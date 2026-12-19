using System.Collections.Generic;
using RuneMathMage.Art;
using UnityEngine;

namespace RuneMathMage.World
{
    /// <summary>
    /// Bản đồ thử nghiệm "Vùng đất thần tiên" (chọn trong Cài đặt, không thay hầm ngục), dựng HOÀN TOÀN bằng khối low-poly tự sinh.
    /// Thế giới là nhiều đảo vách đá ở các độ cao khác nhau nổi trên biển mây, nối nhau bằng cầu đá, bậc thang và đường cong:
    ///   quảng trường xuất phát (tiền cảnh: tinh thể lớn, bục sách phép) → cổng dịch chuyển → cầu đá → đảo đường cong (nhà phép)
    ///   → bậc thang → cầu đá → đảo có quảng trường nhỏ → bậc thang lên → đảo đấu trường (mỗi boss một kiểu) → cổng → ...
    ///   → đấu trường cuối là sân học viện, phía sau là lâu đài học viện phép thuật trên đảo cao.
    /// Cảnh quan: cây low-poly nhiều dáng, bụi hoa, hồ, đèn phép, tinh thể phát sáng, thác nước từ mép đảo, đảo bay, núi xa.
    /// Tông màu xanh ngọc – xanh dương – tím phép thuật, ánh sáng dịu.
    /// Vẫn giữ khung tuyến tính dọc +Z (spawn, arenas, PathAt...) để trận đấu, rương buff, cổng, pháp sư tự đi chạy như hầm ngục.
    /// Tường vô hình dọc đường (layer Ignore Raycast, camera bỏ qua) giữ pháp sư không rơi khỏi đảo.
    /// </summary>
    public static partial class FairyBuilder
    {
        public const string PrefKey = "rmm_map";
        /// <summary>Game chỉ còn một bản đồ: 2 = Đảo bay. (Hầm ngục / học viện đã bỏ khỏi game, không chọn được nữa;
        /// lựa chọn cũ lưu trong máy bị bỏ qua.)</summary>
        public static int MapIndex
        {
            get => 2;
            set { }
        }

        /// <summary>Đang chọn một bản đồ ngoài trời (học viện hoặc đảo bay) – dùng chung camera, ánh sáng, cách đi.</summary>
        public static bool Selected
        {
            get => MapIndex >= 1;
            set => MapIndex = value ? 1 : 0;
        }

        public static readonly Color FogColor = new Color(0.66f, 0.76f, 1f);
        public static readonly Color AmbientColor = new Color(0.6f, 0.62f, 0.82f);
        public const int WallLayer = 2; // Ignore Raycast: va chạm nhân vật nhưng camera bỏ qua

        const float PathHalf = 2.4f, StartR = 9f;

        enum SegType { Flat, Stairs, Bridge }

        struct Seg { public float z0, z1, y0, y1, amp; public SegType type; }

        static readonly List<Seg> _segs = new List<Seg>();
        static readonly List<(float x, float z, float r, float y)> _circles = new List<(float, float, float, float)>();
        static System.Random _rng;
        static List<(GameObject go, float z)> _occluders;
        static bool _kit; // có bộ model Blender (FairyKit) → dùng model chi tiết thay cho khối thô

        static Material _grass, _grassDark, _rock, _rockDark, _paving, _pavingEdge, _stone, _stoneDark, _wall, _roofPurple, _roofBlue,
            _wood, _trunk, _gold, _water, _waterfall, _cloud, _leafA, _leafB, _leafC, _leafMagic, _glowWarm, _glowPurple, _glowCyan, _banner, _book, _seaOfClouds;
        static Material[] _flowerMats;

        static float R(float a, float b) => a + (float)_rng.NextDouble() * (b - a);
        static bool Chance(float p) => _rng.NextDouble() < p;

        // ===================== Đường đi =====================
        static int SegAt(float z)
        {
            for (int i = 0; i < _segs.Count; i++) if (z <= _segs[i].z1) return i;
            return _segs.Count - 1;
        }

        /// <summary>Độ lệch ngang của tâm đường: chỉ uốn trên các đảo đường cong, thẳng ở cầu, bậc thang, quảng trường.</summary>
        public static float PathX(float z)
        {
            if (_segs.Count == 0) return 0f;
            var s = _segs[SegAt(z)];
            if (s.type != SegType.Flat || Mathf.Abs(s.amp) < 0.01f) return 0f;
            return s.amp * Mathf.Sin(Mathf.Clamp01((z - s.z0) / (s.z1 - s.z0)) * Mathf.PI);
        }

        /// <summary>Độ cao mặt đường: phẳng trên đảo và cầu, dốc đều trên bậc thang.</summary>
        public static float PathY(float z)
        {
            if (_segs.Count == 0) return 0f;
            var s = _segs[SegAt(z)];
            if (s.type != SegType.Stairs) return s.y0;
            return Mathf.Lerp(s.y0, s.y1, Mathf.Clamp01((z - s.z0) / (s.z1 - s.z0)));
        }

        public static Vector3 PathAt(float z) => new Vector3(PathX(z), PathY(z), z);

        static void AddSeg(SegType t, float z0, float z1, float y0, float y1, float amp = 0f) =>
            _segs.Add(new Seg { type = t, z0 = z0, z1 = z1, y0 = y0, y1 = y1, amp = amp });

        static Material M(Color c, float smooth = 0.12f, Color? emission = null)
        {
            var m = WorldKit.Lit(c, smoothness: smooth, emission: emission);
            m.enableInstancing = true;
            Matte(m);
            return m;
        }

        /// <summary>Vật liệu có ảnh chất liệu, UV theo mét (tile = số mét mỗi ô ảnh).</summary>
        static Material T(Texture2D tex, float tile, float smooth)
        {
            var m = WorldKit.Lit(Color.white, tex, Vector2.one, smoothness: smooth);
            m.enableInstancing = true;
            FairyTextures.WorldUV[m] = tile;
            Matte(m);
            return m;
        }

        /// <summary>Bỏ phản chiếu môi trường (lớp bóng xám làm vật liệu trông như nhựa), giữ bề mặt mờ như tranh vẽ.</summary>
        static void Matte(Material m)
        {
            m.SetFloat("_EnvironmentReflections", 0f);
            m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            if (m.GetFloat("_Smoothness") < 0.5f)
            {
                m.SetFloat("_SpecularHighlights", 0f);
                m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            }
        }

        /// <summary>
        /// Ánh sáng môi trường 3 tầng: trời xanh từ trên, tím nhạt ngang tầm, xanh lá dội từ dưới — bóng không bị xám chết như ánh sáng một màu.
        /// </summary>
        public static void ApplyAmbient()
        {
            var sky = new Color(0.62f, 0.7f, 0.95f);
            var equator = new Color(0.66f, 0.62f, 0.8f);
            var ground = new Color(0.55f, 0.6f, 0.62f);
            var sh = new UnityEngine.Rendering.SphericalHarmonicsL2();
            sh.AddAmbientLight(equator);
            sh.AddDirectionalLight(Vector3.up, (sky - equator) * 1.2f, 1f);
            sh.AddDirectionalLight(Vector3.down, (ground - equator) * 0.8f, 1f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Custom;
            RenderSettings.ambientProbe = sh;
        }

        static void MakeMaterials()
        {
            FairyTextures.WorldUV.Clear();
            _grass = T(FairyTextures.Grass, 6f, 0.05f);
            _grassDark = M(new Color(0.26f, 0.6f, 0.44f));
            _rock = T(FairyTextures.Rock, 10f, 0.05f);
            _rockDark = M(new Color(0.4f, 0.37f, 0.6f));
            _paving = T(FairyTextures.Paving, 3.2f, 0.08f);
            _pavingEdge = M(new Color(0.55f, 0.5f, 0.68f), 0.2f);
            _stone = T(FairyTextures.Stone, 2.4f, 0.06f);
            _stoneDark = M(new Color(0.6f, 0.55f, 0.72f), 0.06f);
            _wall = T(FairyTextures.Plaster, 4f, 0.04f);
            _roofPurple = M(new Color(0.4f, 0.27f, 0.78f), 0.12f);
            _roofBlue = M(new Color(0.22f, 0.32f, 0.8f), 0.12f);
            _wood = M(new Color(0.62f, 0.44f, 0.3f));
            _trunk = M(new Color(0.48f, 0.33f, 0.26f));
            _gold = M(new Color(0.98f, 0.78f, 0.36f), 0.55f, new Color(0.25f, 0.17f, 0.02f));
            _water = M(new Color(0.3f, 0.7f, 1f), 0.92f, new Color(0.05f, 0.2f, 0.42f));
            _waterfall = M(new Color(0.75f, 0.92f, 1f), 0.6f, new Color(0.3f, 0.5f, 0.75f));
            _cloud = M(new Color(0.96f, 0.97f, 1f), 0f, new Color(0.42f, 0.44f, 0.52f));
            _seaOfClouds = M(new Color(0.72f, 0.78f, 0.98f), 0f, new Color(0.12f, 0.14f, 0.26f));
            _leafA = M(new Color(0.3f, 0.68f, 0.44f));
            _leafB = M(new Color(0.44f, 0.78f, 0.4f));
            _leafC = M(new Color(0.22f, 0.56f, 0.5f));
            _leafMagic = M(new Color(0.6f, 0.44f, 0.94f), 0.2f, new Color(0.12f, 0.05f, 0.25f));
            _glowWarm = M(new Color(1f, 0.82f, 0.45f), 0.3f, new Color(0.9f, 0.6f, 0.18f));
            _glowPurple = M(new Color(0.62f, 0.36f, 1f), 0.8f, new Color(0.42f, 0.16f, 0.95f));
            _glowCyan = M(new Color(0.3f, 0.82f, 1f), 0.8f, new Color(0.08f, 0.55f, 0.9f));
            _banner = M(new Color(0.34f, 0.3f, 0.78f), 0.2f);
            _book = M(new Color(0.98f, 0.94f, 0.82f), 0.1f, new Color(0.2f, 0.18f, 0.1f));
            _flowerMats = new[]
            {
                M(new Color(1f, 0.56f, 0.8f)), M(Color.white), M(new Color(0.78f, 0.6f, 1f)), M(new Color(1f, 0.86f, 0.4f)), M(new Color(0.55f, 0.8f, 1f)),
            };
        }

        static void SetupKit()
        {
            FairyKit.Reset();
            _kit = FairyKit.Available;
            if (!_kit) return;
            foreach (var (n, m) in new (string, Material)[] {
                ("Stone", _stone), ("StoneDark", _stoneDark), ("Wall", _wall), ("Timber", _wood), ("RoofPurple", _roofPurple), ("RoofBlue", _roofBlue),
                ("Gold", _gold), ("GlowWarm", _glowWarm), ("GlowPurple", _glowPurple), ("GlowCyan", _glowCyan), ("Leaf", _leafA), ("LeafLight", _leafB),
                ("LeafMagic", _leafMagic), ("Trunk", _trunk), ("Grass", _grass), ("Rock", _rock), ("Banner", _banner), ("Water", _water), ("Glass", _water) })
                FairyKit.SetMaterial(n, m);
        }

        /// <summary>Đổi một vật liệu trong model vừa đặt (vd cờ theo màu boss, tinh thể xanh thay tím).</summary>
        static void Swap(GameObject go, Material from, Material to)
        {
            if (go == null) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var ms = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < ms.Length; i++) if (ms[i] == from) { ms[i] = to; changed = true; }
                if (changed) r.sharedMaterials = ms;
            }
        }

        static void AddCol(GameObject go, Vector3 center, Vector3 size)
        {
            if (go == null) return;
            var c = go.AddComponent<BoxCollider>(); c.center = center; c.size = size;
        }

        // ===================== Khối cơ bản =====================
        static GameObject Prism(Transform p, string name, int sides, Vector3 pos, float radius, float height, Material mat, float topScale = 1f, float yaw = 0f) =>
            LowPoly.Obj(p, name, LowPoly.Prism(sides, 1f, topScale), pos, new Vector3(radius, height, radius), Quaternion.Euler(0, yaw, 0), mat);

        /// <summary>Hộp có TÂM ở pos, kích thước size (theo trục sau khi xoay rot).</summary>
        static GameObject Box(Transform p, string name, Vector3 pos, Vector3 size, Material mat, Quaternion? rot = null)
        {
            var q = rot ?? Quaternion.identity;
            return LowPoly.Obj(p, name, LowPoly.Box(), pos - q * Vector3.up * size.y * 0.5f, size, q, mat);
        }

        static GameObject Blob(Transform p, string name, Vector3 pos, Vector3 size, Material mat) =>
            LowPoly.Obj(p, name, LowPoly.Blob(_rng.Next(4)), pos, size, Quaternion.Euler(0, R(0f, 360f), 0), mat);

        static void Bound(Transform root, Vector3 pos, Vector3 size, Quaternion? rot = null)
        {
            var go = new GameObject("Bound");
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos;
            if (rot.HasValue) go.transform.localRotation = rot.Value;
            go.layer = WallLayer;
            go.AddComponent<BoxCollider>().size = size;
        }

        static void SolidBox(Transform root, Vector3 center, Vector3 size, Quaternion? rot = null)
        {
            var go = new GameObject("Col");
            go.transform.SetParent(root, false);
            go.transform.localPosition = center;
            if (rot.HasValue) go.transform.localRotation = rot.Value;
            go.AddComponent<BoxCollider>().size = size;
        }

        // ===================== Đảo =====================
        /// <summary>Đảo vách đá với đường viền tròn méo (rx, rz), mặt trên ở độ cao center.y, có va chạm mặt trên.</summary>
        static Transform IslandAt(Transform root, Vector3 center, float rx, float rz, float depth, int pts = 22)
        {
            var outline = new List<Vector2>();
            for (int i = 0; i < pts; i++)
            {
                float a = i * Mathf.PI * 2f / pts;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                // dạng "tròn vuông" phủ kín đường đi hơn hình elip, thêm méo ngẫu nhiên cho tự nhiên
                float sx = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.7f), sz = Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 0.7f);
                float k = 1f + R(-0.06f, 0.08f);
                outline.Add(new Vector2(sx * rx * k, sz * rz * k));
            }
            var go = LowPoly.Obj(root, "Island", LowPoly.Island(outline, depth, _rng.Next()), center, Vector3.one, Quaternion.identity, _grass, _rock);
            var top = new GameObject("IslandTop");
            top.transform.SetParent(go.transform, false);
            top.AddComponent<MeshCollider>().sharedMesh = LowPoly.IslandTop(outline);
            return go.transform;
        }

        /// <summary>Thác nước đổ từ mép đảo xuống (dải nước sáng + hơi nước dưới chân + vũng nước trên mép).</summary>
        static void Waterfall(Transform root, Vector3 lip, Vector3 outward, float height)
        {
            var rot = Quaternion.LookRotation(outward);
            Box(root, "Waterfall", lip + outward * 0.45f - Vector3.up * (height * 0.5f - 0.15f), new Vector3(2.6f, height, 0.35f), _waterfall, rot);
            WorldKit.Particles("FallMist", root, lip + outward * 0.8f - Vector3.up * height, new ParticleSpec
            { color = Color.white, rate = 26, lifetime = 1.6f, speed = 1.4f, size = 1.1f, shape = ParticleSystemShapeType.Box, boxSize = new Vector3(3f, 1f, 1f) });
            Prism(root, "FallPool", 10, lip - outward * 1.4f + Vector3.up * 0.02f, 1.6f, 0.06f, _water);
        }

        // ===================== Đường đi trên đảo =====================
        static void PathIsland(Transform root, float z0, float z1, float y, float amp, int k)
        {
            // Đảo phủ cả khúc cua, dư thêm để đặt nhà; xê dịch về phía khúc cua
            float cx = amp * 0.5f;
            float rx = Mathf.Abs(amp) * 0.5f + PathHalf + 9f, rz = (z1 - z0) * 0.5f + 2.5f;
            IslandAt(root, new Vector3(cx, y, (z0 + z1) * 0.5f), rx, rz, R(16f, 22f));
            Paving(root, z0 + 0.2f, z1 - 0.2f, y);
            float sign = Mathf.Sign(amp);
            // Nhà phép thuật phía trong khúc cua (còn chỗ rộng); đèn dọc đường; cây, bụi hoa; tinh thể; thác nước ở mép
            float hz = (z0 + z1) * 0.5f + R(-2f, 2f);
            var housePos = new Vector3(PathX(hz) - sign * (PathHalf + 7f), y, hz);
            MagicHouse(root, housePos, sign > 0 ? -90f : 90f, k % 2 == 0); // mặt trước (−Z cục bộ) quay ra đường
            for (float z = z0 + 2f; z < z1; z += 5f)
            {
                float side = ((int)((z - z0) / 5f) % 2 == 0) ? 1f : -1f;
                MagicLamp(root, new Vector3(PathX(z) + side * (PathHalf + 0.8f), y, z), k % 3 == 2);
            }
            for (int t = 0; t < 10; t++)
            {
                float z = R(z0, z1), side = Chance(0.5f) ? 1f : -1f;
                var p = new Vector3(PathX(z) + side * R(PathHalf + 2.5f, PathHalf + 8f), y, z);
                if (Mathf.Abs(p.x - cx) > rx - 2f) continue;
                if ((p - housePos).magnitude < 4.5f) continue;
                if (Chance(0.55f)) Tree(root, p, R(0.85f, 1.25f)); else FlowerBush(root, p);
            }
            Crystals(root, new Vector3(PathX(z1 - 2f) + sign * (PathHalf + 2.2f), y, z1 - 2f), 0.8f, Chance(0.5f));
            if (Chance(0.75f))
                Waterfall(root, new Vector3(cx + sign * rx * 0.97f, y, (z0 + z1) * 0.5f + R(-3f, 3f)), new Vector3(sign, 0f, 0f), R(14f, 20f));
        }

        /// <summary>Dải đường lát đá (giữa sáng, viền đậm) bám theo tâm đường cong.</summary>
        static void Paving(Transform root, float z0, float z1, float y)
        {
            Ribbon(root, "Paving", z0, z1, y + 0.04f, -PathHalf, PathHalf, _paving);
            Ribbon(root, "PavingEdgeL", z0, z1, y + 0.06f, -PathHalf - 0.35f, -PathHalf, _pavingEdge);
            Ribbon(root, "PavingEdgeR", z0, z1, y + 0.06f, PathHalf, PathHalf + 0.35f, _pavingEdge);
        }

        static void Ribbon(Transform root, string name, float z0, float z1, float y, float a, float b, Material mat)
        {
            var v = new List<Vector3>(); var tri = new List<int>();
            int prev = -1;
            for (float z = z0; z <= z1 + 0.01f; z += 0.5f)
            {
                bool inCircle = false;
                foreach (var c in _circles) if (new Vector2(PathX(z) - c.x, z - c.z).magnitude < c.r - 0.4f) inCircle = true;
                if (inCircle) { prev = -1; continue; }
                float x = PathX(z), dx = (PathX(z + 0.25f) - PathX(z - 0.25f)) / 0.5f;
                var side = new Vector3(1f, 0f, -dx).normalized;
                var c0 = new Vector3(x, y, z);
                int i = v.Count;
                v.Add(c0 + side * a); v.Add(c0 + side * b);
                if (prev >= 0) { tri.Add(prev); tri.Add(i); tri.Add(prev + 1); tri.Add(prev + 1); tri.Add(i); tri.Add(i + 1); }
                prev = i;
            }
            if (v.Count < 4) return;
            var mesh = new Mesh { name = name };
            mesh.SetVertices(v); mesh.SetTriangles(tri, 0);
            if (FairyTextures.WorldUV.TryGetValue(mat, out var tile))
            {
                var uv = new List<Vector2>(v.Count);
                foreach (var p in v) uv.Add(new Vector2(p.x, p.z) / tile);
                mesh.SetUVs(0, uv);
            }
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        /// <summary>Tường vô hình hai bên đường (bỏ qua bên trong quảng trường/đấu trường) + vòng tường quanh các vòng tròn, chừa lối vào/ra.</summary>
        static void PathWalls(Transform root, float z0, float z1)
        {
            const float step = 1.2f;
            for (float z = z0; z < z1; z += step)
            {
                float zm = z + step * 0.5f;
                bool inside = false;
                foreach (var c in _circles) if (new Vector2(PathX(zm) - c.x, zm - c.z).magnitude < c.r + 0.3f) inside = true;
                if (inside) continue;
                var p0 = PathAt(z); var p1 = PathAt(z + step);
                var dir = p1 - p0; dir.y = 0f;
                var side = new Vector3(dir.z, 0f, -dir.x).normalized;
                var rot = Quaternion.LookRotation(dir.normalized);
                var mid = (p0 + p1) * 0.5f;
                foreach (var s in new[] { -1f, 1f })
                    Bound(root, mid + side * s * (PathHalf + 0.55f) + Vector3.up * 1.5f, new Vector3(0.3f, 4f, dir.magnitude + 0.4f), rot);
            }
            foreach (var c in _circles)
            {
                int n = Mathf.CeilToInt(2f * Mathf.PI * c.r / 1.2f);
                for (int i = 0; i < n; i++)
                {
                    float a = (i + 0.5f) * Mathf.PI * 2f / n;
                    var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    var p = new Vector3(c.x, c.y, c.z) + dir * (c.r + 0.3f);
                    if (Mathf.Abs(p.x - PathX(p.z)) < PathHalf + 0.6f && Mathf.Abs(dir.z) > 0.5f) continue; // lối đường đi vào/ra
                    Bound(root, p + Vector3.up * 1.5f, new Vector3(1.3f, 4f, 0.3f), Quaternion.LookRotation(dir));
                }
            }
        }

        // ===================== Cầu, bậc thang, quảng trường =====================
        /// <summary>Cầu đá vòm: mặt cầu ngang mặt đường, vòm cong bên dưới, lan can trụ đá + tay vịn, đèn tinh thể ở hai đầu.</summary>
        static void StoneBridge(Transform root, float z0, float z1, float y)
        {
            float len = z1 - z0, mid = (z0 + z1) * 0.5f, w = PathHalf * 2f + 0.8f;
            Box(root, "BridgeDeck", new Vector3(0f, y - 0.25f, mid), new Vector3(w, 0.5f, len + 1f), _stone);
            SolidBox(root, new Vector3(0f, y - 0.25f, mid), new Vector3(w, 0.5f, len + 1f));
            Box(root, "BridgeTop", new Vector3(0f, y + 0.02f, mid), new Vector3(PathHalf * 2f, 0.04f, len + 1f), _paving);
            const int n = 9;
            float half = len * 0.5f + 0.5f, archH = Mathf.Min(3.5f, len * 0.35f);
            for (int i = 0; i < n; i++)
            {
                float a0 = Mathf.PI * i / n, a1 = Mathf.PI * (i + 1) / n;
                var p0 = new Vector3(0f, y - 0.5f - archH * (1f - Mathf.Sin(a0)), mid - Mathf.Cos(a0) * half);
                var p1 = new Vector3(0f, y - 0.5f - archH * (1f - Mathf.Sin(a1)), mid - Mathf.Cos(a1) * half);
                var d = p1 - p0;
                Box(root, "Arch", (p0 + p1) * 0.5f, new Vector3(w * 0.92f, 0.7f, d.magnitude + 0.15f), _stoneDark, Quaternion.LookRotation(d.normalized));
            }
            if (_kit)
            {
                int segs = Mathf.Max(1, Mathf.RoundToInt(len / 2.2f));
                foreach (var sx in new[] { -1f, 1f })
                    for (int i = 0; i < segs; i++)
                    {
                        float zc = z0 + (i + 0.5f) * len / segs;
                        var go = FairyKit.Place("Balustrade", root, new Vector3(sx * (w * 0.5f - 0.2f), y, zc), 90f, 1f);
                        if (go != null) go.transform.localScale = new Vector3(len / segs / 2.4f, 1f, 1f);
                    }
                MagicLamp(root, new Vector3(-(w * 0.5f - 0.2f), y + 1.2f, z0 - 0.2f), true, 0.6f);
                MagicLamp(root, new Vector3(w * 0.5f - 0.2f, y + 1.2f, z1 + 0.2f), true, 0.6f);
                return;
            }
            foreach (var sx in new[] { -1f, 1f })
            {
                float x = sx * (w * 0.5f - 0.2f);
                for (float z = z0; z <= z1 + 0.01f; z += 1.6f)
                    Prism(root, "Baluster", 6, new Vector3(x, y, z), 0.14f, 0.8f, _stone, 0.8f);
                Box(root, "Rail", new Vector3(x, y + 0.9f, mid), new Vector3(0.32f, 0.16f, len + 0.4f), _stoneDark);
                Prism(root, "BridgePost", 4, new Vector3(x, y, z0 - 0.2f), 0.32f, 1.15f, _stoneDark, 1f, 45f);
                Prism(root, "BridgePost", 4, new Vector3(x, y, z1 + 0.2f), 0.32f, 1.15f, _stoneDark, 1f, 45f);
            }
            MagicLamp(root, new Vector3(-(w * 0.5f - 0.2f), y + 1.15f, z0 - 0.2f), true, 0.6f);
            MagicLamp(root, new Vector3(w * 0.5f - 0.2f, y + 1.15f, z1 + 0.2f), true, 0.6f);
        }

        /// <summary>Bậc thang đá khối đặc (có bệ đỡ bên dưới) + tường thấp hai bên; va chạm là một dốc trơn để đi lên xuống mượt.</summary>
        static void Stairs(Transform root, float z0, float z1, float y0, float y1)
        {
            float dy = y1 - y0, len = z1 - z0;
            int n = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(dy) / 0.28f));
            float run = len / n, w = PathHalf * 2f + 0.4f;
            float lowY = Mathf.Min(y0, y1), baseY = lowY - 3.5f;
            for (int i = 0; i < n; i++)
            {
                float top = dy >= 0f ? y0 + dy * (i + 1f) / n : y0 + dy * i / n;
                float zc = z0 + run * (i + 0.5f);
                Box(root, "Step", new Vector3(0f, (top + baseY) * 0.5f, zc), new Vector3(w, top - baseY, run + 0.02f), i % 2 == 0 ? _stone : _paving);
            }
            foreach (var sx in new[] { -1f, 1f })
            {
                var a = new Vector3(sx * (w * 0.5f + 0.2f), y0 + 0.5f, z0); var b = new Vector3(sx * (w * 0.5f + 0.2f), y1 + 0.5f, z1);
                var d = b - a;
                Box(root, "StairWall", (a + b) * 0.5f + Vector3.up * 0.1f, new Vector3(0.45f, 1.1f, d.magnitude + 0.3f), _stoneDark, Quaternion.LookRotation(d.normalized));
                Box(root, "StairBase", new Vector3(sx * (w * 0.5f + 0.2f), (lowY + baseY) * 0.5f, (z0 + z1) * 0.5f), new Vector3(0.5f, lowY - baseY, len), _rockDark);
            }
            // Dốc trơn làm va chạm
            var p0 = new Vector3(0f, y0, z0); var p1 = new Vector3(0f, y1, z1);
            var rot = Quaternion.LookRotation((p1 - p0).normalized);
            SolidBox(root, (p0 + p1) * 0.5f - rot * Vector3.up * 0.1f, new Vector3(w, 0.2f, (p1 - p0).magnitude + 0.8f), rot);
        }

        /// <summary>Quảng trường nhỏ giữa đường: sàn đá tròn, vòng phép, trung tâm là đài phun nước hoặc trụ tinh thể, đèn, bụi hoa.</summary>
        static void SmallPlaza(Transform root, Vector3 c)
        {
            Prism(root, "PlazaRim", 16, c - Vector3.up * 0.04f, 5.4f, 0.08f, _pavingEdge);
            Prism(root, "Plaza", 16, c, 5f, 0.08f, _paving);
            var sr = WorldKit.Sprite("PlazaRune", root, ArtLibrary.ArcaneCircle(), c + Vector3.up * 0.12f, 6f, new Color(0.5f, 0.9f, 1f, 0.5f), -5, true);
            sr.gameObject.AddComponent<Spin>().degreesPerSecond = 8f;
            if (_kit && Chance(0.6f))
            {
                FairyKit.Place("PortalFountain", root, c, 0f, 0.62f);
                WorldKit.PointLight(root, c + Vector3.up * 2.5f, new Color(0.4f, 0.85f, 1f), 1.8f, 7f);
            }
            else if (Chance(0.5f))
            {
                Prism(root, "FountainBase", 10, c, 1.8f, 0.6f, _stone);
                Prism(root, "FountainWater", 10, c + Vector3.up * 0.6f, 1.5f, 0.04f, _water);
                Prism(root, "FountainPillar", 8, c + Vector3.up * 0.6f, 0.3f, 1.2f, _stone);
                Crystals(root, c + Vector3.up * 1.8f, 0.6f, true, false);
            }
            else
            {
                Prism(root, "CrystalPedestal", 6, c, 1.1f, 0.9f, _stoneDark, 0.85f);
                Crystals(root, c + Vector3.up * 0.9f, 1.3f, false, false);
            }
            SolidBox(root, c + Vector3.up * 0.8f, new Vector3(3f, 1.6f, 3f));
            for (int i = 0; i < 4; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 0.5f;
                var p = c + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * 4.4f;
                if (i % 2 == 0) MagicLamp(root, p, i == 0); else FlowerBush(root, p);
            }
        }

        // ===================== Quảng trường xuất phát (tiền cảnh) =====================
        static void StartPlaza(Transform root)
        {
            IslandAt(root, new Vector3(0f, 0f, -1f), 15f, 14f, 24f);
            Prism(root, "StartRim", 20, new Vector3(0, -0.04f, 0), StartR + 0.6f, 0.08f, _pavingEdge);
            Prism(root, "StartPlaza", 20, Vector3.zero, StartR, 0.08f, _paving);
            var sr = WorldKit.Sprite("StartRune", root, ArtLibrary.ArcaneCircle(), Vector3.up * 0.12f, 7.5f, new Color(0.62f, 0.5f, 1f, 0.7f), -5, true);
            sr.gameObject.AddComponent<Spin>().degreesPerSecond = 6f;
            Balustrade(root, Vector3.zero, StartR + 0.3f, 3.2f);
            if (_kit)
            {
                FairyKit.Place("CrystalPedestal", root, new Vector3(-6.2f, 0f, -4.5f), 0f, 1.4f);
                Swap(FairyKit.Place("CrystalPedestal", root, new Vector3(6.2f, 0f, -4.5f), 0f, 1.4f), _glowPurple, _glowCyan);
                FairyKit.Place("BookPedestal", root, new Vector3(-6.5f, 0f, 3f), 20f, 1.2f);
                WorldKit.Particles("BookMagic", root, new Vector3(-6.5f, 2.2f, 3f), new ParticleSpec
                { color = new Color(0.75f, 0.55f, 1f), colorB = new Color(0.5f, 0.9f, 1f), rate = 12, lifetime = 2f, speed = 0.6f, size = 0.12f, angle = 25f });
                WorldKit.PointLight(root, new Vector3(-6.2f, 3f, -4.5f), new Color(0.7f, 0.45f, 1f), 2f, 6f);
                WorldKit.PointLight(root, new Vector3(6.2f, 3f, -4.5f), new Color(0.4f, 0.85f, 1f), 2f, 6f);
            }
            else
            {
                Pedestal(root, new Vector3(-6.2f, 0f, -4.5f), 1.3f); Crystals(root, new Vector3(-6.2f, 1.8f, -4.5f), 1.5f, false);
                Pedestal(root, new Vector3(6.2f, 0f, -4.5f), 1.3f); Crystals(root, new Vector3(6.2f, 1.8f, -4.5f), 1.5f, true);
                BookPedestal(root, new Vector3(-6.5f, 0f, 3f));
            }
            Banner(root, new Vector3(6.6f, 0f, 3.5f), new Color(0.34f, 0.3f, 0.78f));
            Banner(root, new Vector3(-7.6f, 0f, -0.5f), new Color(0.34f, 0.3f, 0.78f));
            Tree(root, new Vector3(-11f, 0f, 6f), 1.3f, 0); Tree(root, new Vector3(11.5f, 0f, -2f), 1.2f, 3);
            Tree(root, new Vector3(10f, 0f, 8f), 1.1f, 1);
            FlowerBush(root, new Vector3(-10f, 0f, -6f)); FlowerBush(root, new Vector3(9.5f, 0f, -7f)); FlowerBush(root, new Vector3(-12f, 0f, 1f));
            Waterfall(root, new Vector3(-14.6f, 0f, -3f), Vector3.left, 22f);
        }

        // ===================== Đấu trường (mỗi boss một kiểu) =====================
        static void Arena(Transform root, Vector3 c, float r, Color theme, int style)
        {
            IslandAt(root, c, r + 6f, r + 1.5f, R(20f, 26f));
            var floorCol = style switch
            {
                1 => new Color(0.8f, 0.74f, 0.96f), 2 => new Color(0.84f, 0.88f, 0.98f), 3 => new Color(0.86f, 0.94f, 0.96f),
                4 => new Color(0.9f, 0.84f, 0.96f), 5 => new Color(0.94f, 0.9f, 0.86f), _ => new Color(0.9f, 0.88f, 0.84f)
            };
            Prism(root, "ArenaRim", 24, c - Vector3.up * 0.04f, r + 0.7f, 0.08f, _pavingEdge);
            Prism(root, "ArenaFloor", 24, c, r, 0.08f, M(floorCol, 0.25f));
            var rune = WorldKit.Sprite("ArenaRune", root, ArtLibrary.ArcaneCircle(), c + Vector3.up * 0.12f, r * 1.3f, new Color(theme.r, theme.g, theme.b, 0.65f), -5, true);
            rune.gameObject.AddComponent<Spin>().degreesPerSecond = 6f;
            Balustrade(root, c, r + 0.35f, 3.4f);
            for (int i = 0; i < 4; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 0.5f;
                Banner(root, c + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * (r - 0.6f), theme);
            }
            switch (style)
            {
                case 0: // Vườn hoa: bụi hoa, cây tròn, hồ nhỏ có lá súng
                    for (int i = 0; i < 10; i++)
                    {
                        var p = c + Dir(i, 10) * (r + R(2f, 4.5f));
                        if (Mathf.Abs(p.x) < PathHalf + 2f) continue;
                        if (i % 2 == 0) FlowerBush(root, p); else Tree(root, p, R(0.9f, 1.2f), 0);
                    }
                    Pond(root, c + new Vector3(r + 3.2f, 0f, 0f), 2.2f);
                    break;
                case 1: // Rừng tinh thể: cụm tinh thể quanh mép, cây tím phép thuật
                    for (int i = 0; i < 12; i++)
                    {
                        var p = c + Dir(i, 12) * (r + R(1.6f, 4.5f));
                        if (Mathf.Abs(p.x) < PathHalf + 2f) continue;
                        if (i % 3 == 0) Tree(root, p, R(1f, 1.3f), 2); else Crystals(root, p, R(0.9f, 1.6f), i % 2 == 0, i % 4 == 1);
                    }
                    break;
                case 2: // Tháp quan sát cạnh đấu trường
                    Observatory(root, c + new Vector3(-(r + 3.5f), 0f, r * 0.2f));
                    for (int i = 0; i < 8; i++)
                    {
                        var p = c + Dir(i, 8) * (r + 3f);
                        if (Mathf.Abs(p.x) < PathHalf + 2f || p.x < -r) continue;
                        Tree(root, p, R(0.9f, 1.2f), i % 4);
                    }
                    break;
                case 3: // Hồ: vòng nước quanh sàn, thác đổ từ mép đảo
                    Prism(root, "LakeRing", 24, c - Vector3.up * 0.06f, r + 3.5f, 0.06f, _water);
                    for (int i = 0; i < 14; i++)
                    {
                        var p = c + Dir(i, 14) * (r + 2f);
                        if (Mathf.Abs(p.x) < PathHalf + 2f) continue;
                        Prism(root, "Lily", 7, p + Vector3.up * 0.02f, 0.5f, 0.03f, _grassDark);
                    }
                    Waterfall(root, c + new Vector3(r + 5.8f, 0f, 0f), Vector3.right, 20f);
                    Waterfall(root, c + new Vector3(-(r + 5.8f), 0f, 2f), Vector3.left, 18f);
                    break;
                case 4: // Quảng trường cổng dịch chuyển: các cổng phép nhỏ quanh mép
                    for (int i = 0; i < 4; i++)
                    {
                        float a = (i + 0.5f) * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                        var dir = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                        if (Mathf.Abs(dir.z) > 0.9f) continue;
                        MiniPortal(root, c + dir * (r + 2.6f), Quaternion.LookRotation(-dir), theme);
                    }
                    Crystals(root, c + new Vector3(r + 4f, 0f, -3f), 1.2f, true);
                    break;
                case 5: // Sân học viện: 4 tháp nhỏ mái tím quanh sân
                    foreach (var a in new[] { 45f, 135f, 225f, 315f })
                        Tower(root, c + Quaternion.Euler(0, a, 0) * Vector3.forward * (r + 2.4f), 7f, 1.5f, _roofPurple);
                    break;
            }
            WorldKit.PointLight(root, c + new Vector3(0, 4f, 0), theme, 1.6f, r * 1.6f);
            WorldKit.Particles("Fireflies", root, c + new Vector3(0, 1.4f, 0), new ParticleSpec
            {
                color = new Color(0.8f, 0.9f, 1f), colorB = theme, rate = 10, lifetime = 3f, speed = 0.3f, size = 0.12f,
                shape = ParticleSystemShapeType.Box, boxSize = new Vector3(r * 2f, r * 2f, 2f)
            });
        }

        static Vector3 Dir(int i, int n) { float a = (i + 0.5f) * Mathf.PI * 2f / n; return new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); }

        // ===================== Công trình =====================
        /// <summary>Cổng dịch chuyển: hai trụ đá, vòm đá cong, tinh thể trên đỉnh; barrier = màn phép chắn đường (mở khi hạ boss).</summary>
        static Gate PortalGate(Transform root, float z, float y, Color color, bool barrier)
        {
            var g = new GameObject("PortalGate").transform;
            g.SetParent(root, false);
            g.localPosition = new Vector3(0f, y, z);
            float half = PathHalf + 0.9f;
            foreach (var sx in new[] { -1f, 1f })
            {
                Prism(g, "GatePillarBase", 4, new Vector3(sx * half, 0f, 0f), 0.75f, 0.5f, _stoneDark, 1f, 45f);
                Prism(g, "GatePillar", 8, new Vector3(sx * half, 0.5f, 0f), 0.42f, 3.2f, _stone);
                SolidBox(g, new Vector3(sx * half, 2f, 0f), new Vector3(1f, 4f, 1f));
            }
            var arch = new GameObject("Arch").transform;
            arch.SetParent(g, false);
            const int n = 9;
            for (int i = 0; i < n; i++)
            {
                float a0 = Mathf.PI * i / n, a1 = Mathf.PI * (i + 1) / n;
                var p0 = new Vector3(-Mathf.Cos(a0) * half, 3.7f + Mathf.Sin(a0) * 1.6f, 0f);
                var p1 = new Vector3(-Mathf.Cos(a1) * half, 3.7f + Mathf.Sin(a1) * 1.6f, 0f);
                var d = p1 - p0;
                Box(arch, "ArchStone", (p0 + p1) * 0.5f, new Vector3(0.7f, 0.55f, d.magnitude + 0.08f), i % 2 == 0 ? _stone : _stoneDark, Quaternion.LookRotation(d.normalized));
            }
            LowPoly.Obj(arch, "ArchGem", LowPoly.Crystal(), new Vector3(0f, 5.4f, -0.3f), Vector3.one * 0.9f, Quaternion.identity, _glowPurple);
            _occluders?.Add((arch.gameObject, z));
            if (!barrier) return null;

            var gateGo = new GameObject("Gate");
            gateGo.transform.SetParent(g, false);
            SolidBox(gateGo.transform, new Vector3(0, 1.8f, 0), new Vector3(half * 2f - 0.8f, 3.6f, 0.4f));
            var rune = WorldKit.Sprite("GateRune", gateGo.transform, ArtLibrary.ArcaneCircle(), new Vector3(0, 2.2f, -0.1f), 3.4f, new Color(color.r, color.g, color.b, 0.9f), 0);
            rune.gameObject.AddComponent<Spin>().degreesPerSecond = 25f;
            WorldKit.PointLight(gateGo.transform, new Vector3(0, 2.4f, -1.4f), color, 3f, 9f);
            WorldKit.Particles("GateMotes", gateGo.transform, new Vector3(0, 0.2f, -0.3f), new ParticleSpec
            {
                color = color, colorB = Color.white, rate = 16, lifetime = 2f, speed = 0.8f, size = 0.16f,
                shape = ParticleSystemShapeType.Box, boxSize = new Vector3(PathHalf * 1.8f, 0.2f, 1f)
            });
            var gate = gateGo.AddComponent<Gate>();
            gate.color = color;
            return gate;
        }

        static void MiniPortal(Transform root, Vector3 p, Quaternion rot, Color color)
        {
            var g = new GameObject("MiniPortal").transform;
            g.SetParent(root, false);
            g.localPosition = p; g.localRotation = rot;
            foreach (var sx in new[] { -1f, 1f }) Prism(g, "Pillar", 6, new Vector3(sx * 1.2f, 0f, 0f), 0.28f, 2.6f, _stone);
            LowPoly.Obj(g, "Ring", LowPoly.Torus(1.25f, 0.14f), new Vector3(0f, 2.6f, 0f), Vector3.one, Quaternion.Euler(90f, 0f, 0f), _gold);
            var disc = WorldKit.Sprite("PortalDisc", g, ArtLibrary.ArcaneCircle(), new Vector3(0f, 2.6f, 0f), 2.2f, new Color(color.r, color.g, color.b, 0.85f), 0);
            disc.gameObject.AddComponent<Spin>().degreesPerSecond = 40f;
        }

        /// <summary>Nhà phép thuật: thân tường kem (lăng trụ 8 hoặc hộp), mái nhọn tím/xanh, cửa sổ phát sáng, cửa gỗ, ống khói.</summary>
        static void MagicHouse(Transform root, Vector3 p, float yaw, bool round)
        {
            if (_kit)
            {
                var go = FairyKit.Place("Cottage", root, p, yaw, round ? 0.7f : 0.78f);
                if (Chance(0.45f)) Swap(go, _roofPurple, _roofBlue);
                AddCol(go, new Vector3(0f, 2.5f, 0f), new Vector3(5.6f, 5f, 5f));
                return;
            }
            var h = new GameObject("MagicHouse").transform;
            h.SetParent(root, false);
            h.localPosition = p; h.localRotation = Quaternion.Euler(0, yaw, 0);
            var roof = Chance(0.5f) ? _roofPurple : _roofBlue;
            if (round)
            {
                Prism(h, "Foundation", 8, Vector3.zero, 2.6f, 0.4f, _stoneDark);
                Prism(h, "Walls", 8, Vector3.up * 0.4f, 2.3f, 3.2f, _wall);
                Prism(h, "Trim", 8, Vector3.up * 3.6f, 2.5f, 0.25f, _wood);
                Prism(h, "Roof", 8, Vector3.up * 3.85f, 2.8f, 3.4f, roof, 0f);
            }
            else
            {
                Box(h, "Foundation", Vector3.up * 0.2f, new Vector3(4.6f, 0.4f, 4.6f), _stoneDark);
                Box(h, "Walls", Vector3.up * 1.9f, new Vector3(4f, 3f, 4f), _wall);
                Box(h, "Trim", Vector3.up * 3.52f, new Vector3(4.4f, 0.25f, 4.4f), _wood);
                LowPoly.Obj(h, "Roof", LowPoly.Pyramid(), Vector3.up * 3.65f, new Vector3(5f, 3f, 5f), Quaternion.identity, roof);
            }
            Box(h, "Door", new Vector3(0f, 1.3f, -2.05f), new Vector3(1f, 1.8f, 0.2f), _wood);
            foreach (var x in new[] { -1.1f, 1.1f }) Box(h, "Window", new Vector3(x, 2.5f, -2.02f), new Vector3(0.6f, 0.7f, 0.15f), _glowWarm);
            Box(h, "WindowSide", new Vector3(-2.02f, 2.4f, 0f), new Vector3(0.15f, 0.7f, 0.6f), _glowWarm);
            Box(h, "Chimney", new Vector3(1f, 5.2f, 0.8f), new Vector3(0.6f, 1.6f, 0.6f), _stoneDark);
            var col = h.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 2f, 0f); col.size = new Vector3(4.6f, 4f, 4.6f);
        }

        static void Tower(Transform root, Vector3 p, float height, float radius, Material roof)
        {
            Prism(root, "TowerBase", 8, p, radius * 1.15f, 0.5f, _stoneDark);
            Prism(root, "Tower", 8, p + Vector3.up * 0.5f, radius, height, _wall);
            Prism(root, "TowerTrim", 8, p + Vector3.up * (0.5f + height), radius * 1.18f, 0.3f, _gold);
            Prism(root, "TowerRoof", 8, p + Vector3.up * (0.8f + height), radius * 1.3f, radius * 2.6f, roof, 0f);
            Box(root, "TowerWindow", p + new Vector3(0f, height * 0.7f, -radius * 0.95f), new Vector3(0.5f, 0.9f, 0.12f), _glowWarm);
        }

        /// <summary>Tháp quan sát: tháp tròn, vòm xanh, vòng thiên cầu vàng quay chậm trên đỉnh.</summary>
        static void Observatory(Transform root, Vector3 p)
        {
            if (_kit)
            {
                var go = FairyKit.Place("Observatory", root, p, 30f, 1f);
                AddCol(go, new Vector3(0f, 3.5f, 0f), new Vector3(7f, 7f, 7f));
                return;
            }
            Prism(root, "ObsBase", 10, p, 3.6f, 0.6f, _stoneDark);
            Prism(root, "ObsTower", 10, p + Vector3.up * 0.6f, 3f, 5.5f, _wall);
            Prism(root, "ObsBalcony", 10, p + Vector3.up * 6.1f, 3.6f, 0.35f, _stone);
            LowPoly.Obj(root, "ObsDome", LowPoly.Dome(), p + Vector3.up * 6.45f, new Vector3(2.8f, 2.6f, 2.8f), Quaternion.identity, _roofBlue);
            var rings = new GameObject("Armillary").transform;
            rings.SetParent(root, false);
            rings.localPosition = p + Vector3.up * 10.2f;
            LowPoly.Obj(rings, "Ring1", LowPoly.Torus(2.2f, 0.1f), Vector3.zero, Vector3.one, Quaternion.Euler(70f, 0f, 0f), _gold);
            LowPoly.Obj(rings, "Ring2", LowPoly.Torus(1.8f, 0.09f), Vector3.zero, Vector3.one, Quaternion.Euler(0f, 0f, 60f), _gold);
            LowPoly.Obj(rings, "Core", LowPoly.Blob(), Vector3.zero, Vector3.one * 0.9f, Quaternion.identity, _roofBlue);
            rings.gameObject.AddComponent<Spin>().degreesPerSecond = 12f;
            for (int i = 0; i < 4; i++)
            {
                var d = new Vector3(Mathf.Sin(i * Mathf.PI * 0.5f), 0, Mathf.Cos(i * Mathf.PI * 0.5f));
                Box(root, "ObsWindow", p + d * 2.95f + Vector3.up * 4f, new Vector3(0.6f, 1f, 0.12f), _glowWarm, Quaternion.LookRotation(d));
            }
            Banner(root, p + new Vector3(3.4f, 0f, -1.5f), new Color(0.34f, 0.3f, 0.78f));
            SolidBox(root, p + Vector3.up * 3f, new Vector3(6f, 6f, 6f));
        }

        /// <summary>Lâu đài học viện phép thuật trên đảo cao phía xa: tháp chính, các tháp mái tím, tường, cổng phép, vòng phép xoay.</summary>
        static void Academy(Transform root, Vector3 c)
        {
            IslandAt(root, c + new Vector3(0f, 0f, 4f), 34f, 26f, 34f, 28);
            if (_kit)
            {
                FairyKit.Place("Castle", root, c + new Vector3(0f, 0f, -12f), 0f, 1.05f);
                for (int i = 0; i < 12; i++)
                {
                    var p = c + new Vector3(R(-30f, 30f), 0f, R(-22f, 26f));
                    if (Mathf.Abs(p.x - c.x) < 22f && p.z - c.z > -16f) continue;
                    Tree(root, p, R(1f, 1.5f));
                }
                Waterfall(root, c + new Vector3(-33f, 0f, 0f), Vector3.left, 30f);
                Waterfall(root, c + new Vector3(33f, 0f, 8f), Vector3.right, 28f);
                return;
            }
            var gate = c + new Vector3(0f, 0f, -16f);
            for (int i = -4; i <= 4; i++)
            {
                if (i == 0) continue;
                Box(root, "AcademyWall", gate + new Vector3(i * 3.4f, 3f, 0f), new Vector3(3.4f, 6f, 1.6f), _wall);
                Box(root, "Merlon", gate + new Vector3(i * 3.4f, 6.4f, 0f), new Vector3(1.6f, 0.8f, 1.8f), _wall);
            }
            Box(root, "GateArchTop", gate + new Vector3(0f, 7f, 0f), new Vector3(4.2f, 2f, 1.8f), _wall);
            var portal = WorldKit.Sprite("AcademyPortal", root, ArtLibrary.ArcaneCircle(), gate + new Vector3(0f, 3f, -0.9f), 4.4f, new Color(0.65f, 0.55f, 1f, 0.95f), 0);
            portal.gameObject.AddComponent<Spin>().degreesPerSecond = 20f;
            WorldKit.PointLight(root, gate + new Vector3(0f, 3f, -2f), new Color(0.65f, 0.55f, 1f), 3f, 14f);
            foreach (var (x, z, h, r) in new[] { (-14.5f, -16f, 12f, 2.2f), (14.5f, -16f, 12f, 2.2f), (-9f, -4f, 16f, 2.6f), (9f, -4f, 16f, 2.6f),
                                                 (-16f, 6f, 14f, 2.3f), (16f, 6f, 14f, 2.3f), (-6f, 10f, 19f, 2.4f), (6f, 10f, 19f, 2.4f) })
                Tower(root, c + new Vector3(x, 0f, z), h, r, Chance(0.75f) ? _roofPurple : _roofBlue);
            Box(root, "Hall", c + new Vector3(0f, 5f, 0f), new Vector3(16f, 10f, 12f), _wall);
            LowPoly.Obj(root, "HallRoof", LowPoly.Pyramid(), c + new Vector3(0f, 10f, 0f), new Vector3(17f, 5f, 13f), Quaternion.identity, _roofPurple);
            for (int i = -2; i <= 2; i++) Box(root, "HallWindow", c + new Vector3(i * 2.8f, 6f, -6.03f), new Vector3(1f, 2.2f, 0.15f), _glowWarm);
            Tower(root, c + new Vector3(0f, 0f, 4f), 26f, 3.4f, _roofPurple);
            LowPoly.Obj(root, "Spire", LowPoly.Crystal(), c + new Vector3(0f, 36f, 4f), Vector3.one * 2.4f, Quaternion.identity, _glowPurple);
            var ring = new GameObject("MagicRings").transform;
            ring.SetParent(root, false);
            ring.localPosition = c + new Vector3(0f, 31f, 4f);
            LowPoly.Obj(ring, "Ring1", LowPoly.Torus(9f, 0.18f, 40), Vector3.zero, Vector3.one, Quaternion.Euler(12f, 0f, 0f), _glowPurple);
            LowPoly.Obj(ring, "Ring2", LowPoly.Torus(7f, 0.12f, 36), Vector3.zero, Vector3.one, Quaternion.Euler(-18f, 0f, 8f), _glowCyan);
            ring.gameObject.AddComponent<Spin>().degreesPerSecond = 9f;
            for (int i = 0; i < 14; i++)
            {
                var p = c + new Vector3(R(-28f, 28f), 0f, R(-20f, 26f));
                if (Mathf.Abs(p.x - c.x) < 18f && p.z - c.z < 14f && p.z - c.z > -18f) continue;
                Tree(root, p, R(1f, 1.5f), _rng.Next(4));
            }
            Waterfall(root, c + new Vector3(-33f, 0f, 0f), Vector3.left, 30f);
            Waterfall(root, c + new Vector3(33f, 0f, 8f), Vector3.right, 28f);
        }

        // ===================== Cảnh quan nhỏ =====================
        /// <summary>Cây low-poly: 0 tán tròn, 1 cây cao nhiều tầng tán, 2 cây phép thuật tím, 3 cây nón xanh ngọc.</summary>
        static void Tree(Transform root, Vector3 p, float s, int type = -1)
        {
            if (type < 0) type = Chance(0.12f) ? 2 : (_rng.Next(4) == 3 ? 3 : _rng.Next(2));
            if (_kit)
            {
                var go = FairyKit.Place(type == 2 ? "TreeMagic" : type == 0 ? "TreeRound" : "TreeTall", root, p, R(0f, 360f), s * R(0.9f, 1.1f));
                if (type != 2 && Chance(0.4f)) Swap(go, _leafA, _leafC);
                return;
            }
            var leaf = type == 2 ? _leafMagic : (Chance(0.5f) ? _leafA : (Chance(0.5f) ? _leafB : _leafC));
            float trunkH = type == 1 ? 2.6f : type == 3 ? 1.2f : 1.8f;
            Prism(root, "Trunk", 6, p, 0.26f * s, trunkH * s, _trunk, 0.65f, R(0f, 60f));
            switch (type)
            {
                case 1:
                    Blob(root, "Canopy", p + Vector3.up * (trunkH + 0.6f) * s, new Vector3(2.4f, 2f, 2.4f) * s, leaf);
                    Blob(root, "Canopy", p + Vector3.up * (trunkH + 1.9f) * s, new Vector3(1.8f, 1.6f, 1.8f) * s, leaf);
                    Blob(root, "Canopy", p + Vector3.up * (trunkH + 2.9f) * s, new Vector3(1.1f, 1.1f, 1.1f) * s, leaf);
                    break;
                case 3:
                    for (int i = 0; i < 3; i++)
                        Prism(root, "Cone", 7, p + Vector3.up * (trunkH + i * 1.1f) * s, (1.5f - i * 0.38f) * s, 1.8f * s, leaf, 0f, R(0f, 50f));
                    break;
                default:
                    Blob(root, "Canopy", p + Vector3.up * (trunkH + 1.1f) * s, new Vector3(3.2f, 2.7f, 3.2f) * s, leaf);
                    Blob(root, "Canopy", p + new Vector3(1.1f, trunkH + 0.6f, 0.4f) * s, new Vector3(1.9f, 1.6f, 1.9f) * s, leaf);
                    Blob(root, "Canopy", p + new Vector3(-0.9f, trunkH + 0.8f, -0.5f) * s, new Vector3(1.7f, 1.5f, 1.7f) * s, leaf);
                    if (type == 2) LowPoly.Obj(root, "TreeGlow", LowPoly.Crystal(), p + Vector3.up * (trunkH + 2.6f) * s, Vector3.one * 0.5f * s, Quaternion.identity, _glowPurple);
                    break;
            }
        }

        static void FlowerBush(Transform root, Vector3 p)
        {
            if (_kit) { FairyKit.Place("Bush", root, p, R(0f, 360f), R(0.9f, 1.2f)); return; }
            Blob(root, "Bush", p + Vector3.up * 0.45f, new Vector3(1.5f, 1f, 1.4f), Chance(0.5f) ? _leafA : _leafB);
            var fm = _flowerMats[_rng.Next(_flowerMats.Length)];
            for (int k = 0; k < 6; k++)
                Blob(root, "Flower", p + new Vector3(R(-0.6f, 0.6f), R(0.75f, 0.98f), R(-0.55f, 0.55f)), Vector3.one * 0.22f, Chance(0.75f) ? fm : _flowerMats[_rng.Next(_flowerMats.Length)]);
        }

        /// <summary>Đèn phép: trụ đá + đèn lồng ấm hoặc tinh thể xanh trên đỉnh.</summary>
        static void MagicLamp(Transform root, Vector3 p, bool crystal, float s = 1f)
        {
            if (_kit && !crystal) { FairyKit.Place("Lamp", root, p, 0f, s * 0.85f); return; }
            Prism(root, "LampBase", 4, p, 0.32f * s, 0.25f * s, _stoneDark, 1f, 45f);
            Prism(root, "LampPost", 6, p + Vector3.up * 0.25f * s, 0.11f * s, 2.1f * s, _stone, 0.8f);
            if (crystal)
                LowPoly.Obj(root, "LampCrystal", LowPoly.Crystal(), p + Vector3.up * 2.35f * s, Vector3.one * 0.7f * s, Quaternion.identity, _glowCyan);
            else
            {
                Prism(root, "Lantern", 6, p + Vector3.up * 2.3f * s, 0.25f * s, 0.45f * s, _glowWarm);
                Prism(root, "LanternCap", 6, p + Vector3.up * 2.75f * s, 0.32f * s, 0.3f * s, _stoneDark, 0f);
            }
        }

        /// <summary>Cụm tinh thể phát sáng (tím hoặc xanh), có thể kèm đèn nhỏ.</summary>
        static void Crystals(Transform root, Vector3 p, float s, bool cyan, bool light = true)
        {
            var mat = cyan ? _glowCyan : _glowPurple;
            LowPoly.Obj(root, "Crystal", LowPoly.Crystal(), p, new Vector3(1f, 1.8f, 1f) * s, Quaternion.Euler(0, R(0f, 60f), R(-6f, 6f)), mat);
            LowPoly.Obj(root, "Crystal", LowPoly.Crystal(), p + new Vector3(0.45f, 0f, 0.2f) * s, new Vector3(0.6f, 1.1f, 0.6f) * s, Quaternion.Euler(0, R(0f, 60f), -24f), mat);
            LowPoly.Obj(root, "Crystal", LowPoly.Crystal(), p + new Vector3(-0.4f, 0f, -0.15f) * s, new Vector3(0.55f, 0.9f, 0.55f) * s, Quaternion.Euler(0, R(0f, 60f), 20f), mat);
            if (light) WorldKit.PointLight(root, p + Vector3.up * 1.2f * s, cyan ? new Color(0.4f, 0.85f, 1f) : new Color(0.7f, 0.45f, 1f), 1.4f, 5f * s);
        }

        static void Pedestal(Transform root, Vector3 p, float s)
        {
            Prism(root, "PedestalBase", 4, p, 1.1f * s, 0.4f * s, _stoneDark, 1f, 45f);
            Prism(root, "Pedestal", 4, p + Vector3.up * 0.4f * s, 0.8f * s, 0.9f * s, _stone, 0.85f, 45f);
            Prism(root, "PedestalTop", 4, p + Vector3.up * 1.3f * s, 0.95f * s, 0.12f * s, _gold, 1f, 45f);
            Box(root, "PedestalEmblem", p + new Vector3(0f, 0.85f * s, -0.6f * s), new Vector3(0.45f, 0.45f, 0.06f) * s, _banner);
        }

        static void BookPedestal(Transform root, Vector3 p)
        {
            Pedestal(root, p, 1f);
            Box(root, "BookCover", p + new Vector3(0f, 1.46f, 0f), new Vector3(1.8f, 0.08f, 1.2f), _roofPurple);
            Box(root, "BookL", p + new Vector3(-0.42f, 1.58f, 0f), new Vector3(0.8f, 0.12f, 1.1f), _book, Quaternion.Euler(0, 0, 12f));
            Box(root, "BookR", p + new Vector3(0.42f, 1.58f, 0f), new Vector3(0.8f, 0.12f, 1.1f), _book, Quaternion.Euler(0, 0, -12f));
            WorldKit.Particles("BookMagic", root, p + Vector3.up * 1.8f, new ParticleSpec
            { color = new Color(0.75f, 0.55f, 1f), colorB = new Color(0.5f, 0.9f, 1f), rate = 12, lifetime = 2f, speed = 0.6f, size = 0.12f, angle = 25f });
        }

        /// <summary>Cờ huy hiệu: cột đá, lá cờ màu, hình thoi vàng giữa cờ, đỉnh tinh thể.</summary>
        static void Banner(Transform root, Vector3 p, Color color)
        {
            if (_kit)
            {
                var go = FairyKit.Place("Banner", root, p, R(-20f, 20f), 1f);
                Swap(go, _banner, M(color, 0.2f, color * 0.12f));
                return;
            }
            Prism(root, "BannerPole", 6, p, 0.1f, 3.6f, _stoneDark, 0.8f);
            Box(root, "BannerFlag", p + new Vector3(0f, 2.3f, 0.12f), new Vector3(0.9f, 1.6f, 0.06f), M(color, 0.2f, color * 0.12f));
            Box(root, "BannerEmblem", p + new Vector3(0f, 2.3f, 0.07f), new Vector3(0.32f, 0.32f, 0.05f), _gold, Quaternion.Euler(0f, 0f, 45f));
            LowPoly.Obj(root, "BannerTip", LowPoly.Crystal(), p + Vector3.up * 3.6f, Vector3.one * 0.35f, Quaternion.identity, _glowPurple);
        }

        static void Pond(Transform root, Vector3 p, float r)
        {
            Prism(root, "PondRim", 12, p - Vector3.up * 0.04f, r + 0.4f, 0.12f, _stoneDark);
            Prism(root, "Pond", 12, p, r, 0.11f, _water);
            for (int i = 0; i < 3; i++)
                Prism(root, "Lily", 7, p + new Vector3(R(-r * 0.6f, r * 0.6f), 0.12f, R(-r * 0.6f, r * 0.6f)), 0.35f, 0.02f, _grassDark);
        }

        /// <summary>Lan can quanh vòng tròn (trụ đá + tay vịn), chừa lối vào/ra ở trục đường.</summary>
        static void Balustrade(Transform root, Vector3 c, float r, float gap)
        {
            if (_kit)
            {
                int m = Mathf.CeilToInt(2f * Mathf.PI * r / 2.05f);
                for (int i = 0; i < m; i++)
                {
                    float a = (i + 0.5f) * Mathf.PI * 2f / m;
                    var dir = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                    var p = c + dir * r;
                    if (Mathf.Abs(p.x - c.x) < gap + 0.6f) continue;
                    float segLen = 2f * Mathf.PI * r / m;
                    var go = FairyKit.Place("Balustrade", root, p, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 1f); // dọc theo tiếp tuyến vòng tròn
                    if (go != null) go.transform.localScale = new Vector3(segLen / 2.4f, 0.95f, 1f);
                }
                return;
            }
            int n = Mathf.CeilToInt(2f * Mathf.PI * r / 1.4f);
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                var p0 = c + new Vector3(Mathf.Sin(a0), 0, Mathf.Cos(a0)) * r;
                var p1 = c + new Vector3(Mathf.Sin(a1), 0, Mathf.Cos(a1)) * r;
                bool open0 = Mathf.Abs(p0.x - c.x) < gap, open1 = Mathf.Abs(p1.x - c.x) < gap;
                bool post = i % 4 == 0;
                if (!open0) Prism(root, post ? "BalPost" : "Baluster", post ? 4 : 6, p0, post ? 0.26f : 0.12f, post ? 1.05f : 0.8f, post ? _stoneDark : _stone, post ? 1f : 0.8f, 45f);
                if (!open0 && !open1)
                {
                    var d = p1 - p0;
                    Box(root, "BalRail", (p0 + p1) * 0.5f + Vector3.up * 0.88f, new Vector3(0.28f, 0.14f, d.magnitude + 0.05f), _stoneDark, Quaternion.LookRotation(d.normalized));
                }
            }
        }

        // ===================== Hậu cảnh =====================
        static void Backdrop(Transform root, float endZ)
        {
            Prism(root, "SeaOfClouds", 24, new Vector3(0f, -26f, endZ * 0.5f), 420f, 0.5f, _seaOfClouds);
            for (int k = 0; k < 40; k++)
            {
                var p = new Vector3(R(-110f, 110f), R(-22f, -12f), R(-40f, endZ + 120f));
                if (Mathf.Abs(p.x) < 18f && p.y > -16f) continue;
                Blob(root, "LowCloud", p, new Vector3(R(10f, 18f), R(4f, 7f), R(8f, 14f)), _cloud);
            }
            for (int k = 0; k < 16; k++)
            {
                var p = new Vector3(R(-120f, 120f), R(40f, 60f), R(-20f, endZ + 160f));
                for (int b = 0; b < 3; b++) Blob(root, "SkyCloud", p + new Vector3(b * R(4f, 6f), R(-1f, 1.5f), R(-2f, 2f)), new Vector3(R(8f, 12f), R(4f, 6f), R(7f, 10f)), _cloud);
            }
            for (int k = 0; k < 12; k++)
            {
                float side = k % 2 == 0 ? 1f : -1f;
                var p = new Vector3(side * R(30f, 62f), R(8f, 30f), R(-10f, endZ + 30f));
                float s = R(3.5f, 7f);
                var isl = new GameObject("FloatingIsland").transform;
                isl.SetParent(root, false);
                isl.localPosition = p;
                if (_kit)
                {
                    var ig = FairyKit.Place("Island", isl, Vector3.zero, R(0f, 360f), 1f);
                    if (ig != null) ig.transform.localScale = new Vector3(s / 1.85f, s * 1.5f, s / 1.85f);
                }
                else IslandAt(isl, Vector3.zero, s, s * R(0.8f, 1.1f), s * 1.6f, 14);
                if (_kit && Chance(0.45f)) FairyKit.Place(Chance(0.5f) ? "Windmill" : "Cottage", isl, Vector3.zero, R(0f, 360f), 0.8f);
                else if (!_kit && Chance(0.4f)) MagicHouse(isl, Vector3.zero, R(0f, 360f), Chance(0.5f));
                else { Tree(isl, new Vector3(R(-1f, 1f), 0f, R(-1f, 1f)), R(0.8f, 1.2f)); if (s > 5f) Tree(isl, new Vector3(R(-2.5f, 2.5f), 0f, R(-2.5f, 2.5f)), 0.8f); }
                if (Chance(0.5f)) Waterfall(isl, new Vector3(side * -s * 0.95f, 0f, 0f), new Vector3(-side, 0f, 0f), s * 2.2f);
                isl.gameObject.AddComponent<Bob>().Init(0.6f, R(0.3f, 0.7f));
            }
            // Hậu cảnh xa: vách đảo lớn nổi trên biển mây (thay núi hình chóp), phủ cây, có thác đổ
            for (int side = -1; side <= 1; side += 2)
                for (float z = -30f; z < endZ + 150f; z += R(34f, 50f))
                {
                    var c = new Vector3(side * R(80f, 120f), R(-4f, 10f), z);
                    float rr = R(14f, 24f);
                    var isl = IslandAt(root, c, rr, rr * R(0.7f, 1f), rr * R(1.6f, 2.2f), 18);
                    for (int t = 0; t < 7; t++) Tree(isl, new Vector3(R(-rr, rr) * 0.6f, 0f, R(-rr, rr) * 0.5f), R(1.6f, 2.4f));
                    if (Chance(0.6f)) Waterfall(isl, new Vector3(-side * rr * 0.95f, 0f, 0f), new Vector3(-side, 0f, 0f), rr * 2f);
                    if (_kit && Chance(0.35f)) FairyKit.Place(Chance(0.5f) ? "Windmill" : "Cottage", isl, new Vector3(R(-3f, 3f), 0f, R(-3f, 3f)), R(0f, 360f), 1.4f);
                }
            // Dải mây lớn ôm quanh chân các đảo
            for (int k = 0; k < 30; k++)
            {
                var p = new Vector3(R(-150f, 150f), R(-24f, -6f), R(-40f, endZ + 160f));
                if (Mathf.Abs(p.x) < 30f) continue;
                for (int b = 0; b < 4; b++) Blob(root, "CloudBank", p + new Vector3(b * R(6f, 10f), R(-2f, 3f), R(-4f, 4f)), new Vector3(R(12f, 20f), R(6f, 10f), R(10f, 16f)), _cloud);
            }
        }
    }
}
