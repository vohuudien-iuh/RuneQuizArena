using System.Collections.Generic;
using RuneMathMage.AI;
using UnityEngine;

namespace RuneMathMage.Battle
{
    public enum Element { None, Fire, Lightning, Wind, Water, Light }
    public enum SpellEffect { Damage, BlockNextAttack, Heal }
    public enum Affinity { Neutral, Weak, Resist, Absorb, Reflect }
    /// <summary>Phản ứng nguyên tố: hai hệ khác nhau trúng boss liên tiếp.</summary>
    public enum Reaction { None, Firestorm, Superconduct, Steam, ChainLightning, Holy }

    public class SpellDef
    {
        public string id;
        public string name;
        public string description;
        public GlyphClass rune;
        public Element element;
        public int baseDamage;
        public SpellEffect effect;
        public Color color;
        public string runeHint; // gợi ý cách vẽ hiển thị trên thẻ
    }

    /// <summary>Dạng thứ hai của boss (hoá hình khi còn một nửa máu).</summary>
    public class BossForm
    {
        public string attribute;
        public Color attributeColor;
        public Element weakness, resist, absorb, reflect;
        public Element[] dualShield;
    }

    public class BossDef
    {
        public string name;
        public string title;
        public Element weakness;   // trúng: ×2 sát thương (biết trước)
        public Element resist;     // trúng: ×0,5 sát thương
        public Element absorb;     // boss hấp thụ: hồi lại khiên, phải giải lại câu hỏi
        public Element reflect;    // phản đòn: không gây sát thương, người chơi mất máu
        public int attackDamage;
        public float secondsPerQuestion;
        public Color bodyColor;
        public Color shieldColor;
        public int maxHp;          // máu boss: đánh hết máu thì sang phòng sau (không giới hạn số câu)
        public int questionsToDefeat; // số câu đúng cần để hạ boss khi đánh đúng hệ khắc chế, không chí mạng
        public int hitDamage;         // sát thương chuẩn của một câu đúng (dùng để tính máu và vẽ vạch trên thanh máu)
        /// <summary>Cấp độ câu hỏi mục tiêu của phòng này: 0 = không phân bậc (như cũ) · 1 Nhận biết · 2 Thông hiểu · 3 Vận dụng.</summary>
        public int targetLevel;
        public string attribute;   // thuộc tính hiển thị: Nước, Bóng tối, Gió, Đất, Lửa
        public Color attributeColor;
        public int visual;         // model 3D: 0 Slime, 1 Xương, 2 Rồng, 3 Sát thủ xương (KayKit Rogue), 4 Pháp sư xương (KayKit Mage), 5 Quỷ (Demon), 6 Orc
        /// <summary>Khiên kép (boss cấp cao): phải vẽ đúng 2 ấn theo thứ tự; null = không có.</summary>
        public Element[] dualShield;
        /// <summary>Dạng hoá hình khi còn ≤ 50% máu; null = không hoá hình.</summary>
        public BossForm form2;

        public bool HasDualShield => dualShield != null && dualShield.Length == 2;

        public void ApplyForm(BossForm f)
        {
            attribute = f.attribute; attributeColor = f.attributeColor;
            weakness = f.weakness; resist = f.resist; absorb = f.absorb; reflect = f.reflect;
            dualShield = f.dualShield;
        }
    }

    /// <summary>Cấu hình cân bằng game. Đặt ở một chỗ để dễ chỉnh và trình bày trong báo cáo.</summary>
    public static class GameConfig
    {
        public const int PlayerMaxHp = 6;
        public const float FizzleThreshold = 0.50f;   // < 50%: phép xịt, mất lượt
        // Hệ số sát thương, NHÂN dồn với nhau: gốc × tương khắc × chí mạng
        public const float CriticalMultiplier = 1.5f;
        public const float CritWindowSeconds = 10f;    // chí mạng "Nhanh tay": phá khiên trong 10 giây đầu của câu
        public const float ReactionMultiplier = 1.5f;  // phản ứng nguyên tố
        public const int HeavyEvery = 3;               // cứ 3 câu boss gồng một đòn lớn (+1 sát thương)
        public const int BurnBonus = 50;               // Bão lửa: đòn trúng kế tiếp +50
        public const int ChainBonus = 50;              // Lốc điện: +50 sát thương ngay
        public const float SteamSeconds = 5f;          // Hơi nước: +5 giây cho câu sau
        public const int DualShieldExtraSeconds = 5;   // boss khiên kép: thêm 5 giây mỗi câu để vẽ 2 ấn
        public const float WeaknessMultiplier = 1.5f;  // dùng hệ khắc chế
        public const float ResistMultiplier = 0.5f;    // dùng hệ bị kháng
        public const int TimeBonusPerSecond = 10;

        public static readonly List<SpellDef> Spells = new List<SpellDef>
        {
            new SpellDef { id = "fire", name = "Hoả Cầu", rune = GlyphClass.Triangle, element = Element.Fire,
                baseDamage = 100, effect = SpellEffect.Damage, color = new Color(1f, 0.45f, 0.2f),
                description = "Sát thương Lửa", runeHint = "△" },
            new SpellDef { id = "lightning", name = "Lôi Điện", rune = GlyphClass.Lightning, element = Element.Lightning,
                baseDamage = 100, effect = SpellEffect.Damage, color = new Color(1f, 0.9f, 0.25f),
                description = "Sát thương Sét", runeHint = "ϟ" },
            new SpellDef { id = "wind", name = "Lốc Xoáy", rune = GlyphClass.Spiral, element = Element.Wind,
                baseDamage = 100, effect = SpellEffect.Damage, color = new Color(0.55f, 1f, 0.7f),
                description = "Sát thương Gió", runeHint = "@" },
            new SpellDef { id = "ice", name = "Băng Tuyết", rune = GlyphClass.Circle, element = Element.Water,
                baseDamage = 100, effect = SpellEffect.Damage, color = new Color(0.45f, 0.82f, 1f),
                description = "Sát thương Băng, đóng băng boss", runeHint = "○" },
            new SpellDef { id = "light", name = "Ánh Sao", rune = GlyphClass.Star, element = Element.Light,
                baseDamage = 100, effect = SpellEffect.Damage, color = new Color(1f, 1f, 0.75f),
                description = "Sát thương Ánh sáng", runeHint = "☆" },
            new SpellDef { id = "shield", name = "Khiên Ma Thuật", rune = GlyphClass.Square, element = Element.None,
                baseDamage = 50, effect = SpellEffect.BlockNextAttack, color = new Color(0.6f, 0.75f, 0.9f),
                description = "Chặn đòn kế tiếp", runeHint = "□" },
            new SpellDef { id = "heal", name = "Hồi Sinh", rune = GlyphClass.Heart, element = Element.None,
                baseDamage = 40, effect = SpellEffect.Heal, color = new Color(1f, 0.5f, 0.7f),
                description = "Hồi 1 máu", runeHint = "♡" },
        };

        // ---- Độ dài trận: người chơi chọn số câu đúng để thắng và số boss ----
        public const int MinBosses = 1, MaxBosses = 7;
        public const int MinQuestionsPerBoss = 2;
        public const int MaxQuestions = 100;
        public const int DefaultQuestions = 10, DefaultBosses = 3;
        public static readonly int[] QuestionPresets = { 10, 15, 20, 30, 50 };
        /// <summary>Boss sau trâu hơn boss đầu: trùm cuối nhận số câu gấp 1,5 lần boss đầu (tăng đều ở giữa).</summary>
        public const float LastBossWeight = 1.5f;

        public static int MinQuestionsFor(int bosses) => Mathf.Max(1, bosses) * MinQuestionsPerBoss;
        public static int ClampQuestions(int questions, int bosses) => Mathf.Clamp(questions, MinQuestionsFor(bosses), MaxQuestions);

        /// <summary>
        /// Chia tổng số câu cho các boss: mỗi boss ít nhất 2 câu, phần còn lại chia theo trọng số tăng dần 1 → 1,5
        /// (làm tròn theo phần dư lớn nhất để tổng luôn đúng). Ví dụ 10 câu / 3 boss = 3·3·4; 20 câu / 4 boss = 4·5·5·6.
        /// </summary>
        public static int[] SplitQuestions(int questions, int bosses)
        {
            bosses = Mathf.Clamp(bosses, MinBosses, MaxBosses);
            questions = ClampQuestions(questions, bosses);
            var result = new int[bosses];
            var weight = new float[bosses];
            float sum = 0f;
            for (int i = 0; i < bosses; i++)
            {
                weight[i] = bosses == 1 ? 1f : 1f + (LastBossWeight - 1f) * i / (bosses - 1f);
                sum += weight[i];
                result[i] = MinQuestionsPerBoss;
            }
            int rest = questions - bosses * MinQuestionsPerBoss;
            var frac = new float[bosses];
            int given = 0;
            for (int i = 0; i < bosses; i++)
            {
                float share = rest * weight[i] / sum;
                int whole = Mathf.FloorToInt(share);
                result[i] += whole;
                given += whole;
                frac[i] = share - whole;
            }
            for (; given < rest; given++)
            {
                int best = 0;
                for (int i = 1; i < bosses; i++) if (frac[i] > frac[best] + 1e-4f || (Mathf.Abs(frac[i] - frac[best]) <= 1e-4f && i > best)) best = i;
                result[best]++;
                frac[best] = -1f;
            }
            return result;
        }

        /// <summary>
        /// Sát thương CHUẨN của một câu trả lời đúng: dùng phép khắc chế, không chí mạng, không phản ứng.
        ///  • Boss thường: 100 × 1,5 (khắc chế) = 150.
        ///  • Boss khiên kép: ấn thứ hai là đòn đánh, luôn kèm phản ứng với ấn thứ nhất, nên mạnh hơn
        ///    (Hắc Long 100 × 1,5 × 1,5 = 225; Phù Thuỷ 100 × 1,5 × 1,5 + 50 (Lốc điện) = 275).
        /// Boss hoá hình thì lấy dạng có sát thương thấp hơn, để số câu chọn là số câu TỐI ĐA cần trả lời đúng.
        /// Chí mạng (×1,5), phản ứng nguyên tố, Bỏng... chỉ làm boss chết SỚM hơn, không bao giờ làm trận dài thêm.
        /// </summary>
        public static int StandardHitDamage(BossDef b) => ScaleDamage(StandardHitDamageRaw(b), b.targetLevel);

        /// <summary>Sát thương chuẩn trước hệ số bậc.</summary>
        public static float StandardHitDamageRaw(BossDef b)
        {
            float hit = FormHit(b.weakness, b.resist, b.dualShield);
            if (b.form2 != null) hit = Mathf.Min(hit, FormHit(b.form2.weakness, b.form2.resist, b.form2.dualShield));
            return hit;
        }

        // ================= Phân bậc câu hỏi (Nhận biết – Thông hiểu – Vận dụng) =================

        /// <summary>
        /// Cấp độ mục tiêu của boss thứ i trong N boss (bộ đề có phân bậc).
        ///  • N ≥ 3: (i × 3) / N + 1 → 3 boss 1·2·3 · 4 boss 1·1·2·3 · 5 boss 1·1·2·2·3 · 6 boss 1·1·2·2·3·3 · 7 boss 1·1·1·2·2·3·3.
        ///  • N = 1: Thông hiểu. • N = 2: Nhận biết rồi Vận dụng (thiếu câu Vận dụng thì hạ về bậc cao nhất có — xem ApplyTiers).
        /// </summary>
        public static int BossTargetLevel(int i, int n)
        {
            if (n <= 1) return 2;
            if (n == 2) return i == 0 ? 1 : 3;
            return Mathf.Clamp(i * 3 / n + 1, 1, 3);
        }

        /// <summary>Hệ số bậc của boss: Nhận biết ×1 · Thông hiểu ×1,25 · Vận dụng ×1,5 (nhân cả sát thương phép lẫn máu boss).</summary>
        public static float TierFactor(int level) => level == 2 ? 1.25f : level == 3 ? 1.5f : 1f;

        /// <summary>Sát thương sau hệ số bậc. Dùng CHUNG cho đòn đánh và máu boss nên mỗi vạch máu vẫn đúng bằng 1 câu (luật Buổi 30).</summary>
        public static int ScaleDamage(float raw, int level) => (int)System.Math.Round(raw * TierFactor(level), System.MidpointRounding.AwayFromZero);

        /// <summary>Cửa sổ chí mạng "Nhanh tay" (và chặn đòn gồng) theo cấp độ của câu đang hỏi: 10 · 15 · 20 giây.</summary>
        public static float CritWindowFor(int level) => level == 2 ? 15f : level == 3 ? 20f : CritWindowSeconds;

        /// <summary>Thời gian tối thiểu của câu theo cấp độ (câu Vận dụng cần đủ dài để vùng chí mạng 20 giây có ý nghĩa).</summary>
        public static float MinSecondsFor(int level) => level == 3 ? 40f : level == 2 ? 30f : 0f;

        /// <summary>Điểm thưởng độ khó khi giải đúng (nhân cùng hệ số chuỗi): Thông hiểu +80 · Vận dụng +180.</summary>
        public static int LevelScoreBonus(int level) => level == 2 ? 80 : level == 3 ? 180 : 0;

        public static Color LevelColor(int level) => level switch
        {
            1 => new Color(0.16f, 0.72f, 0.66f),   // xanh ngọc
            2 => new Color(0.96f, 0.62f, 0.12f),   // vàng cam
            3 => new Color(0.9f, 0.3f, 0.62f),     // hồng tím
            _ => new Color(0.5f, 0.5f, 0.6f)
        };

        /// <summary>
        /// Gắn cấp độ mục tiêu cho từng boss theo bộ đề và tính lại sát thương chuẩn / máu với hệ số bậc.
        /// Bộ đề không phân bậc: mọi boss giữ targetLevel = 0 và KHÔNG đổi gì (hành vi như cũ). Trả về bộ đề có phân bậc hay không.
        /// </summary>
        public static bool ApplyTiers(List<BossDef> bosses, IEnumerable<RuneMathMage.Data.Question> questions)
        {
            bool tiered = RuneMathMage.Data.Question.HasTieredQuestions(questions);
            if (!tiered) { foreach (var b in bosses) b.targetLevel = 0; return false; }
            int maxLevel = 0;
            foreach (var q in questions) if (q != null && q.level <= RuneMathMage.Data.Question.MaxLevel) maxLevel = System.Math.Max(maxLevel, q.level);
            for (int i = 0; i < bosses.Count; i++)
            {
                var b = bosses[i];
                int lv = BossTargetLevel(i, bosses.Count);
                if (bosses.Count == 2 && i == 1) lv = System.Math.Min(lv, System.Math.Max(1, maxLevel));
                b.targetLevel = lv;
                if (b.questionsToDefeat > 0)
                {
                    b.hitDamage = StandardHitDamage(b);
                    b.maxHp = b.questionsToDefeat * b.hitDamage;
                }
            }
            return true;
        }

        static float FormHit(Element weakness, Element resist, Element[] dual)
        {
            const float baseDamage = 100f;
            if (dual == null || dual.Length < 2) return baseDamage * WeaknessMultiplier;
            var el = dual[1];
            float d = baseDamage * (el == weakness ? WeaknessMultiplier : el == resist ? ResistMultiplier : 1f);
            var r = ReactionOf(dual[0], el);
            if (r != Reaction.None) d *= ReactionMultiplier;
            if (r == Reaction.ChainLightning) d += ChainBonus;
            return d;
        }

        /// <summary>
        /// Tạo danh sách boss theo bảng tương khắc. Mỗi boss có một thuộc tính; mỗi phép tấn công khắc chế đúng một boss.
        /// Rồng luôn là trùm cuối. Thời gian mỗi câu giảm dần từ 30 xuống 20 giây.
        /// Máu mỗi boss tính theo số câu đúng người chơi chọn (xem SplitQuestions, StandardHitDamage).
        /// </summary>
        public static List<BossDef> CreateBosses(int bossCount = DefaultBosses, int questionCount = DefaultQuestions)
        {
            bossCount = Mathf.Clamp(bossCount, MinBosses, MaxBosses);
            var slime = new BossDef { name = "Slime Hỗn Số", attribute = "Nước", attributeColor = new Color(0.35f, 0.65f, 1f), maxHp = 300,
                weakness = Element.Lightning, resist = Element.Fire, absorb = Element.Water, attackDamage = 1, visual = 0,
                bodyColor = new Color(0.35f, 0.85f, 0.4f), shieldColor = new Color(0.5f, 1f, 0.9f, 0.55f) };
            var skeleton = new BossDef { name = "Hiệp Sĩ Xương Phân Số", attribute = "Bóng tối", attributeColor = new Color(0.62f, 0.45f, 0.9f), maxHp = 400,
                weakness = Element.Light, resist = Element.Water, reflect = Element.Lightning, attackDamage = 1, visual = 1,
                form2 = new BossForm { attribute = "Băng giá", attributeColor = new Color(0.6f, 0.85f, 1f),
                    weakness = Element.Fire, resist = Element.Wind, absorb = Element.Water },
                bodyColor = new Color(0.6f, 0.5f, 0.4f), shieldColor = new Color(1f, 0.8f, 0.4f, 0.55f) };
            var assassin = new BossDef { name = "Sát Thủ Số Âm", attribute = "Gió", attributeColor = new Color(0.45f, 0.9f, 0.65f), maxHp = 450,
                weakness = Element.Fire, resist = Element.Lightning, absorb = Element.Wind, attackDamage = 1, visual = 3,
                form2 = new BossForm { attribute = "Bóng đêm", attributeColor = new Color(0.55f, 0.4f, 0.9f),
                    weakness = Element.Light, resist = Element.Fire, reflect = Element.Water },
                bodyColor = new Color(0.5f, 0.35f, 0.8f), shieldColor = new Color(0.75f, 0.45f, 1f, 0.55f) };
            var witch = new BossDef { name = "Phù Thuỷ Hình Học", attribute = "Đất", attributeColor = new Color(0.8f, 0.6f, 0.35f), maxHp = 600,
                weakness = Element.Wind, resist = Element.Fire, reflect = Element.Light, attackDamage = 1, visual = 4,
                dualShield = new[] { Element.Lightning, Element.Wind },
                bodyColor = new Color(0.4f, 0.8f, 0.55f), shieldColor = new Color(0.45f, 1f, 0.6f, 0.55f) };
            // Boss 2 khác nhau theo độ dài trận: Ngắn = Quỷ Lửa, Vừa = Hiệp Sĩ Xương, Dài = Orc
            var demon = new BossDef { name = "Quỷ Lửa Phép Chia", attribute = "Hoả ngục", attributeColor = new Color(1f, 0.4f, 0.3f), maxHp = 400,
                weakness = Element.Water, resist = Element.Fire, reflect = Element.Lightning, attackDamage = 1, visual = 5,
                form2 = new BossForm { attribute = "Quỷ bóng đêm", attributeColor = new Color(0.62f, 0.4f, 0.95f),
                    weakness = Element.Light, resist = Element.Water, absorb = Element.Fire },
                bodyColor = new Color(0.75f, 0.2f, 0.18f), shieldColor = new Color(1f, 0.45f, 0.3f, 0.55f) };
            var orc = new BossDef { name = "Orc Luỹ Thừa", attribute = "Độc", attributeColor = new Color(0.55f, 0.85f, 0.3f), maxHp = 400,
                weakness = Element.Water, resist = Element.Wind, absorb = Element.Lightning, attackDamage = 1, visual = 6,
                form2 = new BossForm { attribute = "Cuồng nộ", attributeColor = new Color(1f, 0.35f, 0.3f),
                    weakness = Element.Light, resist = Element.Water, reflect = Element.Fire },
                bodyColor = new Color(0.4f, 0.6f, 0.25f), shieldColor = new Color(0.6f, 1f, 0.35f, 0.55f) };
            var dragon = new BossDef { name = "Hắc Long Ma Trận", attribute = "Lửa", attributeColor = new Color(1f, 0.45f, 0.25f), maxHp = 800,
                weakness = Element.Water, resist = Element.Wind, reflect = Element.Fire, attackDamage = 2, visual = 2,
                dualShield = new[] { Element.Lightning, Element.Water },
                form2 = new BossForm { attribute = "Lửa đen", attributeColor = new Color(0.75f, 0.3f, 0.9f),
                    weakness = Element.Light, resist = Element.Water, absorb = Element.Fire,
                    dualShield = new[] { Element.Lightning, Element.Light } },
                bodyColor = new Color(0.45f, 0.2f, 0.65f), shieldColor = new Color(1f, 0.35f, 0.6f, 0.55f) };

            // Đội hình theo số boss (Hắc Long luôn là trùm cuối). 3/4/5 boss giữ đúng đội hình cũ.
            List<BossDef> list;
            switch (bossCount)
            {
                case 1: list = new List<BossDef> { dragon }; break;
                case 2: list = new List<BossDef> { slime, dragon }; break;
                case 3: list = new List<BossDef> { slime, demon, dragon }; break;
                case 4: list = new List<BossDef> { slime, skeleton, assassin, dragon }; break;
                case 5: list = new List<BossDef> { slime, orc, assassin, witch, dragon }; break;
                case 6: list = new List<BossDef> { slime, demon, skeleton, assassin, witch, dragon }; break;
                default: list = new List<BossDef> { slime, demon, skeleton, assassin, orc, witch, dragon }; break;
            }
            // Máu boss = số câu đúng được chia × sát thương chuẩn của một câu đúng
            var split = SplitQuestions(questionCount, list.Count);
            for (int i = 0; i < list.Count; i++)
            {
                var b = list[i];
                b.title = i == list.Count - 1 ? "Trùm cuối" : "Boss " + (i + 1);
                b.secondsPerQuestion = Mathf.Round(Mathf.Lerp(30f, 20f, list.Count == 1 ? 1f : i / (list.Count - 1f)))
                    + (b.HasDualShield ? DualShieldExtraSeconds : 0);
                b.questionsToDefeat = split[i];
                b.hitDamage = StandardHitDamage(b);
                b.maxHp = b.questionsToDefeat * b.hitDamage;
            }
            return list;
        }

        /// <summary>Chuỗi trả lời đúng liên tiếp nhân ĐIỂM (không nhân sát thương để giữ cân bằng máu boss).</summary>
        public static float ComboMultiplier(int combo) => combo >= 3 ? 1.5f : combo == 2 ? 1.2f : 1f;

        public static Reaction ReactionOf(Element a, Element b)
        {
            if (a == Element.None || b == Element.None || a == b) return Reaction.None;
            bool Is(Element x, Element y) => (a == x && b == y) || (a == y && b == x);
            if (Is(Element.Fire, Element.Wind)) return Reaction.Firestorm;
            if (Is(Element.Water, Element.Lightning)) return Reaction.Superconduct;
            if (Is(Element.Fire, Element.Water)) return Reaction.Steam;
            if (Is(Element.Lightning, Element.Wind)) return Reaction.ChainLightning;
            if (a == Element.Light || b == Element.Light) return Reaction.Holy;
            return Reaction.None;
        }

        public static string ReactionName(Reaction r)
        {
            switch (r)
            {
                case Reaction.Firestorm: return "Bão lửa";
                case Reaction.Superconduct: return "Siêu dẫn";
                case Reaction.Steam: return "Hơi nước";
                case Reaction.ChainLightning: return "Lốc điện";
                case Reaction.Holy: return "Thánh hoá";
                default: return "";
            }
        }

        public static string ReactionEffect(Reaction r)
        {
            switch (r)
            {
                case Reaction.Firestorm: return $"Bỏng: đòn trúng kế tiếp +{BurnBonus}";
                case Reaction.Superconduct: return "Choáng: boss bỏ lỡ đòn kế tiếp";
                case Reaction.Steam: return $"+{SteamSeconds:0} giây cho câu sau";
                case Reaction.ChainLightning: return $"+{ChainBonus} sát thương lan điện";
                case Reaction.Holy: return "Hồi 1 máu";
                default: return "";
            }
        }

        public static Color ReactionColor(Reaction r)
        {
            switch (r)
            {
                case Reaction.Firestorm: return new Color(1f, 0.5f, 0.25f);
                case Reaction.Superconduct: return new Color(0.6f, 0.75f, 1f);
                case Reaction.Steam: return new Color(0.85f, 0.9f, 0.95f);
                case Reaction.ChainLightning: return new Color(0.75f, 1f, 0.5f);
                case Reaction.Holy: return new Color(1f, 0.95f, 0.6f);
                default: return Color.white;
            }
        }

        /// <summary>Hai hệ cần cho từng phản ứng (để vẽ bảng hướng dẫn).</summary>
        public static readonly (Reaction r, string pair)[] ReactionTable =
        {
            (Reaction.Firestorm, "Lửa + Gió"), (Reaction.Superconduct, "Băng + Sét"), (Reaction.Steam, "Lửa + Băng"),
            (Reaction.ChainLightning, "Sét + Gió"), (Reaction.Holy, "Ánh sáng + hệ khác"),
        };

        /// <summary>Cơ chế riêng của boss (khiên kép, hoá hình) để hiện ở bảng tương khắc và màn giới thiệu.</summary>
        public static string MechanicText(BossDef b)
        {
            var parts = new List<string>();
            if (b.HasDualShield) parts.Add($"Khiên kép {ElementName(b.dualShield[0])} → {ElementName(b.dualShield[1])}");
            if (b.form2 != null) parts.Add($"Hoá hình ở 50% máu: hệ {b.form2.attribute}");
            return string.Join(" · ", parts);
        }

        /// <summary>Hiệu ứng đặc biệt của boss, ví dụ "Hấp thụ Băng" hoặc "Phản đòn Sét".</summary>
        public static string SpecialText(BossDef b) =>
            b.absorb != Element.None ? "Hấp thụ " + ElementName(b.absorb)
            : b.reflect != Element.None ? "Phản đòn " + ElementName(b.reflect) : "Không có";

        public static Color ElementColor(Element e)
        {
            var sp = Spells.Find(x => x.element == e);
            return sp != null ? sp.color : Color.white;
        }

        public static SpellDef SpellForRune(GlyphClass rune) => Spells.Find(sp => sp.rune == rune);

        /// <summary>Quan hệ khắc chế của một hệ với boss.</summary>
        public static Affinity AffinityOf(BossDef b, Element e)
        {
            if (e == Element.None) return Affinity.Neutral;
            if (e == b.weakness) return Affinity.Weak;
            if (e == b.reflect) return Affinity.Reflect;
            if (e == b.absorb) return Affinity.Absorb;
            if (e == b.resist) return Affinity.Resist;
            return Affinity.Neutral;
        }

        public static string AffinityName(Affinity a)
        {
            switch (a)
            {
                case Affinity.Weak: return "Yếu";
                case Affinity.Resist: return "Kháng";
                case Affinity.Absorb: return "Hấp thụ";
                case Affinity.Reflect: return "Phản đòn";
                default: return "Thường";
            }
        }

        public static string ElementName(Element e)
        {
            switch (e)
            {
                case Element.Fire: return "Lửa";
                case Element.Lightning: return "Sét";
                case Element.Wind: return "Gió";
                case Element.Water: return "Băng";
                case Element.Light: return "Ánh sáng";
                default: return "Không";
            }
        }
    }
}
