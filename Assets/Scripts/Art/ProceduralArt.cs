using System;
using System.Collections.Generic;
using RuneMathMage.AI;
using UnityEngine;

namespace RuneMathMage.Art
{
    /// <summary>
    /// Bộ vẽ thủ tục dựa trên Signed Distance Field (SDF): mỗi hình được mô tả bằng hàm khoảng cách,
    /// sau đó tô (fill), viền (stroke) hoặc phát sáng (glow) lên bộ đệm RGBA.
    /// Toạ độ chuẩn hoá: x ∈ [-aspect, aspect], y ∈ [-1, 1], y hướng lên.
    /// </summary>
    public class Painter
    {
        public readonly int W, H;
        readonly Color[] _c;
        readonly float _aspect;
        readonly float _px;   // kích thước 1 pixel trong toạ độ chuẩn hoá
        readonly float _zoom; // > 1: chừa lề để phần phát sáng không bị cắt ở mép texture

        public Painter(int w, int h, float zoom = 1f)
        {
            W = w; H = h;
            _c = new Color[w * h];
            _aspect = (float)w / h;
            _zoom = zoom;
            _px = 2f * zoom / h;
        }

        public Vector2 Coord(int x, int y) =>
            new Vector2(((x + 0.5f) / W * 2f - 1f) * _aspect, (y + 0.5f) / H * 2f - 1f) * _zoom;

        public float[] Field(Func<Vector2, float> sdf)
        {
            var f = new float[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    f[y * W + x] = sdf(Coord(x, y));
            return f;
        }

        // Pha trộn "over"
        void Over(int i, Color col, float a)
        {
            if (a <= 0f) return;
            a = Mathf.Clamp01(a * col.a);
            var d = _c[i];
            float outA = a + d.a * (1f - a);
            if (outA <= 0f) return;
            _c[i] = new Color(
                (col.r * a + d.r * d.a * (1f - a)) / outA,
                (col.g * a + d.g * d.a * (1f - a)) / outA,
                (col.b * a + d.b * d.a * (1f - a)) / outA,
                outA);
        }

        // Pha trộn cộng (phát sáng)
        void Add(int i, Color col, float a)
        {
            if (a <= 0.001f) return;
            var d = _c[i];
            float k = a * col.a;
            _c[i] = new Color(
                Mathf.Min(1f, d.r * d.a + col.r * k),
                Mathf.Min(1f, d.g * d.a + col.g * k),
                Mathf.Min(1f, d.b * d.a + col.b * k),
                Mathf.Min(1f, d.a + k));
            // khử nhân alpha trở lại
            var e = _c[i];
            if (e.a > 0f) _c[i] = new Color(Mathf.Min(1f, e.r / e.a), Mathf.Min(1f, e.g / e.a), Mathf.Min(1f, e.b / e.a), e.a);
        }

        public Painter Fill(float[] f, Color col, float soft = 1.2f)
        {
            float aa = _px * soft;
            for (int i = 0; i < f.Length; i++) Over(i, col, Mathf.Clamp01(0.5f - f[i] / aa));
            return this;
        }

        /// <summary>Tô với màu biến thiên theo vị trí (gradient).</summary>
        public Painter Fill(float[] f, Func<Vector2, Color> shader, float soft = 1.2f)
        {
            float aa = _px * soft;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    float a = Mathf.Clamp01(0.5f - f[i] / aa);
                    if (a > 0f) Over(i, shader(Coord(x, y)), a);
                }
            return this;
        }

        /// <summary>
        /// Tô có đổ bóng nổi khối (bevel): pháp tuyến lấy từ gradient của SDF, càng gần mép càng nghiêng ra ngoài.
        /// Ánh sáng chiếu từ hướng <paramref name="light"/> → hình phẳng trông có khối 3D.
        /// </summary>
        public Painter FillShaded(float[] f, Func<Vector2, Color> baseColor, Color hi, Color lo, float bevel,
            float outline = 0.012f, Color? outlineColor = null, Vector2? light = null)
        {
            float aa = _px * 1.2f;
            var l2 = light ?? new Vector2(-0.55f, 0.75f);
            var L = new Vector3(l2.x, l2.y, 0.9f).normalized;
            float flat = L.z; // độ sáng của mặt phẳng hướng thẳng ra người xem
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    float d = f[i];
                    if (d > aa) continue;
                    int xl = Mathf.Max(0, x - 1), xr = Mathf.Min(W - 1, x + 1);
                    int yd = Mathf.Max(0, y - 1), yu = Mathf.Min(H - 1, y + 1);
                    var g = new Vector2(f[y * W + xr] - f[y * W + xl], f[yu * W + x] - f[yd * W + x]);
                    if (g.sqrMagnitude > 1e-12f) g.Normalize();
                    float h = Mathf.Clamp01(-d / bevel);
                    float tilt = 1f - h * h * (3f - 2f * h);
                    var n = new Vector3(g.x * tilt * 1.4f, g.y * tilt * 1.4f, 1f).normalized;
                    float k = Vector3.Dot(n, L) - flat;
                    var c = baseColor(Coord(x, y));
                    float a0 = c.a;
                    c = k > 0f ? Color.Lerp(c, hi, Mathf.Clamp01(k * 2.6f)) : Color.Lerp(c, lo, Mathf.Clamp01(-k * 1.8f));
                    c.a = a0;
                    Over(i, c, Mathf.Clamp01(0.5f - d / aa));
                }
            if (outline > 0f) Stroke(f, outline, outlineColor ?? new Color(0.04f, 0.02f, 0.08f, 1f));
            return this;
        }

        public Painter Stroke(float[] f, float width, Color col)
        {
            float aa = _px * 1.2f;
            for (int i = 0; i < f.Length; i++) Over(i, col, Mathf.Clamp01(0.5f - (Mathf.Abs(f[i]) - width * 0.5f) / aa));
            return this;
        }

        /// <summary>Phát sáng quanh đường biên (|d|) hoặc ra ngoài hình (outsideOnly).</summary>
        public Painter Glow(float[] f, float radius, Color col, float intensity = 1f, bool outsideOnly = false)
        {
            for (int i = 0; i < f.Length; i++)
            {
                float d = outsideOnly ? Mathf.Max(0f, f[i]) : Mathf.Abs(f[i]);
                Add(i, col, intensity * Mathf.Exp(-d / radius));
            }
            return this;
        }

        public Painter Shade(Func<Vector2, Color> shader, bool additive = false)
        {
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    var c = shader(Coord(x, y));
                    if (additive) Add(y * W + x, c, 1f); else Over(y * W + x, c, 1f);
                }
            return this;
        }

        /// <summary>Hoàn thiện bộ đệm: làm mờ dần alpha ở 6% sát mép để sprite không lộ khung chữ nhật.</summary>
        public Color[] Finish(bool fadeEdges)
        {
            if (!fadeEdges) return _c;
            float m = 0.06f;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W, v = (y + 0.5f) / H;
                    float e = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(e / m));
                    int i = y * W + x;
                    var c = _c[i]; c.a *= k; _c[i] = c;
                }
            return _c;
        }

        public Texture2D ToTexture(string name, bool fadeEdges = true)
        {
            Finish(fadeEdges);
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
            {
                name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            tex.SetPixels(_c);
            tex.Apply(false, false); // giữ readable để tạo silhouette loé sáng
            return tex;
        }
    }

    /// <summary>Thư viện hàm SDF cơ bản.</summary>
    public static class Sdf
    {
        public static float Circle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

        public static float Ellipse(Vector2 p, Vector2 c, Vector2 r)
        {
            var q = new Vector2((p.x - c.x) / r.x, (p.y - c.y) / r.y);
            float k = Mathf.Min(r.x, r.y);
            return (q.magnitude - 1f) * k; // xấp xỉ, đủ dùng cho hình nghệ thuật
        }

        public static float Box(Vector2 p, Vector2 c, Vector2 half, float round = 0f)
        {
            var d = new Vector2(Mathf.Abs(p.x - c.x) - half.x + round, Mathf.Abs(p.y - c.y) - half.y + round);
            var o = new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f));
            return o.magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f) - round;
        }

        public static float Segment(Vector2 p, Vector2 a, Vector2 b)
        {
            var pa = p - a; var ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * h).magnitude;
        }

        public static float Polyline(Vector2 p, IList<Vector2> pts, bool closed)
        {
            float d = float.MaxValue;
            int n = pts.Count;
            for (int i = 0; i < n - 1; i++) d = Mathf.Min(d, Segment(p, pts[i], pts[i + 1]));
            if (closed && n > 2) d = Mathf.Min(d, Segment(p, pts[n - 1], pts[0]));
            return d;
        }

        /// <summary>SDF có dấu của đa giác (Inigo Quilez).</summary>
        public static float Polygon(Vector2 p, IList<Vector2> v)
        {
            float d = Vector2.Dot(p - v[0], p - v[0]);
            float s = 1f;
            for (int i = 0, j = v.Count - 1; i < v.Count; j = i, i++)
            {
                var e = v[j] - v[i];
                var w = p - v[i];
                var b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Vector2.Dot(e, e));
                d = Mathf.Min(d, Vector2.Dot(b, b));
                bool c1 = p.y >= v[i].y, c2 = p.y < v[j].y, c3 = e.x * w.y > e.y * w.x;
                if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) s *= -1f;
            }
            return s * Mathf.Sqrt(d);
        }

        public static float Union(float a, float b) => Mathf.Min(a, b);

        public static float SmoothUnion(float a, float b, float k)
        {
            float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
            return Mathf.Lerp(b, a, h) - k * h * (1f - h);
        }

        public static float Subtract(float a, float b) => Mathf.Max(a, -b);

        /// <summary>Khoảng cách tới cạnh ô lục giác (lưới tổ ong). Trả về ~0 trên cạnh.</summary>
        public static float HexEdge(Vector2 p, float cell)
        {
            p /= cell;
            var s = new Vector2(1f, 1.7320508f);
            var hc1 = new Vector2(Mathf.Floor(p.x / s.x) + 0.5f, Mathf.Floor(p.y / s.y) + 0.5f);
            var hc2 = new Vector2(Mathf.Floor((p.x - 0.5f) / s.x) + 0.5f, Mathf.Floor((p.y - 0.866f) / s.y) + 0.5f);
            var h1 = p - Vector2.Scale(hc1, s);
            var h2 = p - Vector2.Scale(hc2 + new Vector2(0.5f, 0.5f), s);
            var q = h1.sqrMagnitude < h2.sqrMagnitude ? h1 : h2;
            q = new Vector2(Mathf.Abs(q.x), Mathf.Abs(q.y));
            float hex = Mathf.Max(Vector2.Dot(q, new Vector2(0.5f, 0.8660254f)), q.x);
            return (0.5f - hex) * cell;
        }
    }

    /// <summary>Hình dạng nét chuẩn của 7 ấn kí — dùng để vẽ icon và làm "mẫu gợi ý" cho người chơi.</summary>
    public static class RuneShapes
    {
        public static List<Vector2> Get(GlyphClass g, float s = 1f)
        {
            var pts = new List<Vector2>();
            switch (g)
            {
                case GlyphClass.Triangle:
                    pts.Add(new Vector2(0f, 0.6f)); pts.Add(new Vector2(0.55f, -0.38f)); pts.Add(new Vector2(-0.55f, -0.38f)); pts.Add(new Vector2(0f, 0.6f));
                    break;
                case GlyphClass.Lightning:
                    pts.Add(new Vector2(0.2f, 0.65f)); pts.Add(new Vector2(-0.28f, 0.02f)); pts.Add(new Vector2(0.12f, 0.02f)); pts.Add(new Vector2(-0.2f, -0.65f));
                    break;
                case GlyphClass.Spiral:
                    for (int i = 0; i <= 140; i++)
                    {
                        float t = i / 140f * Mathf.PI * 2f * 2.6f;
                        float r = 0.04f + 0.56f * (i / 140f);
                        pts.Add(new Vector2(Mathf.Cos(t) * r, Mathf.Sin(t) * r));
                    }
                    break;
                case GlyphClass.Square:
                    pts.Add(new Vector2(-0.45f, 0.45f)); pts.Add(new Vector2(0.45f, 0.45f)); pts.Add(new Vector2(0.45f, -0.45f));
                    pts.Add(new Vector2(-0.45f, -0.45f)); pts.Add(new Vector2(-0.45f, 0.45f));
                    break;
                case GlyphClass.Circle:
                    for (int i = 0; i <= 72; i++)
                    {
                        float t = i / 72f * Mathf.PI * 2f;
                        pts.Add(new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * 0.5f);
                    }
                    break;
                case GlyphClass.Star:
                    for (int i = 0; i <= 10; i++)
                    {
                        float t = Mathf.PI / 2f + i * Mathf.PI / 5f;
                        float r = i % 2 == 0 ? 0.62f : 0.25f;
                        pts.Add(new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * r);
                    }
                    break;
                case GlyphClass.Heart:
                    for (int i = 0; i <= 80; i++)
                    {
                        float t = i / 80f * Mathf.PI * 2f;
                        float x = 16f * Mathf.Pow(Mathf.Sin(t), 3);
                        float y = 13f * Mathf.Cos(t) - 5f * Mathf.Cos(2 * t) - 2f * Mathf.Cos(3 * t) - Mathf.Cos(4 * t);
                        pts.Add(new Vector2(x, y + 2f) / 30f);
                    }
                    break;
            }
            for (int i = 0; i < pts.Count; i++) pts[i] *= s;
            return pts;
        }
    }

    /// <summary>
    /// Kho hình ảnh. Ưu tiên ảnh thật đặt ở Assets/Resources/Art/&lt;key&gt;.png (để nhóm thay art sau),
    /// nếu không có sẽ sinh bằng code. Kết quả được cache.
    /// </summary>
    public static partial class ArtLibrary
    {
        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, Texture2D> TexCache = new Dictionary<string, Texture2D>();

        /// <summary>Texture theo key: ưu tiên Resources/Art/&lt;key&gt;.png, nếu không có thì sinh bằng code.</summary>
        public static Texture2D Texture(string key, Func<Texture2D> generate)
        {
            if (TexCache.TryGetValue(key, out var t) && t != null) return t;
            t = Resources.Load<Texture2D>("Art/" + key);
            if (t == null) t = generate();
            TexCache[key] = t;
            return t;
        }

        /// <summary>Sprite cho UI (tâm ở giữa).</summary>
        public static Sprite Get(string key, Func<Texture2D> generate) => GetSprite(key, generate, new Vector2(0.5f, 0.5f), 100f);

        public static Sprite GetSprite(string key, Func<Texture2D> generate, Vector2 pivot, float ppu)
        {
            string ck = $"{key}@{pivot.x:0.00},{pivot.y:0.00},{ppu}";
            if (Cache.TryGetValue(ck, out var s) && s != null) return s;
            var tex = Texture(key, generate);
            s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, ppu);
            s.name = key;
            Cache[ck] = s;
            return s;
        }

        // ---------------- Vòng ấn kí (như ảnh tham khảo: vòng tròn phát sáng + biểu tượng) ----------------
        public static Sprite RuneCircle(GlyphClass rune, Color color) =>
            // Khoá lưu gồm cả màu: cùng một ấn có thể được vẽ trắng (sảnh, hướng dẫn) và có màu (thanh phép trong trận)
            Get("rune_" + rune.ToString().ToLowerInvariant() + "_" + ColorUtility.ToHtmlStringRGBA(color), () => MakeRuneCircle(rune, color, 256));

        static Texture2D MakeRuneCircle(GlyphClass rune, Color color, int size)
        {
            var p = new Painter(size, size, 1.12f);
            var white = Color.Lerp(color, Color.white, 0.6f);

            // Tinh vân màu phía sau
            p.Shade(v =>
            {
                float r = v.magnitude;
                float a = Mathf.Clamp01(1f - r / 0.95f);
                return new Color(color.r * 0.5f, color.g * 0.5f, color.b * 0.5f, a * a * 0.85f);
            });

            var outer = p.Field(v => Sdf.Circle(v, Vector2.zero, 0.86f));
            p.Glow(outer, 0.05f, color, 0.8f).Stroke(outer, 0.035f, white);

            var inner = p.Field(v => Sdf.Circle(v, Vector2.zero, 0.74f));
            p.Stroke(inner, 0.012f, new Color(color.r, color.g, color.b, 0.8f));

            // Vạch chia như mặt đồng hồ phép thuật
            var ticks = p.Field(v =>
            {
                float d = float.MaxValue;
                for (int i = 0; i < 16; i++)
                {
                    float a = i * Mathf.PI / 8f;
                    var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    float len = i % 4 == 0 ? 0.62f : 0.68f;
                    d = Mathf.Min(d, Sdf.Segment(v, dir * len, dir * 0.74f));
                }
                return d;
            });
            p.Stroke(ticks, 0.012f, new Color(color.r, color.g, color.b, 0.75f));

            var pts = RuneShapes.Get(rune, 0.95f);
            var sym = p.Field(v => Sdf.Polyline(v, pts, false));
            p.Glow(sym, 0.07f, color, 0.9f).Stroke(sym, 0.085f, color).Stroke(sym, 0.035f, white);
            return p.ToTexture("rune_" + rune);
        }

        // ---------------- Đấu trường ----------------
        public static Sprite Arena(int theme) => Get("arena_" + theme, () => MakeArena(theme));

        static readonly Color[][] ArenaThemes =
        {
            new[] { new Color(0.02f, 0.06f, 0.07f), new Color(0.07f, 0.2f, 0.2f), new Color(0.3f, 1f, 0.8f) },  // Boss 1: hầm ngục xanh ngọc
            new[] { new Color(0.12f, 0.02f, 0.05f), new Color(0.4f, 0.1f, 0.12f), new Color(1f, 0.55f, 0.15f) }, // Boss 2: đấu trường dung nham
            new[] { new Color(0.01f, 0.02f, 0.1f), new Color(0.05f, 0.12f, 0.35f), new Color(0.35f, 0.7f, 1f) }, // Trùm: bầu trời khiên lục giác
            new[] { new Color(0.16f, 0.27f, 0.6f), new Color(0.34f, 0.5f, 0.9f), new Color(1f, 0.92f, 0.6f) }, // Menu (sáng, thân thiện học sinh)
        };

        static Texture2D MakeArena(int theme)
        {
            var t = ArenaThemes[Mathf.Clamp(theme, 0, ArenaThemes.Length - 1)];
            Color top = t[0], bottom = t[1], glow = t[2];
            var p = new Painter(640, 360);
            float aspect = 640f / 360f;

            // Nền: gradient + quầng sáng phía sau boss
            p.Shade(v =>
            {
                float k = Mathf.InverseLerp(1f, -1f, v.y);
                var c = Color.Lerp(top, bottom, k * k);
                float halo = Mathf.Exp(-((v - new Vector2(0f, 0.25f)).magnitude) / 0.45f) * 0.35f;
                c += glow * halo;
                c.a = 1f;
                return c;
            });

            // Cột đá hai bên
            for (int side = -1; side <= 1; side += 2)
            {
                for (int k = 0; k < 2; k++)
                {
                    float x = side * (aspect - 0.25f - k * 0.55f);
                    float w = 0.16f - k * 0.04f;
                    var col = p.Field(v => Sdf.Box(v, new Vector2(x, 0.1f - k * 0.1f), new Vector2(w, 1.05f), 0.02f));
                    var stone = Color.Lerp(top, Color.black, 0.3f + k * -0.15f);
                    p.Fill(col, v => Color.Lerp(stone, stone + glow * 0.12f, Mathf.InverseLerp(-1f, 1f, v.y)));
                    p.Glow(col, 0.015f, glow, 0.25f, true);
                }
            }

            // Theme 2: lưới lục giác trên trời
            if (theme == 2)
            {
                p.Shade(v =>
                {
                    if (v.y < -0.1f) return Color.clear;
                    float e = Mathf.Abs(Sdf.HexEdge(v + new Vector2(0f, 0.3f), 0.32f));
                    float a = Mathf.Exp(-e / 0.012f) * 0.55f * Mathf.InverseLerp(-0.1f, 0.9f, v.y);
                    return new Color(glow.r, glow.g, glow.b, a);
                }, true);
            }

            // Sàn: các vòng ellipse phát sáng (pháp trận dưới chân)
            var floor = p.Field(v => Sdf.Ellipse(v, new Vector2(0f, -0.72f), new Vector2(1.5f, 0.32f)));
            p.Fill(floor, v => Color.Lerp(bottom * 0.7f, bottom * 1.1f, Mathf.InverseLerp(-1f, -0.4f, v.y)));
            for (int i = 0; i < 4; i++)
            {
                float s = 1f - i * 0.22f;
                var ring = p.Field(v => Sdf.Ellipse(v, new Vector2(0f, -0.72f), new Vector2(1.35f * s, 0.27f * s)));
                p.Glow(ring, 0.01f, glow, 0.55f - i * 0.08f).Stroke(ring, 0.008f, Color.Lerp(glow, Color.white, 0.4f));
            }

            // Lava (theme 1) chảy về phía người xem
            if (theme == 1)
            {
                foreach (float x in new[] { -0.9f, 0.85f })
                {
                    var lava = p.Field(v => Sdf.Polygon(v, new[]
                    {
                        new Vector2(x - 0.06f, -0.85f), new Vector2(x + 0.06f, -0.85f),
                        new Vector2(x * 1.25f + 0.18f, -1.05f), new Vector2(x * 1.25f - 0.18f, -1.05f)
                    }));
                    p.Glow(lava, 0.03f, glow, 0.8f, true).Fill(lava, new Color(1f, 0.6f, 0.2f));
                }
            }

            // Vignette
            p.Shade(v =>
            {
                float r = new Vector2(v.x / aspect, v.y).magnitude;
                return new Color(0f, 0f, 0f, Mathf.Clamp01((r - 0.6f) * 0.9f));
            });
            return p.ToTexture("arena_" + theme, false);
        }

        // ---------------- Khiên năng lượng lục giác ----------------
        public static Sprite HexShield(Color color) =>
            Get("hexshield_" + ColorUtility.ToHtmlStringRGB(color), () => MakeHexShield(color));

        static Texture2D MakeHexShield(Color color)
        {
            var p = new Painter(384, 384, 1.08f);
            var white = Color.Lerp(color, Color.white, 0.5f);
            p.Shade(v =>
            {
                float r = v.magnitude;
                if (r > 0.95f) return Color.clear;
                float fres = Mathf.Pow(r / 0.95f, 3f); // mép sáng hơn tâm (hiệu ứng Fresnel)
                float e = Mathf.Abs(Sdf.HexEdge(v, 0.2f));
                float line = Mathf.Exp(-e / 0.01f);
                float a = 0.08f + fres * 0.35f + line * (0.25f + fres * 0.5f);
                return new Color(color.r, color.g, color.b, Mathf.Clamp01(a));
            });
            var rim = p.Field(v => Sdf.Circle(v, Vector2.zero, 0.94f));
            p.Glow(rim, 0.03f, color, 0.9f).Stroke(rim, 0.012f, white);
            return p.ToTexture("hexshield");
        }


        // ---------------- Boss ----------------
        public static Sprite Boss(int index) => Get("boss_" + (index + 1), () => MakeBoss(index));

        static Texture2D MakeBoss(int index)
        {
            switch (index)
            {
                case 0: return MakeSlime();
                case 1: return MakeGolem();
                default: return MakeDragon();
            }
        }

    }
}
