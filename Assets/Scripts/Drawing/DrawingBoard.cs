using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RuneMathMage.Drawing
{
    /// <summary>
    /// Bảng phép thuật: người chơi vẽ bằng chuột/cảm ứng lên RawImage.
    /// Giữ song song 2 bộ đệm: ink[] (0..1, dùng cho AI) và pixels (màu, dùng hiển thị).
    /// </summary>
    [RequireComponent(typeof(RawImage))]
    public class DrawingBoard : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public int resolutionX = 256;
        public int resolutionY = 256;
        public float brushRadius = 9f;
        public Color32 background = new Color32(18, 14, 40, 255);
        public Color32 inkColor = new Color32(120, 230, 255, 255);

        public event Action StrokeEnded;
        /// <summary>Toạ độ chuẩn hoá (0..1, gốc trên-trái) — dùng để vẽ lại nét trong thế giới 3D.</summary>
        public event Action<Vector2> StrokeBegan;
        public event Action<Vector2> StrokeMoved;
        public event Action Cleared;
        public bool IsDrawing => _drawing;

        public bool Interactable { get; set; } = true;
        public bool IsEmpty { get; private set; } = true;
        public int StrokeCount { get; private set; }
        public int Width => resolutionX;
        public int Height => resolutionY;
        public float Aspect => (float)resolutionX / resolutionY;

        RawImage _image;
        Texture2D _tex;
        float[] _ink;
        Color32[] _pixels;
        bool _dirty;
        bool _drawing;
        Vector2 _last;

        /// <summary>Gọi sau khi đặt kích thước (mặc định tự gọi ở Start nếu chưa gọi).</summary>
        public void Init(int resX, int resY)
        {
            resolutionX = resX; resolutionY = resY;
            if (_tex != null) Destroy(_tex);
            _image = GetComponent<RawImage>();
            _tex = new Texture2D(resolutionX, resolutionY, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "DrawingBoardTex"
            };
            _ink = new float[resolutionX * resolutionY];
            _pixels = new Color32[resolutionX * resolutionY];
            _image.texture = _tex;
            Clear();
        }

        void OnDestroy()
        {
            if (_tex != null) Destroy(_tex);
        }

        void Start()
        {
            if (_tex == null) Init(resolutionX, resolutionY);
        }

        public void Clear()
        {
            if (_ink == null) return;
            Cleared?.Invoke();
            Array.Clear(_ink, 0, _ink.Length);
            for (int i = 0; i < _pixels.Length; i++) _pixels[i] = background;
            IsEmpty = true;
            StrokeCount = 0;
            _dirty = true;
        }

        /// <summary>
        /// Đổi màu nền và vẽ lại toàn bộ (giữ nguyên mực). Nền trong suốt dùng khi bảng đè lên hình webcam:
        /// đặt nền = màu mực với alpha 0 để mép nét hoà mượt vào hình camera.
        /// </summary>
        public void SetBackground(Color32 bg)
        {
            background = bg;
            if (_ink == null) return;
            for (int y = 0; y < resolutionY; y++)
                for (int x = 0; x < resolutionX; x++)
                    _pixels[(resolutionY - 1 - y) * resolutionX + x] = Color32.Lerp(background, inkColor, _ink[y * resolutionX + x]);
            _dirty = true;
        }

        /// <summary>Bản sao bộ đệm mực (hàng 0 ở trên) để đưa vào tiền xử lý.</summary>
        public float[] GetInk() => (float[])_ink.Clone();

        public void OnPointerDown(PointerEventData e)
        {
            if (TryToPixel(e, out var p)) BeginStrokePx(p);
        }

        public void OnDrag(PointerEventData e)
        {
            if (TryToPixel(e, out var p)) ContinueStrokePx(p);
        }

        public void OnPointerUp(PointerEventData e) => EndStroke();

        // ---------- API vẽ dùng chung cho chuột, cảm ứng và ĐIỀU KHIỂN BẰNG TAY ----------
        /// <summary>Đặt bút tại toạ độ chuẩn hoá (0..1, gốc trên-trái của bảng).</summary>
        public void BeginStroke(Vector2 uv) => BeginStrokePx(new Vector2(uv.x * resolutionX, uv.y * resolutionY));
        public void ContinueStroke(Vector2 uv) => ContinueStrokePx(new Vector2(uv.x * resolutionX, uv.y * resolutionY));

        void BeginStrokePx(Vector2 p)
        {
            if (!Interactable) return;
            _drawing = true;
            _last = p;
            Stamp(p);
            StrokeBegan?.Invoke(new Vector2(p.x / resolutionX, p.y / resolutionY));
        }

        void ContinueStrokePx(Vector2 p)
        {
            if (!_drawing || !Interactable) return;
            Line(_last, p);
            _last = p;
            StrokeMoved?.Invoke(new Vector2(p.x / resolutionX, p.y / resolutionY));
        }

        public void EndStroke()
        {
            if (!_drawing) return;
            _drawing = false;
            StrokeCount++;
            StrokeEnded?.Invoke();
        }

        bool TryToPixel(PointerEventData e, out Vector2 p)
        {
            var rt = (RectTransform)transform;
            p = default;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var local))
                return false;
            var r = rt.rect;
            float u = (local.x - r.xMin) / r.width;
            float v = (local.y - r.yMin) / r.height;
            // Toạ độ pixel với hàng 0 ở TRÊN
            p = new Vector2(u * resolutionX, (1f - v) * resolutionY);
            return true;
        }

        void Line(Vector2 a, Vector2 b)
        {
            float dist = Vector2.Distance(a, b);
            int steps = Mathf.Max(1, Mathf.CeilToInt(dist / (brushRadius * 0.35f)));
            for (int i = 1; i <= steps; i++) Stamp(Vector2.Lerp(a, b, (float)i / steps));
        }

        void Stamp(Vector2 c)
        {
            int r = Mathf.CeilToInt(brushRadius + 1);
            int cx = Mathf.RoundToInt(c.x), cy = Mathf.RoundToInt(c.y);
            for (int y = cy - r; y <= cy + r; y++)
            {
                if (y < 0 || y >= resolutionY) continue;
                for (int x = cx - r; x <= cx + r; x++)
                {
                    if (x < 0 || x >= resolutionX) continue;
                    float d = Vector2.Distance(new Vector2(x, y), c);
                    // Mép mềm 1.5px để nét mượt
                    float a = Mathf.Clamp01((brushRadius - d) / 1.5f + 0.5f);
                    if (a <= 0f) continue;
                    int i = y * resolutionX + x;
                    if (a <= _ink[i]) continue;
                    _ink[i] = a;
                    int ti = (resolutionY - 1 - y) * resolutionX + x; // texture: hàng 0 ở dưới
                    _pixels[ti] = Color32.Lerp(background, inkColor, a);
                }
            }
            IsEmpty = false;
            _dirty = true;
        }

        void LateUpdate()
        {
            if (!_dirty || _tex == null) return;
            _tex.SetPixels32(_pixels);
            _tex.Apply(false);
            _dirty = false;
        }
    }
}
