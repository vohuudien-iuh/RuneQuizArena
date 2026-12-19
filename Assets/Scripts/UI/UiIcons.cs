using System;
using System.Collections.Generic;
using UnityEngine;

namespace RuneMathMage.UI
{
    /// <summary>
    /// Bộ icon phẳng một màu cho giao diện, vẽ bằng code từ hàm khoảng cách (SDF) nên mép mịn, không cần file ảnh.
    /// Màu trắng: tô màu bằng Image.color. Toạ độ thiết kế 96×96, gốc dưới-trái.
    /// </summary>
    public static class UiIcons
    {
        const int S = 96;
        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        public static Sprite Character => Get("character", p => Mathf.Min(Circle(p, 48, 67, 15), Mathf.Max(Circle(p, 48, 14, 30), 14 - p.y)));

        /// <summary>Hai người (phòng học / nhiều người chơi).</summary>
        public static Sprite Group => Get("group", p => Min(
            Circle(p, 34, 62, 12), Mathf.Max(Circle(p, 34, 18, 24), 18 - p.y),
            Circle(p, 64, 66, 13), Mathf.Max(Circle(p, 64, 20, 26), 20 - p.y)));

        public static Sprite Question => Get("question", p => Min(
            Mathf.Abs(Box(p, 48, 48, 24, 33, 7)) - 3.5f,
            Seg(p, 37, 62, 59, 62, 6), Seg(p, 37, 49, 59, 49, 6), Seg(p, 37, 36, 51, 36, 6)));

        public static Sprite Trophy => Get("trophy", p => Min(
            Box(p, 48, 71, 20, 9, 2), Mathf.Max(Circle(p, 48, 62, 20), p.y - 62),
            Mathf.Max(Mathf.Abs(Circle(p, 28, 68, 9)) - 3f, p.x - 28), Mathf.Max(Mathf.Abs(Circle(p, 68, 68, 9)) - 3f, 68 - p.x),
            Box(p, 48, 36, 4, 8, 0), Box(p, 48, 22, 17, 5, 3)));

        public static Sprite Book => Get("book", p => Mathf.Max(
            Mathf.Min(Box(p, 30, 48, 15, 27, 4), Box(p, 66, 48, 15, 27, 4)),
            -Min(Seg(p, 22, 60, 38, 60, 4), Seg(p, 22, 48, 38, 48, 4), Seg(p, 58, 60, 74, 60, 4), Seg(p, 58, 48, 74, 48, 4))));

        public static Sprite Gear => Get("gear", p =>
        {
            float d = Circle(p, 48, 48, 23);
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4f, c = Mathf.Cos(a), s = Mathf.Sin(a);
                var q = p - new Vector2(48, 48);
                var r = new Vector2(q.x * c + q.y * s, -q.x * s + q.y * c); // quay về trục của răng thứ k
                d = Mathf.Min(d, Box(r, 29, 0, 7, 6, 2));
            }
            return Mathf.Max(d, -Circle(p, 48, 48, 10));
        });

        public static Sprite Exit => Get("exit", p => Min(
            Mathf.Abs(Box(p, 34, 48, 16, 30, 4)) - 3.5f,
            Seg(p, 46, 48, 82, 48, 7), Seg(p, 70, 60, 82, 48, 7), Seg(p, 70, 36, 82, 48, 7)));

        public static Sprite Play => Get("play", p => Tri(p, new Vector2(36, 24), new Vector2(76, 48), new Vector2(36, 72)) - 4f);

        public static Sprite Hand => Get("hand", p => Min(
            Box(p, 48, 34, 18, 17, 8), Seg(p, 36, 46, 36, 72, 9), Seg(p, 46, 48, 46, 80, 9),
            Seg(p, 56, 48, 56, 77, 9), Seg(p, 65, 44, 65, 68, 8), Seg(p, 31, 32, 18, 52, 9)));

        /// <summary>Ngôi sao 5 cánh (sao đánh giá phòng boss).</summary>
        public static Sprite Star => Get("star", p => Star5(p, 48, 46, 42, 0.45f) - 1.5f);
        /// <summary>Vương miện (bảng xếp hạng).</summary>
        public static Sprite Crown => Get("crown", p => Min(Box(p, 48, 26, 32, 9, 3),
            Tri(p, new Vector2(16, 30), new Vector2(24, 72), new Vector2(42, 30)),
            Tri(p, new Vector2(34, 30), new Vector2(48, 80), new Vector2(62, 30)),
            Tri(p, new Vector2(54, 30), new Vector2(72, 72), new Vector2(80, 30)),
            Circle(p, 24, 74, 6), Circle(p, 48, 82, 6), Circle(p, 72, 74, 6)));
        /// <summary>Loa (âm lượng).</summary>
        public static Sprite Music => Get("music", p => Min(Circle(p, 30, 28, 12), Circle(p, 66, 22, 12),
            Seg(p, 40, 28, 40, 76, 7), Seg(p, 76, 22, 76, 70, 7), Seg(p, 40, 76, 76, 70, 11)));
        public static Sprite Speaker => Get("speaker", p => Min(Box(p, 24, 48, 10, 13, 3),
            Tri(p, new Vector2(26, 36), new Vector2(26, 60), new Vector2(52, 80)),
            Tri(p, new Vector2(26, 36), new Vector2(52, 80), new Vector2(52, 16)),
            Mathf.Max(Mathf.Abs(Circle(p, 52, 48, 18)) - 4f, 62 - p.x),
            Mathf.Max(Mathf.Abs(Circle(p, 52, 48, 32)) - 4f, 66 - p.x)));
        /// <summary>Bốn góc (toàn màn hình).</summary>
        public static Sprite Expand => Get("expand", p => Min(
            Seg(p, 18, 78, 40, 78, 10), Seg(p, 18, 78, 18, 56, 10), Seg(p, 78, 78, 56, 78, 10), Seg(p, 78, 78, 78, 56, 10),
            Seg(p, 18, 18, 40, 18, 10), Seg(p, 18, 18, 18, 40, 10), Seg(p, 78, 18, 56, 18, 10), Seg(p, 78, 18, 78, 40, 10)));
        /// <summary>Khối lập phương (chế độ AR).</summary>
        public static Sprite Cube => Get("cube", p => Min(
            Seg(p, 48, 84, 82, 66, 8), Seg(p, 82, 66, 82, 30, 8), Seg(p, 82, 30, 48, 12, 8), Seg(p, 48, 12, 14, 30, 8),
            Seg(p, 14, 30, 14, 66, 8), Seg(p, 14, 66, 48, 84, 8), Seg(p, 14, 66, 48, 48, 8), Seg(p, 82, 66, 48, 48, 8), Seg(p, 48, 48, 48, 12, 8)));
        /// <summary>Tia chớp (AI nhận diện).</summary>
        public static Sprite Bolt => Get("bolt", p => Min(
            Tri(p, new Vector2(54, 88), new Vector2(22, 42), new Vector2(50, 42)),
            Tri(p, new Vector2(42, 8), new Vector2(74, 54), new Vector2(46, 54)),
            Box(p, 48, 48, 14, 7, 1)));

        /// <summary>Dấu tích (đã chọn).</summary>
        public static Sprite Pencil => Get("pencil", p => Min(Seg(p, 34, 34, 72, 72, 15), Tri(p, new Vector2(14, 14), new Vector2(38, 22), new Vector2(22, 38)) - 1f,
            Seg(p, 70, 70, 80, 80, 15)));
        public static Sprite Upload => Get("upload", p => Min(Box(p, 48, 20, 32, 7, 3), Seg(p, 48, 34, 48, 62, 13),
            Tri(p, new Vector2(24, 56), new Vector2(72, 56), new Vector2(48, 84)) - 1f));
        public static Sprite Check => Get("check", p => Min(Seg(p, 20, 50, 40, 28, 13), Seg(p, 40, 28, 78, 70, 13)));
        /// <summary>Mũi tên phải / trái (Tiếp theo, Quay lại).</summary>
        public static Sprite ChevronRight => Get("chev_r", p => Min(Seg(p, 34, 18, 64, 48, 13), Seg(p, 64, 48, 34, 78, 13)));
        public static Sprite ChevronLeft => Get("chev_l", p => Min(Seg(p, 62, 18, 32, 48, 13), Seg(p, 32, 48, 62, 78, 13)));
        public static Sprite ChevronDown => Get("chev_d", p => Min(Seg(p, 20, 62, 48, 34, 13), Seg(p, 48, 34, 76, 62, 13)));

        /// <summary>Ổ khoá (nhân vật chưa mở).</summary>
        public static Sprite Lock => Get("lock", p => Min(Box(p, 48, 34, 26, 21, 6),
            Mathf.Max(Mathf.Abs(Circle(p, 48, 58, 15)) - 5f, 52 - p.y)));

        /// <summary>Khung viền bo góc (9-slice) để đánh dấu thẻ đang chọn.</summary>
        public static Sprite RoundedFrame
        {
            get
            {
                const string key = "frame";
                if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;
                const int size = 64, radius = 16; const float thick = 4f;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float cx = Mathf.Clamp(x + 0.5f, radius, size - radius), cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                        float a = Mathf.Clamp01(radius - d) * Mathf.Clamp01(d - (radius - thick));
                        px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                    }
                tex.SetPixels32(px);
                tex.Apply();
                var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                    SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
                Cache[key] = sprite;
                return sprite;
            }
        }

        // ---------------------------- Vẽ ----------------------------
        static Sprite Get(string key, Func<Vector2, float> sdf)
        {
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Icon_" + key };
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float a = Mathf.Clamp01(0.5f - sdf(new Vector2(x + 0.5f, y + 0.5f)));
                    px[y * S + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
            Cache[key] = sprite;
            return sprite;
        }

        /// <summary>Sao 5 cánh (Inigo Quilez sdStar5): tâm, bán kính ngoài r, tỉ lệ thon cánh rf.</summary>
        static float Star5(Vector2 p, float cx, float cy, float r, float rf)
        {
            p = new Vector2(p.x - cx, p.y - cy);
            var k1 = new Vector2(0.809016994375f, -0.587785252292f);
            var k2 = new Vector2(-k1.x, k1.y);
            p.x = Mathf.Abs(p.x);
            p -= 2f * Mathf.Max(Vector2.Dot(k1, p), 0f) * k1;
            p -= 2f * Mathf.Max(Vector2.Dot(k2, p), 0f) * k2;
            p.x = Mathf.Abs(p.x);
            p.y -= r;
            var ba = rf * new Vector2(-k1.y, k1.x) - new Vector2(0f, 1f);
            float h = Mathf.Clamp(Vector2.Dot(p, ba) / Vector2.Dot(ba, ba), 0f, r);
            return (p - ba * h).magnitude * Mathf.Sign(p.y * ba.x - p.x * ba.y);
        }

        static float Min(params float[] d)
        {
            float m = d[0];
            for (int i = 1; i < d.Length; i++) m = Mathf.Min(m, d[i]);
            return m;
        }

        static float Circle(Vector2 p, float cx, float cy, float r) => Vector2.Distance(p, new Vector2(cx, cy)) - r;

        /// <summary>Hình chữ nhật bo góc: tâm (cx, cy), nửa rộng hx, nửa cao hy, bán kính góc r.</summary>
        static float Box(Vector2 p, float cx, float cy, float hx, float hy, float r)
        {
            var q = new Vector2(Mathf.Abs(p.x - cx) - hx + r, Mathf.Abs(p.y - cy) - hy + r);
            return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
        }

        /// <summary>Đoạn thẳng có đầu tròn, độ dày w.</summary>
        static float Seg(Vector2 p, float ax, float ay, float bx, float by, float w)
        {
            var a = new Vector2(ax, ay); var ab = new Vector2(bx, by) - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t) - w * 0.5f;
        }

        /// <summary>Tam giác (đỉnh xếp ngược chiều kim đồng hồ): khoảng cách gần đúng, đủ cho khử răng cưa.</summary>
        static float Tri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            // Tự đổi thứ tự đỉnh nếu đang xếp theo chiều kim đồng hồ
            if ((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x) < 0f) (b, c) = (c, b);
            float Edge(Vector2 u, Vector2 v) { var e = v - u; var n = new Vector2(e.y, -e.x).normalized; return Vector2.Dot(p - u, n); }
            return Mathf.Max(Edge(a, b), Mathf.Max(Edge(b, c), Edge(c, a)));
        }
    }
}
