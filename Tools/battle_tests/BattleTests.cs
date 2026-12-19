// Kiểm thử logic trận đấu NGOÀI Unity (BattleSession là C# thuần). Chạy: bash Tools/battle_tests/run.sh
// Gồm: tương thích ngược với bộ đề chưa phân bậc (level 0) + phân bậc Nhận biết – Thông hiểu – Vận dụng theo boss.
using System;
using System.Collections.Generic;
using System.Linq;
using RuneMathMage.AI;
using RuneMathMage.Battle;
using RuneMathMage.Data;

static class BattleTests
{
    static int _pass, _fail;

    static void Check(bool ok, string name)
    {
        if (ok) { _pass++; Console.WriteLine("  ĐẠT  " + name); }
        else { _fail++; Console.WriteLine("  LỖI  " + name); }
    }

    static RecognitionResult R(GlyphClass g, float conf = 0.95f) => new RecognitionResult { label = g, confidence = conf };

    static QuestionSet Untiered(int n = 10)
    {
        var set = new QuestionSet { title = "Không phân bậc" };
        for (int i = 0; i < n; i++) set.questions.Add(Question.Choice($"Câu {i + 1}", i % 4, "a", "b", "c", "d"));
        return set;
    }

    /// <summary>Bộ đề có mạch: concepts mạch × 3 bậc × perLevel câu.</summary>
    static List<Question> Tiered(int concepts, int perLevel = 2, bool withL3 = true)
    {
        var list = new List<Question>();
        for (int c = 0; c < concepts; c++)
            for (int lv = 1; lv <= (withL3 ? 3 : 2); lv++)
                for (int k = 0; k < perLevel; k++)
                {
                    var q = Question.Choice($"m{c} L{lv} #{k}", (c + lv + k) % 4, "a", "b", "c", "d");
                    q.level = lv; q.conceptId = "m" + c;
                    list.Add(q);
                }
        return list;
    }

    /// <summary>Trả lời đúng câu hiện tại (chậm hay nhanh tuỳ slow) rồi vẽ ấn đúng tới khi trúng đòn.</summary>
    static CastOutcome SolveCurrent(BattleSession s, bool slow)
    {
        if (slow)
        {
            s.GrantBuff(BuffKind.Shield);   // chặn đòn gồng khi cố ý chờ quá cửa sổ chí mạng
            float wait = s.CritWindowSeconds + 0.5f;
            while (wait > 0f) { s.Tick(0.5f, out var _); wait -= 0.5f; if (s.Phase != BattlePhase.Shield) break; }
        }
        var o = s.SubmitShield(R(s.ExpectedGlyph.Value), false);
        if (o.kind != OutcomeKind.ShieldBroken) return o;
        CastOutcome hit = null;
        for (int guard = 0; guard < 5 && s.Phase == BattlePhase.Rune; guard++) hit = s.SubmitRune(R(s.ExpectedGlyph.Value), false);
        return hit;
    }

    static void Main()
    {
        Console.WriteLine("── Tương thích ngược (bộ đề level 0) ──");
        {
            var set = Untiered(10);
            var bosses = GameConfig.CreateBosses(3, 10);
            var before = bosses.Select(b => (b.maxHp, b.hitDamage)).ToList();
            var s = new BattleSession(bosses, set.questions, seed: 7);
            Check(!s.Tiered && bosses.All(b => b.targetLevel == 0), "bộ đề chưa gắn bậc → chế độ cũ, targetLevel = 0");
            Check(bosses.Select(b => (b.maxHp, b.hitDamage)).SequenceEqual(before), "máu và sát thương chuẩn boss không đổi");
            // thứ tự câu đúng như Fisher–Yates cũ với cùng seed
            var pool = new List<Question>(set.questions); var rng = new Random(7);
            for (int i = pool.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (pool[i], pool[j]) = (pool[j], pool[i]); }
            Check(s.CurrentQuestion == pool[0], "câu đầu trùng thứ tự xáo Fisher–Yates cũ");
            s.BeginFight();
            Check(Math.Abs(s.CritWindowSeconds - 10f) < 0.01f && Math.Abs(s.QuestionSeconds - bosses[0].secondsPerQuestion) < 0.01f, "cửa sổ chí mạng 10 giây, thời gian câu như cũ");
            var asked = new List<Question> { s.CurrentQuestion };
            var o = SolveCurrent(s, false);
            Check(o.critical && o.damage == (int)Math.Round(bosses[0].hitDamage * GameConfig.CriticalMultiplier) && o.levelBonus == 0, "trả lời nhanh: chí mạng ×1,5, không có thưởng bậc");
            asked.Add(s.CurrentQuestion);
            int hp = s.PlayerHp;
            var wrong = s.SubmitShield(R(GlyphClass.LetterD == s.ExpectedGlyph ? GlyphClass.LetterA : GlyphClass.LetterD), false);
            Check(wrong.kind == OutcomeKind.WrongAnswer && s.PlayerHp == hp - 1 && s.CurrentQuestion != asked.Last(), "sai đáp án: mất 1 máu và đổi câu");
            // 25 câu liên tiếp không lặp ngay
            var s2 = new BattleSession(GameConfig.CreateBosses(3, 10), Untiered(10).questions, seed: 3);
            s2.BeginFight();
            bool repeat = false; Question last = null;
            for (int i = 0; i < 25; i++)
            {
                var q = s2.CurrentQuestion; if (q == last) repeat = true; last = q;
                s2.GrantBuff(BuffKind.Shield); s2.GrantBuff(BuffKind.Potion);
                s2.SubmitShield(R(s2.ExpectedGlyph == GlyphClass.LetterA ? GlyphClass.LetterB : GlyphClass.LetterA), false);
            }
            Check(!repeat, "25 câu liên tiếp từ bộ 10 câu không hỏi lặp ngay");
            // chơi hoàn hảo thắng đủ 3 boss
            var s3 = new BattleSession(GameConfig.CreateBosses(3, 10), Untiered(10).questions, seed: 11);
            int answered = 0;
            while (!s3.IsOver && answered < 40)
            {
                if (s3.Phase == BattlePhase.BossIntro) s3.BeginFight();
                if (s3.Phase == BattlePhase.BossDefeated) { s3.NextBoss(); continue; }
                SolveCurrent(s3, false); answered++;
            }
            Check(s3.Phase == BattlePhase.Victory, "chơi hoàn hảo (nhanh tay) thắng đủ 3 boss");
            // đòn gồng sau 10 giây ở câu thứ 3
            var s4 = new BattleSession(GameConfig.CreateBosses(3, 30), Untiered(10).questions, seed: 5);
            s4.BeginFight(); SolveCurrent(s4, false); SolveCurrent(s4, false);
            CastOutcome heavy = null; for (int i = 0; i < 25 && heavy == null; i++) { s4.Tick(0.5f, out var t); if (t != null && t.heavy) heavy = t; }
            Check(heavy != null && s4.QuestionElapsed > 10f && s4.QuestionElapsed <= 10.6f, "đòn gồng tung ra ngay sau 10 giây (câu thứ 3)");
        }

        Console.WriteLine("── Công thức BossTargetLevel(i, N) ──");
        {
            string Row(int n) => string.Join("·", Enumerable.Range(0, n).Select(i => GameConfig.BossTargetLevel(i, n)));
            Check(Row(3) == "1·2·3", "3 boss: 1·2·3");
            Check(Row(4) == "1·1·2·3", "4 boss: 1·1·2·3");
            Check(Row(5) == "1·1·2·2·3", "5 boss: 1·1·2·2·3");
            Check(Row(6) == "1·1·2·2·3·3", "6 boss: 1·1·2·2·3·3");
            Check(Row(7) == "1·1·1·2·2·3·3", "7 boss: 1·1·1·2·2·3·3");
            Check(Row(1) == "2" && Row(2) == "1·3", "1 boss: 2 · 2 boss: 1·3");
            var b2 = GameConfig.CreateBosses(2, 8);
            GameConfig.ApplyTiers(b2, Tiered(3, 2, withL3: false));
            Check(b2[1].targetLevel == 2, "2 boss, bộ đề không có câu Vận dụng → boss 2 hạ về Thông hiểu");
            Check(!Question.HasTieredQuestions(Tiered(1, 3).Where(q => q.level == 2)), "chỉ một bậc → không tính là phân bậc");
        }

        Console.WriteLine("── Liên kết mạch kiến thức ──");
        foreach (int n in new[] { 3, 5 })
        {
            var qs = Tiered(6, 3);
            var bosses = GameConfig.CreateBosses(n, n * 3);
            var s = new BattleSession(bosses, qs, seed: 21);
            var perBoss = new List<List<Question>>();
            for (int i = 0; i < n; i++) perBoss.Add(new List<Question>());
            int guard = 0;
            while (!s.IsOver && guard++ < 200)
            {
                if (s.Phase == BattlePhase.BossIntro) s.BeginFight();
                if (s.Phase == BattlePhase.BossDefeated) { s.NextBoss(); continue; }
                perBoss[s.BossIndex].Add(s.CurrentQuestion);
                SolveCurrent(s, false);
            }
            bool levelsOk = true, chainOk = true, pairOk = true;
            var seen = new HashSet<string>();
            for (int i = 0; i < n; i++)
            {
                int want = GameConfig.BossTargetLevel(i, n);
                if (perBoss[i].Any(q => q.level != want)) levelsOk = false;
                if (want > 1 && perBoss[i].Any(q => !seen.Contains(q.conceptId))) chainOk = false;
                foreach (var q in perBoss[i]) seen.Add(q.conceptId);
            }
            if (n == 5)
            {
                // Boss 3 nối mạch của Boss 1, Boss 4 nối mạch của Boss 2
                var b1 = perBoss[0].Select(q => q.conceptId).ToHashSet();
                var b2 = perBoss[1].Select(q => q.conceptId).ToHashSet();
                pairOk = perBoss[2].All(q => b1.Contains(q.conceptId)) && perBoss[3].All(q => b2.Contains(q.conceptId));
            }
            Check(s.Phase == BattlePhase.Victory && levelsOk, $"{n} boss: mỗi boss hỏi đúng bậc mục tiêu, thắng trận");
            Check(chainOk, $"{n} boss: boss bậc cao chỉ hỏi mạch đã xuất hiện ở boss trước");
            if (n == 5) Check(pairOk, "5 boss: Boss 3 nối mạch Boss 1, Boss 4 nối mạch Boss 2");
            Check(perBoss[0].Select(q => q.conceptId).Distinct().Count() == perBoss[0].Count || perBoss[0].Count > 6, $"{n} boss: chặng Nhận biết xoay vòng các mạch (không lặp mạch khi còn mạch mới)");
        }

        Console.WriteLine("── Máu boss khớp số câu × sát thương chuẩn ──");
        foreach (bool withL3 in new[] { true, false })
        {
            var bosses = GameConfig.CreateBosses(3, 9);
            var s = new BattleSession(bosses, Tiered(4, 3, withL3), seed: 4);
            bool hpRule = bosses.All(b => b.maxHp == b.questionsToDefeat * b.hitDamage);
            bool factor = bosses[1].hitDamage == GameConfig.ScaleDamage(150, 2) && bosses[2].hitDamage == GameConfig.ScaleDamage(GameConfig.StandardHitDamageRaw(bosses[2]), 3);
            Check(hpRule, $"máu = số câu × sát thương chuẩn ở mọi boss ({(withL3 ? "đủ 3 bậc" : "thiếu câu Vận dụng → fallback")})");
            if (withL3) Check(factor && bosses[1].hitDamage == 188, "hệ số bậc: Thông hiểu ×1,25 (150 → 188), Vận dụng ×1,5");
            bool exact = true; int guard = 0;
            var hits = new int[bosses.Count];
            while (!s.IsOver && guard++ < 100)
            {
                if (s.Phase == BattlePhase.BossIntro) s.BeginFight();
                if (s.Phase == BattlePhase.BossDefeated) { s.NextBoss(); continue; }
                int bi = s.BossIndex;
                var o = SolveCurrent(s, true);   // chậm: không chí mạng
                if (o == null || o.kind != OutcomeKind.Hit || o.critical) { exact = false; break; }
                hits[bi]++;
                if (o.bossDefeated && hits[bi] != bosses[bi].questionsToDefeat) exact = false;
            }
            Check(exact && s.Phase == BattlePhase.Victory, $"đánh đủ số câu khắc chế (không chí mạng) hạ vừa khít từng boss, không dư máu lẻ ({(withL3 ? "đủ bậc" : "có câu fallback")})");
        }

        Console.WriteLine("── Cửa sổ chí mạng 10 / 15 / 20 giây ──");
        foreach (var (lv, win) in new[] { (1, 10f), (2, 15f), (3, 20f) })
        {
            var qs = Tiered(2, 4);
            var bosses = GameConfig.CreateBosses(3, 18);   // 6 câu mỗi boss: đủ máu để thử 3 câu liền ở cùng boss
            var s = new BattleSession(bosses, qs, seed: 9);
            // tới boss có bậc lv
            int guard = 0;
            while (s.BossIndex < lv - 1 && guard++ < 60)
            {
                if (s.Phase == BattlePhase.BossIntro) s.BeginFight();
                if (s.Phase == BattlePhase.BossDefeated) { s.NextBoss(); continue; }
                SolveCurrent(s, false);
            }
            if (s.Phase == BattlePhase.BossIntro) s.BeginFight();
            Check(s.CurrentLevel == lv && Math.Abs(s.CritWindowSeconds - win) < 0.01f, $"câu bậc {lv}: cửa sổ chí mạng {win:0} giây");
            if (lv == 3) Check(s.QuestionSeconds >= 40f, "câu Vận dụng có ít nhất 40 giây");
            // vào câu thứ 3 (đòn gồng chờ sẵn), chờ win − 1 giây rồi phá khiên: vẫn chí mạng và chặn được đòn gồng
            SolveCurrent(s, false); SolveCurrent(s, false);
            CastOutcome heavyEarly = null;
            for (float t = 0; t < win - 1f; t += 0.5f) { s.Tick(0.5f, out var x); if (x != null && x.heavy) heavyEarly = x; }
            bool critAvail = s.CritAvailable;
            var o = s.SubmitShield(R(s.ExpectedGlyph.Value), false);
            Check(heavyEarly == null && critAvail && o.critical && o.heavyInterrupted, $"bậc {lv}: phá khiên ở giây {win - 1:0} vẫn CHÍ MẠNG và chặn đòn gồng");
            for (int g = 0; g < 5 && s.Phase == BattlePhase.Rune; g++) o = s.SubmitRune(R(s.ExpectedGlyph.Value), false);
            Check(o.kind == OutcomeKind.Hit && o.levelBonus == GameConfig.LevelScoreBonus(lv), $"bậc {lv}: thưởng điểm độ khó +{GameConfig.LevelScoreBonus(lv)}");
            // câu kế: chờ quá cửa sổ thì không còn chí mạng
            if (!s.IsOver && s.Phase == BattlePhase.Shield)
            {
                float w2 = s.CritWindowSeconds;
                s.GrantBuff(BuffKind.Shield);
                for (float t = 0; t <= w2; t += 0.5f) s.Tick(0.5f, out var _);
                Check(!s.CritAvailable, $"bậc {lv}: quá {w2:0} giây thì hết chí mạng");
            }
        }

        Console.WriteLine("── Bộ đề mẫu 15 câu ──");
        {
            var sample = QuestionSet.CreateSample();
            var concepts = sample.questions.GroupBy(q => q.conceptId).ToList();
            Check(sample.Validate().Count == 0 && sample.IsTiered, "bộ mẫu hợp lệ và có phân bậc");
            Check(concepts.Count == 5 && concepts.All(g => g.Select(q => q.level).OrderBy(x => x).SequenceEqual(new[] { 1, 2, 3 })), "5 mạch × 3 bậc (mỗi mạch đủ Nhận biết · Thông hiểu · Vận dụng)");
            var play = sample.ForPlay(new Random(1));
            Check(play.All(q => q.level > 0 && q.HasConcept), "ForPlay (tráo đáp án) giữ nguyên level và conceptId");
        }

        Console.WriteLine("── Ngân hàng thật: Toán 3, Tiếng Anh 5 (đã gắn mạch) ──");
        {
            var doc = System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText("Assets/Resources/QuestionBank/question_bank.json"));
            foreach (var (grade, subject, chapter) in new[] { (3, "toan", "Chủ đề 9"), (5, "tieng_anh", "Chủ đề 2") })
            {
                var qs = new List<Question>();
                foreach (var e in doc.RootElement.GetProperty("questions").EnumerateArray())
                {
                    if (e.GetProperty("grade").GetInt32() != grade || e.GetProperty("subject").GetString() != subject) continue;
                    if (!e.GetProperty("chapter").GetString().StartsWith(chapter + ":")) continue;
                    var opts = e.GetProperty("options").EnumerateArray().ToList();
                    string right = e.GetProperty("correctOptionId").GetString();
                    var q = Question.Choice(e.GetProperty("prompt").GetString(), opts.FindIndex(o => o.GetProperty("id").GetString() == right),
                        opts.Select(o => o.GetProperty("text").GetString()).ToArray());
                    q.level = e.GetProperty("level").GetInt32();
                    q.conceptId = e.TryGetProperty("conceptId", out var c) ? c.GetString() : "";
                    qs.Add(q);
                }
                if (qs.Count == 0) { Console.WriteLine($"  (bỏ qua Lớp {grade} {subject}: bộ câu này không kèm trong bản công khai)"); continue; }
                var s = new BattleSession(GameConfig.CreateBosses(3, 12), qs, seed: 2);
                var per = new List<List<Question>> { new List<Question>(), new List<Question>(), new List<Question>() };
                int guard = 0;
                while (!s.IsOver && guard++ < 100)
                {
                    if (s.Phase == BattlePhase.BossIntro) s.BeginFight();
                    if (s.Phase == BattlePhase.BossDefeated) { s.NextBoss(); continue; }
                    per[s.BossIndex].Add(s.CurrentQuestion);
                    SolveCurrent(s, true);
                }
                var c1 = per[0].Select(q => q.conceptId).ToHashSet();
                bool lv = per[0].All(q => q.level == 1) && per[1].All(q => q.level == 2) && per[2].All(q => q.level == 3);
                int linked2 = per[1].Count(q => c1.Contains(q.conceptId)), linked3 = per[2].Count(q => c1.Contains(q.conceptId));
                Check(s.Tiered && s.Phase == BattlePhase.Victory && lv, $"Lớp {grade} {subject} · {chapter} ({qs.Count} câu): 3 boss hỏi Nhận biết → Thông hiểu → Vận dụng");
                Check(linked2 == per[1].Count && linked3 * 2 >= per[2].Count,
                    $"   boss 2 nối mạch boss 1: {linked2}/{per[1].Count} câu · boss 3: {linked3}/{per[2].Count} câu  [{string.Join(", ", c1.Select(x => x.Substring(x.LastIndexOf("cd") + 5)))}]");
            }
        }

        Console.WriteLine($"\n{_pass} đạt, {_fail} lỗi");
        Environment.Exit(_fail == 0 ? 0 : 1);
    }
}
