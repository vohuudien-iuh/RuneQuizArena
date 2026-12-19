using System;
using System.Collections.Generic;
using UnityEngine;

namespace RuneMathMage.Data
{
    [Serializable]
    public class BankOption
    {
        public string id;
        public string text;
    }

    /// <summary>Một câu trong ngân hàng. JsonUtility bỏ qua các trường khác của file (nguồn chương trình, gợi ý trình bày...).</summary>
    [Serializable]
    public class BankQuestion
    {
        public string id;
        public int grade;
        public string subject;
        public string topic;
        public string chapter;     // chương theo sách (bộ nhập từ nguồn khác); trống thì dùng topic
        public int level;          // 1 Nhận biết · 2 Thông hiểu · 3 Vận dụng (0 = chưa phân bậc)
        public string conceptId;   // mạch kiến thức (Tools/question_bank/tag_concepts.py tự gắn); trống = chưa gắn
        public string prompt;
        public BankOption[] options;
        public string correctOptionId;
        public string explanation;
        public string image;       // tên hình minh hoạ trong Resources/QuestionBank/Images (trống = không có hình)
        public bool isOptionalSubject;
    }

    [Serializable]
    class BankFile
    {
        public BankQuestion[] questions;
    }

    /// <summary>
    /// Ngân hàng câu hỏi lớp 1–5 (250 câu khởi đầu + bộ Toán 3, Tiếng Anh 5 nhóm thu thập, có hình minh hoạ) (Resources/QuestionBank/question_bank.json). Mỗi trận lấy ngẫu nhiên số câu đã chọn theo lớp và môn.
    /// Mọi câu đều là trắc nghiệm A–D, học sinh vẽ chữ cái của đáp án.
    /// </summary>
    public static class QuestionBank
    {
        public const string AllSubjects = "";

        static readonly string[] SubjectOrder =
            { "toan", "tieng_viet", "tnxh", "khoa_hoc", "lich_su_dia_li", "tieng_anh", "tin_hoc", "cong_nghe", "dao_duc", "am_nhac", "mi_thuat" };

        static readonly Dictionary<string, string> SubjectNames = new Dictionary<string, string>
        {
            { "toan", "Toán" }, { "tieng_viet", "Tiếng Việt" }, { "tnxh", "Tự nhiên và Xã hội" }, { "khoa_hoc", "Khoa học" },
            { "lich_su_dia_li", "Lịch sử và Địa lí" }, { "tieng_anh", "Tiếng Anh" }, { "tin_hoc", "Tin học" }, { "cong_nghe", "Công nghệ" },
            { "dao_duc", "Đạo đức" }, { "am_nhac", "Âm nhạc" }, { "mi_thuat", "Mĩ thuật" },
        };

        static List<BankQuestion> _all;

        static List<BankQuestion> All
        {
            get
            {
                if (_all != null) return _all;
                _all = new List<BankQuestion>();
                var asset = Resources.Load<TextAsset>("QuestionBank/question_bank");
                if (asset == null) { Debug.LogWarning("[QuestionBank] Thiếu file ngân hàng câu hỏi."); return _all; }
                var file = JsonUtility.FromJson<BankFile>(asset.text);
                if (file?.questions != null) _all.AddRange(file.questions);
                return _all;
            }
        }

        public static string SubjectName(string subject)
        {
            if (subject == AllSubjects) return "Tất cả môn";
            return SubjectNames.TryGetValue(subject, out var name) ? name : subject;
        }

        /// <summary>Các môn có câu hỏi ở lớp này, theo thứ tự cố định.</summary>
        public static List<string> SubjectsOf(int grade)
        {
            var result = new List<string>();
            foreach (var s in SubjectOrder)
                if (All.Exists(q => q.grade == grade && q.subject == s)) result.Add(s);
            return result;
        }

        public const string AllChapters = "";

        static string ChapterOf(BankQuestion q) => string.IsNullOrEmpty(q.chapter) ? q.topic : q.chapter;

        /// <summary>Các chương của một môn ở một lớp, theo thứ tự xuất hiện trong file (thứ tự chương trình).</summary>
        public static List<string> ChaptersOf(int grade, string subject)
        {
            var result = new List<string>();
            if (subject == AllSubjects) return result;
            foreach (var q in All)
                if (q.grade == grade && q.subject == subject && !result.Contains(ChapterOf(q))) result.Add(ChapterOf(q));
            return result;
        }

        public static int Count(int grade, string subject, string chapter) =>
            Pick(grade, subject).FindAll(q => chapter == AllChapters || ChapterOf(q) == chapter).Count;

        /// <summary>Số câu chọn được. "Tất cả môn" không tính Tiếng Anh lớp 1–2 vì đây là môn tự chọn.</summary>
        public static int Count(int grade, string subject) => Pick(grade, subject).Count;

        static List<BankQuestion> Pick(int grade, string subject) => All.FindAll(q =>
            q.grade == grade && (subject == AllSubjects ? !q.isOptionalSubject : q.subject == subject));

        /// <summary>Tạo bộ câu ngẫu nhiên. Môn chưa đủ câu thì lấy thêm từ các môn khác cùng lớp. Trả về null nếu không có dữ liệu.</summary>
        /// <summary>
        /// Bộ câu cho một trận: TẤT CẢ câu khớp lớp/môn/chương (trận dài bao lâu tuỳ máu boss).
        /// Ít hơn minCount thì lấy thêm chương khác cùng môn, rồi môn khác cùng lớp, để không lặp lại quá nhiều.
        /// </summary>
        public static QuestionSet Build(int grade, string subject, string chapter, int minCount = QuestionSet.RequiredCount)
        {
            int count = minCount;
            var pool = Pick(grade, subject).FindAll(q => chapter == AllChapters || ChapterOf(q) == chapter);
            if (pool.Count == 0) return null;
            Shuffle(pool);
            if (pool.Count < count && chapter != AllChapters)
            {
                // Chương chưa đủ câu: lấy thêm các chương khác của cùng môn trước
                var sameSubject = Pick(grade, subject).FindAll(q => ChapterOf(q) != chapter);
                Shuffle(sameSubject);
                pool.AddRange(sameSubject.GetRange(0, Mathf.Min(count - pool.Count, sameSubject.Count)));
            }
            if (pool.Count < count)
            {
                var extra = All.FindAll(q => q.grade == grade && (subject == AllSubjects || q.subject != subject) && !q.isOptionalSubject && !pool.Contains(q));
                Shuffle(extra);
                pool.AddRange(extra.GetRange(0, Mathf.Min(count - pool.Count, extra.Count)));
            }

            var set = new QuestionSet { title = $"Lớp {grade} · {SubjectName(subject)}", teacher = "Ngân hàng câu hỏi" };
            for (int i = 0; i < pool.Count; i++)
            {
                var q = pool[i];
                var texts = new string[q.options.Length];
                int correct = 0;
                for (int k = 0; k < q.options.Length; k++)
                {
                    texts[k] = q.options[k].text;
                    if (q.options[k].id == q.correctOptionId) correct = k;
                }
                var question = Question.Choice(q.prompt, correct, texts);
                question.image = q.image;
                question.level = q.level >= 0 && q.level <= Question.MaxLevel ? q.level : 0;
                question.conceptId = q.conceptId ?? "";
                set.questions.Add(question);
            }
            return set;
        }

        static readonly Dictionary<string, Sprite> _images = new Dictionary<string, Sprite>();

        /// <summary>Hình minh hoạ của câu hỏi (Resources/QuestionBank/Images/&lt;tên&gt;). Không có thì trả về null.</summary>
        public static Sprite LoadImage(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (_images.TryGetValue(name, out var cached)) return cached;
            var sprite = Resources.Load<Sprite>("QuestionBank/Images/" + name);
            if (sprite == null)
            {
                var tex = Resources.Load<Texture2D>("QuestionBank/Images/" + name);
                if (tex != null) sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            }
            if (sprite == null) Debug.LogWarning("[QuestionBank] Thiếu hình " + name);
            _images[name] = sprite;
            return sprite;
        }

        static void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
