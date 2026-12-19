using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace RuneMathMage.UI
{
    /// <summary>Bảng màu chung của game.</summary>
    public static class Palette
    {
        public static readonly Color Bg = new Color(0.24f, 0.36f, 0.68f);
        public static readonly Color Panel = new Color(0.18f, 0.28f, 0.6f, 0.93f);
        public static readonly Color PanelLight = new Color(0.3f, 0.45f, 0.85f, 1f);
        public static readonly Color Accent = new Color(0.47f, 0.87f, 1f);
        public static readonly Color Gold = new Color(1f, 0.82f, 0.35f);
        public static readonly Color Danger = new Color(1f, 0.38f, 0.42f);
        public static readonly Color Good = new Color(0.45f, 0.95f, 0.55f);
        public static readonly Color Text = new Color(0.93f, 0.92f, 1f);
        public static readonly Color Muted = new Color(0.82f, 0.87f, 1f);
    }

    /// <summary>
    /// Tiện ích dựng UI bằng code (không cần prefab/scene). Sprite được sinh thủ tục
    /// nên project không phụ thuộc asset ngoài.
    /// </summary>
    public static class UIKit
    {
        static Font _font;
        public static Font Font => _font ? _font : (_font = LoadFont());

        static Font LoadFont()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            // Trình duyệt không có font hệ thống để mượn chữ có dấu → dùng font tiếng Việt đi kèm game
            // (Be Vietnam Pro, giấy phép OFL, Assets/Resources/Fonts). Bản Android/PC giữ font cũ để không lệch bố cục.
            var vn = Resources.Load<Font>("Fonts/BeVietnamPro-Regular");
            if (vn != null) return vn;
#endif
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        static readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite>();

        // ---------------- Sprite thủ tục ----------------
        public static Sprite Circle => GetSprite("circle", () => MakeCircle(128, 0f));
        public static Sprite Ring => GetSprite("ring", () => MakeCircle(256, 0.86f));
        public static Sprite Rounded => GetSprite("rounded", () => MakeRounded(64, 16));

        static Sprite GetSprite(string key, System.Func<Sprite> make)
        {
            if (!_sprites.TryGetValue(key, out var s) || s == null) _sprites[key] = s = make();
            return s;
        }

        static Sprite MakeCircle(int size, float innerRatio)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float r = size / 2f, inner = r * innerRatio;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                    float a = Mathf.Clamp01(r - d);
                    if (innerRatio > 0f) a = Mathf.Min(a, Mathf.Clamp01(d - inner));
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite MakeRounded(int size, int radius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                    float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    float a = Mathf.Clamp01(radius - d);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            // 9-slice để bo góc không bị méo khi giãn
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }

        // ---------------- RectTransform ----------------
        public static RectTransform Rect(GameObject go) => go.TryGetComponent<RectTransform>(out var rt) ? rt : go.AddComponent<RectTransform>();

        public static RectTransform Stretch(RectTransform rt, float left = 0, float right = 0, float top = 0, float bottom = 0)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom); rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        /// <summary>Đặt theo neo (anchor) + vị trí + kích thước.</summary>
        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static GameObject Node(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        // ---------------- Thành phần ----------------
        public static Image Image(Transform parent, string name, Color color, Sprite sprite = null)
        {
            var go = Node(name, parent);
            var img = go.AddComponent<Image>();
            img.color = color;
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = sprite.border != Vector4.zero ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            }
            return img;
        }

        public static Image Panel(Transform parent, string name, Color? color = null) =>
            Image(parent, name, color ?? Palette.Panel, Rounded);

        public static Text Label(Transform parent, string text, int size, Color? color = null,
            TextAnchor align = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Normal)
        {
            var go = Node("Text", parent);
            var t = go.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.color = color ?? Palette.Text;
            t.alignment = align;
            t.fontStyle = style;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.supportRichText = true;
            return t;
        }

        public static Button Button(Transform parent, string label, UnityAction onClick, Color? color = null, int fontSize = 30)
        {
            var img = Image(parent, "Button_" + label, color ?? Palette.PanelLight, Rounded);
            var btn = img.gameObject.AddComponent<Button>();
            var colors = btn.colors;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            colors.disabledColor = new Color(0.45f, 0.45f, 0.5f, 0.6f);
            btn.colors = colors;
            if (onClick != null) btn.onClick.AddListener(onClick);
            var t = Label(img.transform, label, fontSize, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(t.rectTransform, 8, 8, 4, 4);
            return btn;
        }

        public static void SetButtonText(Button b, string text) => b.GetComponentInChildren<Text>().text = text;

        /// <summary>
        /// Viền bo góc vẽ bằng một khung riêng (9-slice), độ dày tính theo pixel giao diện.
        /// Thay cho component Outline: Outline vẽ chồng thêm 4 bản sao của cả khung bằng màu viền, lộ qua nền
        /// bán trong suốt làm nền bị ám màu (khung xanh đen hoá nâu).
        /// </summary>
        public static Image Frame(Transform parent, Color color, float thickness = 2f, float outset = 0f)
        {
            var f = Image(parent, "Frame", color, UiIcons.RoundedFrame);
            Stretch(f.rectTransform, -outset, -outset, -outset, -outset);
            f.pixelsPerUnitMultiplier = 4f / Mathf.Max(0.5f, thickness); // khung gốc dày 4 px
            f.raycastTarget = false;
            return f;
        }

        public static InputField Input(Transform parent, string placeholder, int fontSize = 26,
            InputField.ContentType type = InputField.ContentType.Standard, int charLimit = 0)
        {
            var bg = Image(parent, "Input", new Color(0.1f, 0.17f, 0.4f, 1f), Rounded);
            var field = bg.gameObject.AddComponent<InputField>();

            var text = Label(bg.transform, "", fontSize, Palette.Text, TextAnchor.MiddleLeft);
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            Stretch(text.rectTransform, 14, 14, 4, 4);

            var ph = Label(bg.transform, placeholder, fontSize, Palette.Muted * new Color(1, 1, 1, 0.6f), TextAnchor.MiddleLeft, FontStyle.Italic);
            ph.horizontalOverflow = HorizontalWrapMode.Overflow;
            Stretch(ph.rectTransform, 14, 14, 4, 4);

            field.textComponent = text;
            field.placeholder = ph;
            field.contentType = type;
            field.characterLimit = charLimit;
            field.caretColor = Palette.Accent;
            field.selectionColor = new Color(0.47f, 0.87f, 1f, 0.35f);
            return field;
        }

        public static HorizontalLayoutGroup HRow(GameObject go, float spacing, bool expandWidth = true)
        {
            var h = go.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = true; h.childControlHeight = true;
            h.childForceExpandWidth = expandWidth; h.childForceExpandHeight = true;
            return h;
        }

        public static VerticalLayoutGroup VCol(GameObject go, float spacing, bool expandHeight = false)
        {
            var v = go.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = true; v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = expandHeight;
            return v;
        }

        public static LayoutElement Layout(Component c, float prefW = -1, float prefH = -1, float flexW = -1, float flexH = -1)
        {
            if (!c.TryGetComponent<LayoutElement>(out var le)) le = c.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = prefW; le.preferredHeight = prefH;
            le.flexibleWidth = flexW; le.flexibleHeight = flexH;
            return le;
        }

        public static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
        public static string Colorize(string s, Color c) => $"<color=#{Hex(c)}>{s}</color>";
    }
}
