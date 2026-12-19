using System;
using System.Collections.Generic;
using RuneMathMage.AI;
using RuneMathMage.Data;

namespace RuneMathMage.Battle
{
    public enum BattlePhase
    {
        BossIntro,    // boss xuất hiện
        Shield,       // Bước 1: vẽ đáp án để phá khiên toán học
        SpellSelect,  // (bản cũ: chọn thẻ phép — không còn dùng, giữ để tương thích)
        Rune,         // Bước 2: vẽ ấn kí bất kỳ → AI nhận ra ấn nào thì tung phép đó
        BossDefeated,
        Victory,
        Defeat
    }

    /// <summary>Buff nhặt được ở hành lang (phải giải đố mới lấy được).</summary>
    public enum BuffKind { Potion, Shield, Hourglass, Crit, Hint }

    public enum OutcomeKind
    {
        ShieldBroken, WrongAnswer, Fizzle, WrongRune, Hit, Timeout, EmptyDrawing, Absorbed, Reflected,
        LayerBroken,  // khiên kép: vỡ lớp thứ nhất, vẽ tiếp ấn thứ hai
        LayerBlocked, // khiên kép: vẽ sai hệ/sai thứ tự, khiên kép hồi lại
        HeavyAttack   // boss tung đòn gồng (không phá khiên kịp trong 10 giây đầu)
    }

    public class CastOutcome
    {
        public OutcomeKind kind;
        public RecognitionResult recognition;
        public bool critical;
        public bool weakness;
        public SpellDef spell;        // phép AI nhận ra từ ấn kí
        public Affinity affinity;     // quan hệ khắc chế với boss
        public bool newlyDiscovered;  // (bản cũ) lần đầu biết quan hệ khắc chế — nay mọi thuộc tính đều hiện sẵn
        public int damage;
        public int bossHealed;        // boss hấp thụ phép: hồi lại ngần này máu
        public int scoreGained;
        public int levelBonus;        // điểm thưởng độ khó của câu (phân bậc)
        public bool healed;
        public bool shieldRaised;

        public bool bossAttacked;
        public bool attackBlocked;
        public int damageTaken;

        public bool attackStunned;    // boss đang choáng (Siêu dẫn) nên không đánh được
        public bool heavy;            // đòn gồng
        public bool heavyInterrupted; // phá khiên nhanh nên chặn được đòn gồng

        public Reaction reaction;     // phản ứng nguyên tố của đòn này
        public int bonusDamage;       // sát thương cộng thêm (Bỏng, Lốc điện)
        public bool reactionHealed;
        public int combo;             // chuỗi đúng liên tiếp sau đòn này (0 = vừa mất chuỗi)
        public bool comboBroken;
        public float comboMultiplier = 1f;
        public bool transformed;      // boss vừa hoá hình
        public int stars;             // số sao của phòng khi hạ boss
        public int layerIndex;        // khiên kép: lớp vừa vỡ / lớp đang chặn

        public bool bossDefeated;
        public bool playerDefeated;
        public string message;
    }

    /// <summary>
    /// Logic trận đấu thuần C# (không phụ thuộc UI).
    /// - Mỗi boss có MÁU; câu hỏi bốc lần lượt từ bộ đề (hết thì xáo lại) cho tới khi boss hết máu.
    /// - Sát thương = gốc × tương khắc (khắc chế ×1,5 · bị kháng ×0,5) × chí mạng (×1,5), nhân dồn.
    /// - Chí mạng "Nhanh tay": phá khiên trong 10 giây đầu của câu (hoặc có buff Chí mạng, chỉ 1 đòn).
    /// - Phản ứng nguyên tố: đòn trúng để lại dấu hệ trên boss; hệ khác trúng tiếp tạo phản ứng ×1,5 + hiệu ứng phụ.
    /// - Khiên kép (boss cấp cao): vẽ đúng 2 ấn theo thứ tự, ấn thứ hai luôn kích hoạt phản ứng.
    /// - Hoá hình: boss còn ≤ 50% máu thì đổi thuộc tính. Đòn gồng: cứ 3 câu, phá khiên trong 10 giây đầu để chặn.
    /// - Chuỗi đúng liên tiếp nhân điểm ×1,2 / ×1,5.
    /// UI chỉ gọi các hàm Submit/Tick và hiển thị kết quả CastOutcome.
    /// </summary>
    public class BattleSession
    {
        public readonly List<BossDef> Bosses;
        readonly List<Question> _pool;
        readonly Random _rng;
        int _cursor;

        public BattlePhase Phase { get; private set; }
        public int BossIndex { get; private set; }
        public BossDef Boss => Bosses[BossIndex];
        public int BossHp { get; private set; }
        public Question CurrentQuestion => _tiered ? _current : _pool.Count == 0 ? null : _pool[_cursor];

        // ---- Phân bậc câu hỏi (Nhận biết – Thông hiểu – Vận dụng) ----
        readonly bool _tiered;
        readonly TieredQuestionPicker _picker;
        Question _current;
        /// <summary>Bộ đề có phân bậc: mỗi boss hỏi một cấp độ (Boss.targetLevel) và nối mạch kiến thức của boss trước.</summary>
        public bool Tiered => _tiered;
        /// <summary>Các mạch kiến thức đã xuất hiện trong trận, theo thứ tự (chế độ phân bậc).</summary>
        public IReadOnlyList<string> ActiveConcepts => _picker != null ? _picker.ActiveConcepts : (IReadOnlyList<string>)Array.Empty<string>();
        /// <summary>Cấp độ của câu đang hỏi (0 nếu trận không phân bậc).</summary>
        public int CurrentLevel => _tiered && CurrentQuestion != null ? CurrentQuestion.level : 0;
        /// <summary>Câu thứ mấy đang hỏi ở boss hiện tại (bắt đầu từ 1).</summary>
        public int BossQuestionNumber { get; private set; }
        public SpellDef SelectedSpell { get; private set; }
        /// <summary>Mọi thuộc tính của boss (khắc chế, kháng, hấp thụ, phản đòn) hiển thị ngay từ đầu cho học sinh dễ hiểu.</summary>
        public bool IsKnown(int boss, Element e) => true;

        public int PlayerHp { get; private set; }
        /// <summary>Máu tối đa của pháp sư, tăng theo số boss và số câu (xem PlayerHpFor).</summary>
        public int MaxHp { get; private set; }
        public bool ShieldActive { get; private set; }
        public float TimeLeft { get; private set; }
        public float TotalSeconds { get; private set; }
        public int Score { get; private set; }

        public int Casts { get; private set; }
        public int SuccessfulCasts { get; private set; }
        public int Crits { get; private set; }
        /// <summary>Số câu trả lời đúng (phá khiên rồi tung phép trúng).</summary>
        public int QuestionsCleared { get; private set; }
        /// <summary>Số câu đã trả lời (đúng hoặc sai, kể cả hết giờ).</summary>
        public int QuestionsAnswered { get; private set; }

        // ---- Chí mạng "Nhanh tay" ----
        /// <summary>Thời gian đã trôi của câu hiện tại ở bước phá khiên.</summary>
        public float QuestionElapsed { get; private set; }
        /// <summary>Độ dài vùng chí mạng (vùng vàng trên thanh thời gian). Giây cộng thêm không kéo dài vùng này.</summary>
        public float CritWindowSeconds => GameConfig.CritWindowFor(CurrentLevel);   // 10 · 15 · 20 giây theo cấp độ câu
        bool _pendingCrit;
        /// <summary>Lúc này có đang được chí mạng không (để tô vàng thanh thời gian).</summary>
        public bool CritAvailable => Phase == BattlePhase.Rune ? _pendingCrit : CritNext || QuestionElapsed < CritWindowSeconds;

        // ---- Buff từ hành lang ----
        public const float HourglassSeconds = 15f;
        /// <summary>Giây cộng thêm cho câu kế tiếp (Đồng hồ cát). Không tính vào điểm thưởng thời gian.</summary>
        public float BonusSeconds { get; private set; }
        /// <summary>Câu kế tiếp chắc chắn chí mạng (buff Chí mạng).</summary>
        public bool CritNext { get; private set; }
        /// <summary>Số lượt loại 2 đáp án sai còn lại (Gợi ý), dùng ở câu trắc nghiệm kế tiếp.</summary>
        public int HintCharges { get; private set; }
        public int BuffsCollected { get; private set; }
        /// <summary>Thời gian tối đa của câu hiện tại (gồm cả giây cộng thêm từ Đồng hồ cát).</summary>
        public float QuestionSeconds { get; private set; }

        // ---- Phản ứng, khiên kép, hoá hình, đòn gồng ----
        /// <summary>Dấu hệ đang bám trên boss (đòn trúng trước để lại).</summary>
        public Element Mark { get; private set; }
        /// <summary>Số lớp khiên kép đã vỡ ở câu này (0 hoặc 1).</summary>
        public int LayersBroken { get; private set; }
        /// <summary>Hệ cần vẽ tiếp để phá khiên kép; None nếu boss không có khiên kép.</summary>
        public Element NextLayer => Boss.HasDualShield && LayersBroken < 2 ? Boss.dualShield[LayersBroken] : Element.None;
        public bool Transformed { get; private set; }
        public bool BossStunned { get; private set; }
        /// <summary>Bỏng từ Bão lửa: đòn trúng kế tiếp +50.</summary>
        public bool BossBurning { get; private set; }
        int _charge;
        /// <summary>Thanh gồng đòn của boss: 1..3; đủ 3 là câu có đòn gồng.</summary>
        public int HeavyCharge => _charge;
        public bool HeavyPending => _charge >= GameConfig.HeavyEvery;

        // ---- Chuỗi, sao, câu cần ôn ----
        public int Combo { get; private set; }
        public int MaxCombo { get; private set; }
        public int Reactions { get; private set; }
        public readonly List<int> BossStars = new List<int>();
        public int TotalStars { get { int n = 0; foreach (var x in BossStars) n += x; return n; } }
        /// <summary>Câu trả lời sai hoặc hết giờ (không trùng), để ôn lại ở màn kết quả.</summary>
        public readonly List<Question> Mistakes = new List<Question>();
        int _roomHpLost, _roomCrits;

        public bool IsOver => Phase == BattlePhase.Victory || Phase == BattlePhase.Defeat;
        public bool IsTimerRunning => Phase == BattlePhase.Shield || Phase == BattlePhase.SpellSelect || Phase == BattlePhase.Rune;

        /// <summary>Kết quả AI mà game đang chờ ở pha hiện tại.</summary>
        public GlyphClass? ExpectedGlyph
        {
            get
            {
                if (Phase == BattlePhase.Shield && CurrentQuestion != null)
                    return CurrentQuestion.IsChoice ? Glyphs.FromLetter(CurrentQuestion.AnswerLetter) : Glyphs.FromDigit(CurrentQuestion.answer);
                if (Phase == BattlePhase.Rune)
                {
                    // Gợi ý "tốt nhất" (dùng cho chế độ giả lập tự đúng): lớp khiên kép cần phá, không thì phép khắc chế boss
                    var want = NextLayer != Element.None ? NextLayer : Boss.weakness;
                    foreach (var sp in GameConfig.Spells) if (sp.element == want) return sp.rune;
                    return GameConfig.Spells[0].rune;
                }
                return null;
            }
        }

        /// <summary>Nhóm ký hiệu game đang chờ → quyết định dùng mô hình CNN nào.</summary>
        public GlyphKind ExpectedKind =>
            Phase == BattlePhase.Rune || Phase == BattlePhase.SpellSelect ? GlyphKind.Rune
            : CurrentQuestion != null && CurrentQuestion.IsChoice ? GlyphKind.Letter : GlyphKind.Digit;

        /// <summary>
        /// Máu pháp sư: 6 + 0,5 máu cho mỗi câu vượt quá 10 + 1 cho mỗi boss vượt quá 3 (tối đa 60).
        /// Cơ sở (mô phỏng): người trả lời ĐÚNG HẾT nhưng chậm (quá 10 giây, không chặn được đòn gồng) mất khoảng
        /// 0,5 máu mỗi câu, nên vẫn thắng và còn dư để trả lời sai khoảng 1/5 số câu.
        /// Ví dụ 10 câu/3 boss = 6 máu; 20 câu/4 boss = 12; 30 câu/5 boss = 18; 50 câu/7 boss = 30.
        /// </summary>
        public static int PlayerHpFor(List<BossDef> bosses)
        {
            int questions = 0;
            foreach (var b in bosses) questions += b.questionsToDefeat;
            int hp = GameConfig.PlayerMaxHp + (Math.Max(0, questions - 10) + 1) / 2 + Math.Max(0, bosses.Count - 3);
            return Math.Min(60, hp);
        }

        readonly bool _shuffle = true;

        /// <param name="shuffle">false = hỏi đúng thứ tự giáo viên soạn (tắt "Tráo thứ tự câu").</param>
        public BattleSession(List<BossDef> bosses, List<Question> questions, int? seed = null, bool shuffle = true)
        {
            _shuffle = shuffle;
            if (bosses == null || bosses.Count == 0) throw new ArgumentException("Cần ít nhất một boss.");
            if (questions == null || questions.Count == 0) throw new ArgumentException("Bộ đề đang trống.");
            Bosses = bosses;
            _rng = seed.HasValue ? new Random(seed.Value) : new Random();
            _pool = new List<Question>(questions);
            Shuffle();
            // Bộ đề có phân bậc: gắn cấp độ cho từng boss (máu, sát thương theo hệ số bậc) và chọn câu theo mạch kiến thức
            _tiered = GameConfig.ApplyTiers(bosses, questions);
            if (_tiered)
            {
                var levels = new int[bosses.Count];
                for (int i = 0; i < levels.Length; i++) levels[i] = bosses[i].targetLevel;
                _picker = new TieredQuestionPicker(questions, levels, _rng, shuffle);
                _current = _picker.Next(0);
            }
            MaxHp = PlayerHpFor(bosses);
            PlayerHp = MaxHp;
            BossIndex = 0;
            BossHp = Boss.maxHp;
            Phase = BattlePhase.BossIntro;
        }

        public void BeginFight()
        {
            if (Phase != BattlePhase.BossIntro) return;
            Phase = BattlePhase.Shield;
            BossQuestionNumber = 1;
            _charge = 0;
            StartQuestionTimer();
        }

        // ---------- Hàng đợi câu hỏi ----------
        void Shuffle()
        {
            if (!_shuffle) return;
            for (int i = _pool.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                (_pool[i], _pool[j]) = (_pool[j], _pool[i]);
            }
        }

        /// <summary>Sang câu kế; hết bộ đề thì xáo lại (tránh hỏi lại ngay câu vừa hỏi).</summary>
        void AdvanceCursor()
        {
            if (_tiered) { _current = _picker.Next(BossIndex); return; }
            _cursor++;
            if (_cursor < _pool.Count) return;
            var last = _pool[_pool.Count - 1];
            Shuffle();
            if (_shuffle && _pool.Count > 1 && _pool[0] == last) (_pool[0], _pool[1]) = (_pool[1], _pool[0]);
            _cursor = 0;
        }

        void NextQuestion()
        {
            AdvanceCursor();
            BossQuestionNumber++;
            Phase = BattlePhase.Shield;
            _pendingCrit = false;
            LayersBroken = 0;
            StartQuestionTimer();
        }

        void StartQuestionTimer()
        {
            QuestionSeconds = Math.Max(Boss.secondsPerQuestion, GameConfig.MinSecondsFor(CurrentLevel)) + BonusSeconds;
            TimeLeft = QuestionSeconds;
            BonusSeconds = 0f;
            QuestionElapsed = 0f;
            if (_charge < GameConfig.HeavyEvery) _charge++; // đòn gồng chưa tung thì vẫn chờ ở câu sau
        }

        public void Tick(float dt, out CastOutcome timeoutOutcome)
        {
            timeoutOutcome = null;
            if (!IsTimerRunning) return;
            TotalSeconds += dt;
            TimeLeft -= dt;
            if (Phase == BattlePhase.Shield)
            {
                QuestionElapsed += dt;
                if (HeavyPending && QuestionElapsed > CritWindowSeconds)
                {
                    // Không phá khiên kịp trong cửa sổ chí mạng (10/15/20 giây): boss tung đòn gồng, câu hỏi vẫn tiếp tục
                    _charge = 0;
                    timeoutOutcome = new CastOutcome { kind = OutcomeKind.HeavyAttack, heavy = true, message = $"{Boss.name} tung ĐÒN GỒNG!" };
                    BossAttack(timeoutOutcome, true);
                    return;
                }
            }
            if (TimeLeft > 0f) return;

            timeoutOutcome = new CastOutcome { kind = OutcomeKind.Timeout, message = "Hết giờ! Boss tấn công, sang câu khác." };
            CountAnswer();
            RecordMistake();
            BreakCombo(timeoutOutcome);
            BossAttack(timeoutOutcome);
            if (Phase != BattlePhase.Defeat) NextQuestion();
        }

        // ---------- Buff ----------
        /// <summary>Nhận buff sau khi giải đúng câu đố ở hành lang.</summary>
        public string GrantBuff(BuffKind kind)
        {
            BuffsCollected++;
            switch (kind)
            {
                case BuffKind.Potion:
                    if (PlayerHp < MaxHp) { PlayerHp++; return "Bình máu: +1 máu!"; }
                    ShieldActive = true;
                    return "Bình máu: máu đã đầy, nhận Khiên thay thế!";
                case BuffKind.Shield: ShieldActive = true; return "Khiên: chặn đòn kế tiếp của boss!";
                case BuffKind.Hourglass: BonusSeconds += HourglassSeconds; return $"Đồng hồ cát: +{HourglassSeconds:0} giây cho câu tiếp theo!";
                case BuffKind.Crit: CritNext = true; return "Chí mạng: câu tiếp theo chắc chắn CHÍ MẠNG ×1,5!";
                default: HintCharges++; return "Gợi ý: loại 2 đáp án sai ở câu trắc nghiệm tiếp theo!";
            }
        }

        /// <summary>Dùng một lượt Gợi ý (UI gọi khi hiện câu trắc nghiệm).</summary>
        public bool UseHint()
        {
            if (HintCharges <= 0) return false;
            HintCharges--;
            return true;
        }

        // ---------- Bước 1: phá khiên ----------
        public CastOutcome SubmitShield(RecognitionResult r, bool emptyDrawing)
        {
            if (Phase != BattlePhase.Shield) throw new InvalidOperationException("Không ở pha phá khiên.");
            var o = new CastOutcome { recognition = r };
            if (emptyDrawing) { o.kind = OutcomeKind.EmptyDrawing; o.message = "Bảng phép đang trống — hãy vẽ đáp án."; return o; }

            Casts++;
            var expected = ExpectedGlyph.Value;
            string drawnName = Glyphs.DisplayName(r.label);

            if (r.label != expected)
            {
                o.kind = OutcomeKind.WrongAnswer;
                o.message = Glyphs.KindOf(r.label) == Glyphs.KindOf(expected)
                    ? $"AI đọc được {drawnName} — sai đáp án! Sang câu khác."
                    : $"AI thấy {drawnName} — cần vẽ một {Glyphs.KindName(Glyphs.KindOf(expected))}! Sang câu khác.";
                CountAnswer();
                RecordMistake();
                BreakCombo(o);
                BossAttack(o);
                if (Phase != BattlePhase.Defeat) NextQuestion(); // sai thì đổi câu, tránh đoán lần lượt A, B, C
            }
            else if (r.confidence < GameConfig.FizzleThreshold)
            {
                // Đúng đáp án nhưng vẽ quá ẩu: boss đánh, vẫn giữ câu này để vẽ lại cho rõ
                o.kind = OutcomeKind.Fizzle;
                o.message = $"Đúng {drawnName} nhưng nét vẽ quá ẩu ({r.ConfidencePercent}%) — phép xịt! Vẽ lại rõ hơn.";
                BreakCombo(o);
                BossAttack(o);
            }
            else
            {
                o.kind = OutcomeKind.ShieldBroken;
                SuccessfulCasts++;
                bool fast = QuestionElapsed <= CritWindowSeconds;
                _pendingCrit = fast || CritNext;
                o.critical = _pendingCrit;
                o.message = _pendingCrit
                    ? (fast ? "Khiên vỡ thật nhanh! Phép tiếp theo sẽ CHÍ MẠNG — vẽ ấn chú!" : "Khiên vỡ! Buff Chí mạng: phép tiếp theo CHÍ MẠNG — vẽ ấn chú!")
                    : "Khiên vỡ! Vẽ ấn chú để tấn công!";
                if (HeavyPending && fast)
                {
                    _charge = 0;
                    o.heavyInterrupted = true;
                    o.message = $"Phá khiên trong {CritWindowSeconds:0} giây — đã CHẶN ĐÒN GỒNG! Phép tiếp theo CHÍ MẠNG!";
                }
                if (Boss.HasDualShield)
                    o.message += $" Khiên kép: vẽ {GameConfig.ElementName(Boss.dualShield[0])} rồi {GameConfig.ElementName(Boss.dualShield[1])}.";
                Phase = BattlePhase.Rune;
            }
            return o;
        }

        // ---------- (tương thích bản cũ) ----------
        public void SelectSpell(SpellDef spell)
        {
            if (Phase != BattlePhase.SpellSelect && Phase != BattlePhase.Rune) return;
            SelectedSpell = spell;
            Phase = BattlePhase.Rune;
        }

        public void BackToSpellSelect() { }

        // ---------- Bước 2: vẽ ấn kí → AI nhận ra phép → tính khắc chế + sát thương ----------
        public CastOutcome SubmitRune(RecognitionResult r, bool emptyDrawing)
        {
            if (Phase != BattlePhase.Rune) throw new InvalidOperationException("Không ở pha kết ấn.");
            var o = new CastOutcome { recognition = r };
            if (emptyDrawing) { o.kind = OutcomeKind.EmptyDrawing; o.message = "Bảng phép đang trống — hãy vẽ ấn chú."; return o; }

            Casts++;
            var spell = GameConfig.SpellForRune(r.label);
            o.spell = spell;
            if (spell == null)
            {
                o.kind = OutcomeKind.WrongRune;
                o.message = $"AI thấy {Glyphs.DisplayName(r.label)} — đó không phải ấn chú!";
                BreakCombo(o);
                BossAttack(o);
                return o;
            }
            if (r.confidence < GameConfig.FizzleThreshold)
            {
                o.kind = OutcomeKind.Fizzle;
                o.message = $"Ấn {Glyphs.DisplayName(r.label)} quá ẩu ({r.ConfidencePercent}%) — phép xịt!";
                BreakCombo(o);
                BossAttack(o);
                return o;
            }

            o.affinity = GameConfig.AffinityOf(Boss, spell.element);
            string el = GameConfig.ElementName(spell.element);

            if (o.affinity == Affinity.Reflect)
            {
                // Phản đòn: phép bật ngược lại người chơi, vẫn ở pha vẽ ấn để thử phép khác
                o.kind = OutcomeKind.Reflected;
                o.message = $"{spell.name} bị PHẢN ĐÒN — {Boss.name} phản lại hệ {el}!";
                BreakCombo(o);
                BossAttack(o);
                return o;
            }
            if (o.affinity == Affinity.Absorb)
            {
                // Hấp thụ: boss hút phép và hồi máu, sang câu khác
                o.kind = OutcomeKind.Absorbed;
                o.bossHealed = Math.Min(GameConfig.ScaleDamage(spell.baseDamage, Boss.targetLevel), Boss.maxHp - BossHp);
                BossHp += o.bossHealed;
                o.message = $"{Boss.name} HẤP THỤ hệ {el} — hồi {o.bossHealed} máu!";
                CountAnswer();
                BreakCombo(o);
                NextQuestion();
                return o;
            }

            // Khiên kép: ấn hệ (không tính Khiên/Hồi sinh) phải đúng thứ tự 2 lớp
            if (Boss.HasDualShield && spell.element != Element.None)
            {
                var need = Boss.dualShield[LayersBroken];
                string first = GameConfig.ElementName(Boss.dualShield[0]), second = GameConfig.ElementName(Boss.dualShield[1]);
                if (spell.element != need)
                {
                    o.kind = OutcomeKind.LayerBlocked;
                    o.layerIndex = LayersBroken;
                    if (LayersBroken > 0) Mark = Element.None;
                    LayersBroken = 0;
                    o.message = $"Khiên kép chặn {spell.name}! Phải vẽ {first} trước, rồi {second}.";
                    BreakCombo(o);
                    return o;
                }
                if (LayersBroken == 0)
                {
                    o.kind = OutcomeKind.LayerBroken;
                    o.layerIndex = 0;
                    SuccessfulCasts++;
                    LayersBroken = 1;
                    Mark = spell.element; // lớp thứ nhất để lại dấu: ấn thứ hai chắc chắn tạo phản ứng
                    o.message = $"Vỡ lớp khiên {first}! Vẽ tiếp {second} để phá lớp cuối.";
                    return o;
                }
                LayersBroken = 2; // ấn thứ hai đúng: đòn đánh xuyên khiên kép
            }

            // Trúng đòn
            SuccessfulCasts++;
            o.kind = OutcomeKind.Hit;
            o.critical = _pendingCrit;
            o.weakness = o.affinity == Affinity.Weak;

            // Phản ứng nguyên tố: dấu hệ cũ + hệ mới khác nhau
            if (spell.element != Element.None)
            {
                o.reaction = GameConfig.ReactionOf(Mark, spell.element);
                Mark = o.reaction != Reaction.None ? Element.None : spell.element;
            }

            float dmg = spell.baseDamage;
            if (o.weakness) dmg *= GameConfig.WeaknessMultiplier;
            if (o.affinity == Affinity.Resist) dmg *= GameConfig.ResistMultiplier;
            if (o.critical) { dmg *= GameConfig.CriticalMultiplier; Crits++; _roomCrits++; }
            if (o.reaction != Reaction.None) { dmg *= GameConfig.ReactionMultiplier; Reactions++; }
            if (_pendingCrit) CritNext = false; // buff Chí mạng chỉ dùng cho 1 đòn trúng, kể cả khi đã nhanh tay
            if (BossBurning) { BossBurning = false; o.bonusDamage += GameConfig.BurnBonus; }
            switch (o.reaction)
            {
                case Reaction.Firestorm: BossBurning = true; break;
                case Reaction.Superconduct: BossStunned = true; break;
                case Reaction.Steam: BonusSeconds += GameConfig.SteamSeconds; break;
                case Reaction.ChainLightning: o.bonusDamage += GameConfig.ChainBonus; break;
                case Reaction.Holy: if (PlayerHp < MaxHp) { PlayerHp++; o.reactionHealed = true; } break;
            }
            // Hệ số bậc theo cấp độ của PHÒNG (Boss.targetLevel), không theo câu thực tế — khớp đúng máu boss = số câu × sát thương chuẩn
            o.damage = GameConfig.ScaleDamage(dmg + o.bonusDamage, Boss.targetLevel);
            BossHp = Math.Max(0, BossHp - o.damage);

            if (spell.effect == SpellEffect.Heal && PlayerHp < MaxHp) { PlayerHp++; o.healed = true; }
            if (spell.effect == SpellEffect.BlockNextAttack) { ShieldActive = true; o.shieldRaised = true; }

            // Chuỗi đúng liên tiếp nhân điểm. Giây cộng thêm từ Đồng hồ cát không được tính vào điểm thưởng
            Combo++;
            MaxCombo = Math.Max(MaxCombo, Combo);
            o.combo = Combo;
            o.comboMultiplier = GameConfig.ComboMultiplier(Combo);
            int timeBonus = (int)Math.Ceiling(Math.Max(0f, Math.Min(TimeLeft, Boss.secondsPerQuestion))) * GameConfig.TimeBonusPerSecond;
            o.levelBonus = GameConfig.LevelScoreBonus(CurrentLevel);   // thưởng độ khó: Thông hiểu +80 · Vận dụng +180
            o.scoreGained = (int)Math.Round((o.damage + timeBonus + o.levelBonus) * o.comboMultiplier);
            Score += o.scoreGained;

            var parts = new List<string> { $"{spell.name}: {o.damage} sát thương" };
            if (o.reaction != Reaction.None) parts.Add($"{GameConfig.ReactionName(o.reaction).ToUpper()} ×1,5");
            if (o.critical) parts.Add("CHÍ MẠNG ×1,5");
            if (o.weakness) parts.Add("KHẮC CHẾ ×1,5");
            if (o.affinity == Affinity.Resist) parts.Add($"bị kháng hệ {el} ×0,5");
            if (o.healed || o.reactionHealed) parts.Add("+1 máu");
            if (o.shieldRaised) parts.Add("khiên sẵn sàng");
            o.message = string.Join(" · ", parts);

            QuestionsCleared++;
            CountAnswer();
            SelectedSpell = null;

            if (BossHp <= 0)
            {
                o.bossDefeated = true;
                _pendingCrit = false;
                // Sao của phòng: 1 sao hạ boss · +1 nếu mất tối đa 1 máu · +1 nếu có chí mạng
                o.stars = 1 + (_roomHpLost <= 1 ? 1 : 0) + (_roomCrits > 0 ? 1 : 0);
                BossStars.Add(o.stars);
                if (!_tiered) AdvanceCursor(); // boss sau bắt đầu bằng câu mới (phân bậc: chọn ở NextBoss theo bậc của boss sau)
                Phase = BossIndex >= Bosses.Count - 1 ? BattlePhase.Victory : BattlePhase.BossDefeated;
                return o;
            }
            if (Boss.form2 != null && !Transformed && BossHp * 2 <= Boss.maxHp)
            {
                // Hoá hình: đổi thuộc tính, dấu hệ cũ tan biến
                Boss.ApplyForm(Boss.form2);
                Transformed = true;
                Mark = Element.None;
                o.transformed = true;
            }
            NextQuestion();
            return o;
        }

        /// <summary>Sau khi hạ boss: chuyển sang boss kế tiếp.</summary>
        public void NextBoss()
        {
            if (Phase != BattlePhase.BossDefeated) return;
            BossIndex++;
            BossHp = Boss.maxHp;
            if (_tiered) _current = _picker.Next(BossIndex);
            BossQuestionNumber = 0;
            ShieldActive = false;
            Mark = Element.None;
            LayersBroken = 0;
            Transformed = BossStunned = BossBurning = false;
            _charge = 0;
            _roomHpLost = _roomCrits = 0;
            Phase = BattlePhase.BossIntro;
        }

        void BreakCombo(CastOutcome o)
        {
            if (Combo > 0) o.comboBroken = Combo >= 2;
            Combo = 0;
        }

        /// <summary>Các câu đã gặp trong trận (kể cả sai), cho thống kê câu hỏi của phòng học.</summary>
        public readonly List<Question> Asked = new List<Question>();

        void CountAnswer()
        {
            QuestionsAnswered++;
            var q = CurrentQuestion;
            if (q != null) Asked.Add(q);
        }

        void RecordMistake()
        {
            var q = CurrentQuestion;
            if (q != null && !Mistakes.Contains(q)) Mistakes.Add(q);
        }

        void BossAttack(CastOutcome o, bool heavy = false)
        {
            o.bossAttacked = true;
            if (BossStunned)
            {
                BossStunned = false;
                o.attackStunned = true;
                o.message += heavy ? " Nhưng boss đang CHOÁNG, đòn gồng tan biến!" : " Boss đang CHOÁNG, không đánh được!";
                return;
            }
            if (ShieldActive)
            {
                ShieldActive = false;
                o.attackBlocked = true;
                o.message += " Khiên Ma Thuật đã chặn đòn!";
                return;
            }
            o.damageTaken = Boss.attackDamage + (heavy ? 1 : 0);
            _roomHpLost += o.damageTaken;
            PlayerHp = Math.Max(0, PlayerHp - o.damageTaken);
            if (PlayerHp <= 0)
            {
                o.playerDefeated = true;
                Phase = BattlePhase.Defeat;
            }
        }

        public RunRecord ToRecord(string playerName, string setTitle) => new RunRecord
        {
            playerName = playerName,
            setTitle = setTitle,
            victory = Phase == BattlePhase.Victory,
            score = Score,
            totalSeconds = TotalSeconds,
            casts = Casts,
            successfulCasts = SuccessfulCasts,
            crits = Crits,
            maxCombo = MaxCombo,
            stars = TotalStars,
            dateIso = DateTime.Now.ToString("yyyy-MM-dd HH:mm")
        };
    }

    /// <summary>
    /// Chọn câu cho trận có phân bậc, liên kết mạch kiến thức giữa các boss (Concept-Locked Progression):
    ///  • Chặng Nhận biết: rút câu bậc 1 của các mạch hạt giống (nhiều boss bậc 1 thì chia đều tập hạt giống), ghi mạch vào ActiveConcepts.
    ///  • Chặng Thông hiểu: ưu tiên câu bậc 2 của mạch do chặng bậc 1 tương ứng giới thiệu (5 boss: Boss 3 nối Boss 1, Boss 4 nối Boss 2), rồi mạch đã gặp.
    ///  • Chặng Vận dụng: ưu tiên câu bậc 3 của các mạch đã gặp từ đầu trận.
    ///  • Hết câu ưu tiên: câu cùng bậc bất kỳ → bậc lân cận (ưu tiên mạch đã gặp) → câu bất kỳ → hết cả bộ thì xáo lại (không lặp ngay câu vừa hỏi).
    /// Trong cùng mức ưu tiên: mạch ít được hỏi ở bậc này nhất trước (xoay vòng các mạch), rồi theo thứ tự mạch xuất hiện.
    /// </summary>
    public class TieredQuestionPicker
    {
        readonly List<Question> _all;
        readonly int[] _bossLevels;
        readonly List<string> _seeds = new List<string>();
        readonly HashSet<Question> _asked = new HashSet<Question>();
        readonly Dictionary<string, int> _used = new Dictionary<string, int>();      // "mạch|bậc" → số câu đã hỏi
        readonly Dictionary<string, int> _introducedBy = new Dictionary<string, int>(); // mạch → chặng bậc 1 đã giới thiệu
        public readonly List<string> ActiveConcepts = new List<string>();
        Question _last;

        public IReadOnlyList<string> Seeds => _seeds;

        public TieredQuestionPicker(List<Question> questions, int[] bossLevels, Random rng, bool shuffle)
        {
            _all = new List<Question>(questions);
            _bossLevels = bossLevels ?? new int[0];
            if (shuffle)
                for (int i = _all.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (_all[i], _all[j]) = (_all[j], _all[i]); }
            // Mạch hạt giống: theo thứ tự xuất hiện (đã xáo nếu bật Tráo câu); mạch liên kết (có câu ở ≥ 2 bậc) đứng trước
            var order = new List<string>();
            var mask = new Dictionary<string, int>();
            foreach (var q in _all)
            {
                if (q == null || !q.HasConcept) continue;
                if (!mask.ContainsKey(q.conceptId)) { mask[q.conceptId] = 0; order.Add(q.conceptId); }
                mask[q.conceptId] |= 1 << Math.Max(0, Math.Min(3, q.level));
            }
            foreach (var c in order) if (Bits(mask[c] & 0b1110) >= 2) _seeds.Add(c);
            foreach (var c in order) if (Bits(mask[c] & 0b1110) < 2) _seeds.Add(c);
        }

        static int Bits(int m) { int n = 0; for (; m != 0; m &= m - 1) n++; return n; }

        int LevelOf(int boss) => boss >= 0 && boss < _bossLevels.Length ? _bossLevels[boss] : 0;
        int StageCount(int level) { int n = 0; foreach (var l in _bossLevels) if (l == level) n++; return Math.Max(1, n); }
        int StageIndex(int boss) { int n = 0; for (int i = 0; i < boss && i < _bossLevels.Length; i++) if (_bossLevels[i] == LevelOf(boss)) n++; return n; }

        /// <summary>Phần tập hạt giống dành cho boss bậc 1 này (chia đều cho các boss bậc 1).</summary>
        List<string> SeedChunk(int boss)
        {
            int m = StageCount(1), k = StageIndex(boss), n = _seeds.Count;
            int a = k * n / m, b = (k + 1) * n / m;
            return _seeds.GetRange(a, Math.Max(0, b - a));
        }

        public Question Next(int boss)
        {
            int lv = LevelOf(boss);
            var q = Pick(boss, lv);
            if (q == null)
            {
                // Đã hỏi hết bộ đề: xáo lại, tránh hỏi lại ngay câu vừa hỏi
                _asked.Clear();
                if (_last != null && _all.Count > 1) _asked.Add(_last);
                q = Pick(boss, lv) ?? _last ?? (_all.Count > 0 ? _all[0] : null);
            }
            if (q == null) return null;
            _asked.Add(q);
            _last = q;
            if (q.HasConcept)
            {
                string key = q.conceptId + "|" + q.level;
                _used[key] = (_used.TryGetValue(key, out int u) ? u : 0) + 1;
                if (!ActiveConcepts.Contains(q.conceptId))
                {
                    ActiveConcepts.Add(q.conceptId);
                    if (lv == 1) _introducedBy[q.conceptId] = StageIndex(boss);
                }
            }
            return q;
        }

        Question Pick(int boss, int lv)
        {
            Question best;
            if (lv == 1)
            {
                var chunk = SeedChunk(boss);
                if ((best = Choose(q => q.level == 1 && chunk.Contains(q.conceptId))) != null) return best;
                if ((best = Choose(q => q.level == 1 && q.HasConcept)) != null) return best;
            }
            else if (lv >= 2)
            {
                if (lv == 2)
                {
                    // nối đúng mạch của chặng bậc 1 tương ứng
                    int pref = StageIndex(boss) * StageCount(1) / StageCount(2);
                    if ((best = Choose(q => q.level == 2 && q.HasConcept && _introducedBy.TryGetValue(q.conceptId, out int st) && st == pref)) != null) return best;
                }
                if ((best = Choose(q => q.level == lv && q.HasConcept && ActiveConcepts.Contains(q.conceptId))) != null) return best;
            }
            if ((best = Choose(q => q.level == lv)) != null) return best;                                   // fallback 1: cùng bậc
            if ((best = Choose(q => Math.Abs(q.level - lv) == 1 && q.HasConcept && ActiveConcepts.Contains(q.conceptId))) != null) return best;
            if ((best = Choose(q => Math.Abs(q.level - lv) == 1)) != null) return best;                    // fallback 2: bậc lân cận
            return Choose(q => true);                                                                         // fallback 3: bất kỳ
        }

        Question Choose(Func<Question, bool> pred)
        {
            Question best = null;
            int bestUse = int.MaxValue, bestRank = int.MaxValue;
            foreach (var q in _all)
            {
                if (q == null || _asked.Contains(q) || !pred(q)) continue;
                int use = 0, rank = 1 << 20;
                if (q.HasConcept)
                {
                    use = _used.TryGetValue(q.conceptId + "|" + q.level, out int u) ? u : 0;
                    int a = ActiveConcepts.IndexOf(q.conceptId);
                    rank = a >= 0 ? a : 1000 + _seeds.IndexOf(q.conceptId);
                }
                if (use < bestUse || (use == bestUse && rank < bestRank)) { best = q; bestUse = use; bestRank = rank; }
            }
            return best;
        }
    }
}
