using System;
using System.Collections;
using System.Globalization;
using Unity.InferenceEngine;
using UnityEngine;

namespace RuneMathMage.Hand
{
    /// <summary>
    /// Theo dõi 1 bàn tay qua webcam bằng MediaPipe Hands (BlazeHand, Google — Apache-2.0),
    /// chạy trên máy bằng Unity Inference Engine. Hai mô hình:
    ///   1) hand_detector (192×192): tìm lòng bàn tay → khung + 7 điểm (dùng 2016 anchor)
    ///   2) hand_landmarks_detector (224×224): 21 khớp (x, y, z) + xác suất có tay + tay trái/phải + toạ độ 3D (mét)
    /// Khung đầu: chạy (1)→(2). Khung sau: BÁM THEO vùng tay suy ra từ 21 khớp khung trước, chỉ chạy (2)
    /// cho tới khi mất tay (giống cơ chế ROI tracking của MediaPipe) → nhanh và ổn định hơn.
    /// Công thức giải mã dựa trên mẫu chính chủ của Unity (sentis-samples/BlazeDetectionSample/Hand),
    /// viết lại để lấy mẫu ảnh trên CPU; đã đối chiếu với bản tham chiếu Python (AI/handtracking/).
    /// </summary>
    public class BlazeHandTracker : MonoBehaviour, IHandTracker
    {
        const string Folder = "HandTracking/";
        const int DetSize = 192, LmkSize = 224, NumAnchors = 2016;

        public float detectThreshold = 0.5f;
        public float presenceThreshold = 0.5f;
        public float trackPresenceThreshold = 0.3f; // đang bám theo thì chấp nhận tay nhoè hơn
        public BackendType backend = BackendType.CPU;
        public int requestedWidth = 640, requestedHeight = 480, requestedFps = 30;

        public string Name => "Webcam · MediaPipe Hands (BlazeHand) · Inference Engine";
        public bool IsRunning => _cam != null && _cam.isPlaying;
        public string Status { get; private set; } = "Chưa bật";
        public HandFrame Latest { get; private set; }
        public Texture CameraTexture => _cam;
        public bool Mirrored => true; // camera trước: hiển thị như gương cho tự nhiên

        WebCamTexture _cam;
        Worker _det, _lmk;
        float[,] _anchors;
        Color32[] _pixels;
        float[] _detIn = new float[DetSize * DetSize * 3];
        float[] _lmkIn = new float[LmkSize * LmkSize * 3];
        bool _hasRoi;
        Vector2 _lastCentre, _velocity;
        Vector2 _roiCenter; float _roiSize, _roiAngle; // vùng tay trong toạ độ ảnh (pixel, y hướng xuống)
        int _frame;
        bool _modelsReady;

        // ===================== Khởi tạo =====================
        public bool LoadModels()
        {
            if (_modelsReady) return true;
            var detAsset = Resources.Load<ModelAsset>(Folder + "hand_detector");
            var lmkAsset = Resources.Load<ModelAsset>(Folder + "hand_landmarks_detector");
            var csv = Resources.Load<TextAsset>(Folder + "hand_anchors");
            if (detAsset == null || lmkAsset == null || csv == null)
            {
                Status = "Thiếu mô hình MediaPipe Hands trong Resources/HandTracking";
                return false;
            }
            _anchors = LoadAnchors(csv.text);
            _det = new Worker(ModelLoader.Load(detAsset), backend);
            _lmk = new Worker(ModelLoader.Load(lmkAsset), backend);
            _modelsReady = true;
            return true;
        }

        public void StartTracking()
        {
            if (IsRunning) return;
            if (!LoadModels()) return;
            StartCoroutine(OpenCamera());
        }

        IEnumerator OpenCamera()
        {
            Status = "Đang xin quyền camera…";
#if UNITY_ANDROID && !UNITY_EDITOR
            // App Android: xin quyền CAMERA kiểu Android (hộp hỏi của hệ thống), chờ người dùng trả lời
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera))
            {
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Camera);
                float wait = 0f;
                while (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera) && wait < 20f)
                { wait += Time.unscaledDeltaTime; yield return null; }
            }
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera)) { Status = "Không được phép dùng camera"; yield break; }
#else
            yield return Application.RequestUserAuthorization(UserAuthorization.WebCam);
            if (!Application.HasUserAuthorization(UserAuthorization.WebCam)) { Status = "Không được phép dùng camera"; yield break; }
#endif
            var devices = WebCamTexture.devices;
            if (devices.Length == 0) { Status = "Không tìm thấy webcam"; yield break; }
            string name = devices[0].name;
            foreach (var d in devices) if (d.isFrontFacing) { name = d.name; break; }
            _cam = new WebCamTexture(name, requestedWidth, requestedHeight, requestedFps);
            _cam.Play();
            Status = "Đang mở camera " + name + "…";
            float t = 0f;
            while (_cam.width <= 16 && t < 5f) { t += Time.unscaledDeltaTime; yield return null; }
            Status = _cam.width > 16 ? $"Camera {_cam.width}×{_cam.height} · giơ 1 bàn tay vào khung" : "Camera không trả về hình";
        }

        public void StopTracking()
        {
            StopAllCoroutines();
            if (_cam != null) { _cam.Stop(); Destroy(_cam); _cam = null; }
            _hasRoi = false;
            Latest = default;
            Status = "Đã tắt";
        }

        void Update()
        {
            if (_cam == null || !_cam.isPlaying || !_cam.didUpdateThisFrame || _cam.width <= 16) return;
            int w = _cam.width, h = _cam.height;
            if (_pixels == null || _pixels.Length != w * h) _pixels = new Color32[w * h];
            _cam.GetPixels32(_pixels);
            if (Rotated180) System.Array.Reverse(_pixels);   // camera trước điện thoại cầm ngang ngược chiều: xoay 180°
            Latest = Process(_pixels, w, h, true, _cam.videoVerticallyMirrored, Mirrored);
        }

        /// <summary>Ảnh camera đang bị xoay 180° (điện thoại cầm ngang một chiều). Ảnh xem trước cũng phải xoay theo.</summary>
        public bool Rotated180 => _cam != null && _cam.videoRotationAngle == 180;

        void OnDestroy()
        {
            StopTracking();
            _det?.Dispose(); _lmk?.Dispose();
        }

        /// <summary>Chạy trên một ảnh tĩnh (dùng để kiểm thử). Luôn chạy model tìm tay.</summary>
        public HandFrame ProcessTexture(Texture2D tex, bool mirror = false)
        {
            if (!LoadModels()) return default;
            _hasRoi = false;
            return Process(tex.GetPixels32(), tex.width, tex.height, true, false, mirror);
        }

        // ===================== Pipeline =====================
        /// <param name="bottomUp">pixel xếp hàng 0 ở DƯỚI (chuẩn texture Unity).</param>
        HandFrame Process(Color32[] px, int w, int h, bool bottomUp, bool flipV, bool mirror)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var frame = new HandFrame { frameIndex = ++_frame };
            if (bottomUp && flipV) bottomUp = false;

            // Đang bám theo khung trước: ngưỡng thấp hơn để không mất tay khi nhoè chuyển động.
            // Bám hỏng thì tìm lại bằng model tìm tay NGAY trong khung này, không bỏ trống một khung.
            bool tracked = _hasRoi && RunLandmarks(px, w, h, bottomUp, mirror, trackPresenceThreshold, false, ref frame);
            if (!tracked)
            {
                _hasRoi = false;
                if (Detect(px, w, h, bottomUp)) RunLandmarks(px, w, h, bottomUp, mirror, presenceThreshold, true, ref frame);
            }
            frame.inferenceMs = (float)sw.Elapsed.TotalMilliseconds;
            return frame;
        }

        /// <summary>Chạy model 21 khớp trên vùng tay hiện tại. Trả về false nếu xác suất có tay dưới ngưỡng.</summary>
        bool RunLandmarks(Color32[] px, int w, int h, bool bottomUp, bool mirror, float threshold, bool fromDetector, ref HandFrame frame)
        {
            // Ma trận: toạ độ tensor 224 → toạ độ ảnh (pixel, y xuống) = T(tâm)·R(góc)·S(tỉ lệ)·T(−112)
            float s = _roiSize / LmkSize;
            var M2 = Affine.Mul(Affine.Mul(Affine.Mul(Affine.T(_roiCenter), Affine.R(_roiAngle)), Affine.S(s)), Affine.T(new Vector2(-LmkSize / 2f, -LmkSize / 2f)));
            Sample(px, w, h, bottomUp, _lmkIn, LmkSize, M2);

            float[] lm, world; float presence, handed;
            using (var input = new Tensor<float>(new TensorShape(1, LmkSize, LmkSize, 3), _lmkIn))
            {
                _lmk.Schedule(input);
                lm = (_lmk.PeekOutput("Identity") as Tensor<float>).DownloadToArray();
                presence = (_lmk.PeekOutput("Identity_1") as Tensor<float>).DownloadToArray()[0];
                handed = (_lmk.PeekOutput("Identity_2") as Tensor<float>).DownloadToArray()[0];
                world = (_lmk.PeekOutput("Identity_3") as Tensor<float>).DownloadToArray();
            }

            frame.presence = presence;
            if (presence < threshold) return false;

            var img = new Vector2[HandFrame.JointCount];
            frame.joints = new Vector3[HandFrame.JointCount];
            frame.worldJoints = new Vector3[HandFrame.JointCount];
            for (int i = 0; i < HandFrame.JointCount; i++)
            {
                img[i] = Affine.Apply(M2, new Vector2(lm[3 * i], lm[3 * i + 1]));
                float x = img[i].x / w, y = img[i].y / h, z = lm[3 * i + 2] * s / w;
                if (mirror) x = 1f - x;
                frame.joints[i] = new Vector3(x, y, z);
                // toạ độ 3D (mét): x phải, y LÊN, z ra xa camera; lật x nếu hiển thị gương
                frame.worldJoints[i] = new Vector3((mirror ? -1f : 1f) * world[3 * i], -world[3 * i + 1], world[3 * i + 2]);
            }
            frame.detected = true;
            frame.handedness = handed;
            frame.fromDetector = fromDetector;

            UpdateRoiFromLandmarks(img, fromDetector);
            return true;
        }

        bool Detect(Color32[] px, int w, int h, bool bottomUp)
        {
            int size = Mathf.Max(w, h);
            float sc = size / (float)DetSize;
            var M = Affine.Mul(Affine.T(new Vector2(-(size - w) / 2f, -(size - h) / 2f)), Affine.S(sc));
            Sample(px, w, h, bottomUp, _detIn, DetSize, M);
            float[] boxes, scores;
            using (var input = new Tensor<float>(new TensorShape(1, DetSize, DetSize, 3), _detIn))
            {
                _det.Schedule(input);
                boxes = (_det.PeekOutput("Identity") as Tensor<float>).DownloadToArray();   // [1, 2016, 18]
                scores = (_det.PeekOutput("Identity_1") as Tensor<float>).DownloadToArray(); // [1, 2016, 1]
            }
            int best = 0;
            for (int i = 1; i < NumAnchors; i++) if (scores[i] > scores[best]) best = i;
            float score = 1f / (1f + Mathf.Exp(-Mathf.Clamp(scores[best], -100f, 100f)));
            if (score < detectThreshold) return false;

            int o = best * 18;
            var anchor = new Vector2(_anchors[best, 0], _anchors[best, 1]) * DetSize;
            var centre = anchor + new Vector2(boxes[o], boxes[o + 1]);
            float box = Mathf.Max(boxes[o + 2], boxes[o + 3]);
            var kp0 = anchor + new Vector2(boxes[o + 4], boxes[o + 5]);  // cổ tay
            var kp2 = anchor + new Vector2(boxes[o + 8], boxes[o + 9]);  // gốc ngón giữa
            var up = (kp2 - kp0).normalized;
            centre += 0.5f * box * up;
            box *= 2.6f;
            // Đổi sang toạ độ ảnh
            _roiCenter = Affine.Apply(M, centre);
            _roiSize = box * sc;
            _roiAngle = Mathf.Atan2(up.x, -up.y);
            _hasRoi = true;
            return true;
        }

        // Các khớp vùng lòng bàn tay (giống MediaPipe): hình dạng ổn định khi ngón tay co duỗi
        static readonly int[] PalmJoints = { 0, 1, 2, 3, 5, 6, 9, 10, 13, 14, 17, 18 };

        /// <summary>
        /// Vùng tay cho khung sau, theo MediaPipe "landmarks → ROI": hướng cổ tay → gốc ngón giữa, khung bao các khớp lòng
        /// bàn tay ×2, dời 10% về phía ngón. Thêm: DỰ ĐOÁN vị trí khung sau theo vận tốc và nới rộng vùng khi tay chạy nhanh.
        /// </summary>
        void UpdateRoiFromLandmarks(Vector2[] p, bool fromDetector)
        {
            var up = (p[(int)HandJoint.MiddleMcp] - p[(int)HandJoint.Wrist]).normalized;
            if (up.sqrMagnitude < 1e-6f) { _hasRoi = false; return; }
            var right = new Vector2(-up.y, up.x);
            float minU = float.MaxValue, maxU = float.MinValue, minV = float.MaxValue, maxV = float.MinValue;
            foreach (int i in PalmJoints)
            {
                float u = Vector2.Dot(p[i], right), v = Vector2.Dot(p[i], up);
                minU = Mathf.Min(minU, u); maxU = Mathf.Max(maxU, u); minV = Mathf.Min(minV, v); maxV = Mathf.Max(maxV, v);
            }
            float height = maxV - minV;
            float size = Mathf.Max(maxU - minU, height) * 2.0f;
            var centre = right * ((minU + maxU) * 0.5f) + up * ((minV + maxV) * 0.5f) + up * (0.1f * height);

            var move = fromDetector ? Vector2.zero : centre - _lastCentre;
            _velocity = fromDetector ? Vector2.zero : Vector2.Lerp(_velocity, move, 0.7f);
            _lastCentre = centre;

            _roiCenter = centre + _velocity;
            _roiSize = size * (1f + Mathf.Clamp(_velocity.magnitude / size * 1.2f, 0f, 0.4f));
            _roiAngle = Mathf.Atan2(up.x, -up.y);
            _hasRoi = true;
        }

        static void Sample(Color32[] px, int w, int h, bool bottomUp, float[] dst, int n, Affine M)
        {
            const float inv = 1f / 255f;
            for (int ty = 0; ty < n; ty++)
            {
                for (int tx = 0; tx < n; tx++)
                {
                    float x = M.a * tx + M.b * ty + M.c;
                    float y = M.d * tx + M.e * ty + M.f;
                    int o = (ty * n + tx) * 3;
                    if (x < 0 || y < 0 || x > w || y > h) { dst[o] = dst[o + 1] = dst[o + 2] = 0f; continue; }
                    float fx = Mathf.Clamp(x - 0.5f, 0, w - 1), fy = Mathf.Clamp(y - 0.5f, 0, h - 1);
                    int x0 = (int)fx, y0 = (int)fy, x1 = Mathf.Min(x0 + 1, w - 1), y1 = Mathf.Min(y0 + 1, h - 1);
                    float ax = fx - x0, ay = fy - y0;
                    int r0 = bottomUp ? (h - 1 - y0) * w : y0 * w;
                    int r1 = bottomUp ? (h - 1 - y1) * w : y1 * w;
                    Color32 c00 = px[r0 + x0], c10 = px[r0 + x1], c01 = px[r1 + x0], c11 = px[r1 + x1];
                    float w00 = (1 - ax) * (1 - ay), w10 = ax * (1 - ay), w01 = (1 - ax) * ay, w11 = ax * ay;
                    dst[o] = (c00.r * w00 + c10.r * w10 + c01.r * w01 + c11.r * w11) * inv;
                    dst[o + 1] = (c00.g * w00 + c10.g * w10 + c01.g * w01 + c11.g * w11) * inv;
                    dst[o + 2] = (c00.b * w00 + c10.b * w10 + c01.b * w01 + c11.b * w11) * inv;
                }
            }
        }

        static float[,] LoadAnchors(string csv)
        {
            var a = new float[NumAnchors, 4];
            var lines = csv.Split('\n');
            for (int i = 0; i < NumAnchors; i++)
            {
                var v = lines[i].Split(',');
                for (int j = 0; j < 4; j++) a[i, j] = float.Parse(v[j], CultureInfo.InvariantCulture);
            }
            return a;
        }
    }

    /// <summary>Ma trận affine 2×3: (x, y) → (a x + b y + c, d x + e y + f).</summary>
    public struct Affine
    {
        public float a, b, c, d, e, f;
        public static Affine T(Vector2 t) => new Affine { a = 1, e = 1, c = t.x, f = t.y };
        public static Affine S(float s) => new Affine { a = s, e = s };
        public static Affine R(float th) { float cs = Mathf.Cos(th), sn = Mathf.Sin(th); return new Affine { a = cs, b = -sn, d = sn, e = cs }; }
        public static Affine Mul(Affine p, Affine q) => new Affine
        {
            a = p.a * q.a + p.b * q.d, b = p.a * q.b + p.b * q.e, c = p.a * q.c + p.b * q.f + p.c,
            d = p.d * q.a + p.e * q.d, e = p.d * q.b + p.e * q.e, f = p.d * q.c + p.e * q.f + p.f
        };
        public static Vector2 Apply(Affine m, Vector2 p) => new Vector2(m.a * p.x + m.b * p.y + m.c, m.d * p.x + m.e * p.y + m.f);
    }
}
