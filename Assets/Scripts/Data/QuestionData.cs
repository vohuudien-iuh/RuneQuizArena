using System;
using System.Collections.Generic;

namespace RuneMathMage.Data
{
    public enum QuestionType
    {
        Number = 0,  // tự luận: vẽ 1 chữ số 0–9 (mô hình "digits")
        Choice = 1   // trắc nghiệm: vẽ chữ cái A/B/C/D (mô hình "letters")
    }

    /// <summary>
    /// Một câu hỏi do giáo viên soạn.
    ///  • Tự luận: answer = 0–9 (chữ số cần vẽ).
    ///  • Trắc nghiệm: options = 4 phương án A–D, answer = 0–3 (A–D) — học sinh vẽ chữ cái.
    /// </summary>
    [Serializable]
    public class Question
    {
        public string prompt;
        public int answer;
        public QuestionType type = QuestionType.Number;
        public string[] options = new string[0];
        public string image = "";   // hình minh hoạ (tên file trong Resources/QuestionBank/Images), trống = không có
        /// <summary>Cấp độ nhận thức: 0 = chưa phân bậc · 1 = Nhận biết · 2 = Thông hiểu · 3 = Vận dụng.</summary>
        public int level;
        /// <summary>Mạch kiến thức (vd "hcn_chu_vi"): gom các câu cùng một đơn vị kiến thức qua các bậc. "" = chưa gắn.</summary>
        public string conceptId = "";

        public Question() { }
        public Question(string prompt, int answer)
        {
            this.prompt = prompt;
            this.answer = answer;
        }

        public static Question Choice(string prompt, int correctIndex, params string[] options) =>
            new Question(prompt, correctIndex) { type = QuestionType.Choice, options = options };

        public bool IsChoice => type == QuestionType.Choice;
        public char AnswerLetter => (char)('A' + answer);

        /// <summary>Chuỗi hiển thị đáp án đúng ("7" hoặc "B").</summary>
        public string AnswerText => IsChoice ? AnswerLetter.ToString() : answer.ToString();

        public Question Clone() => new Question(prompt, answer)
        {
            type = type, options = (string[])(options ?? new string[0]).Clone(), image = image, level = level, conceptId = conceptId ?? ""
        };
        public bool HasConcept => !string.IsNullOrEmpty(conceptId);

        public const int MaxLevel = 3;
        /// <summary>Tên cấp độ ("" nếu chưa phân bậc).</summary>
        public static string LevelName(int level) => level switch { 1 => "Nhận biết", 2 => "Thông hiểu", 3 => "Vận dụng", _ => "" };

        /// <summary>
        /// Bộ đề "có phân bậc" khi có câu gắn bậc 1–3 ở ít nhất 2 bậc khác nhau. Không thì trận chạy đúng như cũ (xáo ngẫu nhiên).
        /// </summary>
        public static bool HasTieredQuestions(IEnumerable<Question> questions)
        {
            int mask = 0;
            if (questions != null)
                foreach (var q in questions)
                    if (q != null && q.level >= 1 && q.level <= MaxLevel) mask |= 1 << q.level;
            int n = 0;
            for (int l = 1; l <= MaxLevel; l++) if ((mask & (1 << l)) != 0) n++;
            return n >= 2;
        }
        public bool HasImage => !string.IsNullOrEmpty(image);
    }

    /// <summary>Bộ đề gồm đúng 10 câu, giáo viên là người tạo.</summary>
    [Serializable]
    public class QuestionSet
    {
        public const int RequiredCount = 10;   // số câu mặc định khi soạn bộ mới / lấy từ ngân hàng
        public const int MinCount = 5, MaxCount = 40;
        public const int MinAnswer = 0;
        public const int MaxAnswer = 9;

        public string title = "Bộ đề mới";
        public string teacher = "";
        public List<Question> questions = new List<Question>();
        /// <summary>Mỗi học sinh nhận câu theo thứ tự ngẫu nhiên khác nhau.</summary>
        public bool shuffleQuestions = true;
        /// <summary>Câu trắc nghiệm: đảo vị trí 4 phương án cho từng học sinh (đáp án đúng tự đổi chữ theo).</summary>
        public bool shuffleOptions = true;

        /// <summary>Có câu gắn cấp độ ở ít nhất 2 bậc → trận chia bậc theo boss (xem GameConfig.BossTargetLevel).</summary>
        public static bool HasTieredQuestions(IEnumerable<Question> questions) => Question.HasTieredQuestions(questions);
        public bool IsTiered => Question.HasTieredQuestions(questions);

        public QuestionSet Clone()
        {
            var copy = new QuestionSet { title = title, teacher = teacher, shuffleQuestions = shuffleQuestions, shuffleOptions = shuffleOptions };
            foreach (var q in questions) copy.questions.Add(q.Clone());
            return copy;
        }

        /// <summary>
        /// Bản câu hỏi cho một lượt chơi: nếu bật Tráo đáp án thì mỗi câu trắc nghiệm được đảo 4 phương án
        /// và đổi chỉ số đáp án đúng cho khớp (A/B/C/D của mỗi em khác nhau). Không đụng vào bộ đề gốc.
        /// </summary>
        public List<Question> ForPlay(Random rng = null)
        {
            rng ??= new Random();
            var list = new List<Question>();
            foreach (var q in questions)
            {
                var c = q.Clone();
                if (shuffleOptions && c.IsChoice && c.options != null && c.options.Length > 1 && c.answer >= 0 && c.answer < c.options.Length)
                {
                    string right = c.options[c.answer];
                    var order = new List<int>();
                    for (int i = 0; i < c.options.Length; i++) order.Add(i);
                    for (int i = order.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (order[i], order[j]) = (order[j], order[i]); }
                    var opts = new string[c.options.Length];
                    for (int i = 0; i < opts.Length; i++) { opts[i] = q.options[order[i]]; if (order[i] == q.answer) c.answer = i; }
                    c.options = opts;
                }
                list.Add(c);
            }
            return list;
        }

        /// <summary>Kiểm tra bộ đề hợp lệ. Trả về danh sách lỗi (rỗng = hợp lệ).</summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            if (questions == null || questions.Count < MinCount || questions.Count > MaxCount)
            {
                errors.Add($"Bộ đề cần từ {MinCount} đến {MaxCount} câu (hiện có {questions?.Count ?? 0}).");
                return errors;
            }
            for (int i = 0; i < questions.Count; i++)
            {
                var q = questions[i];
                if (q == null || string.IsNullOrWhiteSpace(q.prompt))
                    errors.Add($"Câu {i + 1}: chưa nhập nội dung.");
                if (q == null) continue;
                if (q.IsChoice)
                {
                    if (q.options == null || q.options.Length != 4) errors.Add($"Câu {i + 1}: trắc nghiệm cần đủ 4 phương án A–D.");
                    else for (int k = 0; k < 4; k++) if (string.IsNullOrWhiteSpace(q.options[k])) errors.Add($"Câu {i + 1}: phương án {(char)('A' + k)} đang trống.");
                    if (q.answer < 0 || q.answer > 3) errors.Add($"Câu {i + 1}: đáp án trắc nghiệm phải là A, B, C hoặc D.");
                }
                else if (q.answer < MinAnswer || q.answer > MaxAnswer)
                    errors.Add($"Câu {i + 1}: đáp án phải là 1 chữ số từ {MinAnswer} đến {MaxAnswer}.");
            }
            return errors;
        }

        /// <summary>
        /// Bộ đề MẶC ĐỊNH khi chưa chọn lớp/môn trong ngân hàng và chưa có bộ đề giáo viên lưu sẵn:
        /// 15 câu trắc nghiệm kiến thức Unity cơ bản (dùng cho đánh boss và rương vật phẩm, hỏi ngẫu nhiên).
        /// </summary>
        /// <summary>Tên bộ đề mặc định (dùng để nhận ra bản cũ đã lưu chưa phân bậc).</summary>
        public const string SampleTitle = "Kiến thức Unity cơ bản";

        static Question C(int level, string concept, string prompt, int answer, params string[] options)
        {
            var q = Question.Choice(prompt, answer, options);
            q.level = level; q.conceptId = concept;
            return q;
        }

        /// <summary>
        /// 15 câu = 5 mạch kiến thức × 3 cấp độ: mỗi mạch có câu Nhận biết (khái niệm) → Thông hiểu (cách hoạt động)
        /// → Vận dụng (tình huống thật), để trận 3 boss đi đúng chuỗi kiến thức từ dễ tới khó.
        /// </summary>
        public static QuestionSet CreateSample()
        {
            return new QuestionSet
            {
                title = SampleTitle,
                teacher = "Nhóm 5",
                questions = new List<Question>
                {
                    // ── Nhận biết: khái niệm nền ──
                    C(1, "unity_gameobject", "GameObject trong Unity là gì?", 0, "Đối tượng cơ bản đại diện cho mọi thứ trong Scene", "Một file âm thanh của dự án", "Một ngôn ngữ lập trình", "Cửa sổ chạy thử game"),
                    C(1, "unity_physics", "Rigidbody trong Unity có tác dụng gì?", 1, "Tạo hiệu ứng ánh sáng", "Mô phỏng vật lý (trọng lực, lực đẩy) cho đối tượng", "Quản lý âm thanh", "Tạo giao diện"),
                    C(1, "unity_editor", "Cửa sổ Hierarchy trong Unity hiển thị gì?", 0, "Danh sách GameObject trong Scene đang mở", "Mã nguồn của script", "Kết quả xuất bản game", "Danh sách phím tắt"),
                    C(1, "unity_prefab", "Prefab trong Unity là gì?", 3, "Một loại Scene đặc biệt", "Một ngôn ngữ lập trình mới", "Một công cụ xoay đối tượng", "Mẫu GameObject được lưu lại để tái sử dụng"),
                    C(1, "unity_script", "Ngôn ngữ lập trình chính dùng để viết script trong Unity là gì?", 2, "Python", "Java", "C#", "PHP"),
                    // ── Thông hiểu: hiểu cách hoạt động ──
                    C(2, "unity_gameobject", "Vì sao một GameObject trống không hiển thị gì và không tự làm gì?", 2, "Vì Scene chưa được lưu", "Vì chưa bấm nút Build", "Vì hình ảnh và hành vi đến từ các Component gắn vào nó", "Vì GameObject chỉ chạy trên điện thoại"),
                    C(2, "unity_physics", "Hai vật đều có Collider nhưng KHÔNG vật nào có Rigidbody, cho chúng chạm nhau thì sao?", 3, "Cả hai nảy bật ra xa", "Cả hai cùng rơi xuống", "Unity báo lỗi và dừng game", "Không có phản ứng vật lý vì cần ít nhất một vật có Rigidbody"),
                    C(2, "unity_editor", "Chọn một GameObject rồi đổi Position trong Inspector thì điều gì xảy ra?", 2, "Đối tượng bị xoá khỏi Scene", "Màu của đối tượng đổi theo", "Vị trí của đối tượng trong Scene thay đổi theo", "Game tự chạy thử"),
                    C(2, "unity_prefab", "Sửa Prefab gốc thì các bản sao của nó trong Scene sẽ thế nào?", 0, "Được cập nhật theo thay đổi của Prefab gốc", "Bị xoá hết", "Giữ nguyên, không bao giờ đổi", "Biến thành Scene mới"),
                    C(2, "unity_script", "Hàm Update() trong script Unity được gọi khi nào?", 1, "Chỉ một lần khi mở game", "Mỗi khung hình (frame) một lần", "Khi bấm nút Build", "Khi đóng Unity"),
                    // ── Vận dụng: xử lý tình huống thực tế ──
                    C(3, "unity_gameobject", "Muốn một chiếc hộp vừa HIỆN HÌNH vừa RƠI xuống đất, cần gắn những Component nào?", 1, "Audio Source và Light", "Mesh Renderer (hiện hình) và Rigidbody (rơi)", "Camera và Canvas", "Chỉ cần đổi tên GameObject"),
                    C(3, "unity_physics", "Nhân vật có Rigidbody nhưng cứ rơi xuyên qua sàn. Cách sửa hợp lý nhất là gì?", 0, "Gắn Collider cho sàn và cho nhân vật", "Xoá Rigidbody của nhân vật", "Tăng độ sáng của Scene", "Đổi tên sàn thành Ground"),
                    C(3, "unity_editor", "Muốn làm màn chơi thứ hai tách biệt với màn đầu, em nên làm gì?", 3, "Xoá hết đối tượng của màn đầu", "Đổi tên Project", "Tạo thêm một Camera trong màn đầu", "Tạo một Scene mới và thêm vào Build Settings"),
                    C(3, "unity_prefab", "Game cần 50 đồng xu giống hệt nhau. Cách làm gọn và dễ sửa nhất là gì?", 2, "Vẽ tay từng đồng xu một", "Tạo 50 Scene, mỗi Scene một đồng xu", "Tạo Prefab đồng xu rồi đặt nhiều bản sao", "Chụp ảnh đồng xu dán lên màn hình"),
                    C(3, "unity_script", "Muốn nhân vật chạy nhanh như nhau trên máy mạnh và máy yếu, trong Update() nên nhân tốc độ với gì?", 3, "Số khung hình đã chạy", "Một số ngẫu nhiên", "Kích thước màn hình", "Time.deltaTime"),
                }
            };
        }
    }

    /// <summary>Phân phối câu hỏi cho các boss sau khi xáo trộn ngẫu nhiên (mặc định 3 – 3 – 4).</summary>
    public static class QuestionDistributor
    {
        public static List<List<Question>> Distribute(QuestionSet set, IReadOnlyList<int> perBoss, int? seed = null)
        {
            var pool = new List<Question>(set.questions);
            var rng = seed.HasValue ? new Random(seed.Value) : new Random();

            // Fisher–Yates shuffle
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }

            var result = new List<List<Question>>();
            int cursor = 0;
            foreach (int n in perBoss)
            {
                var chunk = new List<Question>();
                for (int k = 0; k < n && cursor < pool.Count; k++) chunk.Add(pool[cursor++]);
                result.Add(chunk);
            }
            return result;
        }
    }
}
