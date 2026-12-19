using System;
using System.Collections.Generic;
using RuneMathMage.Drawing;
using RuneMathMage.Hand;
using RuneMathMage.UI;
using UnityEngine;
using UnityEngine.UI;

namespace RuneMathMage.Core
{
    /// <summary>
    /// Điều khiển toàn bộ game bằng 1 bàn tay qua webcam:
    ///   ☝️ chỉ ngón trỏ  → VẼ (tay ở đâu trong khung camera cũng vẽ, không cần đưa vào bảng)
    ///   ✊ nắm tay        → nhấc bút, di chuyển con trỏ
    ///   🤏 chụm cái+trỏ  → CLICK vào nút dưới con trỏ (như chuột)
    ///   🖐 xoè tay, giữ   → THI TRIỂN
    ///   ✌️ hai ngón, giữ  → XOÁ BẢNG
    ///
    /// Khi bật, BẢNG VẼ trở thành KHUNG WEBCAM: hình camera (lật gương) làm nền, nét vẽ phát sáng đè lên đúng
    /// vị trí đầu ngón tay. Cùng một "vùng camera" C được ánh xạ:
    ///   • sang bảng vẽ (để vẽ)  • sang toàn màn hình (con trỏ để click)
    /// Sau này với AR/XR chỉ cần thay bước chiếu (đầu ngón 3D → mặt phẳng bảng phép ảo).
    /// </summary>
    public class HandControl
    {
        const float LostGrace = 0.25f;  // mất tay ngắn hơn ngần này thì nét vẫn tiếp tục (nối thẳng khi thấy lại)
        const float PenGrace = 0.2f;    // nhận không rõ tư thế ngắn hơn ngần này thì chưa nhấc bút
        const float CropHeight = 0.62f; // vùng camera dùng để vẽ: cao 62% khung (tay di chuyển ít hơn = nhạy hơn), rộng theo tỉ lệ bảng

        readonly GameApp _app;
        readonly RectTransform _root;
        readonly DrawingBoard _board;
        readonly RectTransform _boardRect;
        readonly Action _cast;
        readonly Func<bool> _canAct;

        readonly HandGestureRecognizer _gestures = new HandGestureRecognizer();
        readonly OneEuroFilter2 _filter = new OneEuroFilter2(1.8f, 8f, 4f); // đơn vị: toạ độ chuẩn hoá 0..1 mỗi giây
        BlazeHandTracker _tracker;

        // Trên bảng vẽ
        RawImage _camView;
        RectTransform _overlay, _marker;
        Image _markerRing;
        readonly List<RectTransform> _jointDots = new List<RectTransform>();
        readonly List<RectTransform> _bones = new List<RectTransform>();
        Text _status;
        Color32 _boardBg;
        // Trên màn hình
        RectTransform _cursor;
        Image _ring, _dot;
        Text _chip; // trạng thái nhỏ khi bảng vẽ đang ẩn (ngoài trận)

        bool _enabled, _drawing;
        Rect _crop = new Rect(0.12f, 0.1f, 0.76f, 0.8f); // vùng camera C (chuẩn hoá, gốc trên-trái, đã lật gương)
        Vector2 _tipOffset = new Vector2(0f, -0.08f);    // đầu ngón trỏ − gốc ngón trỏ (lần chỉ tay gần nhất)
        Vector2 _uvFiltered;
        GameObject _previewFrame;       // khung camera nhỏ ở các màn không có bảng vẽ
        float _clickCooldown = 0.6f;    // vừa sang màn mới: tay còn đang chụm từ màn trước không được tính là bấm tiếp
        float _clickFlash, _fpsTimer, _fps, _frameDt, _lostTime, _uncertain;
        readonly List<Vector2> _pending = new List<Vector2>(); // điểm chờ khi chưa chắc còn vẽ: chắc rồi mới nối vào nét
        int _fpsFrames, _lastFrameIndex;

        public bool Enabled => _enabled;
        bool _previewAllowed = true;
        /// <summary>Cho hiện khung camera nhỏ (màn ngoài trận): tắt khi màn đó không còn chỗ trống, con trỏ tay vẫn chạy.</summary>
        public bool PreviewAllowed
        {
            set
            {
                if (_previewAllowed == value) return;
                _previewAllowed = value;
                if (_previewFrame != null) _previewFrame.SetActive(_enabled && value);
            }
        }
        public IHandTracker Tracker => _tracker;
        public int Clicks { get; private set; }

        /// <summary>Trong trận: có bảng vẽ, vừa vẽ vừa bấm nút.</summary>
        public HandControl(GameApp app, RectTransform root, DrawingBoard board, Action cast, Func<bool> canAct)
            : this(app, root, board, cast, canAct, Vector2.zero) { }

        /// <summary>Ngoài trận: chỉ có con trỏ để bấm nút và một khung camera nhỏ, góc dưới-trái đặt tại previewPos.</summary>
        public HandControl(GameApp app, RectTransform root, Vector2 previewPos)
            : this(app, root, null, null, () => false, previewPos) { }

        /// <summary>Ngoài trận, khung camera neo theo góc anchor (vd. (1,1) = góc trên-phải), previewPos tính từ góc đó.</summary>
        public HandControl(GameApp app, RectTransform root, Vector2 previewPos, Vector2 anchor)
            : this(app, root, null, null, () => false, previewPos, anchor) { }

        HandControl(GameApp app, RectTransform root, DrawingBoard board, Action cast, Func<bool> canAct, Vector2 previewPos, Vector2 anchor = default)
        {
            _app = app; _root = root; _board = board; _cast = cast; _canAct = canAct;
            if (board != null)
            {
                _boardRect = (RectTransform)board.transform;
                _boardBg = board.background;
            }
            else
            {
                var frame = UIKit.Panel(root, "HandPreview", new Color(0.13f, 0.22f, 0.54f, 0.94f));
                UIKit.Place(frame.rectTransform, anchor, previewPos, new Vector2(320, 180), anchor);
                frame.raycastTarget = false;
                _previewFrame = frame.gameObject;
                _boardRect = UIKit.Stretch(UIKit.Node("Surface", frame.transform).GetComponent<RectTransform>(), 3, 3, 3, 3);
            }
            _gestures.CastTriggered += () => { if (_canAct()) { EndStroke(); _cast(); } };
            _gestures.ClearTriggered += () => { if (_canAct()) { EndStroke(); _board.Clear(); } };
            _gestures.PinchStarted += Click;
            BuildUI();
            SetVisible(false);
            if (_app.HandMode) Toggle(); // đã bật ở màn trước thì tiếp tục, không phải bật lại
        }

        void BuildUI()
        {
            // --- Hình camera nằm SAU nét vẽ, trong khung bảng ---
            var frame = _boardRect.parent;
            _camView = UIKit.Node("WebcamView", frame).AddComponent<RawImage>();
            UIKit.Stretch(_camView.rectTransform, 3, 3, 3, 3);
            _camView.rectTransform.SetSiblingIndex(_boardRect.GetSiblingIndex()); // ngay dưới lớp mực
            _camView.color = new Color(0.62f, 0.62f, 0.7f, 1f);                   // làm tối để nét sáng nổi lên
            _camView.raycastTarget = false;

            // --- Khung xương + vòng đầu ngón đè lên bảng ---
            _overlay = UIKit.Node("HandOverlay", _boardRect).GetComponent<RectTransform>();
            UIKit.Stretch(_overlay);
            for (int i = 0; i < HandFrame.Bones.GetLength(0); i++)
            {
                var b = UIKit.Image(_overlay, "Bone", new Color(0.3f, 1f, 0.8f, 0.35f));
                b.raycastTarget = false; b.rectTransform.pivot = new Vector2(0f, 0.5f);
                _bones.Add(b.rectTransform);
            }
            for (int i = 0; i < HandFrame.JointCount; i++)
            {
                var d = UIKit.Image(_overlay, "Joint" + i, new Color(1f, 0.85f, 0.2f, 0.45f), UIKit.Circle);
                d.raycastTarget = false; d.rectTransform.sizeDelta = Vector2.one * 6;
                _jointDots.Add(d.rectTransform);
            }
            _marker = UIKit.Node("TipMarker", _overlay).GetComponent<RectTransform>();
            _marker.sizeDelta = new Vector2(30, 30);
            _markerRing = UIKit.Image(_marker, "Ring", Color.white, UIKit.Ring);
            UIKit.Stretch(_markerRing.rectTransform);
            _markerRing.type = Image.Type.Filled; _markerRing.fillMethod = Image.FillMethod.Radial360;
            _markerRing.raycastTarget = false;

            _status = UIKit.Label(_boardRect, "", 15, Palette.Text, TextAnchor.LowerLeft);
            UIKit.Stretch(_status.rectTransform, 8, 8, 8, 6);
            _status.gameObject.AddComponent<Outline>().effectColor = Color.black;

            _chip = UIKit.Label(_root, "", 16, Palette.Text, TextAnchor.UpperLeft);
            UIKit.Place(_chip.rectTransform, new Vector2(0f, 1f), new Vector2(40, -266), new Vector2(460, 50), new Vector2(0f, 1f));
            _chip.gameObject.AddComponent<Outline>().effectColor = Color.black;

            // --- Con trỏ màn hình (để click) ---
            _cursor = UIKit.Node("HandCursor", _root).GetComponent<RectTransform>();
            UIKit.Place(_cursor, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56, 56));
            _ring = UIKit.Image(_cursor, "Ring", new Color(0.5f, 0.95f, 1f, 0.9f), UIKit.Ring);
            UIKit.Stretch(_ring.rectTransform);
            _ring.type = Image.Type.Filled; _ring.fillMethod = Image.FillMethod.Radial360; _ring.fillAmount = 1f;
            _ring.raycastTarget = false;
            _dot = UIKit.Image(_cursor, "Dot", new Color(1f, 1f, 1f, 0.95f), UIKit.Circle);
            UIKit.Place(_dot.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(14, 14));
            _dot.raycastTarget = false;
        }

        void SetVisible(bool v)
        {
            if (_previewFrame != null) _previewFrame.SetActive(v && _previewAllowed);
            _camView.gameObject.SetActive(v);
            _overlay.gameObject.SetActive(v);
            _status.gameObject.SetActive(v);
            _chip.gameObject.SetActive(v);
            _cursor.gameObject.SetActive(v);
            if (_board == null) return;
            // Nền bảng trong suốt để thấy camera (mép nét hoà vào hình); tắt thì trả lại nền tối
            var ink = _board.inkColor;
            _board.SetBackground(v ? new Color32(ink.r, ink.g, ink.b, 0) : _boardBg);
        }

        public void Toggle()
        {
            _enabled = !_enabled;
            _app.HandMode = _enabled;
            if (_enabled)
            {
                if (_tracker == null)
                {
                    _tracker = _app.GetComponent<BlazeHandTracker>();
                    if (_tracker == null) _tracker = _app.gameObject.AddComponent<BlazeHandTracker>();
                }
                _tracker.StartTracking();
                _filter.Reset();
            }
            else
            {
                EndStroke();
                _tracker?.StopTracking();
            }
            SetVisible(_enabled);
            _cursor.SetAsLastSibling();
        }

        /// <summary>Đưa con trỏ tay lên trên cùng (sau khi mở một bảng mới đè lên màn hình).</summary>
        public void BringToFront() => _cursor.SetAsLastSibling();

        void EndStroke()
        {
            _pending.Clear(); _uncertain = 0f;
            if (_drawing) { _board.EndStroke(); _drawing = false; }
        }

        /// <summary>Vùng camera C: cao CropHeight, rộng sao cho cùng tỉ lệ với bảng vẽ (hình camera không bị méo).</summary>
        void UpdateCrop()
        {
            var tex = _tracker.CameraTexture;
            float camAspect = tex != null && tex.height > 16 ? (float)tex.width / tex.height : 4f / 3f;
            var br = _boardRect.rect;
            float boardAspect = br.height > 1f ? br.width / br.height : 1.25f;
            float h = CropHeight, w = boardAspect * h / camAspect;
            if (w > 0.98f) { w = 0.98f; h = w * camAspect / boardAspect; }
            _crop = new Rect(0.5f - w / 2f, 0.5f - h / 2f, w, h);
            _camView.texture = tex;
            // Hiển thị lật gương: u chạy ngược. uvRect của Unity có gốc DƯỚI-trái.
            bool m = _tracker.Mirrored;
            if (_tracker is RuneMathMage.Hand.BlazeHandTracker bt && bt.Rotated180)
            {
                // ảnh camera ngược 180° (điện thoại cầm ngang): lật cả hai chiều, khớp với ảnh đã xoay đưa vào mô hình
                m = !m;
                _camView.uvRect = new Rect(m ? 1f - _crop.x : _crop.x, _crop.y + _crop.height, m ? -_crop.width : _crop.width, -_crop.height);
                return;
            }
            _camView.uvRect = new Rect(m ? 1f - _crop.x : _crop.x, 1f - _crop.y - _crop.height, m ? -_crop.width : _crop.width, _crop.height);
        }

        public void Update(float dt)
        {
            if (!_enabled || _tracker == null) return;
            var f = _tracker.Latest;
            UpdateCrop();

            // Game chạy nhanh hơn camera: chỉ xử lí khi có khung camera MỚI, thời gian tính từ khung trước
            _fpsTimer += dt; _frameDt += dt;
            if (_fpsTimer >= 1f) { _fps = _fpsFrames / _fpsTimer; _fpsFrames = 0; _fpsTimer = 0f; }
            _clickFlash = Mathf.Max(0f, _clickFlash - dt);
            _clickCooldown = Mathf.Max(0f, _clickCooldown - dt);
            if (f.frameIndex == _lastFrameIndex)
            {
                if (f.frameIndex == 0) { _status.text = _tracker.Status; _chip.text = _boardRect.gameObject.activeInHierarchy ? "" : _tracker.Status; } // camera chưa có khung nào
                return;
            }
            _lastFrameIndex = f.frameIndex; _fpsFrames++;
            float camDt = Mathf.Max(_frameDt, 1e-3f);
            _frameDt = 0f;

            string meta = $"<color=#C8C4EE>{_fps:0} khung/s · {f.inferenceMs:0.0} ms{(f.detected && !f.fromDetector ? " · bám" : "")}</color>";
            if (!f.detected)
            {
                // Mất tay thoáng qua (nhoè do vẩy nhanh): giữ nguyên trạng thái để nét không bị đứt
                _lostTime += camDt;
                if (_lostTime <= LostGrace) return;
                _gestures.Update(f, camDt);
                EndStroke();
                _overlay.gameObject.SetActive(false);
                _cursor.gameObject.SetActive(false);
                _status.text = $"{_tracker.Status}\n<size=13>{meta}</size>";
                _chip.text = _boardRect.gameObject.activeInHierarchy ? "" : $"{_tracker.Status} · {meta}";
                return;
            }
            _lostTime = 0f;
            _gestures.Update(f, camDt);
            string pose = HandGestureRecognizer.PoseName(_gestures.Pinching ? HandPose.Pinch : _gestures.Pose);
            _status.text = $"{pose}\n<size=13>{meta}</size>";
            _chip.text = _boardRect.gameObject.activeInHierarchy ? "" : $"{pose} · {meta}";
            _overlay.gameObject.SetActive(true);

            // Điểm điều khiển = đầu ngón trỏ. Khi ngón trỏ gập (nắm/chụm), dùng gốc ngón + độ lệch đã nhớ
            // để con trỏ không "nhảy" khi đổi tư thế.
            var tip3 = f.Joint(HandJoint.IndexTip); var mcp3 = f.Joint(HandJoint.IndexMcp);
            Vector2 tip = new Vector2(tip3.x, tip3.y), mcp = new Vector2(mcp3.x, mcp3.y);
            if (_gestures.Extended[1] && !_gestures.Pinching) _tipOffset = tip - mcp; else tip = mcp + _tipOffset;

            // Chiếu lên "mặt phẳng vẽ": vùng camera C → (u, v) 0..1, gốc trên-trái; làm mượt bằng One Euro
            var uvRaw = new Vector2((tip.x - _crop.x) / _crop.width, (tip.y - _crop.y) / _crop.height);
            _uvFiltered = _filter.Filter(uvRaw, camDt);
            var uv = new Vector2(Mathf.Clamp01(_uvFiltered.x), Mathf.Clamp01(_uvFiltered.y));

            DrawSkeleton(f);

            // VẼ: chỉ tay là vẽ, ở đâu trong khung cũng được (bảng chỉ hiển thị lại)
            UpdatePen(uv, camDt);

            // Vòng đánh dấu đầu ngón trên hình camera
            var ov = _overlay.rect;
            _marker.anchoredPosition = new Vector2(ov.xMin + uv.x * ov.width, ov.yMax - uv.y * ov.height) - ov.center;
            bool hold = _gestures.Pose == HandPose.Open || _gestures.Pose == HandPose.Victory;
            _markerRing.fillAmount = hold ? _gestures.HoldProgress : 1f;
            _markerRing.color = _drawing ? new Color(0.35f, 1f, 0.95f)
                              : _gestures.Pose == HandPose.Open ? new Color(1f, 0.82f, 0.3f)
                              : _gestures.Pose == HandPose.Victory ? new Color(1f, 0.45f, 0.45f)
                              : new Color(1f, 0.3f, 0.3f);

            // Con trỏ màn hình: cùng (u, v) → toàn màn hình. Ẩn khi đang vẽ cho đỡ rối.
            var size = _root.rect.size;
            _cursor.anchoredPosition = new Vector2((uv.x - 0.5f) * size.x, (0.5f - uv.y) * size.y);
            _cursor.gameObject.SetActive(!_drawing);
            bool overButton = ButtonUnder(_cursor.position) != null;
            _dot.color = _gestures.Pinching || _clickFlash > 0f ? new Color(1f, 0.85f, 0.3f)
                       : overButton ? new Color(0.45f, 0.95f, 1f) : Color.white;
            _ring.fillAmount = hold ? _gestures.HoldProgress : 1f;
            _ring.color = hold ? (_gestures.Pose == HandPose.Open ? new Color(1f, 0.8f, 0.3f, 0.95f) : new Color(1f, 0.4f, 0.4f, 0.95f))
                        : overButton ? new Color(0.5f, 0.95f, 1f, 0.95f) : new Color(1f, 1f, 1f, 0.5f);
            _cursor.localScale = Vector3.one * (_clickFlash > 0f ? 0.75f : 1f);
            _cursor.SetAsLastSibling();
        }

        /// <summary>
        /// Hạ/nhấc bút. Một vài khung nhận nhầm tư thế (hay gặp khi tay chạy nhanh) không làm đứt nét: các điểm trong lúc
        /// chưa chắc được giữ tạm, chỉ nối vào nét nếu ngón trỏ vẫn chỉ. Nhấc bút thật thì bỏ chúng, nên không có nét thừa.
        /// </summary>
        void UpdatePen(Vector2 uv, float camDt)
        {
            bool canDraw = _canAct();
            bool rawPoint = _gestures.RawPose == HandPose.Point && !_gestures.Pinching;
            if (!_drawing)
            {
                if (canDraw && rawPoint && _gestures.Pose == HandPose.Point) { _board.BeginStroke(uv); _drawing = true; }
                return;
            }
            if (!canDraw) { EndStroke(); return; }
            if (rawPoint)
            {
                foreach (var p in _pending) _board.ContinueStroke(p);
                _pending.Clear(); _uncertain = 0f;
                _board.ContinueStroke(uv);
                return;
            }
            // Đổi hẳn sang tư thế khác thì nhấc ngay; chỉ "không rõ" thì chờ thêm một chút
            var pose = _gestures.Pose;
            bool clearlyOther = pose == HandPose.Fist || pose == HandPose.Open || pose == HandPose.Victory || _gestures.Pinching;
            _uncertain += camDt;
            if (clearlyOther || _uncertain > PenGrace) EndStroke();
            else _pending.Add(uv);
        }

        /// <summary>Chụm tay = click: bấm nút dưới con trỏ màn hình.</summary>
        void Click()
        {
            if (!_enabled || _clickCooldown > 0f) return;
            EndStroke();
            _clickFlash = 0.18f;
            var b = ButtonUnder(_cursor.position);
            if (b == null) return;
            _clickCooldown = 0.35f;
            Clicks++;
            b.onClick.Invoke();
        }

        static readonly List<Button> Buttons = new List<Button>();

        /// <summary>
        /// Nút nằm dưới con trỏ — kiểm tra hình học trực tiếp trong toạ độ cục bộ của từng nút (không cần EventSystem,
        /// nên dùng được cả với canvas world-space trong AR). Lấy nút vẽ sau cùng (nằm trên cùng).
        /// </summary>
        public Button ButtonUnder(Vector3 cursorWorld)
        {
            _root.GetComponentsInChildren(false, Buttons);
            Button best = null;
            foreach (var b in Buttons)
            {
                if (!b.IsInteractable() || !b.isActiveAndEnabled) continue;
                var rt = (RectTransform)b.transform;
                if (rt.rect.Contains((Vector2)rt.InverseTransformPoint(cursorWorld))) best = b;
            }
            return best;
        }

        /// <summary>Vẽ khung xương lên hình camera trong bảng (cùng phép chiếu với nét vẽ nên khớp vị trí tay).</summary>
        void DrawSkeleton(HandFrame f)
        {
            var r = _overlay.rect;
            Vector2 P(int i) => new Vector2(r.xMin + (f.joints[i].x - _crop.x) / _crop.width * r.width,
                                            r.yMax - (f.joints[i].y - _crop.y) / _crop.height * r.height) - r.center;
            for (int i = 0; i < HandFrame.JointCount; i++) _jointDots[i].anchoredPosition = P(i);
            for (int k = 0; k < _bones.Count; k++)
            {
                var a = P(HandFrame.Bones[k, 0]); var b = P(HandFrame.Bones[k, 1]);
                var d = b - a;
                _bones[k].anchoredPosition = a;
                _bones[k].sizeDelta = new Vector2(d.magnitude, 2f);
                _bones[k].localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            }
        }

        public void Dispose()
        {
            // Không tắt camera ở đây: màn sau tiếp tục dùng. Tắt khi người chơi tắt điều khiển tay.
            EndStroke();
        }
    }
}
