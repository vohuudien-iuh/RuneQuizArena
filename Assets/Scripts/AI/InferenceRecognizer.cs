using System;
using System.Collections.Generic;
using Unity.InferenceEngine;
using UnityEngine;

namespace RuneMathMage.AI
{
    /// <summary>
    /// Bộ nhận diện THẬT: chạy 3 mô hình CNN (.onnx, huấn luyện bằng PyTorch — xem thư mục AI/)
    /// ngay trên máy người chơi bằng Unity Inference Engine (kế nhiệm Sentis), không cần máy chủ.
    ///   • digits.onnx  — 10 lớp 0–9   (MNIST)
    ///   • letters.onnx — 26 lớp A–Z   (EMNIST Letters)
    ///   • runes.onnx   — 7 lớp ấn kí  (Quick, Draw! + dữ liệu tự sinh)
    /// Đầu vào [1,1,28,28] (đã qua DrawingPreprocessor), đầu ra là xác suất softmax.
    /// Mô hình đặt tại Assets/AI/Resources/AIModels/{digits,letters,runes}.onnx.
    /// </summary>
    public sealed class InferenceRecognizer : IGlyphRecognizer, IDisposable
    {
        public const string ResourceFolder = "AIModels/";
        static readonly string[] Files = { "digits", "letters", "runes" };

        readonly Dictionary<GlyphKind, Worker> _workers = new Dictionary<GlyphKind, Worker>();
        readonly BackendType _backend;

        public string Name => $"CNN thật · Inference Engine ({_backend})";
        public bool IsReady => _workers.Count == 3;

        /// <summary>Thử nạp đủ 3 mô hình; thiếu file nào thì trả về null (game dùng giả lập).</summary>
        public static InferenceRecognizer TryCreate(BackendType backend = BackendType.CPU)
        {
            var assets = new ModelAsset[3];
            for (int i = 0; i < 3; i++)
            {
                assets[i] = Resources.Load<ModelAsset>(ResourceFolder + Files[i]);
                if (assets[i] == null)
                {
                    Debug.LogWarning($"[AI] Không tìm thấy mô hình Resources/{ResourceFolder}{Files[i]} → dùng bộ giả lập.");
                    return null;
                }
            }
            var r = new InferenceRecognizer(backend);
            for (int i = 0; i < 3; i++) r._workers[(GlyphKind)i] = new Worker(ModelLoader.Load(assets[i]), backend);
            return r;
        }

        InferenceRecognizer(BackendType backend) { _backend = backend; }

        public RecognitionResult Recognize(float[] tensor28, GlyphKind kind)
        {
            var worker = _workers[kind];
            var sw = System.Diagnostics.Stopwatch.StartNew();
            float[] probs;
            using (var input = new Tensor<float>(new TensorShape(1, 1, Glyphs.InputSize, Glyphs.InputSize), tensor28))
            {
                worker.Schedule(input);
                var output = worker.PeekOutput() as Tensor<float>;
                probs = output.DownloadToArray(); // đồng bộ (CPU) — mô hình nhỏ nên < vài ms
            }
            sw.Stop();

            int best = 0;
            for (int i = 1; i < probs.Length; i++) if (probs[i] > probs[best]) best = i;
            return new RecognitionResult
            {
                kind = kind,
                label = Glyphs.FromModelIndex(kind, best),
                confidence = probs[best],
                probabilities = probs,
                inferenceMs = (float)sw.Elapsed.TotalMilliseconds
            };
        }

        public void Dispose()
        {
            foreach (var w in _workers.Values) w?.Dispose();
            _workers.Clear();
        }
    }
}
