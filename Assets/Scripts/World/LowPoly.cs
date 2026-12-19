using System.Collections.Generic;
using UnityEngine;

namespace RuneMathMage.World
{
    /// <summary>
    /// Bộ dựng khối low-poly bằng code (không cần model ngoài): lăng trụ, nón, cầu thấp đa giác, tinh thể, vòng xuyến, đảo vách đá.
    /// Mọi khối đổ bóng phẳng (mỗi tam giác một pháp tuyến riêng) cho vẻ low-poly trau chuốt. Lưới dùng lại được thì lưu đệm.
    /// </summary>
    public static class LowPoly
    {
        static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>();

        /// <summary>Gom tam giác rồi tạo lưới đổ bóng phẳng (đỉnh tách riêng từng mặt).</summary>
        public class Builder
        {
            readonly List<Vector3> _v = new List<Vector3>();
            readonly List<List<int>> _sub = new List<List<int>>();
            public Builder(int submeshes = 1) { for (int i = 0; i < submeshes; i++) _sub.Add(new List<int>()); }

            public void Tri(Vector3 a, Vector3 b, Vector3 c, int sub = 0)
            {
                int i = _v.Count;
                _v.Add(a); _v.Add(b); _v.Add(c);
                _sub[sub].Add(i); _sub[sub].Add(i + 1); _sub[sub].Add(i + 2);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int sub = 0) { Tri(a, b, c, sub); Tri(a, c, d, sub); }

            public Mesh Build(string name)
            {
                var m = new Mesh { name = name, indexFormat = _v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                m.SetVertices(_v);
                m.subMeshCount = _sub.Count;
                for (int i = 0; i < _sub.Count; i++) m.SetTriangles(_sub[i], i);
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            }
        }

        static Mesh Cached(string key, System.Func<Mesh> make)
        {
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            m = make();
            Cache[key] = m;
            return m;
        }

        /// <summary>Lăng trụ n cạnh (đáy bán kính r0 ở y=0, đỉnh r1 ở y=1), có nắp; r1 = 0 thành hình chóp.</summary>
        public static Mesh Prism(int sides, float r0, float r1, bool caps = true, float startDeg = 0f) => Cached($"prism{sides}_{r0}_{r1}_{caps}_{startDeg}", () =>
        {
            var b = new Builder();
            float st = startDeg * Mathf.Deg2Rad;
            for (int i = 0; i < sides; i++)
            {
                float a0 = st + i * Mathf.PI * 2f / sides, a1 = st + (i + 1) * Mathf.PI * 2f / sides;
                var d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)); var d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                var p0 = d0 * r0; var p1 = d1 * r0; var q0 = d0 * r1 + Vector3.up; var q1 = d1 * r1 + Vector3.up;
                if (r1 > 0.0001f) b.Quad(p0, q0, q1, p1); else b.Tri(p0, Vector3.up, p1);
                if (caps)
                {
                    b.Tri(Vector3.zero, p0, p1);
                    if (r1 > 0.0001f) b.Tri(Vector3.up, q1, q0);
                }
            }
            return b.Build("Prism");
        });

        /// <summary>Hộp đơn vị: rộng 1 × sâu 1 (tâm ở gốc theo x, z), cao từ y=0 đến y=1.</summary>
        public static Mesh Box() => Prism(4, 0.70710678f, 0.70710678f, true, 45f);

        /// <summary>Chóp đáy vuông đơn vị (mái nhà): đáy 1 × 1 ở y=0, đỉnh ở y=1.</summary>
        public static Mesh Pyramid() => Prism(4, 0.70710678f, 0f, true, 45f);

        /// <summary>Cầu thấp đa giác (khối 20 mặt chia 1 lần, đỉnh xô lệch nhẹ cho tự nhiên) bán kính 0,5.</summary>
        public static Mesh Blob(int variant = 0) => Cached("blob" + variant, () =>
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var v = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            int[] f = { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                        3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            var mid = new Dictionary<long, int>();
            int Mid(int a, int c)
            {
                long key = a < c ? ((long)a << 32) | (uint)c : ((long)c << 32) | (uint)a;
                if (mid.TryGetValue(key, out int i)) return i;
                v.Add((v[a] + v[c]) * 0.5f);
                mid[key] = v.Count - 1;
                return v.Count - 1;
            }
            var tris = new List<int>();
            for (int i = 0; i < f.Length; i += 3)
            {
                int a = f[i], bb = f[i + 1], c = f[i + 2];
                int ab = Mid(a, bb), bc = Mid(bb, c), ca = Mid(c, a);
                tris.AddRange(new[] { a, ab, ca, bb, bc, ab, c, ca, bc, ab, bc, ca });
            }
            var rng = new System.Random(17 + variant);
            for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized * (0.5f * (1f + ((float)rng.NextDouble() - 0.5f) * 0.18f));
            var b = new Builder();
            for (int i = 0; i < tris.Count; i += 3) b.Tri(v[tris[i]], v[tris[i + 1]], v[tris[i + 2]]);
            return b.Build("Blob");
        });

        /// <summary>Tinh thể: song chóp 6 cạnh, thân dài (cao 1, gốc ở y=0).</summary>
        public static Mesh Crystal() => Cached("crystal", () =>
        {
            var b = new Builder();
            const int n = 6;
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                var p0 = new Vector3(Mathf.Cos(a0) * 0.22f, 0.25f, Mathf.Sin(a0) * 0.22f);
                var p1 = new Vector3(Mathf.Cos(a1) * 0.22f, 0.25f, Mathf.Sin(a1) * 0.22f);
                var q0 = p0 + Vector3.up * 0.45f; var q1 = p1 + Vector3.up * 0.45f;
                b.Tri(Vector3.zero, p0, p1);
                b.Quad(p0, q0, q1, p1);
                b.Tri(q0, Vector3.up, q1);
            }
            return b.Build("Crystal");
        });

        /// <summary>Vòng xuyến (vòng thiên cầu, vòng phép) bán kính R, dày r, nằm trong mặt phẳng XZ.</summary>
        public static Mesh Torus(float R, float r, int seg = 28, int tube = 6) => Cached($"torus{R}_{r}_{seg}", () =>
        {
            var b = new Builder();
            Vector3 P(int i, int j)
            {
                float u = i * Mathf.PI * 2f / seg, w = j * Mathf.PI * 2f / tube;
                var c = new Vector3(Mathf.Cos(u), 0f, Mathf.Sin(u));
                return c * (R + r * Mathf.Cos(w)) + Vector3.up * r * Mathf.Sin(w);
            }
            for (int i = 0; i < seg; i++)
                for (int j = 0; j < tube; j++)
                    b.Quad(P(i, j), P(i, j + 1), P(i + 1, j + 1), P(i + 1, j));
            return b.Build("Torus");
        });

        /// <summary>Bán cầu thấp đa giác (vòm), bán kính 1, đáy ở y=0.</summary>
        public static Mesh Dome(int seg = 10, int rings = 4) => Cached($"dome{seg}_{rings}", () =>
        {
            var b = new Builder();
            Vector3 P(int i, int j)
            {
                float u = i * Mathf.PI * 2f / seg, w = j * Mathf.PI * 0.5f / rings;
                return new Vector3(Mathf.Cos(u) * Mathf.Cos(w), Mathf.Sin(w), Mathf.Sin(u) * Mathf.Cos(w));
            }
            for (int i = 0; i < seg; i++)
                for (int j = 0; j < rings; j++)
                    b.Quad(P(i, j), P(i, j + 1), P(i + 1, j + 1), P(i + 1, j));
            return b.Build("Dome");
        });

        /// <summary>
        /// Đảo vách đá: mặt cỏ phẳng (submesh 0) theo đường viền cho trước, mép cỏ rủ xuống, thân đá (submesh 1) thu nhỏ dần
        /// xuống dưới thành chóp, mỗi tầng xô lệch ngẫu nhiên. outline: các điểm (x, z) quanh tâm (0,0), theo góc tăng dần (cos a, sin a).
        /// </summary>
        public static Mesh Island(IList<Vector2> outline, float depth, int seed)
        {
            var rng = new System.Random(seed);
            float J(float a) => ((float)rng.NextDouble() - 0.5f) * 2f * a;
            int n = outline.Count;
            var b = new Builder(2);
            var top = new Vector3[n];
            for (int i = 0; i < n; i++) top[i] = new Vector3(outline[i].x, 0f, outline[i].y);
            for (int i = 0; i < n; i++) b.Tri(Vector3.zero, top[(i + 1) % n], top[i], 0);
            // Mép cỏ rủ xuống
            var lip = new Vector3[n];
            for (int i = 0; i < n; i++) lip[i] = new Vector3(top[i].x * 1.02f, -0.7f + J(0.25f), top[i].z * 1.02f);
            for (int i = 0; i < n; i++) b.Quad(top[i], top[(i + 1) % n], lip[(i + 1) % n], lip[i], 0);
            // Thân vách đá: phần trên dựng gần thẳng đứng (như vách núi trong tranh), thu nhỏ dần thành chóp đá phía dưới
            var prev = lip;
            float[] ys = { -depth * 0.14f, -depth * 0.3f, -depth * 0.46f, -depth * 0.62f, -depth * 0.78f, -depth * 0.9f };
            float[] sc = { 0.99f, 0.96f, 0.9f, 0.76f, 0.56f, 0.32f };
            for (int k = 0; k < ys.Length; k++)
            {
                var ring = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    float s = sc[k] * (1f + J(0.08f));
                    ring[i] = new Vector3(top[i].x * s + J(0.45f), ys[k] + J(depth * 0.03f), top[i].z * s + J(0.45f));
                }
                for (int i = 0; i < n; i++) b.Quad(prev[i], prev[(i + 1) % n], ring[(i + 1) % n], ring[i], 1);
                prev = ring;
            }
            var tip = new Vector3(J(1f), -depth * 1.1f, J(1f));
            for (int i = 0; i < n; i++) b.Tri(prev[i], prev[(i + 1) % n], tip, 1);
            return b.Build("Island");
        }

        /// <summary>Mặt trên phẳng của đảo (để làm va chạm đi lại).</summary>
        public static Mesh IslandTop(IList<Vector2> outline)
        {
            var b = new Builder();
            int n = outline.Count;
            for (int i = 0; i < n; i++)
                b.Tri(Vector3.zero, new Vector3(outline[(i + 1) % n].x, 0f, outline[(i + 1) % n].y), new Vector3(outline[i].x, 0f, outline[i].y));
            return b.Build("IslandTop");
        }

        /// <summary>Tạo GameObject mang lưới + vật liệu.</summary>
        public static GameObject Obj(Transform parent, string name, Mesh mesh, Vector3 pos, Vector3 scale, Quaternion rot, params Material[] mats)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            // Vật liệu có ảnh chất liệu (cỏ, đá, đá lát): tính UV theo mét để ảnh phủ đều, không kéo giãn theo khối
            float tile = 0f;
            foreach (var mt in mats) if (mt != null && FairyTextures.WorldUV.TryGetValue(mt, out var tl)) { tile = tl; break; }
            if (tile > 0f) mesh = FairyTextures.BakeWorldUV(mesh, parent != null ? parent.TransformPoint(pos) : pos, (parent != null ? parent.rotation : Quaternion.identity) * rot, scale, tile);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            return go;
        }
    }
}
