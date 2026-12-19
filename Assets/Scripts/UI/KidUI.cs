using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace RuneMathMage.UI
{
    /// <summary>
    /// Bộ giao diện "kẹo ngọt" cho thiếu nhi: nút bo tròn to, nền chuyển sắc, viền sáng, gờ đậm bên dưới tạo cảm giác nổi,
    /// chữ trắng viền đậm. Toàn bộ hình vẽ bằng code (không cần file ảnh), tô màu bằng Image.color.
    /// </summary>
    public static class KidUI
    {
        // Bảng màu tươi
        public static readonly Color Teal = new Color(0.16f, 0.72f, 0.64f);
        public static readonly Color Yellow = new Color(1f, 0.74f, 0.18f);
        public static readonly Color Blue = new Color(0.29f, 0.56f, 0.96f);
        public static readonly Color Purple = new Color(0.58f, 0.4f, 0.92f);
        public static readonly Color Pink = new Color(0.95f, 0.43f, 0.64f);
        public static readonly Color Green = new Color(0.3f, 0.78f, 0.35f);
        public static readonly Color Orange = new Color(1f, 0.52f, 0.25f);
        public static readonly Color Red = new Color(0.94f, 0.36f, 0.4f);
        public static readonly Color Gold = new Color(1f, 0.8f, 0.2f);
        public static readonly Color Ink = new Color(0.24f, 0.18f, 0.45f);        // chữ đậm trên nền kem
        public static readonly Color Cream = new Color(1f, 0.96f, 0.86f);
        public static readonly Color DeepPurple = new Color(0.25f, 0.2f, 0.58f);
        public static readonly Color[] Rainbow = { Teal, Yellow, Blue, Purple, Pink, Green, Orange, Red };

        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
        const int Tex = 128, Radius = 44;

        /// <summary>Khối bo góc có chuyển sắc trên sáng dưới tối + vệt bóng phía trên (9-slice).</summary>
        public static Sprite Candy => Make("candy", true);
        /// <summary>Khối bo góc phẳng (không chuyển sắc) cho gờ, bóng đổ, nền.</summary>
        public static Sprite Flat => Make("flat", false);

        static Sprite Make(string key, bool shaded)
        {
            if (Cache.TryGetValue(key, out var s) && s != null) return s;
            var tex = new Texture2D(Tex, Tex, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Kid_" + key };
            var px = new Color32[Tex * Tex];
            for (int y = 0; y < Tex; y++)
                for (int x = 0; x < Tex; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, Radius, Tex - Radius), cy = Mathf.Clamp(y + 0.5f, Radius, Tex - Radius);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    float a = Mathf.Clamp01(Radius - d + 0.5f);
                    float v = 1f;
                    if (shaded)
                    {
                        float t = 1f - (y + 0.5f) / Tex;           // 0 ở trên, 1 ở dưới
                        v = Mathf.Lerp(1f, 0.8f, t);
                        if (t < 0.42f) v = Mathf.Lerp(v, 1.25f, 0.35f * (1f - t / 0.42f)); // vệt bóng
                    }
                    byte g = (byte)(Mathf.Clamp01(v) * 255);
                    px[y * Tex + x] = new Color32(g, g, g, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, Tex, Tex), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(Radius + 2, Radius + 2, Radius + 2, Radius + 2));
            Cache[key] = s;
            return s;
        }

        /// <summary>Đuôi ruy băng: khối chữ nhật có khía chữ V ở mép trái (lật ngang cho đuôi phải).</summary>
        public static Sprite RibbonTail
        {
            get
            {
                if (Cache.TryGetValue("tail", out var s) && s != null) return s;
                const int n = 64;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Kid_tail" };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float notch = 22f * (1f - Mathf.Abs(y + 0.5f - n / 2f) / (n / 2f));
                        float a = Mathf.Clamp01(x + 0.5f - notch);
                        float shade = Mathf.Lerp(0.8f, 1f, (y + 0.5f) / n);
                        byte g = (byte)(shade * 255);
                        px[y * n + x] = new Color32(g, g, g, (byte)(a * 255));
                    }
                tex.SetPixels32(px);
                tex.Apply();
                s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
                Cache["tail"] = s;
                return s;
            }
        }

        /// <summary>Viền bo góc có độ dày tuỳ chỉnh (đơn vị giao diện).</summary>
        public static Image Stroke(Transform parent, Color color, float thickness, float outset = 0f)
        {
            var f = UIKit.Image(parent, "Stroke", color, UiIcons.RoundedFrame);
            UIKit.Stretch(f.rectTransform, -outset, -outset, -outset, -outset);
            f.pixelsPerUnitMultiplier = 4f / Mathf.Max(0.5f, thickness);
            f.raycastTarget = false;
            return f;
        }

        /// <summary>Bán kính góc mong muốn (đơn vị giao diện) → hệ số cho Image.pixelsPerUnitMultiplier.</summary>
        public static void Round(Image img, float radius)
        {
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = Radius / Mathf.Max(4f, radius);
        }

        public static Image Block(Transform parent, string name, Color color, float radius, bool shaded = false)
        {
            var img = UIKit.Image(parent, name, color, shaded ? Candy : Flat);
            Round(img, radius);
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Chữ trắng viền đậm kiểu game thiếu nhi.</summary>
        public static Text Title(Transform parent, string text, int size, Color? color = null, Color? outline = null, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var t = UIKit.Label(parent, text, size, color ?? Color.white, align, FontStyle.Bold);
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = outline ?? new Color(0.15f, 0.1f, 0.3f, 0.85f);
            o.effectDistance = new Vector2(2f, -2f);
            var sh = t.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.35f);
            sh.effectDistance = new Vector2(0f, -3f);
            return t;
        }

        public static Color Darker(Color c, float k = 0.62f) => new Color(c.r * k, c.g * k, c.b * k, c.a);
        public static Color Lighter(Color c, float k = 0.45f) => Color.Lerp(c, Color.white, k);

        /// <summary>
        /// Nút kẹo: gờ đậm (dưới) + thân chuyển sắc + viền sáng + chữ viền. Trả về đối tượng để đổi màu/chữ/trạng thái chọn.
        /// </summary>
        /// <summary>
        /// Thanh kéo kiểu kẹo: rãnh tối bo tròn, phần đã kéo tô màu, núm tròn trắng viền màu, ô % bên phải.
        /// Kéo hoặc chạm vào rãnh đều được. onChange nhận giá trị 0–1. Đặt chỗ bằng Rect (mặc định neo giữa).
        /// </summary>
        public static Slider Slider(Transform parent, float value, Color color, UnityAction<float> onChange, out Text percent, float width = 420f, float height = 66f)
        {
            var root = UIKit.Node("Slider", parent).GetComponent<RectTransform>();
            root.sizeDelta = new Vector2(width, height);

            var track = Block(root, "Track", new Color(0.16f, 0.12f, 0.36f, 0.35f), 16f);
            UIKit.Place(track.rectTransform, new Vector2(0f, 0.5f), new Vector2(18, 0), new Vector2(width - 160, 30), new Vector2(0f, 0.5f));
            track.raycastTarget = true;

            var fillArea = UIKit.Node("FillArea", track.transform).GetComponent<RectTransform>();
            UIKit.Stretch(fillArea, 0, 0, 0, 0);
            var fill = Block(fillArea, "Fill", color, 16f, true);
            fill.raycastTarget = false;
            var frt = fill.rectTransform; frt.anchorMin = new Vector2(0f, 0f); frt.anchorMax = new Vector2(0f, 1f); frt.offsetMin = frt.offsetMax = Vector2.zero;

            var handleArea = UIKit.Node("HandleArea", track.transform).GetComponent<RectTransform>();
            UIKit.Stretch(handleArea, 0, 0, 0, 0);
            var handle = UIKit.Image(handleArea, "Handle", Color.white, UIKit.Circle);
            var hrt = handle.rectTransform; hrt.sizeDelta = new Vector2(54, 0); hrt.anchorMin = new Vector2(0f, 0f); hrt.anchorMax = new Vector2(0f, 1f);
            hrt.offsetMin = new Vector2(-27, -12); hrt.offsetMax = new Vector2(27, 12);
            var ring = UIKit.Image(handle.transform, "Ring", Darker(color, 0.8f), UIKit.Ring);
            UIKit.Stretch(ring.rectTransform); ring.raycastTarget = false;
            handle.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.3f);

            var box = Block(root, "Value", Color.white, 18f);
            UIKit.Place(box.rectTransform, new Vector2(1f, 0.5f), new Vector2(0, 0), new Vector2(110, height - 6), new Vector2(1f, 0.5f));
            box.raycastTarget = false;
            var pct = UIKit.Label(box.transform, "", 28, Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIKit.Stretch(pct.rectTransform); pct.raycastTarget = false;
            percent = pct;

            var slider = track.gameObject.AddComponent<Slider>();
            slider.fillRect = frt;
            slider.handleRect = hrt;
            slider.targetGraphic = handle;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            slider.minValue = 0f; slider.maxValue = 1f;
            slider.SetValueWithoutNotify(Mathf.Clamp01(value));
            pct.text = Mathf.RoundToInt(slider.value * 100f) + "%";
            slider.onValueChanged.AddListener(v =>
            {
                pct.text = Mathf.RoundToInt(v * 100f) + "%";
                onChange?.Invoke(v);
            });
            return slider;
        }

        public static KidButton Button(Transform parent, string label, Color color, UnityAction onClick, int fontSize, float radius = 26f)
        {
            var root = UIKit.Node("Kid_" + label, parent).GetComponent<RectTransform>();
            var kb = new KidButton { Rect = root, Base = color };

            kb.Glow = Block(root, "Glow", Gold, radius + 10f);
            UIKit.Stretch(kb.Glow.rectTransform, -9, -9, -9, -13);
            kb.Glow.gameObject.SetActive(false);

            var drop = Block(root, "Drop", new Color(0.05f, 0.02f, 0.15f, 0.28f), radius + 2f);
            UIKit.Stretch(drop.rectTransform, -2, -2, 12, -16);

            kb.Lip = Block(root, "Lip", Darker(color), radius);
            UIKit.Stretch(kb.Lip.rectTransform, 0, 0, 7, -8);

            kb.Body = Block(root, "Body", color, radius, true);
            UIKit.Stretch(kb.Body.rectTransform);
            kb.Body.raycastTarget = true;
            kb.Btn = kb.Body.gameObject.AddComponent<Button>();
            var cols = kb.Btn.colors;
            cols.highlightedColor = new Color(1.08f, 1.08f, 1.08f); cols.pressedColor = new Color(0.85f, 0.85f, 0.85f);
            cols.disabledColor = new Color(0.55f, 0.55f, 0.6f, 0.7f);
            kb.Btn.colors = cols;
            if (onClick != null) kb.Btn.onClick.AddListener(onClick);

            // Vệt bóng sáng nửa trên (kiểu nút game mobile) + viền sáng trong + viền đậm ngoài
            kb.Shine = Block(kb.Body.transform, "Shine", new Color(1f, 1f, 1f, 0.22f), Mathf.Max(8f, radius - 8f));
            var sr = kb.Shine.rectTransform;
            sr.anchorMin = new Vector2(0f, 0.52f); sr.anchorMax = new Vector2(1f, 1f);
            sr.offsetMin = new Vector2(10f, 0f); sr.offsetMax = new Vector2(-10f, -6f);
            var rim = Stroke(kb.Body.transform, new Color(1f, 1f, 1f, 0.5f), 2f, -3f);
            rim.name = "Rim";
            kb.Edge = Stroke(kb.Body.transform, Darker(color, 0.5f), 3f);
            kb.Edge.name = "Edge";

            kb.Label = Title(kb.Body.transform, label, fontSize, Color.white, Darker(color, 0.45f));
            UIKit.Stretch(kb.Label.rectTransform, 12, 12, 4, 6);
            kb.Label.horizontalOverflow = HorizontalWrapMode.Wrap;
            kb.Label.verticalOverflow = VerticalWrapMode.Truncate;
            kb.Label.resizeTextForBestFit = true; kb.Label.resizeTextMinSize = 14; kb.Label.resizeTextMaxSize = fontSize;
            kb.Label.lineSpacing = 0.9f;

            kb.Check = UIKit.Image(root, "Check", Gold, UIKit.Circle);
            UIKit.Place(kb.Check.rectTransform, new Vector2(1f, 1f), new Vector2(10, 12), new Vector2(50, 50), new Vector2(1f, 1f));
            kb.Check.raycastTarget = false;
            var tick = UIKit.Image(kb.Check.transform, "Tick", new Color(0.35f, 0.2f, 0.02f), UiIcons.Check);
            UIKit.Stretch(tick.rectTransform, 9, 9, 9, 9);
            tick.raycastTarget = false;
            kb.Check.gameObject.SetActive(false);
            return kb;
        }
    }

    /// <summary>Công tắc bật/tắt kiểu kẹo: rãnh xanh lá (bật) hoặc xám (tắt), núm trắng trượt sang hai bên.</summary>
    public class KidToggle
    {
        public RectTransform Rect;
        public Button Btn;
        public Image Track, Knob;
        public Text Label;
        public bool On { get; private set; }
        static readonly Color OnCol = new Color(0.3f, 0.78f, 0.36f), OffCol = new Color(0.62f, 0.6f, 0.74f);

        public static KidToggle Create(Transform parent, UnityAction onClick)
        {
            var t = new KidToggle();
            t.Rect = UIKit.Node("Toggle", parent).GetComponent<RectTransform>();
            var lip = KidUI.Block(t.Rect, "Lip", Color.black, 34f);
            UIKit.Stretch(lip.rectTransform, 0, 0, 5, -5);
            t.Track = KidUI.Block(t.Rect, "Track", OnCol, 34f, true);
            UIKit.Stretch(t.Track.rectTransform);
            t.Track.raycastTarget = true;
            t.Btn = t.Track.gameObject.AddComponent<Button>();
            if (onClick != null) t.Btn.onClick.AddListener(onClick);
            KidUI.Stroke(t.Track.transform, new Color(1f, 1f, 1f, 0.45f), 2f, -3f);
            t.Label = KidUI.Title(t.Track.transform, "", 22);
            UIKit.Stretch(t.Label.rectTransform, 14, 14, 2, 4);
            t.Knob = UIKit.Image(t.Track.transform, "Knob", Color.white, UIKit.Circle);
            t.Knob.raycastTarget = false;
            t.Knob.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.3f);
            t._lip = lip;
            return t;
        }

        Image _lip;

        public void Set(bool on, string onText = "BẬT", string offText = "TẮT")
        {
            On = on;
            var c = on ? OnCol : OffCol;
            Track.color = c;
            _lip.color = KidUI.Darker(c);
            float h = Rect.rect.height > 1f ? Rect.rect.height : 64f;
            float k = h - 12f;
            var kr = Knob.rectTransform;
            kr.anchorMin = kr.anchorMax = new Vector2(on ? 1f : 0f, 0.5f);
            kr.pivot = new Vector2(on ? 1f : 0f, 0.5f);
            kr.sizeDelta = new Vector2(k, k);
            kr.anchoredPosition = new Vector2(on ? -6f : 6f, 0f);
            Label.text = on ? onText : offText;
            Label.alignment = on ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
            Label.GetComponent<Outline>().effectColor = KidUI.Darker(c, 0.45f);
        }
    }

    public class KidButton
    {
        public RectTransform Rect;
        public Button Btn;
        public Image Body, Lip, Glow, Check, Shine, Edge;
        public Text Label;
        public Color Base;
        public Image Art;   // nút dùng ảnh vẽ sẵn (GoldSkin) → không tô màu bằng code nữa

        public void SetColor(Color c)
        {
            Base = c;
            if (Art != null) return;
            Body.color = c;
            Lip.color = KidUI.Darker(c);
            if (Edge != null) Edge.color = KidUI.Darker(c, 0.5f);
            Label.GetComponent<Outline>().effectColor = KidUI.Darker(c, 0.45f);
        }

        /// <summary>Đang chọn: viền vàng phát sáng, dấu tích, phóng to nhẹ.</summary>
        public void SetSelected(bool on, bool showCheck = true)
        {
            Glow.gameObject.SetActive(on);
            Check.gameObject.SetActive(on && showCheck);
            Rect.localScale = Vector3.one * (on ? 1.04f : 1f);
            Check.transform.SetAsLastSibling();
        }

        public void Place(float x, float y, float w, float h) =>
            UIKit.Place(Rect, new Vector2(0f, 1f), new Vector2(x, y), new Vector2(w, h), new Vector2(0f, 1f));

        public bool Interactable
        {
            get => Btn.interactable;
            set { Btn.interactable = value; Label.color = value ? Color.white : new Color(1f, 1f, 1f, 0.55f); }
        }
    }

    /// <summary>
    /// Khoác ảnh nút vàng vẽ sẵn (Resources/UI/Btn*.png) lên một KidButton. Chữ có sẵn trong ảnh cho các nhãn quen
    /// (CHƠI NGAY, TIẾP THEO, QUAY LẠI, VÀO PHÒNG, TẠO PHÒNG); nhãn khác dùng nút vàng trơn kéo dãn 9 mảnh + chữ viết bằng code.
    /// Tự đổi ảnh khi code đổi Label.text (vd. "Đang tìm phòng…").
    /// </summary>
    public class GoldSkin : MonoBehaviour
    {
        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
        static readonly Color OutlineCol = new Color(0.45f, 0.22f, 0.02f, 0.95f);
        KidButton _kb;
        string _last;
        readonly List<GameObject> _extras = new List<GameObject>();

        /// <summary>Ảnh trong Resources/UI → Sprite (có viền 9 mảnh cho nút trơn); null nếu chưa có file.</summary>
        public static Sprite Load(string name, Vector4 border = default)
        {
            if (Cache.TryGetValue(name, out var sp)) return sp;
            var t = Resources.Load<Texture2D>("UI/" + name);
            sp = t == null ? null : Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            Cache[name] = sp;
            return sp;
        }

        static Sprite Blank => Load("BtnBlank", new Vector4(130, 100, 130, 100));

        /// <summary>Gắn vào nút; trả về false nếu thiếu ảnh (giữ nút vẽ bằng code).</summary>
        public static bool Apply(KidButton kb)
        {
            if (kb == null || Blank == null) return false;
            var g = kb.Rect.gameObject.AddComponent<GoldSkin>();
            g._kb = kb;
            foreach (Transform c in kb.Rect) if (c != kb.Body.transform) c.gameObject.SetActive(false);   // bóng, gờ, quầng
            foreach (Transform c in kb.Body.transform)
            {
                if (c.name == "Shine" || c.name == "Rim" || c.name == "Edge") c.gameObject.SetActive(false);
                else if (c != kb.Label.transform) g._extras.Add(c.gameObject);   // icon ▶ / khoá do code thêm
            }
            kb.Body.color = new Color(1f, 1f, 1f, 0f);   // vẫn nhận bấm, không vẽ
            kb.Art = UIKit.Image(kb.Body.transform, "Art", Color.white, Blank);
            kb.Art.transform.SetAsFirstSibling();
            UIKit.Stretch(kb.Art.rectTransform, -4, -4, -4, -4);
            kb.Art.raycastTarget = false;
            kb.Btn.targetGraphic = kb.Art;
            var cols = kb.Btn.colors;
            cols.highlightedColor = new Color(1.12f, 1.12f, 1.12f); cols.pressedColor = new Color(0.82f, 0.82f, 0.82f);
            cols.selectedColor = Color.white; cols.disabledColor = new Color(0.6f, 0.6f, 0.62f, 0.85f);
            kb.Btn.colors = cols;
            var o = kb.Label.GetComponent<Outline>();
            if (o != null) { o.effectColor = OutlineCol; o.effectDistance = new Vector2(2.5f, -2.5f); }
            g.Refresh();
            return true;
        }

        static string Key(string label)
        {
            var k = label.ToUpperInvariant().Replace("▶", "").Replace("›", "").Replace("+", "").Trim();
            return k switch
            {
                "CHƠI NGAY" => "BtnPlay",
                "TIẾP THEO" => "BtnNext",
                "QUAY LẠI" => "BtnBack",
                "VÀO PHÒNG" => "BtnJoin",
                "TẠO PHÒNG" or "TẠO PHÒNG MỚI" => "BtnCreate",
                _ => null,
            };
        }

        void LateUpdate() { if (_kb != null && _kb.Label.text != _last) Refresh(); }

        void Refresh()
        {
            _last = _kb.Label.text;
            var key = Key(_last);
            var sp = key != null ? Load(key) : null;
            bool baked = sp != null;
            var art = _kb.Art;
            if (baked) { art.sprite = sp; art.type = Image.Type.Simple; art.preserveAspect = true; }
            else
            {
                art.sprite = Blank; art.type = Image.Type.Sliced; art.preserveAspect = false;
                float h = Mathf.Max(1f, _kb.Rect.rect.height + 8f);
                art.pixelsPerUnitMultiplier = Blank.rect.height / h;   // viền giữ đúng tỉ lệ theo chiều cao nút
            }
            _kb.Label.enabled = !baked;
            foreach (var e in _extras) if (e != null) e.SetActive(!baked);
        }

        void OnRectTransformDimensionsChange() { if (_kb != null && _kb.Art != null && _kb.Label.enabled) Refresh(); }
    }
}
