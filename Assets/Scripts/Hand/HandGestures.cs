using System;
using UnityEngine;

namespace RuneMathMage.Hand
{
    public enum HandPose
    {
        None,     // không thấy tay / tư thế không rõ
        Point,    // ☝️ chỉ ngón trỏ → VẼ
        Fist,     // ✊ nắm tay → nhấc bút
        Open,     // 🖐 xoè bàn tay → giữ để THI TRIỂN
        Victory,  // ✌️ trỏ + giữa → giữ để XOÁ BẢNG
        Pinch     // 🤏 chụm đầu ngón cái + đầu ngón trỏ → CLICK
    }

    /// <summary>
    /// Nhận cử chỉ từ khung xương 21 khớp. Dùng toạ độ 3D (mét) nên không phụ thuộc tay gần/xa camera.
    /// Một ngón được coi là DUỖI nếu (1) THẲNG: khoảng cách gốc ngón→đầu ngón gần bằng tổng chiều dài 3 đốt
    /// (ngón co thì tỉ lệ này nhỏ), và (2) HƯỚNG RA NGOÀI: đầu ngón xa cổ tay hơn khớp giữa (PIP).
    /// Có chống nhiễu: tư thế phải giữ ổn định vài khung liên tiếp mới được chấp nhận.
    /// </summary>
    public class HandGestureRecognizer
    {
        public float straightness = 0.85f;  // |MCP→TIP| / (tổng 3 đốt) ≥ ngưỡng → ngón thẳng
        public float straightnessKeep = 0.76f; // ngón đang duỗi thì cần xuống dưới ngưỡng này mới tính là co (chống nhấp nháy)
        public float extendRatio = 1.0f;    // tip phải xa cổ tay hơn PIP
        public int stableFrames = 2;        // số khung liên tiếp để xác nhận tư thế mới
        public float holdSeconds = 0.55f;   // giữ Open / Victory bao lâu thì kích hoạt
        // Chụm: so khoảng cách 2 đầu ngón với cỡ bàn tay (cổ tay → gốc ngón giữa) để không phụ thuộc tay to/nhỏ.
        // Có trễ (hysteresis): chụm khi < 0.28, chỉ coi là thả khi > 0.42 → không bị click 2 lần do rung.
        public float pinchOn = 0.34f, pinchOff = 0.46f;
        public float minIndexReach = 0.40f; // |đầu ngón trỏ − gốc ngón trỏ| / cỡ bàn tay khi chụm (nắm tay ≈ 0–0.3)

        public HandPose Pose { get; private set; }      // tư thế đã chống nhiễu
        public HandPose RawPose { get; private set; }   // tư thế của riêng khung mới nhất (phản ứng tức thì)
        public float HoldProgress { get; private set; } // 0..1 tiến độ giữ Open/Victory
        public bool[] Extended { get; } = new bool[5];   // ngón cái, trỏ, giữa, áp út, út

        public event Action CastTriggered;  // xoè tay đủ lâu
        public event Action ClearTriggered; // hai ngón đủ lâu
        public event Action PinchStarted;   // vừa chụm tay (= nhấn chuột)

        public bool Pinching { get; private set; }
        public float PinchRatio { get; private set; } // khoảng cách 2 đầu ngón / cỡ bàn tay

        HandPose _candidate;
        int _candidateCount, _pinchFrames;
        float _holdTime;
        bool _fired;

        /// <summary>Phân loại tư thế cho một khung (không có chống nhiễu) — tách riêng để kiểm thử.</summary>
        public HandPose Classify(HandFrame f)
        {
            if (!f.detected || f.joints == null) return HandPose.None;
            var w = f.World(HandJoint.Wrist);
            float palm = Vector3.Distance(w, f.World(HandJoint.MiddleMcp));
            PinchRatio = palm > 1e-6f ? Vector3.Distance(f.World(HandJoint.ThumbTip), f.World(HandJoint.IndexTip)) / palm : 9f;
            bool Ext(HandJoint tip, HandJoint pip, bool was)
            {
                var mcp = f.World(pip - 1); var p = f.World(pip); var d = f.World(pip + 1); var t = f.World(tip);
                float chain = Vector3.Distance(mcp, p) + Vector3.Distance(p, d) + Vector3.Distance(d, t);
                bool straight = chain > 1e-6f && Vector3.Distance(mcp, t) / chain >= (was ? straightnessKeep : straightness);
                return straight && Vector3.Distance(t, w) > Vector3.Distance(p, w) * extendRatio;
            }
            Extended[1] = Ext(HandJoint.IndexTip, HandJoint.IndexPip, Extended[1]);
            Extended[2] = Ext(HandJoint.MiddleTip, HandJoint.MiddlePip, Extended[2]);
            Extended[3] = Ext(HandJoint.RingTip, HandJoint.RingPip, Extended[3]);
            Extended[4] = Ext(HandJoint.PinkyTip, HandJoint.PinkyPip, Extended[4]);
            // Ngón cái: đầu ngón xa gốc ngón út hơn khớp IP
            var pinkyMcp = f.World(HandJoint.PinkyMcp);
            Extended[0] = Vector3.Distance(f.World(HandJoint.ThumbTip), pinkyMcp) > Vector3.Distance(f.World(HandJoint.ThumbIp), pinkyMcp) * 1.05f;

            bool i = Extended[1], m = Extended[2], r = Extended[3], p = Extended[4];
            // Chụm: 2 đầu ngón sát nhau NHƯNG ngón trỏ không co hẳn vào lòng (nắm tay thì đầu ngón trỏ nằm sát gốc ngón,
            // ngón cái cũng gần đó → nếu không có điều kiện này, nắm tay sẽ bị nhận nhầm thành click).
            float indexReach = palm > 1e-6f ? Vector3.Distance(f.World(HandJoint.IndexTip), f.World(HandJoint.IndexMcp)) / palm : 0f;
            if (PinchRatio < (Pinching ? pinchOff : pinchOn) && indexReach > minIndexReach && !(m && r && p)) return HandPose.Pinch;
            if (i && m && r && p) return HandPose.Open;
            if (i && m && !r && !p) return HandPose.Victory;
            if (i && !m) return HandPose.Point; // chỉ cần trỏ duỗi, giữa co; áp út/út hơi nhấp nháy vẫn tính là đang chỉ
            if (!i && !m && !r && !p) return HandPose.Fist;
            return HandPose.None;
        }

        public void Update(HandFrame f, float dt)
        {
            var raw = Classify(f);
            RawPose = raw;
            // Chụm phản ứng ngay (2 khung) để click nhanh; thả ra cũng 2 khung
            bool pinchNow = raw == HandPose.Pinch;
            if (pinchNow != Pinching)
            {
                _pinchFrames++;
                if (_pinchFrames >= 2) { Pinching = pinchNow; _pinchFrames = 0; if (Pinching) PinchStarted?.Invoke(); }
            }
            else _pinchFrames = 0;
            if (raw == _candidate) _candidateCount++;
            else { _candidate = raw; _candidateCount = 1; }
            if (_candidateCount >= stableFrames || raw == HandPose.None && !f.detected)
            {
                if (_candidate != Pose) { Pose = _candidate; _holdTime = 0f; _fired = false; }
            }

            if (Pose == HandPose.Open || Pose == HandPose.Victory)
            {
                _holdTime += dt;
                HoldProgress = Mathf.Clamp01(_holdTime / holdSeconds);
                if (!_fired && _holdTime >= holdSeconds)
                {
                    _fired = true;
                    if (Pose == HandPose.Open) CastTriggered?.Invoke(); else ClearTriggered?.Invoke();
                }
            }
            else HoldProgress = 0f;
        }

        public static string PoseName(HandPose p)
        {
            switch (p)
            {
                case HandPose.Point: return "☝ Chỉ – đang vẽ";
                case HandPose.Fist: return "✊ Nắm – nhấc bút";
                case HandPose.Open: return "🖐 Xoè – giữ để thi triển";
                case HandPose.Victory: return "✌ Hai ngón – giữ để xoá";
                case HandPose.Pinch: return "🤏 Chụm – click";
                default: return "Không rõ";
            }
        }
    }

    /// <summary>
    /// Bộ lọc One Euro (Casiez, Roussel, Vogel — CHI 2012): làm mượt mạnh khi tay đứng yên (khử rung),
    /// làm mượt ít khi tay di chuyển nhanh (giảm trễ). Dùng cho đầu ngón trỏ.
    /// </summary>
    public class OneEuroFilter2
    {
        public float minCutoff, beta, dCutoff;
        Vector2 _x, _dx;
        bool _init;

        public OneEuroFilter2(float minCutoff = 1.2f, float beta = 0.02f, float dCutoff = 1f)
        { this.minCutoff = minCutoff; this.beta = beta; this.dCutoff = dCutoff; }

        static float Alpha(float cutoff, float dt) { float tau = 1f / (2f * Mathf.PI * cutoff); return 1f / (1f + tau / dt); }

        public void Reset() => _init = false;

        public Vector2 Filter(Vector2 x, float dt)
        {
            if (!_init || dt <= 0f) { _init = true; _x = x; _dx = Vector2.zero; return x; }
            var dx = (x - _x) / dt;
            _dx = Vector2.Lerp(_dx, dx, Alpha(dCutoff, dt));
            float cutoff = minCutoff + beta * _dx.magnitude;
            _x = Vector2.Lerp(_x, x, Alpha(cutoff, dt));
            return _x;
        }
    }
}
