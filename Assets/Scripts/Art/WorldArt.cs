using System.Collections.Generic;
using RuneMathMage.AI;
using UnityEngine;

namespace RuneMathMage.Art
{
    /// <summary>Texture cho thế giới 2.5D: nền đá, tường gạch, pháp trận mặt đất, dung nham, hạt sáng.</summary>
    public static partial class ArtLibrary
    {
        // Pivot "chân" của sprite nhân vật (tính từ hệ số zoom của Painter): đặt đúng mặt đất
        public const float BossFootPivot = 0.077f;
        public const float BossTopV = 0.86f;   // đỉnh hình boss (v) để ước lượng chiều cao
        public const float MageFootPivot = 0.035f;

        static readonly Dictionary<Sprite, Sprite> SilhouetteCache = new Dictionary<Sprite, Sprite>();

        /// <summary>
        /// Bản sao trắng tinh của sprite (giữ alpha) — đặt chồng lên sprite gốc và chỉnh alpha để tạo hiệu ứng loé
        /// trắng/đỏ khi trúng đòn. (Không dùng shader GUI/Text vì SpriteRenderer truyền màu qua _RendererColor.)
        /// </summary>
        public static Sprite Silhouette(Sprite src)
        {
            if (src == null) return null;
            if (SilhouetteCache.TryGetValue(src, out var s) && s != null) return s;
            var tex = src.texture;
            Color32[] px;
            try { px = tex.GetPixels32(); }
            catch { return null; } // texture không đọc được (ảnh ngoài chưa bật Read/Write)
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, px[i].a);
            var t = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            t.SetPixels32(px);
            t.Apply(false, true);
            var r = src.rect;
            s = Sprite.Create(t, r, new Vector2(src.pivot.x / r.width, src.pivot.y / r.height), src.pixelsPerUnit);
            SilhouetteCache[src] = s;
            return s;
        }

        public static Sprite BossWorld(int index) =>
            GetSprite("boss_" + (index + 1), () => MakeBoss(index), new Vector2(0.5f, BossFootPivot), 100f);

        public static Sprite MageWorld() => GetSprite("mage", MakeMage, new Vector2(0.5f, MageFootPivot), 100f);

        public static Sprite RuneWorld(GlyphClass rune, Color color)
        {
            string key = "runew_" + rune.ToString().ToLowerInvariant() + "_" + ColorUtility.ToHtmlStringRGBA(color);
            return GetSprite(key, () => MakeRuneCircle(rune, color, 256), new Vector2(0.5f, 0.5f), 256f);
        }

        public static Sprite HexShieldWorld(Color color)
        {
            string key = "hexshield_" + ColorUtility.ToHtmlStringRGB(color);
            return GetSprite(key, () => MakeHexShield(color), new Vector2(0.5f, 0.5f), 384f);
        }

        public static Sprite SoftDot() => GetSprite("softdot", MakeSoftDot, new Vector2(0.5f, 0.5f), 64f);
        public static Sprite ArcaneCircle() => GetSprite("arcane", MakeArcaneCircle, new Vector2(0.5f, 0.5f), 512f);
        public static Sprite Bubble() => GetSprite("bubble", MakeBubble, new Vector2(0.5f, 0.5f), 256f);

        /// <summary>Bầu trời phía sau đấu trường (≈120 m rộng): sao, tinh vân, trăng theo từng khu.</summary>
        public static Sprite Sky(int index) => GetSprite("sky_" + index, () => MakeSky(index), new Vector2(0.5f, 0.5f), 4.2f);

        public static Texture2D StoneTiles() => Texture("stone_tiles", MakeStoneTiles);
        public static Texture2D Bricks() => Texture("bricks", MakeBricks);
        public static Texture2D Lava() => Texture("lava", MakeLava);

        // ---------------- Nhiễu giá trị lặp (tileable value noise), không phụ thuộc hàm native ----------------
        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 2147483647);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        static float ValueNoise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            int Wrap(int v) => ((v % period) + period) % period;
            float a = Hash(Wrap(x0), Wrap(y0), seed), b = Hash(Wrap(x0 + 1), Wrap(y0), seed);
            float c = Hash(Wrap(x0), Wrap(y0 + 1), seed), d = Hash(Wrap(x0 + 1), Wrap(y0 + 1), seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Fbm(float u, float v, int basePeriod, int seed, int octaves = 4)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            int period = basePeriod;
            for (int o = 0; o < octaves; o++)
            {
                sum += amp * ValueNoise(u * period, v * period, period, seed + o * 17);
                norm += amp; amp *= 0.5f; period *= 2;
            }
            return sum / norm;
        }

        static Texture2D Finish(Color[] px, int w, int h, string name, bool repeat)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true)
            {
                name = name,
                wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4
            };
            tex.SetPixels(px);
            tex.Apply(true, false); // giữ dữ liệu để Editor lưu được thành asset
            return tex;
        }

        // ---------------- Bầu trời ----------------
        static Texture2D MakeSky(int index)
        {
            const int W = 512, H = 256;
            Color top, horizon, neb, moon; Vector2 moonPos; float moonR;
            switch (index)
            {
                case 0: top = new Color(0.01f, 0.03f, 0.05f); horizon = new Color(0.05f, 0.22f, 0.24f); neb = new Color(0.2f, 0.8f, 0.7f); moon = new Color(0.8f, 1f, 0.95f); moonPos = new Vector2(0.78f, 0.72f); moonR = 0.07f; break;
                case 1: top = new Color(0.06f, 0.01f, 0.02f); horizon = new Color(0.45f, 0.1f, 0.04f); neb = new Color(1f, 0.4f, 0.1f); moon = new Color(1f, 0.55f, 0.25f); moonPos = new Vector2(0.22f, 0.7f); moonR = 0.09f; break;
                default: top = new Color(0.02f, 0.01f, 0.08f); horizon = new Color(0.25f, 0.12f, 0.45f); neb = new Color(0.65f, 0.35f, 1f); moon = new Color(0.85f, 0.75f, 1f); moonPos = new Vector2(0.76f, 0.74f); moonR = 0.14f; break;
            }
            var px = new Color[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (float)x / W, v = (float)y / H;
                    var c = Color.Lerp(horizon, top, Mathf.Pow(Mathf.Clamp01((v - 0.25f) / 0.75f), 0.7f));
                    // Tinh vân
                    float n = Fbm(u * 2f, v, 4, 90 + index * 7, 5);
                    float band = Mathf.Exp(-Mathf.Pow((v - 0.6f - Mathf.Sin(u * 6.28f) * 0.08f) / 0.18f, 2f));
                    c += neb * Mathf.Pow(n, 2.2f) * band * 0.55f;
                    // Sao
                    float h = Hash(x, y, 300 + index);
                    if (h > 0.9965f) { float b = (h - 0.9965f) / 0.0035f; c += Color.white * (0.5f + 0.5f * b) * Mathf.Clamp01((v - 0.3f) * 2f); }
                    // Trăng + quầng
                    var d = new Vector2((u - moonPos.x) * 2f, v - moonPos.y);
                    float dist = d.magnitude;
                    c += moon * Mathf.Exp(-Mathf.Max(0f, dist - moonR) / 0.05f) * 0.35f;
                    if (dist < moonR)
                    {
                        float crater = Fbm(u * 8f, v * 4f, 4, 11, 3);
                        var mc = Color.Lerp(moon * 0.75f, moon, crater);
                        float edge = Mathf.Clamp01((moonR - dist) / 0.006f);
                        c = Color.Lerp(c, mc, edge);
                    }
                    c.a = 1f;
                    px[y * W + x] = c;
                }
            return Finish(px, W, H, "sky_" + index, false);
        }

        // ---------------- Nền đá lát (lặp) ----------------
        static Texture2D MakeStoneTiles()
        {
            const int S = 256, tiles = 4;
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = (float)x / S, v = (float)y / S;
                    int tx = (int)(u * tiles), ty = (int)(v * tiles);
                    float fx = u * tiles - tx, fy = v * tiles - ty;
                    float edge = Mathf.Min(Mathf.Min(fx, 1 - fx), Mathf.Min(fy, 1 - fy));
                    float grout = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((edge - 0.02f) / 0.05f));
                    float tileTone = 0.75f + Hash(tx, ty, 3) * 0.35f;
                    float n = Fbm(u, v, 8, 11);
                    float crack = Mathf.Abs(Fbm(u, v, 4, 29) - 0.5f) < 0.012f ? 0.6f : 1f;
                    float val = (0.25f + n * 0.35f) * tileTone * crack;
                    val *= Mathf.Lerp(0.35f, 1f, grout);
                    px[y * S + x] = new Color(val, val * 0.97f, val * 1.05f, 1f);
                }
            return Finish(px, S, S, "stone_tiles", true);
        }

        // ---------------- Tường gạch (lặp) ----------------
        static Texture2D MakeBricks()
        {
            const int S = 256, rows = 8, cols = 4;
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = (float)x / S, v = (float)y / S;
                    int r = (int)(v * rows);
                    float shift = (r % 2) * 0.5f;
                    float cu = u * cols + shift;
                    int c = Mathf.FloorToInt(cu);
                    float fx = cu - c, fy = v * rows - r;
                    float edge = Mathf.Min(Mathf.Min(fx, 1 - fx) * 2f, Mathf.Min(fy, 1 - fy));
                    float mortar = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((edge - 0.04f) / 0.06f));
                    float tone = 0.7f + Hash(((c % cols) + cols) % cols, r, 5) * 0.4f;
                    float n = Fbm(u, v, 8, 41);
                    float val = (0.22f + n * 0.3f) * tone * Mathf.Lerp(0.3f, 1f, mortar);
                    px[y * S + x] = new Color(val, val * 0.95f, val * 1.08f, 1f);
                }
            return Finish(px, S, S, "bricks", true);
        }

        // ---------------- Dung nham (lặp) ----------------
        static Texture2D MakeLava()
        {
            const int S = 256;
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = (float)x / S, v = (float)y / S;
                    float n = Fbm(u, v, 4, 77, 5);
                    float veins = 1f - Mathf.Clamp01(Mathf.Abs(n - 0.5f) * 6f);
                    float heat = Mathf.Clamp01(0.25f + veins * 0.9f);
                    var c = Color.Lerp(new Color(0.35f, 0.04f, 0.02f), new Color(1f, 0.55f, 0.1f), heat);
                    c = Color.Lerp(c, new Color(1f, 0.95f, 0.6f), Mathf.Pow(veins, 6f));
                    c.a = 1f;
                    px[y * S + x] = c;
                }
            return Finish(px, S, S, "lava", true);
        }

        // ---------------- Hạt sáng mềm ----------------
        static Texture2D MakeSoftDot()
        {
            const int S = 64;
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(S / 2f, S / 2f)) / (S / 2f);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (0.6f + 0.4f * a);
                    px[y * S + x] = new Color(1f, 1f, 1f, a);
                }
            return Finish(px, S, S, "softdot", false);
        }

        // ---------------- Bong bóng khiên quanh pháp sư ----------------
        static Texture2D MakeBubble()
        {
            var p = new Painter(256, 256, 1.05f);
            p.Shade(v =>
            {
                float r = v.magnitude;
                if (r > 0.95f) return Color.clear;
                return new Color(1f, 1f, 1f, 0.05f + Mathf.Pow(r / 0.95f, 4f) * 0.5f);
            });
            var rim = p.Field(v => Sdf.Circle(v, Vector2.zero, 0.92f));
            p.Glow(rim, 0.04f, Color.white, 0.8f).Stroke(rim, 0.02f, Color.white);
            return p.ToTexture("bubble");
        }

        // ---------------- Pháp trận mặt đất (vẽ nằm ngang dưới đấu trường / dưới chân) ----------------
        static Texture2D MakeArcaneCircle()
        {
            var p = new Painter(512, 512, 1.04f);
            var w = Color.white;
            var dim = new Color(1f, 1f, 1f, 0.55f);

            var r1 = p.Field(v => Sdf.Circle(v, Vector2.zero, 0.95f));
            p.Glow(r1, 0.03f, w, 0.6f).Stroke(r1, 0.025f, w);
            var r2 = p.Field(v => Sdf.Circle(v, Vector2.zero, 0.86f));
            p.Stroke(r2, 0.01f, dim);
            var r3 = p.Field(v => Sdf.Circle(v, Vector2.zero, 0.55f));
            p.Glow(r3, 0.02f, w, 0.4f).Stroke(r3, 0.015f, w);
            var r4 = p.Field(v => Sdf.Circle(v, Vector2.zero, 0.18f));
            p.Stroke(r4, 0.012f, w);

            // Lục mang tinh (hai tam giác lồng nhau)
            var tri1 = new Vector2[4]; var tri2 = new Vector2[4];
            for (int i = 0; i < 4; i++)
            {
                float a1 = Mathf.PI / 2f + i * Mathf.PI * 2f / 3f;
                float a2 = -Mathf.PI / 2f + i * Mathf.PI * 2f / 3f;
                tri1[i] = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * 0.84f;
                tri2[i] = new Vector2(Mathf.Cos(a2), Mathf.Sin(a2)) * 0.84f;
            }
            var hex = p.Field(v => Mathf.Min(Sdf.Polyline(v, tri1, false), Sdf.Polyline(v, tri2, false)));
            p.Glow(hex, 0.02f, w, 0.5f).Stroke(hex, 0.014f, w);

            // Vành chữ cổ: các ký hiệu nhỏ quanh vòng ngoài (dùng lại hình ấn kí)
            var glyphs = new[] { GlyphClass.Triangle, GlyphClass.Lightning, GlyphClass.Spiral, GlyphClass.Square, GlyphClass.Circle, GlyphClass.Star, GlyphClass.Heart };
            var centers = new Vector2[14];
            var shapes = new System.Collections.Generic.List<Vector2>[14];
            for (int i = 0; i < 14; i++)
            {
                float a = i * Mathf.PI * 2f / 14f;
                centers[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.905f;
                shapes[i] = RuneShapes.Get(glyphs[i % glyphs.Length], 0.07f);
            }
            var ring = p.Field(v =>
            {
                float d = float.MaxValue;
                for (int i = 0; i < 14; i++)
                {
                    var local = v - centers[i];
                    if (local.sqrMagnitude > 0.01f) continue;
                    d = Mathf.Min(d, Sdf.Polyline(local, shapes[i], false));
                }
                return d;
            });
            p.Stroke(ring, 0.008f, w);

            // Tia nối
            var spokes = p.Field(v =>
            {
                float d = float.MaxValue;
                for (int i = 0; i < 6; i++)
                {
                    float a = i * Mathf.PI / 3f;
                    var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    d = Mathf.Min(d, Sdf.Segment(v, dir * 0.18f, dir * 0.55f));
                }
                return d;
            });
            p.Stroke(spokes, 0.008f, dim);
            return p.ToTexture("arcane");
        }
    }
}
