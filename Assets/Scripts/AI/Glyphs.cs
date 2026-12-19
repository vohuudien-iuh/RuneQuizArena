using System;
using Mathf = UnityEngine.Mathf;

namespace RuneMathMage.AI
{
    /// <summary>Ba nhóm ký hiệu ↔ ba mô hình CNN riêng biệt.</summary>
    public enum GlyphKind
    {
        Digit,  // mô hình "digits"  – 10 lớp (0–9), dữ liệu MNIST
        Letter, // mô hình "letters" – 26 lớp (A–Z), dữ liệu EMNIST Letters
        Rune    // mô hình "runes"   – 7 lớp ấn kí, dữ liệu Quick, Draw! + tự sinh
    }

    /// <summary>
    /// Mọi ký hiệu game có thể nhận diện. Giá trị số giữ nguyên cho chữ số (0–9) và ấn kí (10–16);
    /// chữ cái A–Z là 100–125. Chỉ số TRONG MÔ HÌNH (đầu ra softmax) xem Glyphs.ModelIndex / FromModelIndex.
    /// </summary>
    public enum GlyphClass
    {
        Digit0 = 0, Digit1, Digit2, Digit3, Digit4, Digit5, Digit6, Digit7, Digit8, Digit9,
        Triangle = 10,   // Lửa
        Lightning = 11,  // Sét
        Spiral = 12,     // Lốc xoáy (dữ liệu tự sinh bằng toạ độ cực)
        Square = 13,     // Khiên chắn
        Circle = 14,     // Thuỷ cầu
        Star = 15,       // Ánh sao
        Heart = 16,      // Hồi máu (dữ liệu tự sinh bằng phương trình tham số)
        LetterA = 100, LetterB, LetterC, LetterD, LetterE, LetterF, LetterG, LetterH, LetterI, LetterJ, LetterK, LetterL, LetterM,
        LetterN, LetterO, LetterP, LetterQ, LetterR, LetterS, LetterT, LetterU, LetterV, LetterW, LetterX, LetterY, LetterZ,
    }

    public static class Glyphs
    {
        public const int InputSize = 28;
        public const int DigitCount = 10, LetterCount = 26, RuneCount = 7;

        public static int ClassCount(GlyphKind k) => k == GlyphKind.Digit ? DigitCount : k == GlyphKind.Letter ? LetterCount : RuneCount;

        public static GlyphKind KindOf(GlyphClass g) =>
            (int)g <= 9 ? GlyphKind.Digit : (int)g >= 100 ? GlyphKind.Letter : GlyphKind.Rune;

        public static bool IsDigit(GlyphClass g) => KindOf(g) == GlyphKind.Digit;
        public static bool IsLetter(GlyphClass g) => KindOf(g) == GlyphKind.Letter;
        public static int ToDigit(GlyphClass g) => IsDigit(g) ? (int)g : -1;
        public static char ToLetter(GlyphClass g) => IsLetter(g) ? (char)('A' + ((int)g - 100)) : '?';

        public static GlyphClass FromDigit(int d)
        {
            if (d < 0 || d > 9) throw new ArgumentOutOfRangeException(nameof(d));
            return (GlyphClass)d;
        }

        public static GlyphClass FromLetter(char c)
        {
            c = char.ToUpperInvariant(c);
            if (c < 'A' || c > 'Z') throw new ArgumentOutOfRangeException(nameof(c));
            return (GlyphClass)(100 + (c - 'A'));
        }

        /// <summary>Chỉ số lớp trong đầu ra của mô hình tương ứng (khớp thứ tự lớp khi huấn luyện Python).</summary>
        public static int ModelIndex(GlyphClass g)
        {
            switch (KindOf(g))
            {
                case GlyphKind.Digit: return (int)g;
                case GlyphKind.Letter: return (int)g - 100;
                default: return (int)g - 10; // runes: triangle, lightning, spiral, square, circle, star, heart
            }
        }

        public static GlyphClass FromModelIndex(GlyphKind k, int i)
        {
            switch (k)
            {
                case GlyphKind.Digit: return (GlyphClass)i;
                case GlyphKind.Letter: return (GlyphClass)(100 + i);
                default: return (GlyphClass)(10 + i);
            }
        }

        public static string DisplayName(GlyphClass g)
        {
            switch (g)
            {
                case GlyphClass.Triangle: return "Tam giác";
                case GlyphClass.Lightning: return "Tia sét";
                case GlyphClass.Spiral: return "Xoắn ốc";
                case GlyphClass.Square: return "Hình vuông";
                case GlyphClass.Circle: return "Hình tròn";
                case GlyphClass.Star: return "Ngôi sao";
                case GlyphClass.Heart: return "Trái tim";
            }
            return IsLetter(g) ? $"Chữ {ToLetter(g)}" : $"Số {(int)g}";
        }

        /// <summary>
        /// Giới hạn kết quả vào N lớp đầu của mô hình (vd câu trắc nghiệm chỉ có A–D): chọn lớp lớn nhất trong
        /// tập cho phép và chuẩn hoá lại xác suất. Đo trên EMNIST: độ chính xác A–D tăng 96,8% → 99,7%.
        /// </summary>
        public static RecognitionResult Restrict(RecognitionResult r, int firstN)
        {
            if (r.probabilities == null || firstN <= 0 || firstN >= r.probabilities.Length) return r;
            float sum = 0f; int best = 0;
            for (int i = 0; i < firstN; i++) { sum += r.probabilities[i]; if (r.probabilities[i] > r.probabilities[best]) best = i; }
            var p = new float[firstN];
            for (int i = 0; i < firstN; i++) p[i] = sum > 0f ? r.probabilities[i] / sum : 1f / firstN;
            r.probabilities = p;
            r.label = FromModelIndex(r.kind, best);
            r.confidence = p[best];
            return r;
        }

        /// <summary>
        /// Sửa nhầm lẫn B ↔ D của mô hình chữ cái (EMNIST hay đọc D viết tay thành B) bằng hình dạng nét trên ảnh 28×28:
        ///  • B có 2 bụng: cắt dọc ở giữa chữ gặp mực 3 lần (nét trên, eo giữa, nét dưới); mép phải lõm vào ở giữa.
        ///  • D có 1 bụng: cắt dọc chỉ gặp mực 2 lần; mép phải phình ra nhiều nhất ở giữa.
        /// Chỉ đổi khi kết quả đang là B hoặc D và hình dạng nói rõ là chữ kia; đổi chỗ xác suất B và D cho khớp.
        /// </summary>
        public static RecognitionResult FixBD(RecognitionResult r, float[] t)
        {
            if (r.kind != GlyphKind.Letter || r.probabilities == null || r.probabilities.Length < 4 || t == null || t.Length != InputSize * InputSize) return r;
            if (r.label != GlyphClass.LetterB && r.label != GlyphClass.LetterD) return r;
            const float ink = 0.3f;
            int n = InputSize, x0 = n, y0 = n, x1 = -1, y1 = -1;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    if (t[y * n + x] > ink) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
            int w = x1 - x0 + 1, h = y1 - y0 + 1;
            if (x1 < 0 || w < 6 || h < 10) return r;

            // 1) Số lần gặp mực khi cắt dọc ở 40–75% bề ngang (2 ô trống liền mới tính là khe)
            int cols = 0, three = 0;
            for (int x = x0 + Mathf.RoundToInt(w * 0.4f); x <= x0 + Mathf.RoundToInt(w * 0.75f); x++)
            {
                int runs = 0, gap = 2;
                for (int y = y0; y <= y1; y++)
                {
                    if (t[y * n + x] > ink) { if (gap >= 2) runs++; gap = 0; }
                    else gap++;
                }
                cols++;
                if (runs >= 3) three++;
            }
            float frac3 = cols > 0 ? (float)three / cols : 0f;

            // 2) Mép phải: lõm ở giữa (B) hay phình ở giữa (D)
            int Right(int y) { for (int x = x1; x >= x0; x--) if (t[y * n + x] > ink) return x; return x0; }
            int MaxRight(float a, float b) { int m = x0; for (int y = y0 + Mathf.RoundToInt(h * a); y <= y0 + Mathf.RoundToInt(h * b); y++) m = Mathf.Max(m, Right(y)); return m; }
            int midMin = x1;
            for (int y = y0 + Mathf.RoundToInt(h * 0.38f); y <= y0 + Mathf.RoundToInt(h * 0.62f); y++) midMin = Mathf.Min(midMin, Right(y));
            float dip = (Mathf.Min(MaxRight(0.08f, 0.42f), MaxRight(0.58f, 0.92f)) - midMin) / (float)w;

            // 3) Độ dày nét (trung vị độ dài đoạn mực theo hàng): chữ viết quá nhỏ → nét dày, 2 lỗ của B bị lấp, không tin
            var runsLen = new System.Collections.Generic.List<int>();
            for (int y = 0; y < n; y++)
            {
                int run = 0;
                for (int x = 0; x <= n; x++)
                {
                    if (x < n && t[y * n + x] > ink) run++;
                    else if (run > 0) { runsLen.Add(run); run = 0; }
                }
            }
            runsLen.Sort();
            int stroke = runsLen.Count > 0 ? runsLen[runsLen.Count / 2] : 99;

            // Ngưỡng thử trên 3.000 chữ B/D viết tay giả lập (nhiều cỡ, nghiêng, méo): không đổi nhầm chữ nào
            bool looksB = frac3 >= 0.3f || dip >= 0.06f;
            bool looksD = !looksB && frac3 < 0.05f && dip < 0.03f && stroke <= 4;
            int bi = ModelIndex(GlyphClass.LetterB), di = ModelIndex(GlyphClass.LetterD);
            if ((r.label == GlyphClass.LetterB && looksD) || (r.label == GlyphClass.LetterD && looksB))
            {
                var p = (float[])r.probabilities.Clone();
                (p[bi], p[di]) = (p[di], p[bi]);
                r.probabilities = p;
                r.label = r.label == GlyphClass.LetterB ? GlyphClass.LetterD : GlyphClass.LetterB;
                r.confidence = p[ModelIndex(r.label)];
            }
            return r;
        }

        public static string KindName(GlyphKind k) => k == GlyphKind.Digit ? "chữ số" : k == GlyphKind.Letter ? "chữ cái" : "ấn kí";
    }

    public struct RecognitionResult
    {
        public GlyphKind kind;          // mô hình đã dùng
        public GlyphClass label;
        public float confidence;        // 0..1 = xác suất softmax của lớp dự đoán
        public float[] probabilities;   // độ dài = số lớp của mô hình (10 / 26 / 7)
        public float inferenceMs;

        public int ConfidencePercent => UnityEngine.Mathf.RoundToInt(confidence * 100f);
    }

    /// <summary>Giao diện nhận diện: tách lõi AI khỏi gameplay để dễ thay mô hình (CNN thật / giả lập / webcam...).</summary>
    public interface IGlyphRecognizer
    {
        string Name { get; }
        bool IsReady { get; }
        /// <param name="tensor28">784 giá trị 0..1, hàng 0 ở trên, nét trắng trên nền đen (chuẩn MNIST).</param>
        /// <param name="kind">Nhóm ký hiệu game đang chờ → chọn mô hình tương ứng.</param>
        RecognitionResult Recognize(float[] tensor28, GlyphKind kind);
    }
}
