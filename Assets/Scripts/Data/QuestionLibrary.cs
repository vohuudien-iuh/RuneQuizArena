using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace RuneMathMage.Data
{
    /// <summary>
    /// Thư viện NHIỀU bộ đề của giáo viên (question_sets.json). Bộ đang dùng để chơi vẫn lưu riêng ở question_set.json
    /// (QuestionRepository) nên phần cũ của game không phải đổi. Lần đầu mở: lấy bộ đề đang dùng làm bộ đầu tiên.
    /// </summary>
    public static class QuestionLibrary
    {
        [Serializable] class SetList { public List<QuestionSet> sets = new List<QuestionSet>(); }

        static string FilePath => Path.Combine(Application.persistentDataPath, "question_sets.json");
        static List<QuestionSet> _cache;

        public static List<QuestionSet> All
        {
            get
            {
                if (_cache != null) return _cache;
                _cache = new List<QuestionSet>();
                try
                {
                    if (File.Exists(FilePath))
                    {
                        var list = JsonUtility.FromJson<SetList>(File.ReadAllText(FilePath));
                        if (list?.sets != null)
                            foreach (var s in list.sets) if (s != null && s.Validate().Count == 0) _cache.Add(s);
                    }
                }
                catch (Exception e) { Debug.LogWarning($"[QuestionLibrary] Không đọc được thư viện đề: {e.Message}"); }
                if (_cache.Count == 0) { _cache.Add(QuestionRepository.Load()); Write(); }
                return _cache;
            }
        }

        /// <summary>Lưu bộ đề: index &lt; 0 = thêm mới (trả về vị trí mới), ngược lại ghi đè.</summary>
        public static int Save(QuestionSet set, int index)
        {
            var all = All;
            if (index < 0 || index >= all.Count) { all.Add(set); index = all.Count - 1; }
            else all[index] = set;
            Write();
            return index;
        }

        public static void Delete(int index)
        {
            var all = All;
            if (index < 0 || index >= all.Count || all.Count <= 1) return; // luôn giữ ít nhất 1 bộ
            all.RemoveAt(index);
            Write();
        }

        public static int Duplicate(int index)
        {
            var all = All;
            if (index < 0 || index >= all.Count) return index;
            var copy = all[index].Clone();
            copy.title = all[index].title + " (bản sao)";
            all.Insert(index + 1, copy);
            Write();
            return index + 1;
        }

        static void Write()
        {
            try { File.WriteAllText(FilePath, JsonUtility.ToJson(new SetList { sets = _cache }, true)); }
            catch (Exception e) { Debug.LogWarning($"[QuestionLibrary] Không lưu được: {e.Message}"); }
        }
    }
}
