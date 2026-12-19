using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace RuneMathMage.Data
{
    /// <summary>Lưu/đọc bộ đề của giáo viên dưới dạng JSON trong persistentDataPath.</summary>
    public static class QuestionRepository
    {
        static string FilePath => Path.Combine(Application.persistentDataPath, "question_set.json");

        public static QuestionSet Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var set = JsonUtility.FromJson<QuestionSet>(File.ReadAllText(FilePath));
                    // bộ đề mẫu cũ (tính nhẩm lớp 2) từng được lưu → thay bằng bộ mặc định mới
                    if (set != null && set.title != null && set.title.StartsWith("Bộ đề mẫu")) return QuestionSet.CreateSample();
                    // bộ mặc định 15 câu bản cũ (chưa gắn cấp độ / mạch kiến thức) → bản mới có phân bậc
                    if (set != null && set.title == QuestionSet.SampleTitle && !QuestionSet.HasTieredQuestions(set.questions)) return QuestionSet.CreateSample();
                    if (set != null && set.Validate().Count == 0) return set;
                    Debug.LogWarning("[QuestionRepository] File bộ đề không hợp lệ, dùng bộ đề mẫu.");
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[QuestionRepository] Không đọc được bộ đề: {e.Message}");
            }
            return QuestionSet.CreateSample();
        }

        public static void Save(QuestionSet set)
        {
            File.WriteAllText(FilePath, JsonUtility.ToJson(set, true));
            Debug.Log($"[QuestionRepository] Đã lưu bộ đề vào {FilePath}");
        }
    }

    [Serializable]
    public class RunRecord
    {
        public string playerName;
        public string setTitle;
        public bool victory;
        public int score;
        public float totalSeconds;
        public int casts;
        public int successfulCasts;
        public int crits;
        public int maxCombo;
        public int stars;
        public string dateIso;
    }

    /// <summary>Tiến trình lâu dài: tổng số sao kiếm được qua mọi trận (dùng để mở khoá nhân vật).</summary>
    public static class Progress
    {
        const string StarsKey = "rmm_stars";
        public static int TotalStars => PlayerPrefs.GetInt(StarsKey, 0);

        /// <summary>Đặt thẳng số sao (đăng nhập: lấy sao của tài khoản; đăng xuất: trả lại sao của máy).</summary>
        public static void SetStars(int stars)
        {
            PlayerPrefs.SetInt(StarsKey, Mathf.Max(0, stars));
            PlayerPrefs.Save();
        }

        /// <summary>Cộng sao; trả về các nhân vật vừa được mở khoá.</summary>
        public static List<CharacterDef> AddStars(int stars)
        {
            var unlocked = new List<CharacterDef>();
            if (stars <= 0) return unlocked;
            int before = TotalStars, after = before + stars;
            PlayerPrefs.SetInt(StarsKey, after);
            PlayerPrefs.Save();
            foreach (var c in CharacterCatalog.All)
                if (c.starsRequired > before && c.starsRequired <= after) unlocked.Add(c);
            return unlocked;
        }
    }

    [Serializable]
    class RunRecordList { public List<RunRecord> records = new List<RunRecord>(); }

    /// <summary>Bảng xếp hạng cục bộ: thắng trước, rồi thời gian nhanh nhất (nền móng cho chế độ nhiều người "ai nhanh nhất thắng").</summary>
    public static class Leaderboard
    {
        const int MaxRecords = 20;
        static string FilePath => Path.Combine(Application.persistentDataPath, "leaderboard.json");

        public static List<RunRecord> Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var list = JsonUtility.FromJson<RunRecordList>(File.ReadAllText(FilePath));
                    if (list?.records != null) return list.records;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Leaderboard] Không đọc được: {e.Message}");
            }
            return new List<RunRecord>();
        }

        public static void Add(RunRecord record)
        {
            var records = Load();
            records.Add(record);
            records.Sort(Compare);
            if (records.Count > MaxRecords) records.RemoveRange(MaxRecords, records.Count - MaxRecords);
            File.WriteAllText(FilePath, JsonUtility.ToJson(new RunRecordList { records = records }, true));
        }

        public static int Compare(RunRecord a, RunRecord b)
        {
            if (a.victory != b.victory) return a.victory ? -1 : 1;
            if (a.victory) return a.totalSeconds.CompareTo(b.totalSeconds); // thắng: nhanh hơn xếp trên
            return b.score.CompareTo(a.score);                              // thua: điểm cao hơn xếp trên
        }
    }
}
