using UnityEngine;

namespace RuneMathMage.AI
{
    /// <summary>
    /// Bộ nhận diện GIẢ LẬP — dùng để demo nhanh hoặc khi máy chưa có mô hình .onnx.
    /// Nhãn và độ tin cậy điều khiển từ panel "Góc nhìn AI" (Tự đúng / Thủ công + % tin cậy).
    /// </summary>
    public class SimulatedRecognizer : IGlyphRecognizer
    {
        public enum Mode { AutoCorrect, Manual }

        public string Name => "Giả lập (không dùng CNN)";
        public bool IsReady => true;

        public Mode mode = Mode.AutoCorrect;
        public GlyphClass manualLabel = GlyphClass.Digit0;
        public float confidence = 0.9f;

        /// <summary>Nhãn game đang chờ (do màn chơi đặt) — dùng cho chế độ Tự đúng.</summary>
        public GlyphClass? Expected { get; set; }

        public RecognitionResult Recognize(float[] tensor28, GlyphKind kind)
        {
            GlyphClass label;
            if (mode == Mode.AutoCorrect && Expected.HasValue && Glyphs.KindOf(Expected.Value) == kind) label = Expected.Value;
            else if (Glyphs.KindOf(manualLabel) == kind) label = manualLabel;
            else label = Glyphs.FromModelIndex(kind, 0);

            float conf = Mathf.Clamp01(confidence);
            int n = Glyphs.ClassCount(kind);
            var probs = new float[n];
            float rest = (1f - conf) / (n - 1);
            for (int i = 0; i < n; i++) probs[i] = rest;
            probs[Glyphs.ModelIndex(label)] = conf;
            return new RecognitionResult { kind = kind, label = label, confidence = conf, probabilities = probs };
        }
    }
}
