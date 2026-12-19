using System.Collections.Generic;
using RuneMathMage.Art;
using UnityEngine;

namespace RuneMathMage.World
{
    /// <summary>
    /// "Học viện phép thuật": bản đồ thần tiên dựng theo BỐ CỤC của ảnh tham chiếu (không còn hành lang thẳng):
    ///   tiền cảnh  – quảng trường đá tròn, vòng phép tím xanh ở giữa, lan can + đèn + tinh thể, sách phép trên bệ bên trái;
    ///   trung cảnh – bậc thang lên → lối vòng cong sang trái → cầu đá bắc chéo qua khe mây sang phải
    ///                → quảng trường cổng dịch chuyển (bên phải, có thác) → bậc thang lên đồi → đường vòng → bậc thang;
    ///   bên trái   – vách đá cao có tháp quan sát mái vòm xanh, nhà fantasy ở các cao độ;
    ///   hậu cảnh   – lâu đài học viện trên cao nguyên cao nhất, vòng phép quanh tháp, núi đá và đảo nổi hai bên.
    /// Đường đi là MỘT đường cong 3D duy nhất (z tăng dần) nên vẫn dùng chung khung PathAt(z) / đấu trường theo z với hầm ngục;
    /// boss (1–7) đứng rải đều theo độ dài đường, boss cuối ở sân trước lâu đài.
    /// Cây phân cấp GameObject: Map/{Plaza, Path, Left, Right, Castle, Terrain, Decor, Backdrop}.
    /// </summary>
    public static partial class FairyBuilder
    {
        enum PathKind { Road, Stairs, Bridge }

        // Các đoạn đường: kiểu + điểm điều khiển (Road: đường cong qua các điểm; Stairs/Bridge: thẳng giữa 2 điểm)
        static readonly (PathKind kind, Vector3[] pts)[] Route =
        {
            (PathKind.Road,   new[] { new Vector3(0f, 0f, -3f), new Vector3(1.5f, 0f, 4f), new Vector3(4.2f, 0f, 10.5f) }),
            (PathKind.Stairs, new[] { new Vector3(4.2f, 0f, 10.5f), new Vector3(6.4f, 3.5f, 19.5f) }),
            // lối vòng chỉ lượn nhẹ sang trái rồi quay dần sang phải để vào cầu (không bẻ gấp gần 90° ở đầu cầu)
            (PathKind.Road,   new[] { new Vector3(6.4f, 3.5f, 19.5f), new Vector3(5f, 3.5f, 24f), new Vector3(2.4f, 3.5f, 28f), new Vector3(0.9f, 3.5f, 31.4f), new Vector3(2.8f, 3.5f, 34.6f) }),
            (PathKind.Bridge, new[] { new Vector3(2.8f, 3.5f, 34.6f), new Vector3(17.5f, 4.5f, 44.5f) }),
            (PathKind.Road,   new[] { new Vector3(17.5f, 4.5f, 44.5f), new Vector3(22f, 4.5f, 47.5f), new Vector3(24.5f, 4.5f, 51f), new Vector3(24.2f, 4.5f, 55f) }),
            (PathKind.Stairs, new[] { new Vector3(24.2f, 4.5f, 55f), new Vector3(21.5f, 9f, 62.5f) }),
            (PathKind.Road,   new[] { new Vector3(21.5f, 9f, 62.5f), new Vector3(17f, 9f, 66.5f), new Vector3(11.5f, 9f, 70f) }),
            (PathKind.Stairs, new[] { new Vector3(11.5f, 9f, 70f), new Vector3(6.5f, 14f, 77.5f) }),
            (PathKind.Road,   new[] { new Vector3(6.5f, 14f, 77.5f), new Vector3(3.5f, 14f, 81.5f), new Vector3(1.5f, 14f, 85f) }),
            (PathKind.Stairs, new[] { new Vector3(1.5f, 14f, 85f), new Vector3(0.5f, 18f, 92.5f) }),
            (PathKind.Road,   new[] { new Vector3(0.5f, 18f, 92.5f), new Vector3(0.2f, 18f, 98f), new Vector3(0f, 18f, 103.5f) }),
        };

        const float RoadHalf = 2.2f;
        static readonly List<Vector3> _route = new List<Vector3>();
        static readonly List<float> _routeArc = new List<float>();
        static readonly List<PathKind> _routeKind = new List<PathKind>();
        static readonly List<(Vector3 c, float r)> _keepOut = new List<(Vector3, float)>();

        public static Vector3 RouteAt(float z)
        {
            if (_route.Count == 0) return new Vector3(0f, 0f, z);
            if (z <= _route[0].z) return _route[0];
            if (z >= _route[_route.Count - 1].z) return _route[_route.Count - 1];
            int lo = 0, hi = _route.Count - 1;
            while (hi - lo > 1) { int m = (lo + hi) / 2; if (_route[m].z <= z) lo = m; else hi = m; }
            return Vector3.Lerp(_route[lo], _route[hi], Mathf.InverseLerp(_route[lo].z, _route[hi].z, z));
        }

        static Vector3 RouteArc(float s)
        {
            for (int i = 1; i < _routeArc.Count; i++)
                if (_routeArc[i] >= s) return Vector3.Lerp(_route[i - 1], _route[i], Mathf.InverseLerp(_routeArc[i - 1], _routeArc[i], s));
            return _route[_route.Count - 1];
        }

        static List<Vector3> SampleSeg((PathKind kind, Vector3[] pts) seg, float step = 0.5f)
        {
            var o = new List<Vector3>();
            var p = seg.pts;
            if (seg.kind != PathKind.Road || p.Length == 2)
            {
                int n = Mathf.Max(2, Mathf.CeilToInt((p[p.Length - 1] - p[0]).magnitude / step));
                for (int i = 0; i <= n; i++) o.Add(Vector3.Lerp(p[0], p[p.Length - 1], (float)i / n));
                return o;
            }
            for (int i = 0; i < p.Length - 1; i++)
            {
                var p0 = p[Mathf.Max(0, i - 1)]; var p1 = p[i]; var p2 = p[i + 1]; var p3 = p[Mathf.Min(p.Length - 1, i + 2)];
                int n = Mathf.Max(2, Mathf.CeilToInt((p2 - p1).magnitude / step));
                for (int k = 0; k < n; k++)
                {
                    float t = (float)k / n;
                    o.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t + (-p0 + 3f * p1 - 3f * p2 + p3) * t * t * t));
                }
            }
            o.Add(p[p.Length - 1]);
            return o;
        }

        static Transform Group(Transform root, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            return t;
        }

        // ===================== Dựng bản đồ =====================
        public static WorldLayout Build(Transform parent, IReadOnlyList<Color> bossThemes)
        {
            var layout = new WorldLayout();
            var root = new GameObject("Map").transform;
            root.SetParent(parent, false);
            layout.root = root;
            _rng = new System.Random(23);
            _occluders = layout.occluders;
            _keepOut.Clear();
            MakeMaterials();
            SetupKit();

            // ---- Đường đi ----
            _route.Clear(); _routeArc.Clear(); _routeKind.Clear();
            var segSamples = new List<List<Vector3>>();
            foreach (var seg in Route)
            {
                var s = SampleSeg(seg);
                segSamples.Add(s);
                foreach (var p in s)
                    if (_route.Count == 0 || p.z > _route[_route.Count - 1].z + 0.01f) { _route.Add(p); _routeKind.Add(seg.kind); }
            }
            _routeArc.Add(0f);
            for (int i = 1; i < _route.Count; i++) _routeArc.Add(_routeArc[i - 1] + (_route[i] - _route[i - 1]).magnitude);
            layout.spawn = _route[0] + Vector3.up * 0.1f;
            layout.PathAt = RouteAt;
            layout.zones.Add(new Zone { minZ = -100, maxZ = 9999, fog = FogColor, ambient = AmbientColor });

            var gPlaza = Group(root, "Plaza");
            var gPath = Group(root, "Path");
            var gLeft = Group(root, "Left");
            var gRight = Group(root, "Right");
            var gCastle = Group(root, "Castle");
            var gTerrain = Group(root, "Terrain");
            var gDecor = Group(root, "Decor");
            var gBack = Group(root, "Backdrop");

            // ---- Địa hình: các tầng đảo vách đá (cao độ khác nhau, nối bằng bậc thang / cầu) ----
            var islands = new (string name, Vector3 c, float rx, float rz, float depth)[]
            {
                ("PlazaIsland",   new Vector3(0f, 0f, 1f),    20f, 17f, 34f),
                ("TerraceIsland", new Vector3(0f, 3.5f, 28.8f), 15f, 9f, 30f),
                ("ObservatoryCliff", new Vector3(-27f, 9f, 22f), 12f, 11f, 36f),
                ("CottageTerrace",   new Vector3(-15f, 7f, 46f), 10f, 7f, 30f),
                ("HighTerrace",      new Vector3(-34f, 12f, 61f), 10f, 8f, 32f),
                ("PortalIsland",  new Vector3(26f, 4.5f, 50f), 12f, 10f, 32f),
                ("RightFiller",   new Vector3(43f, 7f, 28f), 9f, 8f, 26f),
                ("HillIsland",    new Vector3(16f, 9f, 71f), 13f, 9f, 34f),
                ("UpperIsland",   new Vector3(4f, 14f, 84.6f), 11f, 7f, 36f),
                ("CastlePlateau", new Vector3(0f, 18f, 114.8f), 32f, 22f, 42f),
            };
            var islandT = new Dictionary<string, Transform>();
            foreach (var (name, c, rx, rz, depth) in islands)
            {
                var t = IslandAt(gTerrain, c, rx, rz, depth, 26);
                t.name = name;
                islandT[name] = t;
            }

            // ---- Đường: mặt đi được (va chạm vô hình) + tường vô hình hai bên ----
            WalkSurface(gPath);
            for (int i = 0; i < Route.Length; i++)
            {
                var seg = Route[i];
                switch (seg.kind)
                {
                    case PathKind.Road: Road(gPath, segSamples[i]); break;
                    case PathKind.Stairs: Staircase(gPath, seg.pts[0], seg.pts[1]); break;
                    case PathKind.Bridge: ArchBridge(gPath, seg.pts[0], seg.pts[1]); break;
                }
            }
            RoadLamps(gPath);

            // ---- Khu vực ----
            MainPlaza(gPlaza);
            LeftArea(gLeft);
            RightArea(gRight);
            CastleArea(gCastle);
            Waterfalls(gTerrain);
            ScatterNature(gDecor, islands);
            AcademyBackdrop(gBack);
            PathMotes(gDecor);
            RuneObelisk(gDecor, new Vector3(-6.5f, 3.5f, 22f), false);
            RuneObelisk(gDecor, new Vector3(9f, 3.5f, 23.5f), true);
            RuneObelisk(gDecor, new Vector3(19.5f, 4.5f, 54f), true);
            RuneObelisk(gDecor, new Vector3(-5.5f, 18f, 101.5f), false);
            RuneObelisk(gDecor, new Vector3(5.5f, 18f, 101.5f), false);
            // bình thuốc cạnh sách phép
            var potionC = new Vector3(-7.2f, 0f, 2.6f);
            Prism(gPlaza, "PotionTable", 6, potionC, 0.7f, 0.8f, _wood);
            var pm = new[] { M(new Color(1f, 0.4f, 0.7f), 0.6f, new Color(0.5f, 0.1f, 0.3f)), M(new Color(0.4f, 0.8f, 1f), 0.6f, new Color(0.1f, 0.35f, 0.5f)), M(new Color(0.6f, 1f, 0.5f), 0.6f, new Color(0.2f, 0.45f, 0.1f)) };
            for (int i = 0; i < 3; i++)
            {
                var q = potionC + new Vector3(-0.3f + i * 0.3f, 0.8f, R(-0.15f, 0.15f));
                LowPoly.Obj(gPlaza, "Potion", LowPoly.Dome(8, 3), q, new Vector3(0.14f, 0.3f, 0.14f), Quaternion.Euler(180f, 0f, 0f) , pm[i]);
                Blob(gPlaza, "PotionBody", q + Vector3.up * 0.12f, Vector3.one * 0.24f, pm[i]);
                Prism(gPlaza, "PotionNeck", 6, q + Vector3.up * 0.22f, 0.05f, 0.14f, _glowWarm);
            }
            SkyDome.Create(root);

            // ---- Boss: chỉ dừng đánh ở chỗ THOÁNG (đường bằng / cầu, không có bậc thang + tường má trong khoảng camera phía sau),
            //      rải đều trên các chỗ thoáng đó, boss cuối ở sân trước lâu đài ----
            int n = Mathf.Max(1, bossThemes.Count);
            var stops = BattleStops(n);
            for (int i = 0; i < n; i++)
            {
                float sb = stops[i];
                var boss = RouteArc(sb);
                var player = RouteArc(sb - 7f);
                var trig = RouteArc(sb - 15f);
                layout.arenas.Add(new ArenaInfo
                {
                    index = i,
                    center = (boss + player) * 0.5f,
                    bossSpot = boss + Vector3.up * 0.05f,
                    playerSpot = player + Vector3.up * 0.1f,
                    minZ = trig.z, maxZ = boss.z + 1f,
                    triggerZ = trig.z,
                    theme = bossThemes[i]
                });
            }
            for (int i = 0; i < _route.Count; i += 3)
                layout.footprint.Add(new Rect(_route[i].x - RoadHalf, _route[i].z - RoadHalf, RoadHalf * 2f, RoadHalf * 2f));
            return layout;
        }

        /// <summary>Chỗ đánh boss hợp lệ: từ chỗ camera đứng sau pháp sư (≈11 m trước boss) tới boss toàn đường bằng hoặc cầu, ngoài quảng trường.</summary>
        static bool OpenStop(float sb)
        {
            if (sb - 11f < 0f) return false;
            for (int i = 0; i < _route.Count; i++)
            {
                if (_routeArc[i] < sb - 11f || _routeArc[i] > sb + 1.5f) continue;
                if (_routeKind[i] == PathKind.Stairs) return false;
                var p = _route[i];
                if (new Vector2(p.x - PlazaCenter.x, p.z - PlazaCenter.z).magnitude < PlazaR + 1f && p.y < 1f) return false;
            }
            return true;
        }

        /// <summary>
        /// Chọn n chỗ đánh boss: boss cuối ở sân trước lâu đài, một boss giữa cầu (≈ 3/4 cầu), còn lại chọn trong các chỗ thoáng
        /// sao cho cách nhau xa nhất có thể (thử khoảng cách từ 22 m giảm dần tới 9 m).
        /// </summary>
        static float[] BattleStops(int n)
        {
            float total = _routeArc[_routeArc.Count - 1];
            float last = total - 1f;
            var valid = new List<float>();
            for (float s = 0f; s <= last; s += 0.5f) if (OpenStop(s)) valid.Add(s);
            var fixedStops = new List<float> { last };
            float b0 = -1f, b1 = -1f;
            for (int i = 0; i < _route.Count; i++)
                if (_routeKind[i] == PathKind.Bridge) { if (b0 < 0f) b0 = _routeArc[i]; b1 = _routeArc[i]; }
            if (b0 >= 0f && n >= 2) fixedStops.Add(b0 + (b1 - b0) * 0.74f);
            List<float> pick = null;
            for (float d = 22f; d >= 9f && pick == null; d -= 1f)
            {
                var t = new List<float>(fixedStops);
                foreach (var s in valid)
                {
                    if (t.Count >= n) break;
                    bool ok = true;
                    foreach (var c in t) if (Mathf.Abs(s - c) < d) { ok = false; break; }
                    if (ok) t.Add(s);
                }
                if (t.Count >= n) pick = t;
            }
            if (pick == null)
            {
                // không đủ chỗ thoáng (rất nhiều boss): rải đều phần còn thiếu
                pick = new List<float>(fixedStops);
                for (int i = 0; pick.Count < n; i++) pick.Add(Mathf.Lerp(total * 0.2f, last - 10f, (float)i / Mathf.Max(1, n - fixedStops.Count)));
            }
            pick.Sort();
            return pick.GetRange(pick.Count - n, n).ToArray();
        }

        static Vector3 SideOf(List<Vector3> pts, int i)
        {
            var a = pts[Mathf.Max(0, i - 1)]; var b = pts[Mathf.Min(pts.Count - 1, i + 1)];
            var d = b - a; d.y = 0f;
            if (d.sqrMagnitude < 1e-6f) d = Vector3.forward;
            return Vector3.Cross(Vector3.up, d.normalized);
        }

        /// <summary>Mặt đi vô hình theo toàn tuyến (để bậc thang/cầu đi êm) + tường vô hình hai mép (layer camera bỏ qua).</summary>
        static void WalkSurface(Transform root)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            var wl = new List<Vector3>(); var wt = new List<int>();
            for (int i = 0; i < _route.Count; i++)
            {
                var s = SideOf(_route, i);
                var p = _route[i] + Vector3.up * 0.06f;
                v.Add(p - s * (RoadHalf + 0.4f)); v.Add(p + s * (RoadHalf + 0.4f));
                foreach (var sd in new[] { -1f, 1f })
                {
                    var e = _route[i] + s * sd * (RoadHalf + 0.3f);
                    wl.Add(e - Vector3.up * 0.5f); wl.Add(e + Vector3.up * 2.2f);
                }
                if (i > 0)
                {
                    int a = (i - 1) * 2, b = i * 2;
                    t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                    int wa = (i - 1) * 4, wb = i * 4;
                    for (int k = 0; k < 2; k++)
                    {
                        int o = k * 2;
                        wt.AddRange(new[] { wa + o, wb + o, wa + o + 1, wa + o + 1, wb + o, wb + o + 1, wa + o, wa + o + 1, wb + o, wa + o + 1, wb + o + 1, wb + o });
                    }
                }
            }
            var m = new Mesh { name = "WalkSurface" }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals();
            var go = new GameObject("WalkSurface"); go.transform.SetParent(root, false);
            go.AddComponent<MeshCollider>().sharedMesh = m;
            var wm = new Mesh { name = "PathWalls" }; wm.SetVertices(wl); wm.SetTriangles(wt, 0); wm.RecalculateNormals();
            var wg = new GameObject("PathWalls") { layer = WallLayer }; wg.transform.SetParent(root, false);
            wg.AddComponent<MeshCollider>().sharedMesh = wm;
            // chặn phía sau điểm xuất phát
            var b0 = _route[0];
            Bound(root, b0 + new Vector3(0f, 1f, -1.2f), new Vector3(6f, 3f, 0.4f));
        }

        static readonly Vector3 PlazaCenter = new Vector3(0f, 0f, -1f);
        const float PlazaR = 12.5f;

        /// <summary>Đường lát đá cong: mặt đá lát + dải viền đá sẫm hai bên (không vẽ phần nằm trong quảng trường).</summary>
        static void Road(Transform root, List<Vector3> pts)
        {
            var keep = new List<Vector3>();
            foreach (var p in pts)
                if (new Vector2(p.x - PlazaCenter.x, p.z - PlazaCenter.z).magnitude > PlazaR - 0.6f || Mathf.Abs(p.y - PlazaCenter.y) > 1f) keep.Add(p);
            if (keep.Count < 2) return;
            RoadStrip(root, "Road", keep, RoadHalf, 0.06f, _paving, true);
            RoadStrip(root, "RoadEdge", keep, RoadHalf + 0.4f, 0.035f, _pavingEdge, false);
        }

        static void RoadStrip(Transform root, string name, List<Vector3> pts, float half, float lift, Material mat, bool uvs)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i < pts.Count; i++)
            {
                var s = SideOf(pts, i);
                var p = pts[i] + Vector3.up * lift;
                v.Add(p - s * half); v.Add(p + s * half);
                uv.Add(new Vector2((p - s * half).x, (p - s * half).z) / 3.2f); uv.Add(new Vector2((p + s * half).x, (p + s * half).z) / 3.2f);
                if (i > 0)
                {
                    int a = (i - 1) * 2, b = i * 2;
                    tri.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            }
            var m = new Mesh { name = name }; m.SetVertices(v); if (uvs) m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateNormals();
            var go = new GameObject(name); go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = m; go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        /// <summary>Bậc thang đá: từng bậc khối đá đặc (đứng trên khối đỡ), tường má hai bên có lan can, cờ ở đầu thang.</summary>
        static void Staircase(Transform root, Vector3 a, Vector3 b)
        {
            var d = b - a; var flat = new Vector3(d.x, 0f, d.z);
            float run = flat.magnitude, rise = d.y;
            var dir = flat / run;
            var rot = Quaternion.LookRotation(dir);
            int steps = Mathf.Max(3, Mathf.RoundToInt(rise / 0.32f));
            float sr = run / steps, sh = rise / steps;
            float baseY = a.y - 3f; // khối đỡ sâu: thang trông đặc cả khi bắc qua khe giữa hai đảo
            for (int i = 0; i < steps; i++)
            {
                var c = a + dir * (sr * (i + 0.5f));
                float top = a.y + sh * (i + 1);
                Box(root, "Step", new Vector3(c.x, (top + baseY) * 0.5f, c.z), new Vector3(RoadHalf * 2f, top - baseY, sr + 0.03f), i % 3 == 0 ? _stoneDark : _stone, rot);
            }
            var side = Vector3.Cross(Vector3.up, dir);
            foreach (var sd in new[] { -1f, 1f })
            {
                // tường má nghiêng theo thang
                var p0 = a + side * sd * (RoadHalf + 0.3f); var p1 = b + side * sd * (RoadHalf + 0.3f);
                var mid = (p0 + p1) * 0.5f;
                var wallRot = Quaternion.LookRotation((p1 - p0).normalized);
                Box(root, "StairCheek", mid + Vector3.up * 0.1f, new Vector3(0.6f, 1.6f, (p1 - p0).magnitude + 0.6f), _stone, wallRot);
                Box(root, "StairRail", mid + Vector3.up * 0.95f, new Vector3(0.75f, 0.18f, (p1 - p0).magnitude + 0.7f), _stoneDark, wallRot);
                Prism(root, "StairPost", 4, p0 - dir * 0.2f, 0.45f, 1.4f, _stone, 0.9f, 45f);
                Prism(root, "StairPost", 4, p1 + dir * 0.2f, 0.45f, 1.4f, _stone, 0.9f, 45f);
                MagicLamp(root, p1 + dir * 0.2f + Vector3.up * 1.4f, false, 0.55f);
                if (sd > 0f) Banner(root, p0 - dir * 0.6f + side * sd * 0.6f, new Color(0.36f, 0.3f, 0.82f));
            }
        }

        /// <summary>Cầu đá vòm bắc chéo qua khe: mặt cầu hơi cong, 2 trụ vòm đỡ, lan can đá hai bên, đèn hai đầu.</summary>
        static void ArchBridge(Transform root, Vector3 a, Vector3 b)
        {
            var d = b - a; var flat = new Vector3(d.x, 0f, d.z);
            float len = flat.magnitude;
            var dir = flat / len;
            var side = Vector3.Cross(Vector3.up, dir);
            var rot = Quaternion.LookRotation(dir);
            int n = 12;
            for (int i = 0; i < n; i++)
            {
                float t0 = (float)i / n, t1 = (float)(i + 1) / n;
                var p0 = Vector3.Lerp(a, b, t0); var p1 = Vector3.Lerp(a, b, t1);
                var c = (p0 + p1) * 0.5f;
                Box(root, "BridgeDeck", c + Vector3.up * 0.04f, new Vector3(RoadHalf * 2f + 0.8f, 0.9f, (p1 - p0).magnitude + 0.05f), _stone, Quaternion.LookRotation((p1 - p0).normalized));
            }
            Box(root, "BridgeTop", (a + b) * 0.5f + Vector3.up * 0.1f, new Vector3(RoadHalf * 2f, 0.06f, (b - a).magnitude), _paving, Quaternion.LookRotation((b - a).normalized));
            // trụ đỡ (mũi đá nhọn phía dưới) + vòm cong ∩ giữa các trụ
            var piers = new[] { 0.33f, 0.67f };
            foreach (var t in piers)
            {
                var p = Vector3.Lerp(a, b, t);
                Box(root, "BridgePier", p - Vector3.up * 7.4f, new Vector3(RoadHalf * 2f + 0.6f, 14f, 2f), _stoneDark, rot);
                LowPoly.Obj(root, "PierTip", LowPoly.Pyramid(), p - Vector3.up * 14.4f, new Vector3(RoadHalf * 2f + 0.6f, 4f, 2f), rot * Quaternion.Euler(180f, 0f, 0f), _stoneDark);
            }
            var stops = new[] { 0f, piers[0], piers[1], 1f };
            for (int k = 0; k < 3; k++)
            {
                var p0 = Vector3.Lerp(a, b, stops[k]); var p1 = Vector3.Lerp(a, b, stops[k + 1]);
                var cc = (p0 + p1) * 0.5f;
                float rad = (p1 - p0).magnitude * 0.5f, h = rad * 0.75f;
                float topY = cc.y - 0.42f;
                Vector3 prev = Vector3.zero;
                for (int q = 0; q <= 10; q++)
                {
                    float th = Mathf.PI * q / 10f;
                    var pt = cc + dir * (-Mathf.Cos(th) * rad);
                    pt.y = topY - h + Mathf.Sin(th) * h;
                    if (q > 0)
                    {
                        var seg = pt - prev;
                        Box(root, "ArchRib", (pt + prev) * 0.5f + Vector3.up * 0.3f, new Vector3(RoadHalf * 2f + 0.5f, 0.6f, seg.magnitude + 0.08f), _stone, Quaternion.LookRotation(seg.normalized));
                    }
                    prev = pt;
                }
            }
            if (_kit)
            {
                int segs = Mathf.Max(2, Mathf.RoundToInt(len / 2.3f));
                foreach (var sd in new[] { -1f, 1f })
                    for (int i = 0; i < segs; i++)
                    {
                        var p = Vector3.Lerp(a, b, (i + 0.5f) / segs) + side * sd * (RoadHalf + 0.15f) + Vector3.up * 0.5f;
                        var go = FairyKit.Place("Balustrade", root, p, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg + 90f, 1f);
                        if (go != null) go.transform.localScale = new Vector3(len / segs / 2.4f, 1f, 1f);
                    }
            }
            foreach (var sd in new[] { -1f, 1f })
            {
                MagicLamp(root, a + side * sd * (RoadHalf + 0.5f) + Vector3.up * 0.5f, true, 0.7f);
                MagicLamp(root, b + side * sd * (RoadHalf + 0.5f) + Vector3.up * 0.5f, true, 0.7f);
            }
            Banner(root, Vector3.Lerp(a, b, 0.5f) + side * (RoadHalf + 0.5f) + Vector3.up * 0.5f, new Color(0.36f, 0.3f, 0.82f));
        }

        /// <summary>Đèn lồng dọc các đoạn đường bằng (so le hai bên mỗi ~9 m).</summary>
        static void RoadLamps(Transform root)
        {
            float next = 6f; int side = 1;
            for (int i = 1; i < _route.Count; i++)
            {
                if (_routeArc[i] < next) continue;
                var p = _route[i];
                var prev = _route[i - 1];
                if (Mathf.Abs(p.y - prev.y) > 0.02f || OnBridge(p)) { next = _routeArc[i] + 2f; continue; }
                var s = SideOf(_route, i);
                MagicLamp(root, p + s * side * (RoadHalf + 0.75f), false, 0.95f);
                side = -side;
                next = _routeArc[i] + 9f;
            }
        }

        static bool OnBridge(Vector3 p)
        {
            foreach (var seg in Route)
                if (seg.kind == PathKind.Bridge && p.z > seg.pts[0].z - 0.5f && p.z < seg.pts[1].z + 0.5f) return true;
            return false;
        }

        // ===================== Tiền cảnh: quảng trường phép thuật =====================
        static void MainPlaza(Transform root)
        {
            var c = new Vector3(0f, 0f, -1f);
            const float r = 12.5f;
            _keepOut.Add((c, r + 1.5f));
            Prism(root, "PlazaRim", 24, c - Vector3.up * 0.5f, r + 0.8f, 0.5f, _stoneDark);
            Prism(root, "PlazaFloor", 24, c - Vector3.up * 0.3f, r, 0.34f, _paving);
            Prism(root, "PlazaRing", 24, c - Vector3.up * 0.28f, 8.3f, 0.35f, _stoneDark);
            Prism(root, "CircleFloor", 24, c - Vector3.up * 0.27f, 7.6f, 0.35f, M(new Color(0.42f, 0.36f, 0.7f), 0.35f));
            // Vòng phép: 2 lớp hoa văn quay ngược chiều + quầng sáng
            var col = new Color(0.72f, 0.62f, 1f, 0.95f);
            var s1 = WorldKit.Sprite("MagicCircle", root, ArtLibrary.ArcaneCircle(), c + Vector3.up * 0.1f, 14.5f, col, -1, true);
            s1.gameObject.AddComponent<Spin>().degreesPerSecond = 6f;
            var s2 = WorldKit.Sprite("MagicCircleInner", root, ArtLibrary.ArcaneCircle(), c + Vector3.up * 0.12f, 9f, new Color(0.55f, 0.9f, 1f, 0.85f), 0, true);
            s2.gameObject.AddComponent<Spin>().degreesPerSecond = -10f;
            LowPoly.Obj(root, "CircleGlowRing", LowPoly.Torus(1f, 0.02f, 40, 3), c + Vector3.up * 0.08f, Vector3.one * 7.4f, Quaternion.identity, _glowPurple);
            WorldKit.PointLight(root, c + Vector3.up * 1.5f, new Color(0.65f, 0.55f, 1f), 2.2f, 10f);
            WorldKit.Particles("CircleMotes", root, c + Vector3.up * 0.3f, new ParticleSpec
            { color = new Color(0.75f, 0.65f, 1f), colorB = new Color(0.55f, 0.9f, 1f), rate = 14, lifetime = 2.5f, speed = 0.5f, size = 0.12f, shape = ParticleSystemShapeType.Circle, radius = 6.5f });

            // Lan can tròn có cột + đèn lồng, chừa lối ra về phía bậc thang
            float exitAng = Mathf.Atan2(4.2f - c.x, 10.5f - c.z) * Mathf.Rad2Deg;
            int posts = 16;
            for (int i = 0; i < posts; i++)
            {
                float a0 = i * 360f / posts, a1 = (i + 1) * 360f / posts;
                float am = (a0 + a1) * 0.5f;
                bool exit = Mathf.Abs(Mathf.DeltaAngle(am, exitAng)) < 16f;
                var pp = c + Dir(a0) * r;
                if (!exit || Mathf.Abs(Mathf.DeltaAngle(a0, exitAng)) > 16f)
                {
                    Prism(root, "RailPost", 4, pp, 0.55f, 1.5f, _stone, 0.9f, 45f + a0);
                    Prism(root, "RailPostCap", 4, pp + Vector3.up * 1.5f, 0.65f, 0.18f, _stoneDark, 1f, 45f + a0);
                    if (i % 2 == 0) MagicLamp(root, pp + Vector3.up * 1.68f, i % 4 == 0, 0.5f);
                }
                if (exit) continue;
                var pm = c + Dir(am) * r;
                float segLen = 2f * r * Mathf.Sin(Mathf.PI / posts) - 0.9f;
                if (_kit)
                {
                    var go = FairyKit.Place("Balustrade", root, pm, am, 1f);
                    if (go != null) go.transform.localScale = new Vector3(segLen / 2.4f, 1f, 1f);
                }
                else Box(root, "Rail", pm + Vector3.up * 0.5f, new Vector3(segLen, 1f, 0.35f), _stone, Quaternion.Euler(0f, am + 90f, 0f));
            }
            // Cờ trên hai cột trước
            Banner(root, c + Dir(150f) * (r - 0.9f), new Color(0.34f, 0.3f, 0.82f));
            Banner(root, c + Dir(-150f) * (r - 0.9f), new Color(0.34f, 0.3f, 0.82f));

            // Sách phép lớn mở trên bệ (trái) + dải phép xoáy
            var bookPos = c + new Vector3(-8.6f, 0f, 0.5f);
            if (_kit) FairyKit.Place("BookPedestal", root, bookPos, 35f, 1.8f); else BookPedestal(root, bookPos);
            var swirl = WorldKit.Particles("BookSwirl", root, bookPos + Vector3.up * 2.6f, new ParticleSpec
            { color = new Color(0.78f, 0.5f, 1f), colorB = new Color(0.95f, 0.8f, 1f), rate = 40, lifetime = 1.8f, speed = 1.2f, size = 0.14f, shape = ParticleSystemShapeType.Circle, radius = 1.6f, euler = new Vector3(-90f, 0f, 0f) });
            swirl.gameObject.AddComponent<Spin>().degreesPerSecond = 120f;
            WorldKit.PointLight(root, bookPos + Vector3.up * 2.5f, new Color(0.75f, 0.5f, 1f), 2f, 6f);

            // Tinh thể trên bệ
            CrystalPillar(root, c + new Vector3(-7.5f, 0f, 7.5f), 1.3f, false);
            CrystalPillar(root, c + new Vector3(10.2f, 0f, -5.5f), 1.7f, false);
            CrystalPillar(root, c + new Vector3(9.5f, 0f, 6.5f), 1.2f, true);
        }

        static Vector3 Dir(float deg) => new Vector3(Mathf.Sin(deg * Mathf.Deg2Rad), 0f, Mathf.Cos(deg * Mathf.Deg2Rad));

        static void CrystalPillar(Transform root, Vector3 p, float s, bool cyan)
        {
            if (_kit)
            {
                var go = FairyKit.Place("CrystalPedestal", root, p, R(0f, 90f), s);
                if (cyan) Swap(go, _glowPurple, _glowCyan);
            }
            else { Pedestal(root, p, s); Crystals(root, p + Vector3.up * 1.4f * s, s, cyan, false); }
            WorldKit.PointLight(root, p + Vector3.up * 2.6f * s, cyan ? new Color(0.4f, 0.85f, 1f) : new Color(0.72f, 0.48f, 1f), 1.6f, 6f);
            WorldKit.Particles("CrystalSparkle", root, p + Vector3.up * 2.2f * s, new ParticleSpec
            { color = cyan ? new Color(0.5f, 0.9f, 1f) : new Color(0.8f, 0.6f, 1f), colorB = Color.white, rate = 6, lifetime = 1.5f, speed = 0.4f, size = 0.08f, shape = ParticleSystemShapeType.Sphere, radius = 0.6f });
        }

        // ===================== Bên trái: tháp quan sát + nhà =====================
        static void LeftArea(Transform root)
        {
            var obs = new Vector3(-27f, 9f, 21f);
            _keepOut.Add((obs, 8f));
            if (_kit) AddCol(FairyKit.Place("Observatory", root, obs, 25f, 1.45f), new Vector3(0f, 4f, 0f), new Vector3(8f, 8f, 8f));
            else Observatory(root, obs);
            // ban công lan can quanh chân tháp
            for (int i = 0; i < 10; i++)
            {
                float a = 110f + i * 22f;
                var p = obs + Dir(a) * 8.6f;
                if (_kit) { var go = FairyKit.Place("Balustrade", root, p, a, 1f); if (go != null) go.transform.localScale = new Vector3(1.25f, 1f, 1f); }
            }
            Banner(root, obs + new Vector3(6.5f, 0f, -5f), new Color(0.38f, 0.28f, 0.8f));
            Banner(root, obs + new Vector3(-2f, 0f, -8f), new Color(0.38f, 0.28f, 0.8f));
            // bậc thang trang trí từ lối vòng lên vách tháp
            DecorStairs(root, new Vector3(-9.5f, 3.5f, 27.5f), new Vector3(-16.5f, 9f, 25f));

            var houses = new (Vector3 p, float yaw, float s)[]
            {
                (new Vector3(-15f, 7f, 47f), 20f, 1.3f),
                (new Vector3(-34f, 12f, 62f), 30f, 1.15f),
                (new Vector3(11.5f, 3.5f, 31f), -50f, 0.85f),
                (new Vector3(24f, 9f, 75f), -35f, 0.9f),
            };
            foreach (var (p, yaw, s) in houses)
            {
                _keepOut.Add((p, 5f * s));
                MagicHouse(root, p, yaw, false);
                var h = root.GetChild(root.childCount - 1);
                h.localScale = Vector3.one * s;
                h.localRotation = Quaternion.Euler(0f, yaw + 180f, 0f);
            }
        }

        static void DecorStairs(Transform root, Vector3 a, Vector3 b)
        {
            var d = b - a; var flat = new Vector3(d.x, 0f, d.z);
            float run = flat.magnitude; var dir = flat / run;
            var rot = Quaternion.LookRotation(dir);
            int steps = Mathf.RoundToInt(d.y / 0.35f);
            for (int i = 0; i < steps; i++)
            {
                var c = a + dir * (run / steps * (i + 0.5f));
                float top = a.y + d.y / steps * (i + 1);
                Box(root, "DecorStep", new Vector3(c.x, (top + a.y - 0.6f) * 0.5f, c.z), new Vector3(3f, top - a.y + 0.6f, run / steps + 0.03f), _stone, rot);
            }
            _keepOut.Add(((a + b) * 0.5f, run * 0.5f + 1f));
        }

        // ===================== Bên phải: cổng dịch chuyển =====================
        static void RightArea(Transform root)
        {
            var c = new Vector3(31f, 4.5f, 52f);
            _keepOut.Add((c, 6f));
            Prism(root, "PortalBase", 12, c, 5f, 0.55f, _stoneDark);
            Prism(root, "PortalBase2", 12, c + Vector3.up * 0.55f, 4.2f, 0.55f, _stone);
            Prism(root, "PortalPool", 12, c + Vector3.up * 1.1f, 3.4f, 0.12f, _water);
            if (_kit) FairyKit.Place("PortalFountain", root, c + Vector3.up * 1.1f, 90f, 1.05f);
            WorldKit.PointLight(root, c + Vector3.up * 4f, new Color(0.45f, 0.75f, 1f), 3f, 12f);
            WorldKit.Particles("PortalMotes", root, c + Vector3.up * 3f, new ParticleSpec
            { color = new Color(0.55f, 0.85f, 1f), colorB = new Color(0.8f, 0.6f, 1f), rate = 24, lifetime = 2f, speed = 0.8f, size = 0.12f, shape = ParticleSystemShapeType.Sphere, radius = 1.6f });
            // bậc lên nền cổng (phía đường)
            for (int i = 0; i < 2; i++)
                Box(root, "PortalStep", c + new Vector3(-5.2f - i * 0.6f, 0.27f - i * 0.25f, 0f), new Vector3(0.7f, 0.55f - i * 0.25f, 4f), _stone);
            Crystals(root, c + new Vector3(3.5f, 1.1f, 3f), 1.1f, true);
            Crystals(root, c + new Vector3(2.5f, 1.1f, -3.4f), 0.9f, false);
            // lan can vòng quanh mép quảng trường cổng (phía ngoài)
            for (int i = 0; i < 9; i++)
            {
                float a = 20f + i * 20f;
                var p = new Vector3(26f, 4.5f, 50f) + Dir(a) * 10.5f;
                if (_kit) { var go = FairyKit.Place("Balustrade", root, p, a, 1f); if (go != null) go.transform.localScale = new Vector3(1.35f, 1f, 1f); }
            }
        }

        // ===================== Hậu cảnh: lâu đài học viện =====================
        static void CastleArea(Transform root)
        {
            var c = new Vector3(0f, 18f, 110f);
            _keepOut.Add((c + new Vector3(0f, 0f, 2f), 24f));
            // sân trước lát đá
            Prism(root, "Forecourt", 16, new Vector3(0f, 17.75f, 99f), 7.5f, 0.32f, _paving);
            Prism(root, "ForecourtRim", 16, new Vector3(0f, 17.6f, 99f), 8.1f, 0.4f, _stoneDark);
            _keepOut.Add((new Vector3(0f, 18f, 99f), 9f));
            if (_kit) FairyKit.Place("Castle", root, c, 0f, 1.2f);
            else Academy(root, c);
            // tháp phụ hai bên tạo nhiều lớp kiến trúc
            Tower(root, c + new Vector3(-28f, 0f, -2f), 14f, 2.6f, _roofPurple);
            Tower(root, c + new Vector3(28f, 0f, 0f), 17f, 2.8f, _roofBlue);
            Tower(root, c + new Vector3(-19f, 0f, 12f), 24f, 3f, _roofBlue);
            Tower(root, c + new Vector3(20f, 0f, 14f), 21f, 2.8f, _roofPurple);
            // tường thành nối tháp phụ
            Box(root, "CastleWallL", c + new Vector3(-24f, 3f, -1f), new Vector3(8f, 6f, 1.4f), _wall);
            Box(root, "CastleWallR", c + new Vector3(24f, 3f, -1f), new Vector3(8f, 6f, 1.4f), _wall);
            // vòng phép quanh tháp chính
            var ringHolder = new GameObject("MagicRing").transform;
            ringHolder.SetParent(root, false);
            ringHolder.localPosition = c + new Vector3(0f, 44f, 6f);
            ringHolder.localRotation = Quaternion.Euler(14f, 0f, 8f);
            var ring = LowPoly.Obj(ringHolder, "Ring", LowPoly.Torus(1f, 0.02f, 48, 3), Vector3.zero, Vector3.one * 13f, Quaternion.identity, _glowPurple);
            ring.AddComponent<SpinAxis>().speed = 18f;
            var ring2 = LowPoly.Obj(ringHolder, "Ring2", LowPoly.Torus(1f, 0.015f, 48, 3), Vector3.up * 1.5f, Vector3.one * 10f, Quaternion.Euler(0f, 0f, -10f), _glowCyan);
            ring2.AddComponent<SpinAxis>().speed = -26f;
            WorldKit.Particles("RingSparkle", ringHolder, Vector3.zero, new ParticleSpec
            { color = new Color(0.85f, 0.65f, 1f), colorB = Color.white, rate = 40, lifetime = 2f, speed = 0.3f, size = 0.3f, shape = ParticleSystemShapeType.Circle, radius = 13f, euler = new Vector3(-90f, 0f, 0f) });
            // biểu tượng phép lớn trước cổng chính
            var gate = WorldKit.Sprite("GateSigil", root, ArtLibrary.ArcaneCircle(), c + new Vector3(0f, 6.5f, -6.4f), 7f, new Color(0.6f, 0.85f, 1f, 0.95f), 2);
            gate.gameObject.AddComponent<Spin>().degreesPerSecond = 12f;
            WorldKit.PointLight(root, c + new Vector3(0f, 6f, -8f), new Color(0.55f, 0.7f, 1f), 3f, 12f);
            Banner(root, new Vector3(-6.5f, 18f, 96f), new Color(0.36f, 0.3f, 0.82f));
            Banner(root, new Vector3(6.5f, 18f, 96f), new Color(0.36f, 0.3f, 0.82f));
        }

        // ===================== Thác nước =====================
        static void Waterfalls(Transform root)
        {
            Waterfall(root, new Vector3(37.6f, 4.5f, 50f), Vector3.right, 30f);
            Waterfall(root, new Vector3(-5.2f, 7f, 46f), new Vector3(1f, 0f, -0.3f).normalized, 26f);
            Waterfall(root, new Vector3(28.6f, 9f, 71f), Vector3.right, 30f);
            Waterfall(root, new Vector3(27.6f, 18f, 104f), Vector3.right, 40f);
            Waterfall(root, new Vector3(-38.8f, 9f, 20f), Vector3.left, 32f);
            Waterfall(root, new Vector3(-27.6f, 18f, 104f), Vector3.left, 40f);
        }

        // ===================== Cây cối, bụi hoa, đá nhỏ =====================
        static void ScatterNature(Transform root, (string name, Vector3 c, float rx, float rz, float depth)[] islands)
        {
            foreach (var (name, c, rx, rz, _) in islands)
            {
                float area = rx * rz;
                int trees = Mathf.RoundToInt(area / 13f), bushes = Mathf.RoundToInt(area / 11f);
                for (int k = 0; k < trees + bushes; k++)
                {
                    float a = R(0f, Mathf.PI * 2f), rr = Mathf.Sqrt(R(0.05f, 1f)) * 0.86f;
                    var p = c + new Vector3(Mathf.Cos(a) * rx * rr, 0f, Mathf.Sin(a) * rz * rr);
                    if (!Free(p, k < trees ? 4.2f : 3.2f)) continue;
                    if (k < trees)
                    {
                        // phía trước (gần camera) dùng cây thấp để không che quảng trường
                        float s = p.z < 10f && Mathf.Abs(p.x) < 18f ? R(0.8f, 1f) : R(1f, 1.5f);
                        Tree(root, p, s);
                    }
                    else FlowerBush(root, p);
                    _keepOut.Add((p, k < trees ? 1.6f : 0.8f));
                }
                // thảm hoa nhỏ + khóm cỏ
                int patches = Mathf.RoundToInt(area / 9f);
                for (int k = 0; k < patches; k++)
                {
                    float a = R(0f, Mathf.PI * 2f), rr = Mathf.Sqrt(R(0.05f, 1f)) * 0.9f;
                    var p = c + new Vector3(Mathf.Cos(a) * rx * rr, 0f, Mathf.Sin(a) * rz * rr);
                    if (!Free(p, 2.7f)) continue;
                    if (Chance(0.6f)) FlowerPatch(root, p); else GrassTuft(root, p);
                }
                // đá nhỏ
                for (int k = 0; k < 3; k++)
                {
                    float a = R(0f, Mathf.PI * 2f);
                    var p = c + new Vector3(Mathf.Cos(a) * rx * 0.9f, 0f, Mathf.Sin(a) * rz * 0.9f);
                    if (Free(p, 2.5f)) Blob(root, "Rock", p + Vector3.up * 0.2f, new Vector3(R(0.8f, 1.6f), R(0.5f, 0.9f), R(0.8f, 1.4f)), _rock);
                }
            }
        }

        static void FlowerPatch(Transform root, Vector3 p)
        {
            var fm = _flowerMats[_rng.Next(_flowerMats.Length)];
            int n = _rng.Next(5, 10);
            for (int i = 0; i < n; i++)
            {
                var q = p + new Vector3(R(-0.9f, 0.9f), 0f, R(-0.9f, 0.9f));
                Prism(root, "Stem", 4, q, 0.03f, R(0.2f, 0.4f), _leafA);
                Blob(root, "Flower", q + Vector3.up * R(0.25f, 0.42f), Vector3.one * R(0.16f, 0.24f), Chance(0.8f) ? fm : _flowerMats[_rng.Next(_flowerMats.Length)]);
            }
        }

        static void GrassTuft(Transform root, Vector3 p)
        {
            var m = Chance(0.5f) ? _leafA : _leafB;
            for (int i = 0; i < 4; i++)
                Prism(root, "Tuft", 3, p + new Vector3(R(-0.3f, 0.3f), 0f, R(-0.3f, 0.3f)), R(0.08f, 0.14f), R(0.35f, 0.6f), m, 0f, R(0f, 120f));
        }

        /// <summary>Cột rune: trụ đá khắc ký hiệu, tinh thể phát sáng trên đỉnh.</summary>
        static void RuneObelisk(Transform root, Vector3 p, bool cyan)
        {
            Prism(root, "ObeliskBase", 4, p, 0.75f, 0.35f, _stoneDark, 1f, 45f);
            Prism(root, "Obelisk", 4, p + Vector3.up * 0.35f, 0.45f, 2.6f, _stone, 0.7f, 45f);
            var s = WorldKit.Sprite("Rune", root, ArtLibrary.ArcaneCircle(), p + new Vector3(0f, 1.7f, -0.36f), 0.55f, cyan ? new Color(0.5f, 0.9f, 1f) : new Color(0.8f, 0.6f, 1f), 3);
            s.transform.localRotation = Quaternion.identity;
            LowPoly.Obj(root, "ObeliskCrystal", LowPoly.Crystal(), p + Vector3.up * 3.05f, new Vector3(0.45f, 0.8f, 0.45f), Quaternion.identity, cyan ? _glowCyan : _glowPurple);
        }

        /// <summary>Đom đóm phép dọc đường đi (hạt sáng vàng / tím lơ lửng).</summary>
        static void PathMotes(Transform root)
        {
            for (float s = 8f; s < _routeArc[_routeArc.Count - 1]; s += 16f)
            {
                var p = RouteArc(s);
                WorldKit.Particles("Motes", root, p + Vector3.up * 1.5f, new ParticleSpec
                {
                    color = new Color(1f, 0.9f, 0.55f), colorB = new Color(0.8f, 0.65f, 1f), rate = 5, lifetime = 3.5f, speed = 0.25f, size = 0.09f,
                    shape = ParticleSystemShapeType.Sphere, radius = 4.5f, maxParticles = 30
                });
            }
        }

        static bool Free(Vector3 p, float pathClear)
        {
            foreach (var (c, r) in _keepOut)
                if (new Vector2(p.x - c.x, p.z - c.z).magnitude < r && Mathf.Abs(p.y - c.y) < 6f) return false;
            for (int i = 0; i < _route.Count; i += 2)
            {
                var q = _route[i];
                if (Mathf.Abs(q.y - p.y) < 3f && new Vector2(p.x - q.x, p.z - q.z).magnitude < pathClear) return false;
            }
            foreach (var seg in Route)
                if (seg.kind != PathKind.Road)
                {
                    var a = seg.pts[0]; var b = seg.pts[1];
                    var ab = new Vector2(b.x - a.x, b.z - a.z); var ap = new Vector2(p.x - a.x, p.z - a.z);
                    float t = Mathf.Clamp01(Vector2.Dot(ap, ab) / ab.sqrMagnitude);
                    if ((ap - ab * t).magnitude < pathClear + 0.5f) return false;
                }
            return true;
        }

        // ===================== Hậu cảnh xa =====================
        static void AcademyBackdrop(Transform root)
        {
            Prism(root, "SeaOfClouds", 28, new Vector3(0f, -30f, 50f), 460f, 0.5f, _seaOfClouds);
            // núi đá lớn hai bên lâu đài
            var mountains = new (Vector3 c, float r, float depth)[]
            {
                (new Vector3(-72f, 30f, 118f), 22f, 70f), (new Vector3(74f, 26f, 128f), 24f, 64f),
                (new Vector3(-42f, 40f, 150f), 20f, 80f), (new Vector3(44f, 36f, 160f), 22f, 78f),
                (new Vector3(-88f, 18f, 70f), 18f, 56f), (new Vector3(92f, 16f, 80f), 18f, 54f),
            };
            foreach (var (c, r, depth) in mountains)
            {
                var isl = IslandAt(root, c, r, r * 0.8f, depth, 22);
                isl.name = "Mountain";
                for (int t = 0; t < 8; t++) Tree(isl, new Vector3(R(-r, r) * 0.6f, 0f, R(-r, r) * 0.5f), R(1.8f, 2.6f));
                Waterfall(isl, new Vector3(c.x > 0 ? -r * 0.95f : r * 0.95f, 0f, -r * 0.3f), new Vector3(c.x > 0 ? -1f : 1f, 0f, 0f), depth * 0.7f);
            }
            // đảo nổi mũi đá nhọn phía dưới
            var floats = new (Vector3 p, float s, int what)[]
            {
                (new Vector3(-52f, 32f, 40f), 6f, 0), (new Vector3(-20f, 42f, 72f), 5f, 1), (new Vector3(54f, 30f, 72f), 7f, 2),
                (new Vector3(62f, 40f, 118f), 6f, 1), (new Vector3(-58f, 38f, 112f), 7f, 0), (new Vector3(24f, 46f, 132f), 5f, 1),
                (new Vector3(70f, 18f, 40f), 5f, 0), (new Vector3(-74f, 22f, 28f), 6f, 2),
            };
            foreach (var (p, s, what) in floats)
            {
                var isl = new GameObject("FloatingIsland").transform;
                isl.SetParent(root, false);
                isl.localPosition = p;
                IslandAt(isl, Vector3.zero, s, s * 0.85f, s * 2.6f, 16);
                if (what == 2 && _kit) FairyKit.Place("Windmill", isl, Vector3.zero, R(-30f, 30f), 1.1f);
                else if (what == 1 && _kit) FairyKit.Place("Cottage", isl, Vector3.zero, R(-30f, 30f), 0.8f);
                Tree(isl, new Vector3(s * 0.5f, 0f, s * 0.3f), R(0.9f, 1.3f));
                Tree(isl, new Vector3(-s * 0.5f, 0f, -s * 0.2f), R(0.8f, 1.1f));
                if (s >= 6f) Waterfall(isl, new Vector3(p.x > 0 ? -s * 0.95f : s * 0.95f, 0f, 0f), new Vector3(p.x > 0 ? -1f : 1f, 0f, 0f), s * 2.4f);
                isl.gameObject.AddComponent<Bob>().Init(0.6f, R(0.3f, 0.6f));
            }
            // mây ở nhiều khoảng cách
            for (int k = 0; k < 34; k++)
            {
                var p = new Vector3(R(-160f, 160f), R(-26f, -8f), R(-60f, 220f));
                if (Mathf.Abs(p.x) < 34f && p.z < 120f) continue;
                for (int b = 0; b < 4; b++) Blob(root, "CloudBank", p + new Vector3(b * R(6f, 10f), R(-2f, 3f), R(-4f, 4f)), new Vector3(R(12f, 20f), R(6f, 10f), R(10f, 16f)), _cloud);
            }
            for (int k = 0; k < 18; k++)
            {
                var p = new Vector3(R(-140f, 140f), R(48f, 72f), R(20f, 240f));
                for (int b = 0; b < 3; b++) Blob(root, "SkyCloud", p + new Vector3(b * R(4f, 7f), R(-1f, 2f), R(-2f, 2f)), new Vector3(R(9f, 14f), R(5f, 7f), R(8f, 11f)), _cloud);
            }
        }
    }

    /// <summary>Quay quanh trục Y cục bộ (vòng phép nằm ngang).</summary>
    public class SpinAxis : MonoBehaviour
    {
        public float speed = 20f;
        void Update() => transform.Rotate(0f, speed * Time.deltaTime, 0f, Space.Self);
    }
}
