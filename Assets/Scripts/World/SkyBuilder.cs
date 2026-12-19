using System.Collections.Generic;
using UnityEngine;

namespace RuneMathMage.World
{
    /// <summary>
    /// Map "Đảo bay": chuỗi đảo nổi ở nhiều độ cao nối nhau bằng cầu treo gỗ và bậc đá, lối đi đá lát rời trên cỏ,
    /// phế tích đá phủ rêu (cổng vòm, cột, tường, tháp), cây tán đỏ / xanh / thông, bụi hoa, hoa, cỏ, nấm, đèn lồng gỗ,
    /// thác nước, biển mây và đảo bay xa. Cây cỏ: Quaternius Stylized Nature MegaKit (CC0, Resources/QNature);
    /// đảo, cầu, phế tích: SkyKit tự dựng bằng Blender (Resources/SkyKit). Vật liệu là file .mat (SkyKitSetup) nên giữ đúng khi build.
    /// Đường đi là một đường cong 3D (z tăng dần) như map Học viện → dùng chung khung PathAt / đấu trường / camera sau lưng.
    /// </summary>
    public static class SkyBuilder
    {
        enum Kind { Road, Stairs, Bridge }

        // Đảo to, đoạn đường trên mỗi đảo dài 15–22 m: qua hết cầu rồi mới tới chỗ đánh boss
        static readonly (Kind kind, Vector3[] pts)[] Route =
        {
            (Kind.Road,   new[] { new Vector3(0f, 0f, -8f), new Vector3(0f, 0f, 0f), new Vector3(1.5f, 0f, 6f), new Vector3(3f, 0f, 11.8f) }),
            (Kind.Bridge, new[] { new Vector3(3f, 0f, 11.8f), new Vector3(9f, 0f, 23f) }),
            (Kind.Road,   new[] { new Vector3(9f, 0f, 23f), new Vector3(12f, 0f, 29f), new Vector3(13f, 0f, 35f), new Vector3(12.5f, 0f, 41.5f) }),
            (Kind.Stairs, new[] { new Vector3(12.5f, 0f, 41.5f), new Vector3(11.5f, 3f, 47.8f) }),
            (Kind.Road,   new[] { new Vector3(11.5f, 3f, 47.8f), new Vector3(9f, 3f, 53f), new Vector3(6f, 3f, 59f), new Vector3(3.6f, 3f, 65f), new Vector3(2.5f, 3f, 68.5f) }),
            (Kind.Bridge, new[] { new Vector3(2.5f, 3f, 68.5f), new Vector3(-6f, 3.5f, 80f) }),
            (Kind.Road,   new[] { new Vector3(-6f, 3.5f, 80f), new Vector3(-9.5f, 3.5f, 86f), new Vector3(-10f, 3.5f, 93f), new Vector3(-7.8f, 3.5f, 100f), new Vector3(-6.5f, 3.5f, 103f) }),
            (Kind.Bridge, new[] { new Vector3(-6.5f, 3.5f, 103f), new Vector3(2f, 3.5f, 114.5f) }),
            (Kind.Road,   new[] { new Vector3(2f, 3.5f, 114.5f), new Vector3(4.5f, 3.5f, 120f), new Vector3(4.5f, 3.5f, 127f), new Vector3(3.5f, 3.5f, 134f) }),
            (Kind.Stairs, new[] { new Vector3(3.5f, 3.5f, 134f), new Vector3(2.5f, 7f, 140.8f) }),
            (Kind.Road,   new[] { new Vector3(2.5f, 7f, 140.8f), new Vector3(1f, 7f, 147f), new Vector3(0f, 7f, 155f) }),
        };

        // đảo: model, tâm (mặt cỏ), tỉ lệ, góc xoay, bán kính model gốc
        static (string model, Vector3 c, float s, float yaw, float r)[] Islands = IslandDefs;
        static readonly List<GameObject> _islandGo = new List<GameObject>();
        static readonly (string model, Vector3 c, float s, float yaw, float r)[] IslandDefs =
        {
            ("IslandXL", new Vector3(0f, 0f, 0f),      1.35f, 0f,   9.5f),
            ("IslandL",  new Vector3(12f, 0f, 33f),     1.7f,  40f,  7f),
            ("IslandL",  new Vector3(8f, 3f, 58f),      1.7f,  160f, 7f),
            ("IslandXL", new Vector3(-9f, 3.5f, 91f),   1.35f, 70f,  9.5f),
            ("IslandL",  new Vector3(4f, 3.5f, 125f),   1.7f,  200f, 7f),
            ("IslandXL", new Vector3(0f, 7f, 154f),     1.5f,  20f,  9.5f),
            ("IslandM",  new Vector3(-16f, 1.5f, 27f),  1.2f,  10f,  5f),
            ("IslandS",  new Vector3(27f, 2f, 62f),     1.3f,  0f,   3.2f),
            ("IslandM",  new Vector3(21f, 5f, 100f),    1.1f,  90f,  5f),
            ("IslandS",  new Vector3(-24f, 6f, 132f),   1.3f,  0f,   3.2f),
        };

        static System.Random _rng;
        static float R(float a, float b) => a + (float)_rng.NextDouble() * (b - a);
        static bool Chance(float p) => _rng.NextDouble() < p;

        static readonly List<Vector3> _route = new List<Vector3>();
        static readonly List<float> _arc = new List<float>();
        static readonly List<Kind> _kind = new List<Kind>();
        static readonly List<(Vector3 c, float r)> _keepOut = new List<(Vector3, float)>();
        static readonly List<float> _battleArcs = new List<float>();
        static readonly Dictionary<string, Material> _mats = new Dictionary<string, Material>();

        public static bool Available => Resources.Load<GameObject>("SkyKit/IslandM") != null && Resources.Load<GameObject>("QNature/CommonTree_1") != null;

        static Material Mat(string name)
        {
            if (_mats.TryGetValue(name, out var m) && m != null) return m;
            m = Resources.Load<Material>("SkyKitMats/M_" + name);
            if (m == null) m = WorldKit.Lit(Color.magenta);
            _mats[name] = m;
            return m;
        }

        const int ProbeLayer = 29;
        static (Kind kind, Vector3[] pts)[] _routeDef;

        /// <summary>Mặt cỏ thật dưới điểm p (gần độ cao p.y): bắn tia từ trên xuống vào va chạm tạm của đảo.</summary>
        static bool Ground(Vector3 p, out float y)
        {
            y = p.y;
            var hits = Physics.RaycastAll(p + Vector3.up * 6f, Vector3.down, 12f, 1 << ProbeLayer, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            foreach (var h in hits)
            {
                if (h.normal.y < 0.55f) continue;              // vách đá, không phải mặt cỏ
                float d = Mathf.Abs(h.point.y - p.y);
                if (d < 1.2f && d < best) { best = d; y = h.point.y; }
            }
            return best < float.MaxValue;
        }

        /// <summary>Điểm mặt đất p bị đảo khác che phía trên (nằm dưới / trong khối đá của đảo cao hơn).</summary>
        static bool Covered(Vector3 p)
        {
            foreach (var h in Physics.RaycastAll(p + Vector3.up * 25f, Vector3.down, 24f, 1 << ProbeLayer, QueryTriggerInteraction.Ignore))
                if (h.point.y > p.y + 0.8f) return true;
            return false;
        }

        /// <summary>
        /// Chỗ có bậc thang: kéo đảo trên lại sát đảo dưới (theo hướng tâm–tâm) tới khi toàn bộ chiều dài thang nằm trên cỏ đảo dưới
        /// → vách đảo trên mọc lên từ mặt cỏ đảo dưới như một bậc địa hình, thang dựa vào vách, không còn khối thang treo qua khe trống.
        /// Lối đi trên đảo bị dời được dời theo.
        /// </summary>
        static void AlignStairIslands()
        {
            for (int i = 0; i < _routeDef.Length; i++)
            {
                if (_routeDef[i].kind != Kind.Stairs) continue;
                var pts = _routeDef[i].pts;
                int lo = NearestIsland(pts[0]), hi = NearestIsland(pts[1], lo);
                if (lo < 0 || hi < 0) continue;
                for (int it = 0; it < 40; it++)
                {
                    var cL = Islands[lo].c; var cU = Islands[hi].c;
                    var d = new Vector3(cU.x - cL.x, 0f, cU.z - cL.z).normalized;
                    var side = Vector3.Cross(Vector3.up, d);
                    var edgeU = EdgeFrom(cU, -d);
                    int steps = Mathf.Max(3, Mathf.RoundToInt((cU.y - cL.y) / 0.33f));
                    float run = steps * 0.5f + 1.2f;
                    bool ok = true;
                    for (float t = 0.3f; t <= run && ok; t += 0.4f)
                        foreach (var sd in new[] { -1.8f, 0f, 1.8f })
                        {
                            var q = edgeU - d * t + side * sd; q.y = cL.y;
                            if (!Ground(q, out float gy) || Mathf.Abs(gy - cL.y) > 0.7f) { ok = false; break; }
                        }
                    if (ok) break;
                    var delta = -d * 0.35f;
                    // dời đảo trên + lối đi trên nó
                    var isl = Islands[hi];
                    float rad = isl.r * isl.s;
                    for (int s2 = 0; s2 < _routeDef.Length; s2++)
                        for (int k = 0; k < _routeDef[s2].pts.Length; k++)
                        {
                            var q = _routeDef[s2].pts[k];
                            if (Mathf.Abs(q.y - isl.c.y) < 0.6f && new Vector2(q.x - isl.c.x, q.z - isl.c.z).magnitude < rad * 1.1f) _routeDef[s2].pts[k] = q + delta;
                        }
                    isl.c += delta; Islands[hi] = isl;
                    if (_islandGo[hi] != null) _islandGo[hi].transform.position += delta;
                    Physics.SyncTransforms();
                }
            }
        }

        /// <summary>Cả vùng tròn bán kính r quanh p đều nằm trên mặt cỏ (không lòi ra ngoài mép đảo).</summary>
        static bool OnTop(Vector3 p, float r)
        {
            if (!Ground(p, out float gy0) || Covered(new Vector3(p.x, gy0, p.z))) return false;
            if (r <= 0.01f) return true;
            for (int k = 0; k < 6; k++)
            {
                float a = k * Mathf.PI / 3f;
                if (!Ground(p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r, out _)) return false;
            }
            return true;
        }

        /// <summary>Hạ vật xuống vừa chạm mặt cỏ: đáy thật của lưới (bounds) đặt tại mặt đất − sink.</summary>
        static void Snap(GameObject go, float groundY, float sink)
        {
            if (go == null) return;
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            go.transform.position += Vector3.up * (groundY - sink - b.min.y);
        }

        /// <summary>Đặt vật trên mặt cỏ: chỉ đặt khi vùng chân (bán kính foot) nằm trọn trên đảo, rồi hạ vừa chạm đất.</summary>
        static GameObject PutGround(string path, Transform parent, Vector3 pos, float yaw, float scale, float foot, float sink)
        {
            if (!OnTop(pos, foot) || !Ground(pos, out float gy)) return null;
            var go = Put(path, parent, new Vector3(pos.x, gy, pos.z), yaw, scale);
            Snap(go, gy, sink);
            return go;
        }

        /// <summary>Đặt vật bắt buộc (cổng, tháp cuối map) rồi hạ vừa chạm mặt cỏ nếu dò được đất.</summary>
        static GameObject PutSnap(string path, Transform parent, Vector3 pos, float yaw, float scale, float sink)
        {
            var go = Put(path, parent, pos, yaw, scale);
            if (Ground(pos, out float gy)) Snap(go, gy, sink);
            return go;
        }

        /// <summary>Dời 2 đầu cầu vào trong đảo tới khi đầu cầu + 2 cột cầu đứng chắc trên mặt cỏ (không hở mép).</summary>
        /// <summary>Đầu cầu sau khi khớp vào đảo (cho công cụ chụp kiểm tra).</summary>
        public static readonly List<(Vector3 end, Vector3 inward)> BridgeEnds = new List<(Vector3, Vector3)>();

        /// <summary>Đầu bậc thang (cho công cụ chụp kiểm tra).</summary>
        public static readonly List<(Vector3 a, Vector3 b)> StairEnds = new List<(Vector3, Vector3)>();

        /// <summary>Đảo (trong danh sách Islands) có tâm gần điểm p nhất, cùng độ cao.</summary>
        static int NearestIsland(Vector3 p, int skip = -1)
        {
            int best = -1; float bd = float.MaxValue;
            for (int i = 0; i < Islands.Length; i++)
            {
                if (i == skip || Mathf.Abs(Islands[i].c.y - p.y) > 1.2f) continue;
                float d = new Vector2(Islands[i].c.x - p.x, Islands[i].c.z - p.z).magnitude;
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        /// <summary>Mép đảo: đi từ tâm c theo hướng d tới điểm cỏ cuối cùng (bỏ qua lỗ nhỏ trên mặt cỏ).</summary>
        static Vector3 EdgeFrom(Vector3 c, Vector3 d)
        {
            // mép MẶT CỎ PHẲNG (lệch < 15 cm so với mặt đảo): không tính viền cỏ rủ xuống ở mép
            float refY = Ground(c, out float cy) ? cy : c.y; // độ cao mặt cỏ thật ở tâm đảo
            var last = c; int miss = 0;
            for (float t = 0f; t < 40f; t += 0.1f)
            {
                var p = c + d * t;
                if (Ground(p, out float y) && Mathf.Abs(y - refY) < 0.15f) { last = new Vector3(p.x, y, p.z); miss = 0; }
                else if (++miss > 4) break;
            }
            return last;
        }

        /// <summary>
        /// Bậc thang: hướng từ tâm đảo dưới sang tâm đảo trên. Đỉnh thang = mép đảo trên (bậc cuối bằng đúng mặt cỏ),
        /// chân thang = lùi theo hướng đó một đoạn đủ cho các bậc, nằm trên mặt cỏ đảo dưới.
        /// </summary>
        static void FitStairs()
        {
            StairEnds.Clear();
            for (int i = 0; i < _routeDef.Length; i++)
            {
                if (_routeDef[i].kind != Kind.Stairs) continue;
                var pts = _routeDef[i].pts;
                int lo = NearestIsland(pts[0]), hi = NearestIsland(pts[1], lo);
                if (lo < 0 || hi < 0) continue;
                var cL = Islands[lo].c; var cU = Islands[hi].c;
                var d = new Vector3(cU.x - cL.x, 0f, cU.z - cL.z).normalized;
                var eU = EdgeFrom(cU, -d); var eL = EdgeFrom(cL, d);
                var top = eU + d * 0.6f;                         // đỉnh thang ăn vào cỏ đảo trên
                if (Ground(top, out float ty)) top.y = ty;
                float rise = top.y - cL.y;
                int steps = Mathf.Max(3, Mathf.RoundToInt(rise / 0.3f));
                float need = steps * 0.42f + TopLanding;          // chiều dài tối thiểu cho các bậc + chiếu nghỉ trên
                var foot = eL - d * 1.0f;                         // chân thang trên cỏ đảo dưới, cách mép 0,9 m
                float span = Vector3.Dot(new Vector3(top.x - foot.x, 0f, top.z - foot.z), d);
                if (span < need) foot -= d * (need - span);
                for (int k = 0; k < 10 && !OnTop(foot, 0.6f); k++) foot -= d * 0.3f;
                if (Ground(foot, out float fy)) foot.y = fy;
                pts[0] = foot; pts[1] = top;
                if (i > 0) { var prev = _routeDef[i - 1].pts; prev[prev.Length - 1] = foot; TrimRoad(prev, true); Approach(i - 1, true, foot, -d); }
                if (i + 1 < _routeDef.Length) { _routeDef[i + 1].pts[0] = top; TrimRoad(_routeDef[i + 1].pts, false); Approach(i + 1, false, top, d); }
                StairEnds.Add((foot, top));
            }
        }

        /// <summary>
        /// Cầu: hướng thẳng từ tâm đảo này sang tâm đảo kia (mép 2 đảo vuông góc với cầu → 2 bên đều nhau).
        /// Đo mép thật của từng đảo, đặt hàng cột cách mép 0,6 m; lùi vào thêm nếu 1 trong 2 cột chưa đứng trọn trên cỏ.
        /// </summary>
        static void FitBridgeEnds()
        {
            BridgeEnds.Clear(); Bridges.Clear();
            for (int i = 0; i < _routeDef.Length; i++)
            {
                if (_routeDef[i].kind != Kind.Bridge) continue;
                var pts = _routeDef[i].pts;
                int ia = NearestIsland(pts[0]), ib = NearestIsland(pts[1], ia);
                if (ia < 0 || ib < 0) continue;
                var cA = Islands[ia].c; var cB = Islands[ib].c;
                var d = new Vector3(cB.x - cA.x, 0f, cB.z - cA.z).normalized;
                var side = Vector3.Cross(Vector3.up, d);
                var eA = EdgeFrom(cA, d); var eB = EdgeFrom(cB, -d);
                Vector3 Post(Vector3 e, Vector3 inward)
                {
                    for (float inset = 1.1f; inset < 4.5f; inset += 0.15f)
                    {
                        var p = e + inward * inset;
                        if (OnTop(p + side * BridgeHalf, 0.3f) && OnTop(p - side * BridgeHalf, 0.3f) && OnTop(p, 0.3f))
                        {
                            if (Ground(p, out float y)) p.y = y;
                            return p;
                        }
                    }
                    return e + inward * 0.6f;
                }
                var pA = Post(eA, -d); var pB = Post(eB, d);
                pts[0] = pA; pts[1] = pB;
                Bridges.Add((pA, pB));
                BridgeEnds.Add((pA, -d)); BridgeEnds.Add((pB, d));
                if (i > 0) { var prev = _routeDef[i - 1].pts; prev[prev.Length - 1] = pA; TrimRoad(prev, true); Approach(i - 1, true, pA, -d); }
                if (i + 1 < _routeDef.Length) { _routeDef[i + 1].pts[0] = pB; TrimRoad(_routeDef[i + 1].pts, false); Approach(i + 1, false, pB, d); }
            }
        }

        /// <summary>
        /// Lối đi trên đảo vào thẳng đầu cầu / thang: chèn 2 điểm thẳng hàng với cầu (cách đầu cầu 1,2 m và 3 m về phía trong đảo),
        /// bỏ các điểm cũ nằm trong khoảng đó → đường cong chỉ uốn sau đoạn thẳng, đá lát nằm đúng giữa lối vào cầu.
        /// </summary>
        static void Approach(int seg, bool atEnd, Vector3 anchor, Vector3 inward)
        {
            if (seg < 0 || seg >= _routeDef.Length || _routeDef[seg].kind != Kind.Road) return;
            var list = new List<Vector3>(_routeDef[seg].pts);
            if (!atEnd) list.Reverse();                      // xử lý như thể đầu cầu ở cuối danh sách
            list.RemoveAt(list.Count - 1);
            for (int k = list.Count - 1; k >= 1; k--)
                if (new Vector2(list[k].x - anchor.x, list[k].z - anchor.z).magnitude < 4.2f) list.RemoveAt(k);
            Vector3 G(Vector3 q) { if (Ground(q, out float y)) q.y = y; else q.y = anchor.y; return q; }
            list.Add(G(anchor + inward * 3f));
            list.Add(G(anchor + inward * 1.2f));
            list.Add(anchor);
            if (!atEnd) list.Reverse();
            _routeDef[seg] = (Kind.Road, list.ToArray());
        }

        /// <summary>Bỏ các điểm giữa của đoạn đường quá sát đầu cầu/thang mới (tránh đường gấp khúc quay ngược).</summary>
        static void TrimRoad(Vector3[] pts, bool atEnd)
        {
            if (pts.Length <= 2) return;
            var keep = new List<Vector3>(pts);
            var anchor = atEnd ? keep[keep.Count - 1] : keep[0];
            for (int k = keep.Count - 2; k >= 1; k--)
                if (new Vector2(keep[k].x - anchor.x, keep[k].z - anchor.z).magnitude < 2.5f) keep.RemoveAt(k);
            for (int k = 0; k < pts.Length; k++) pts[k] = keep[Mathf.Min(k, keep.Count - 1)];
        }

        const float TopLanding = 1.5f;      // chiếu nghỉ đá ở đỉnh thang: trùm qua viền cỏ rủ của đảo trên
        const float BridgeHalf = 1.1f;      // nửa khoảng cách 2 cột cầu
        static readonly List<(Vector3 a, Vector3 b)> Bridges = new List<(Vector3, Vector3)>();

        /// <summary>Mặt ván cầu tại t ∈ [0,1]: võng giữa nhịp, nhưng không bao giờ thấp hơn mặt cỏ (đoạn còn trên đảo nằm sát cỏ).</summary>
        static Vector3 DeckAt(Vector3 a, Vector3 b, float t)
        {
            var p = Vector3.Lerp(a, b, t) + Vector3.up * (0.08f - Sag * 4f * t * (1f - t));
            if (Ground(p, out float gy) && p.y < gy + 0.08f) p.y = gy + 0.08f;
            return p;
        }

        static GameObject Put(string path, Transform parent, Vector3 pos, float yaw = 0f, float scale = 1f)
        {
            var prefab = Resources.Load<GameObject>(path);
            if (prefab == null) return null;
            int slash = path.LastIndexOf('/');
            var holder = new GameObject(path.Substring(slash + 1)).transform;
            holder.SetParent(parent, false);
            holder.localPosition = pos;
            holder.localRotation = Quaternion.Euler(0f, yaw, 0f);
            holder.localScale = Vector3.one * scale;
            var go = Object.Instantiate(prefab, holder);
            go.name = holder.name + "_mesh";
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return holder.gameObject;
        }

        static Transform Group(Transform root, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            return t;
        }

        // ===================== Đường đi =====================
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
            for (int i = 1; i < _arc.Count; i++)
                if (_arc[i] >= s) return Vector3.Lerp(_route[i - 1], _route[i], Mathf.InverseLerp(_arc[i - 1], _arc[i], s));
            return _route[_route.Count - 1];
        }

        const float Sag = 0.6f; // độ võng cầu (khớp build_bridge.py)

        static List<Vector3> SampleSeg((Kind kind, Vector3[] pts) seg)
        {
            var o = new List<Vector3>();
            var p = seg.pts;
            if (seg.kind == Kind.Bridge)
            {
                int n = Mathf.CeilToInt((p[1] - p[0]).magnitude / 0.4f);
                for (int i = 0; i <= n; i++)
                {
                    float t = (float)i / n;
                    o.Add(DeckAt(p[0], p[1], t));
                }
                return o;
            }
            if (seg.kind == Kind.Stairs || p.Length == 2)
            {
                int n = Mathf.Max(2, Mathf.CeilToInt((p[p.Length - 1] - p[0]).magnitude / 0.4f));
                for (int i = 0; i <= n; i++) o.Add(Vector3.Lerp(p[0], p[p.Length - 1], (float)i / n));
                return o;
            }
            for (int i = 0; i < p.Length - 1; i++)
            {
                var p0 = p[Mathf.Max(0, i - 1)]; var p1 = p[i]; var p2 = p[i + 1]; var p3 = p[Mathf.Min(p.Length - 1, i + 2)];
                int n = Mathf.Max(2, Mathf.CeilToInt((p2 - p1).magnitude / 0.4f));
                for (int k = 0; k < n; k++)
                {
                    float t = (float)k / n;
                    o.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t + (-p0 + 3f * p1 - 3f * p2 + p3) * t * t * t));
                }
            }
            o.Add(p[p.Length - 1]);
            return o;
        }

        static float HalfWidth(Kind k) => k == Kind.Bridge ? 0.95f : k == Kind.Stairs ? 1.4f : 1.7f;

        static Vector3 SideOf(List<Vector3> pts, int i)
        {
            var a = pts[Mathf.Max(0, i - 1)]; var b = pts[Mathf.Min(pts.Count - 1, i + 1)];
            var d = b - a; d.y = 0f;
            if (d.sqrMagnitude < 1e-6f) d = Vector3.forward;
            return Vector3.Cross(Vector3.up, d.normalized);
        }

        // ===================== Dựng =====================
        public static WorldLayout Build(Transform parent, IReadOnlyList<Color> bossThemes)
        {
            var layout = new WorldLayout();
            var root = new GameObject("Map").transform;
            root.SetParent(parent, false);
            layout.root = root;
            _rng = new System.Random(41);
            _keepOut.Clear(); _mats.Clear();

            var gTerrain = Group(root, "Islands");
            var gPath = Group(root, "Path");
            var gRuins = Group(root, "Ruins");
            var gNature = Group(root, "Nature");
            var gBack = Group(root, "Backdrop");

            // ---- Đảo trước + va chạm TẠM để dò mặt cỏ thật (đặt vật vừa chạm đất, không tràn khỏi mép đảo) ----
            var probes = new List<Collider>();
            Islands = ((string, Vector3, float, float, float)[])IslandDefs.Clone();
            _islandGo.Clear();
            foreach (var isl in Islands)
            {
                var go = Put("SkyKit/" + isl.model, gTerrain, isl.c, isl.yaw, isl.s);
                _islandGo.Add(go);
                if (go == null) continue;
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                {
                    if (mf.sharedMesh == null) continue;
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    mf.gameObject.layer = ProbeLayer;
                    probes.Add(mc);
                }
            }
            Physics.SyncTransforms();
            _routeDef = new (Kind, Vector3[])[Route.Length];
            for (int i = 0; i < Route.Length; i++) _routeDef[i] = (Route[i].kind, (Vector3[])Route[i].pts.Clone());
            FitBridgeEnds();
            FitStairs();

            _route.Clear(); _arc.Clear(); _kind.Clear();
            var segSamples = new List<List<Vector3>>();
            foreach (var seg in _routeDef)
            {
                var s = SampleSeg(seg);
                segSamples.Add(s);
                foreach (var p in s)
                    if (_route.Count == 0 || p.z > _route[_route.Count - 1].z + 0.01f) { _route.Add(p); _kind.Add(seg.kind); }
            }
            _arc.Add(0f);
            for (int i = 1; i < _route.Count; i++) _arc.Add(_arc[i - 1] + (_route[i] - _route[i - 1]).magnitude);
            layout.spawn = _route[0] + Vector3.up * 0.1f;
            layout.PathAt = RouteAt;
            layout.zones.Add(new Zone { minZ = -100, maxZ = 9999, fog = FairyBuilder.FogColor, ambient = FairyBuilder.AmbientColor });

            // Chỗ đánh boss tính TRƯỚC: dọn trống quanh pháp sư, camera sau vai và boss (không cây, đèn, đá chắn)
            int n = Mathf.Max(1, bossThemes.Count);
            var stops = BattleStops(n);
            _battleArcs.Clear();
            foreach (var sb in stops)
            {
                _battleArcs.Add(sb);
                var bp = RouteArc(sb); var pp = RouteArc(sb - 7f);
                var fwd = bp - pp; fwd.y = 0f; fwd.Normalize();
                var right = Vector3.Cross(Vector3.up, fwd);
                _keepOut.Add((bp, 4f)); _keepOut.Add((pp, 3.5f)); _keepOut.Add((pp - fwd * 3.1f + right * 1.05f, 3f));
            }
            WalkSurface(gPath);
            for (int i = 0; i < _routeDef.Length; i++)
            {
                var seg = _routeDef[i];
                if (seg.kind == Kind.Road) SteppingStones(gPath, segSamples[i]);
                else if (seg.kind == Kind.Stairs) StoneStairs(gPath, seg.pts[0], seg.pts[1]);
                else RopeBridge(gPath, seg.pts[0], seg.pts[1]);
            }
            Lanterns(gPath);
            Ruins(gRuins);
            for (int i = 0; i < Islands.Length; i++) Scatter(gNature, Islands[i], i >= 6);
            Waterfalls(gTerrain);
            Backdrop(gBack);
            SkyDome.Create(root);
            // bỏ va chạm tạm của đảo (đi lại dùng mặt đi riêng; tránh va đầu vào mép cỏ rủ khi lên bậc thang)
            foreach (var c in probes) if (c != null) { if (Application.isPlaying) Object.Destroy(c); else Object.DestroyImmediate(c); }

            AddArenas(layout, stops, bossThemes);
            return layout;
        }

        static void AddArenas(WorldLayout layout, float[] stops, IReadOnlyList<Color> bossThemes)
        {
            for (int i = 0; i < stops.Length; i++)
            {
                var boss = RouteArc(stops[i]);
                var player = RouteArc(stops[i] - 7f);
                var trig = RouteArc(stops[i] - 15f);
                layout.arenas.Add(new ArenaInfo
                {
                    index = i, center = (boss + player) * 0.5f,
                    bossSpot = boss + Vector3.up * 0.05f, playerSpot = player + Vector3.up * 0.1f,
                    minZ = trig.z, maxZ = boss.z + 1f, triggerZ = trig.z, theme = i < bossThemes.Count ? bossThemes[i] : Color.white
                });
            }
            for (int i = 0; i < _route.Count; i += 3)
                layout.footprint.Add(new Rect(_route[i].x - 1.6f, _route[i].z - 1.6f, 3.2f, 3.2f));
        }

        // ===================== Map đã "nướng" vào Scene =====================
        /// <summary>Đường đi hiện tại (điểm + loại đoạn) để lưu vào map nướng trong Scene.</summary>
        public static void SnapshotRoute(List<Vector3> pts, List<int> kinds)
        {
            pts.Clear(); kinds.Clear();
            pts.AddRange(_route);
            foreach (var k in _kind) kinds.Add((int)k);
        }

        /// <summary>Khung trận đấu từ đường đi đã lưu (map nướng): chỗ đánh boss tính lại theo số boss của trận.</summary>
        public static WorldLayout LayoutFromRoute(Transform root, List<Vector3> pts, List<int> kinds, IReadOnlyList<Color> bossThemes)
        {
            _route.Clear(); _kind.Clear(); _arc.Clear();
            _route.AddRange(pts);
            foreach (var k in kinds) _kind.Add((Kind)k);
            _arc.Add(0f);
            for (int i = 1; i < _route.Count; i++) _arc.Add(_arc[i - 1] + (_route[i] - _route[i - 1]).magnitude);
            var layout = new WorldLayout { root = root };
            layout.spawn = _route[0] + Vector3.up * 0.1f;
            layout.PathAt = RouteAt;
            layout.zones.Add(new Zone { minZ = -100, maxZ = 9999, fog = FairyBuilder.FogColor, ambient = FairyBuilder.AmbientColor });
            AddArenas(layout, BattleStops(Mathf.Max(1, bossThemes.Count)), bossThemes);
            return layout;
        }

        /// <summary>Chỗ đánh hợp lệ: từ chỗ camera đứng (≈ 11,5 m trước boss) tới sau boss đều là lối đá trên đảo (đã qua hết cầu / bậc thang).</summary>
        static bool OpenStop(float sb, float back = 11.5f)
        {
            if (sb < 24f) return false;
            for (int i = 0; i < _route.Count; i++)
            {
                if (_arc[i] < sb - back || _arc[i] > sb + 2f) continue;
                if (_kind[i] != Kind.Road) return false;
            }
            return true;
        }

        /// <summary>
        /// Chọn n chỗ đánh boss (boss cuối ở cuối map). Ưu tiên chỗ có cả khoảng camera 11,5 m phía sau là lối đá;
        /// thiếu chỗ thì nới dần (khoảng phía sau ngắn lại, các boss gần nhau hơn) nhưng boss + pháp sư LUÔN đứng trên lối đá, không bao giờ trên cầu / bậc thang.
        /// </summary>
        static float[] BattleStops(int n)
        {
            float total = _arc[_arc.Count - 1], last = total - 1f;
            foreach (var back in new[] { 11.5f, 9f, 7.5f })
                for (float d = 24f; d >= 7f; d -= 1f)
                {
                    var valid = new List<float>();
                    for (float s = 0f; s <= last; s += 0.5f) if (OpenStop(s, back)) valid.Add(s);
                    var t = new List<float> { last };
                    foreach (var s in valid)
                    {
                        if (t.Count >= n) break;
                        bool ok = true;
                        foreach (var c in t) if (Mathf.Abs(s - c) < d) { ok = false; break; }
                        if (ok) t.Add(s);
                    }
                    if (t.Count >= n) { t.Sort(); return t.GetRange(t.Count - n, n).ToArray(); }
                }
            // bất đắc dĩ: rải đều nhưng chỉ chọn điểm trên lối đá
            var o = new List<float> { last };
            for (int i = 0; o.Count < n && i < 400; i++)
            {
                float s = Mathf.Lerp(30f, last - 8f, (float)(o.Count - 1) / Mathf.Max(1, n - 1));
                while (s < last && !OpenStop(s, 7.5f)) s += 0.5f;
                o.Add(Mathf.Min(s, last - 1f));
            }
            o.Sort();
            return o.ToArray();
        }

        /// <summary>Mặt đi vô hình theo tuyến (đi êm trên đá lát, bậc thang, cầu võng) + tường vô hình 2 mép (camera bỏ qua).</summary>
        static void WalkSurface(Transform root)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            var wl = new List<Vector3>(); var wt = new List<int>();
            for (int i = 0; i < _route.Count; i++)
            {
                var s = SideOf(_route, i);
                float hw = HalfWidth(_kind[i]);
                var p = _route[i] + Vector3.up * 0.12f;
                v.Add(p - s * (hw + 0.3f)); v.Add(p + s * (hw + 0.3f));
                foreach (var sd in new[] { -1f, 1f })
                {
                    var e = _route[i] + s * sd * (hw + 0.25f);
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
            var wg = new GameObject("PathWalls") { layer = FairyBuilder.WallLayer }; wg.transform.SetParent(root, false);
            wg.AddComponent<MeshCollider>().sharedMesh = wm;
            var b0 = _route[0];
            var bound = new GameObject("Bound") { layer = FairyBuilder.WallLayer }; bound.transform.SetParent(root, false);
            bound.transform.localPosition = b0 + new Vector3(0f, 1f, -1.2f);
            bound.AddComponent<BoxCollider>().size = new Vector3(6f, 3f, 0.4f);
        }

        static readonly string[] PathStones = { "RockPath_Round_Small_1", "RockPath_Round_Small_2", "RockPath_Round_Small_3", "RockPath_Square_Small_1", "RockPath_Square_Small_2", "RockPath_Round_Thin", "RockPath_Round_Wide" };

        /// <summary>Lối đi đá lát rời: từng phiến đá so le trên cỏ, thỉnh thoảng có sỏi bên đường.</summary>
        static void SteppingStones(Transform root, List<Vector3> pts)
        {
            // 2 đầu đoạn (sát đầu cầu / thang): lát kín cả 2 bên lối, không để khoảng cỏ trống trước cầu
            foreach (var (pi, pj) in new[] { (0, Mathf.Min(2, pts.Count - 1)), (pts.Count - 1, Mathf.Max(0, pts.Count - 3)) })
            {
                var e = pts[pi]; var dd = pts[pj] - e; dd.y = 0f; if (dd.sqrMagnitude < 1e-4f) continue; dd.Normalize();
                var sd = Vector3.Cross(Vector3.up, dd);
                foreach (var along in new[] { 0.45f, 1.05f })
                    foreach (var off in new[] { -0.5f, 0.5f })
                        PutGround("QNature/" + PathStones[_rng.Next(3)], root, e + dd * along + sd * (off + R(-0.08f, 0.08f)), R(0f, 360f), R(0.9f, 1.1f), 0.45f, 0.03f);
            }
            float acc = 0f; int k = 0;
            float total = 0f; for (int i = 1; i < pts.Count; i++) total += (pts[i] - pts[i - 1]).magnitude;
            float run = 0f;
            for (int i = 1; i < pts.Count; i++)
            {
                float stepLen = (pts[i] - pts[i - 1]).magnitude;
                acc += stepLen; run += stepLen;
                if (run < 1.5f || run > total - 1.5f) continue; // 2 đầu đã lát riêng ở trên
                if (acc < 1.15f) continue;
                acc = 0f; k++;
                var s = SideOf(pts, i);
                var p = pts[i] + s * ((k % 2 == 0 ? 0.55f : -0.5f) + R(-0.15f, 0.15f));
                bool onLanding = false; // không lát đá đè lên sàn gỗ đầu cầu
                foreach (var (end, inward) in BridgeEnds)
                {
                    var c = end - inward * 0.3f; // chỉ chừa phần ván cầu (phía ngoài hàng cột)
                    if (new Vector2(p.x - c.x, p.z - c.z).magnitude < 0.5f && Mathf.Abs(p.y - c.y) < 1.5f) onLanding = true;
                }
                if (onLanding) continue;
                var name = PathStones[_rng.Next(PathStones.Length)];
                PutGround("QNature/" + name, root, p, R(0f, 360f), R(1.05f, 1.35f), 0.75f, 0.03f);
                if (Chance(0.5f)) PutGround("QNature/" + PathStones[_rng.Next(3)], root, pts[i] - s * ((k % 2 == 0 ? 0.55f : -0.5f)) * 0.9f, R(0f, 360f), R(0.8f, 1.05f), 0.6f, 0.03f);
                if (Chance(0.25f)) PutGround("QNature/Pebble_Round_" + _rng.Next(1, 6), root, pts[i] + s * (Chance(0.5f) ? 1.9f : -1.9f), R(0f, 360f), R(1.2f, 2f), 0.3f, 0.02f);
            }
        }

        static Vector3 FlatDir(Vector3 a, Vector3 b) { var d = b - a; d.y = 0f; return d.normalized; }

        /// <summary>Bậc đá phế tích: từng bậc khối đá (đặc tới đất), đá viền sẫm 2 bên, đèn lồng ở đầu thang.</summary>
        /// <summary>
        /// Cầu thang đá bắc qua khe giữa 2 đảo: chân thang đặt trên cỏ đảo dưới, bậc trên cùng ăn vào cỏ đảo trên (có chiếu nghỉ phẳng bằng mặt cỏ).
        /// Bên dưới là bản thang dày 0,55 m theo độ dốc (không phải khối đá treo); đoạn còn trên đất thì bậc đặc xuống tận cỏ.
        /// Gờ đá 2 bên liền mạch; giữa khe có trụ đá chống, đáy thu nhọn như đá nổi.
        /// </summary>
        static void StoneStairs(Transform root, Vector3 a, Vector3 b)
        {
            var dir = FlatDir(a, b);
            var bTop = b;                                      // đỉnh thật (trên cỏ đảo trên)
            b = bTop - dir * TopLanding; b.y = bTop.y;         // các bậc kết thúc ở đầu chiếu nghỉ
            float run = new Vector2(b.x - a.x, b.z - a.z).magnitude, rise = b.y - a.y;
            int steps = Mathf.Max(3, Mathf.RoundToInt(rise / 0.3f));
            var rot = Quaternion.LookRotation(dir);
            var side = Vector3.Cross(Vector3.up, dir);
            var g = new GameObject("StoneStairs").transform; g.SetParent(root, false);
            const float W = 2.8f, Slab = 0.55f;
            // phần bằng ở chân (nếu đường dài hơn số bậc cần): chiếu nghỉ dưới
            float stepRun = Mathf.Min(0.6f, run / steps);
            float flatRun = run - stepRun * steps;
            if (flatRun > 0.05f)
            {
                var c = a + dir * (flatRun * 0.5f);
                LowPoly.Obj(g, "StairLanding", LowPoly.Box(), new Vector3(c.x, a.y - 0.35f, c.z), new Vector3(W, 0.4f, flatRun + 0.04f), rot, Mat("RuinStone"));
            }
            var s0 = a + dir * flatRun;
            float sh = rise / steps;
            var gapMids = new List<Vector3>();
            for (int i = 0; i < steps; i++)
            {
                var c = s0 + dir * (stepRun * (i + 0.5f));
                float top = a.y + sh * (i + 1);
                float bottom = top - sh - Slab;                    // bản thang mỏng theo độ dốc
                bool onGround = Ground(new Vector3(c.x, a.y, c.z), out float gy) && Mathf.Abs(gy - a.y) < 0.15f; // chỉ mặt cỏ phẳng mới đặc xuống
                bool onUpper = Ground(new Vector3(c.x, b.y, c.z), out float uy) && Mathf.Abs(uy - b.y) < 0.15f;
                if (onGround) bottom = Mathf.Min(bottom, gy - 0.3f);   // còn trên đảo dưới: đặc xuống tận cỏ
                else if (!onUpper) gapMids.Add(new Vector3(c.x, bottom, c.z));
                LowPoly.Obj(g, "Step", LowPoly.Box(), new Vector3(c.x, bottom, c.z), new Vector3(W, top - bottom, stepRun + 0.03f), rot, Mat(i % 3 == 0 ? "RuinStoneDark" : "RuinStone"));
                foreach (var sd in new[] { -1f, 1f })
                    LowPoly.Obj(g, "StairSide", LowPoly.Box(), new Vector3(c.x, bottom - 0.05f, c.z) + side * sd * (W * 0.5f + 0.2f), new Vector3(0.4f, top + 0.3f - bottom + 0.05f, stepRun + 0.03f), rot, Mat("RuinStoneDark"));
            }
            // chiếu nghỉ trên: phẳng bằng mặt cỏ đảo trên, nối liền vào lối đá
            {
                // khối đá đặc từ đầu bậc trên cùng tới 0,3 m trong cỏ đảo trên, mặt bằng mặt cỏ, đáy sâu 2 m: trùm kín viền cỏ rủ
                float gy = Ground(bTop, out float y) ? y : bTop.y;
                float len = TopLanding + 0.3f;
                var c = b + dir * (len * 0.5f);
                LowPoly.Obj(g, "StairTop", LowPoly.Box(), new Vector3(c.x, gy - 2f, c.z), new Vector3(W + 0.8f, 2.03f, len), rot, Mat("RuinStone"));
                foreach (var sd in new[] { -1f, 1f })
                    LowPoly.Obj(g, "StairTopSide", LowPoly.Box(), new Vector3(c.x, gy - 2f, c.z) + side * sd * (W * 0.5f + 0.4f), new Vector3(0.4f, 2.33f, len), rot, Mat("RuinStoneDark"));
            }
            // trụ đá chống giữa khe (đáy nhọn)
            if (gapMids.Count > 0)
            {
                var m = gapMids[gapMids.Count / 2];
                float h = 2.6f;
                LowPoly.Obj(g, "StairPier", LowPoly.Box(), m - Vector3.up * h, new Vector3(W - 0.4f, h + 0.05f, 1.1f), rot, Mat("RuinStoneDark"));
                LowPoly.Obj(g, "StairPierTip", LowPoly.Pyramid(), m - Vector3.up * h, new Vector3(W - 0.4f, 1.6f, 1.1f), rot * Quaternion.Euler(180f, 0f, 0f), Mat("RuinStoneDark")); // úp ngược: mũi nhọn chĩa xuống
            }
            foreach (var sd in new[] { -1f, 1f }) PutGround("SkyKit/LanternPost", root, bTop + side * sd * 2.3f + dir * 0.6f, Mathf.Atan2(-side.x * sd, -side.z * sd) * Mathf.Rad2Deg, 1f, 0.3f, 0.05f);
            _keepOut.Add(((a + b) * 0.5f, run * 0.5f + 1.5f));
        }

        /// <summary>
        /// Cầu treo dựng từng tấm ván bằng code (không kéo giãn model): ván theo mặt cầu võng, đoạn nằm trên đảo thì ván nằm SÁT cỏ;
        /// 4 cột gỗ đối xứng 2 đầu (đứng trên cỏ), tay vịn dây thừng võng nhẹ nối cột sang cột, dây treo dọc, dây đỡ dưới mép ván.
        /// </summary>
        static void RopeBridge(Transform root, Vector3 a, Vector3 b)
        {
            var dir = FlatDir(a, b);
            var side = Vector3.Cross(Vector3.up, dir);
            float len = (b - a).magnitude;
            var g = new GameObject("RopeBridge").transform; g.SetParent(root, false);
            int n = Mathf.Max(4, Mathf.RoundToInt(len / 0.42f));
            string[] woods = { "Wood1", "Wood2", "Wood3" };
            for (int i = 0; i < n; i++)
            {
                float t = (i + 0.5f) / n;
                var p = DeckAt(a, b, t);
                var q = DeckAt(a, b, Mathf.Min(1f, t + 0.02f)) - DeckAt(a, b, Mathf.Max(0f, t - 0.02f));
                var rot = Quaternion.LookRotation(q.normalized) * Quaternion.Euler(0f, R(-2.5f, 2.5f), 0f);
                LowPoly.Obj(g, "Plank", LowPoly.Box(), p - Vector3.up * 0.06f, new Vector3(BridgeHalf * 2f - 0.15f + R(-0.08f, 0.04f), 0.1f, len / n * 0.82f), rot, Mat(woods[_rng.Next(3)]));
            }
            // dầm đỡ dưới 2 mép ván
            foreach (var sd in new[] { -1f, 1f }) Rope(g, k => DeckAt(a, b, k) + side * sd * (BridgeHalf - 0.15f) - Vector3.up * 0.13f, 0.07f, "WoodDark");
            // cột 2 đầu
            foreach (var e in new[] { a, b })
                foreach (var sd in new[] { -1f, 1f })
                {
                    var p = e + side * sd * BridgeHalf;
                    float gy = Ground(p, out float y) ? y : e.y;
                    var bp = new Vector3(p.x, gy - 0.5f, p.z); // cắm sâu: không hở chân ở chỗ cỏ rủ / mép đảo
                    LowPoly.Obj(g, "BridgePost", LowPoly.Prism(8, 1f, 0.85f), bp, new Vector3(0.18f, 1.9f, 0.18f), Quaternion.identity, Mat("WoodDark"));
                    LowPoly.Obj(g, "BridgePostCap", LowPoly.Prism(8, 1f, 0f), bp + Vector3.up * 1.9f, new Vector3(0.18f, 0.24f, 0.18f), Quaternion.identity, Mat("WoodDark"));
                    for (int k = 0; k < 3; k++)
                        LowPoly.Obj(g, "PostRope", LowPoly.Prism(8, 1f, 1f), bp + Vector3.up * (1.3f + k * 0.09f), new Vector3(0.185f, 0.05f, 0.175f), Quaternion.identity, Mat("Rope"));
                }
            // tay vịn: từ đỉnh cột bên này sang cột bên kia, võng nhẹ theo mặt cầu
            float RailY(Vector3 e) => (Ground(e, out float y) ? y : e.y) - 0.5f + 1.6f;
            float ya = RailY(a), yb = RailY(b);
            foreach (var sd in new[] { -1f, 1f })
            {
                System.Func<float, Vector3> rail = k =>
                {
                    var flat = Vector3.Lerp(a, b, k) + side * sd * BridgeHalf;
                    flat.y = Mathf.Lerp(ya, yb, k) - Sag * 0.7f * 4f * k * (1f - k);
                    return flat;
                };
                Rope(g, rail, 0.05f, "Rope");
                int hn = Mathf.Max(2, Mathf.RoundToInt(len / 1.2f));
                for (int h = 1; h < hn; h++)
                {
                    float k = (float)h / hn;
                    var top = rail(k); var bot = DeckAt(a, b, k) + side * sd * (BridgeHalf - 0.12f);
                    var mid = (top + bot) * 0.5f; var dv = top - bot;
                    LowPoly.Obj(g, "Hanger", LowPoly.Box(), mid - dv * 0.5f, new Vector3(0.035f, dv.magnitude, 0.035f), Quaternion.FromToRotation(Vector3.up, dv.normalized), Mat("Rope"));
                }
            }
            _keepOut.Add((a, 2f)); _keepOut.Add((b, 2f));
        }

        /// <summary>Dây / dầm: chuỗi đoạn hộp mảnh nối các điểm f(k), k = 0..1.</summary>
        static void Rope(Transform g, System.Func<float, Vector3> f, float thick, string mat)
        {
            const int segs = 16;
            var prev = f(0f);
            for (int i = 1; i <= segs; i++)
            {
                var cur = f((float)i / segs);
                var dv = cur - prev;
                LowPoly.Obj(g, "RopeSeg", LowPoly.Box(), (prev + cur) * 0.5f - Vector3.up * thick * 0.5f, new Vector3(thick, thick, dv.magnitude + thick * 0.5f), Quaternion.LookRotation(dv.normalized), Mat(mat));
                prev = cur;
            }
        }

        /// <summary>Đèn lồng gỗ dọc lối đá (so le mỗi ~9 m), không đặt trên cầu / bậc thang.</summary>
        static void Lanterns(Transform root)
        {
            float next = 5f; int side = 1;
            for (int i = 1; i < _route.Count; i++)
            {
                if (_arc[i] < next) continue;
                if (_kind[i] != Kind.Road) { next = _arc[i] + 2f; continue; }
                bool nearBattle = false;
                foreach (var sb in _battleArcs) if (_arc[i] > sb - 13f && _arc[i] < sb + 3f) nearBattle = true;
                if (nearBattle) { next = _arc[i] + 1f; continue; }
                var s = SideOf(_route, i);
                var p = _route[i] + s * side * 2.3f;
                if (PutGround("SkyKit/LanternPost", root, p, Mathf.Atan2(-s.x * side, -s.z * side) * Mathf.Rad2Deg + 90f, 1f, 0.3f, 0.05f) == null) { next = _arc[i] + 1f; continue; }
                WorldKit.PointLight(root, p + Vector3.up * 1.8f, new Color(1f, 0.8f, 0.5f), 0.9f, 5f);
                _keepOut.Add((p, 1.2f));
                side = -side; next = _arc[i] + 9f;
            }
        }

        // ===================== Phế tích =====================
        static void Ruin(Transform root, string model, Vector3 p, float yaw, float s = 1f, float keep = 3f)
        {
            Put("SkyKit/" + model, root, p, yaw, s);
            _keepOut.Add((p, keep * s));
        }

        /// <summary>Điểm trong đảo i: góc a (độ, 0 = +Z), cách tâm frac × bán kính; tự dời vào trong / sang bên nếu đè lối đi.</summary>
        static Vector3 OnIsland(int i, float a, float frac)
        {
            var isl = Islands[i];
            float rad = isl.r * isl.s;
            for (int tries = 0; tries < 8; tries++)
            {
                float ang = (a + tries * 17f * (tries % 2 == 0 ? 1 : -1)) * Mathf.Deg2Rad;
                var p = isl.c + new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang)) * rad * frac;
                if (Free(p, 3.8f)) return p;
            }
            return isl.c + new Vector3(Mathf.Sin(a * Mathf.Deg2Rad), 0f, Mathf.Cos(a * Mathf.Deg2Rad)) * rad * frac;
        }

        static bool ClearOfPath(Vector3 p, float d)
        {
            for (int i = 0; i < _route.Count; i += 2)
                if (Mathf.Abs(_route[i].y - p.y) < 3f && new Vector2(p.x - _route[i].x, p.z - _route[i].z).magnitude < d) return false;
            return true;
        }

        static void RuinAt(Transform root, int island, string model, float a, float frac, float yaw, float s = 1f, float keep = 3f)
        {
            var p = OnIsland(island, a, frac);
            for (int t = 0; t < 6 && !OnTop(p, keep * s * 0.6f); t++) p = Vector3.Lerp(p, Islands[island].c, 0.2f); // kéo dần vào giữa đảo
            if (PutGround("SkyKit/" + model, root, p, yaw, s, keep * s * 0.5f, 0.15f) != null) _keepOut.Add((p, keep * s));
        }

        static void Ruins(Transform root)
        {
            // đảo xuất phát: cổng vòm BẮC NGANG lối đi (lối đi xuyên qua lòng cổng), tường đổ, cột
            var gate = RouteArc(7f);
            var gd = RouteArc(8f) - RouteArc(6f);
            PutSnap("SkyKit/RuinArch", root, gate, Mathf.Atan2(gd.x, gd.z) * Mathf.Rad2Deg, 1.8f, 0.15f); // lòng cổng rộng ≈ 4,4 m, camera sau lưng lọt qua
            RuinAt(root, 0, "RuinWall", -70f, 0.55f, 20f);
            RuinAt(root, 0, "RuinPillar", 70f, 0.5f, 0f, 1f, 1.5f);
            RuinAt(root, 0, "RuinPillarBroken", 115f, 0.5f, 40f, 1f, 1.5f);
            RuinAt(root, 0, "RuinPillarBroken", -140f, 0.5f, 10f, 1f, 1.5f);
            // đảo 2: tháp phế tích
            RuinAt(root, 1, "RuinTower", 95f, 0.5f, 200f, 1f, 3.2f);
            RuinAt(root, 1, "RuinPillarBroken", -80f, 0.5f, 0f, 1f, 1.5f);
            // đảo 3
            RuinAt(root, 2, "RuinWall", 80f, 0.5f, -60f);
            RuinAt(root, 2, "RuinPillar", -100f, 0.5f, 0f, 1f, 1.5f);
            RuinAt(root, 2, "RuinPillarBroken", -40f, 0.55f, 0f, 1f, 1.5f);
            // đảo 4: hàng cột + cổng vòm phế tích (như ảnh mẫu)
            RuinAt(root, 3, "RuinArch", -90f, 0.55f, 0f, 1.1f, 3f);
            RuinAt(root, 3, "RuinPillar", -45f, 0.55f, 0f, 1.1f, 1.5f);
            RuinAt(root, 3, "RuinPillar", -135f, 0.55f, 0f, 1.1f, 1.5f);
            RuinAt(root, 3, "RuinPillarBroken", 90f, 0.5f, 0f, 1f, 1.5f);
            RuinAt(root, 3, "RuinWall", 160f, 0.5f, 80f);
            // đảo 5
            RuinAt(root, 4, "RuinPillar", 90f, 0.5f, 0f, 1f, 1.5f);
            RuinAt(root, 4, "RuinPillarBroken", -90f, 0.5f, 0f, 1f, 1.5f);
            RuinAt(root, 4, "RuinWall", 150f, 0.45f, 30f);
            // đảo cuối: cổng lớn ngay sau chỗ boss cuối (lối đi hướng thẳng vào lòng cổng), cột, tường, tháp
            var end = _route[_route.Count - 1];
            PutSnap("SkyKit/RuinArch", root, end + new Vector3(0f, 0f, 5f), 0f, 1.6f, 0.15f);
            _keepOut.Add((end + new Vector3(0f, 0f, 5f), 4f));
            foreach (var sx in new[] { -1f, 1f })
            {
                var pil = end + new Vector3(sx * 5.5f, 0f, 1.5f); PutSnap("SkyKit/RuinPillar", root, pil, 0f, 1.2f, 0.15f); _keepOut.Add((pil, 1.8f));
                var wl = end + new Vector3(sx * 7f, 0f, 6.5f); PutSnap("SkyKit/RuinWall", root, wl, sx * -15f, 1.1f, 0.15f); _keepOut.Add((wl, 3.5f));
                var tw = end + new Vector3(sx * 9.5f, 0f, 3f); PutSnap("SkyKit/RuinTower", root, tw, sx > 0 ? 150f : 30f, 0.85f, 0.15f); _keepOut.Add((tw, 3f));
            }
            WorldKit.Particles("GateMagic", root, end + new Vector3(0f, 2.6f, 5f), new ParticleSpec
            { color = new Color(0.6f, 0.9f, 1f), colorB = new Color(1f, 0.9f, 0.6f), rate = 18, lifetime = 2.5f, speed = 0.4f, size = 0.12f, shape = ParticleSystemShapeType.Sphere, radius = 2.2f });
        }

        // ===================== Cây cỏ =====================
        static readonly string[] TreesRed = { "TwistedTree_1", "TwistedTree_2", "TwistedTree_3", "TwistedTree_4", "TwistedTree_5" };
        static readonly string[] TreesGreen = { "CommonTree_1", "CommonTree_2", "CommonTree_3", "CommonTree_4", "CommonTree_5" };
        static readonly string[] Pines = { "Pine_1", "Pine_2", "Pine_3", "Pine_4", "Pine_5" };
        static readonly string[] Small = { "Bush_Common", "Bush_Common_Flowers", "Flower_3_Group", "Flower_4_Group", "Fern_1", "Plant_1_Big", "Plant_1", "Clover_1", "Clover_2", "Mushroom_Common", "Mushroom_Laetiporus" };
        static readonly string[] Grasses = { "Grass_Common_Short", "Grass_Common_Tall", "Grass_Wispy_Short", "Grass_Wispy_Tall", "Flower_3_Single", "Flower_4_Single", "Plant_7", "Petal_1", "Petal_3" };

        /// <summary>Khung bao thật (nhìn từ trên) của vật cách lối đi dưới margin mét → chìa ra / che lối đi.</summary>
        static bool OverPath(GameObject go, float margin)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return false;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            for (int i = 0; i < _route.Count; i++)
            {
                var q = _route[i];
                if (q.y < b.min.y - 3f || q.y > b.max.y) continue;
                float dx = Mathf.Max(0f, Mathf.Max(b.min.x - q.x, q.x - b.max.x));
                float dz = Mathf.Max(0f, Mathf.Max(b.min.z - q.z, q.z - b.max.z));
                if (dx * dx + dz * dz < (margin + 1.3f) * (margin + 1.3f)) return true; // 1,3 m = nửa bề rộng lối + vai nhân vật
            }
            // Tầm nhìn camera sau lưng: ở khúc cua camera vẫn nhìn thẳng phía trước vài giây → giữ thoáng cả đoạn "nhìn thẳng"
            // (kéo dài tiếp tuyến lối đi thêm 3–8 m) để cây không đứng chắn giữa khung hình rồi bị ẩn đột ngột
            if (margin >= 1f)
                for (int i = 2; i < _route.Count - 2; i += 3)
                {
                    if (_kind[i] != Kind.Road) continue;
                    var tan = _route[i + 2] - _route[i - 2]; tan.y = 0f; if (tan.sqrMagnitude < 1e-4f) continue; tan.Normalize();
                    foreach (var t in new[] { 3f, 5.5f, 8f })
                    {
                        var q = _route[i] + tan * t;
                        if (q.y < b.min.y - 3f || q.y > b.max.y) continue;
                        float dx = Mathf.Max(0f, Mathf.Max(b.min.x - q.x, q.x - b.max.x));
                        float dz = Mathf.Max(0f, Mathf.Max(b.min.z - q.z, q.z - b.max.z));
                        if (dx * dx + dz * dz < 0.8f * 0.8f) return true;
                    }
                }
            return false;
        }

        static void DestroyObj(GameObject go) { if (Application.isPlaying) Object.Destroy(go); else Object.DestroyImmediate(go); }

        static bool Free(Vector3 p, float pathClear)
        {
            foreach (var (c, r) in _keepOut)
                if (new Vector2(p.x - c.x, p.z - c.z).magnitude < r && Mathf.Abs(p.y - c.y) < 5f) return false;
            for (int i = 0; i < _route.Count; i += 2)
            {
                var q = _route[i];
                if (Mathf.Abs(q.y - p.y) < 3f && new Vector2(p.x - q.x, p.z - q.z).magnitude < pathClear) return false;
            }
            return true;
        }

        static void Scatter(Transform root, (string model, Vector3 c, float s, float yaw, float r) isl, bool far)
        {
            float rad = isl.r * isl.s * (isl.model == "IslandLong" ? 0.6f : 0.82f);
            float area = rad * rad;
            int trees = Mathf.RoundToInt(area / (far ? 9f : 16f)), small = Mathf.RoundToInt(area / 9f), grass = Mathf.RoundToInt(area / 3.5f);
            for (int k = 0; k < trees + small + grass; k++)
            {
                float a = R(0f, Mathf.PI * 2f), rr = Mathf.Sqrt(R(0.02f, 1f)) * rad;
                var p = isl.c + new Vector3(Mathf.Cos(a) * rr, 0f, Mathf.Sin(a) * rr);
                bool tree = k < trees, sm = !tree && k < trees + small;
                if (!Free(p, tree ? 3.6f : sm ? 2.6f : 2.0f)) continue;
                if (tree)
                {
                    float roll = (float)_rng.NextDouble();
                    GameObject tg;
                    if (roll < 0.4f) tg = PutGround("QNature/" + TreesRed[_rng.Next(5)], root, p, R(0f, 360f), R(0.36f, 0.48f), 1.2f, 0.25f);
                    else if (roll < 0.78f) tg = PutGround("QNature/" + TreesGreen[_rng.Next(5)], root, p, R(0f, 360f), R(0.6f, 0.8f), 1.2f, 0.25f);
                    else tg = PutGround("QNature/" + Pines[_rng.Next(5)], root, p, R(0f, 360f), R(0.55f, 0.75f), 1.2f, 0.25f);
                    if (tg != null && OverPath(tg, 1.2f)) { DestroyObj(tg); tg = null; } // tán/thân cây chìa ra lối đi → bỏ
                    if (tg != null) _keepOut.Add((p, 2.4f));
                }
                else if (sm)
                {
                    var bg = PutGround("QNature/" + Small[_rng.Next(Small.Length)], root, p, R(0f, 360f), R(0.8f, 1.2f), 0.8f, 0.08f);
                    if (bg != null && OverPath(bg, 0.4f)) { DestroyObj(bg); bg = null; }
                    if (bg != null) _keepOut.Add((p, 0.9f));
                }
                else PutGround("QNature/" + Grasses[_rng.Next(Grasses.Length)], root, p, R(0f, 360f), R(0.8f, 1.3f), 0.4f, 0.05f);
            }
            // đá lớn rải mép đảo
            for (int k = 0; k < 2; k++)
            {
                float a = R(0f, Mathf.PI * 2f);
                var p = isl.c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * rad * 0.95f;
                if (Free(p, 2.8f)) PutGround("QNature/Rock_Medium_" + _rng.Next(1, 4), root, p, R(0f, 360f), R(0.5f, 0.9f), 1.0f, 0.2f);
            }
        }

        // ===================== Thác nước, mây, đảo xa =====================
        static void Waterfall(Transform root, Vector3 lip, Vector3 outward, float height)
        {
            var rot = Quaternion.LookRotation(outward);
            LowPoly.Obj(root, "Waterfall", LowPoly.Box(), lip + outward * 0.4f - Vector3.up * height, new Vector3(2.2f, height, 0.3f), rot, Mat("Waterfall"));
            LowPoly.Obj(root, "FallLip", LowPoly.Prism(10, 1f, 1f), lip - outward * 1.1f + Vector3.up * 0.02f, new Vector3(1.4f, 0.05f, 1.4f), Quaternion.identity, Mat("Water"));
            WorldKit.Particles("FallMist", root, lip + outward * 0.6f - Vector3.up * height * 0.6f, new ParticleSpec
            { color = Color.white, rate = 14, lifetime = 1.6f, speed = 1.2f, size = 1.0f, shape = ParticleSystemShapeType.Box, boxSize = new Vector3(2.5f, 1f, 1f) });
        }

        static void Waterfalls(Transform root)
        {
            foreach (var (i, a, h) in new (int, float, float)[] { (0, -100f, 18f), (1, 100f, 20f), (3, -110f, 22f), (5, 95f, 24f), (2, 120f, 18f) })
            {
                var isl = Islands[i];
                var dir = new Vector3(Mathf.Sin(a * Mathf.Deg2Rad), 0f, Mathf.Cos(a * Mathf.Deg2Rad));
                Waterfall(root, isl.c + dir * isl.r * isl.s * 0.9f, dir, h);
            }
        }

        static void Backdrop(Transform root)
        {
            var cloud = Mat("Cloud");
            for (int k = 0; k < 34; k++)
            {
                var p = new Vector3(R(-150f, 150f), R(-30f, -12f), R(-60f, 230f));
                if (Mathf.Abs(p.x) < 25f && p.z < 125f && p.y > -18f) continue;
                for (int b = 0; b < 4; b++)
                    LowPoly.Obj(root, "Cloud", LowPoly.Blob(_rng.Next(4)), p + new Vector3(b * R(6f, 10f), R(-2f, 3f), R(-4f, 4f)), new Vector3(R(12f, 20f), R(6f, 10f), R(10f, 16f)), Quaternion.Euler(0f, R(0f, 360f), 0f), cloud);
            }
            for (int k = 0; k < 16; k++)
            {
                var p = new Vector3(R(-140f, 140f), R(38f, 60f), R(10f, 240f));
                for (int b = 0; b < 3; b++)
                    LowPoly.Obj(root, "SkyCloud", LowPoly.Blob(_rng.Next(4)), p + new Vector3(b * R(4f, 7f), R(-1f, 2f), R(-2f, 2f)), new Vector3(R(9f, 14f), R(5f, 7f), R(8f, 11f)), Quaternion.Euler(0f, R(0f, 360f), 0f), cloud);
            }
            // đảo bay xa (lơ lửng, nhấp nhô)
            var far = new (Vector3 p, string m, float s)[]
            {
                (new Vector3(-40f, 14f, 30f), "IslandM", 1.3f), (new Vector3(42f, 18f, 60f), "IslandL", 1.2f), (new Vector3(-34f, 22f, 96f), "IslandS", 1.6f),
                (new Vector3(36f, 26f, 120f), "IslandM", 1.4f), (new Vector3(-55f, 10f, 140f), "IslandL", 1.5f), (new Vector3(20f, 30f, 160f), "IslandTiny", 2.2f),
                (new Vector3(-22f, 30f, 55f), "IslandTiny", 1.8f), (new Vector3(55f, 8f, 15f), "IslandS", 1.5f),
            };
            foreach (var (p, m, s) in far)
            {
                var holder = new GameObject("FarIsland").transform;
                holder.SetParent(root, false);
                holder.localPosition = p;
                Put("SkyKit/" + m, holder, Vector3.zero, R(0f, 360f), s);
                int nt = m == "IslandTiny" ? 1 : 3;
                for (int t = 0; t < nt; t++)
                {
                    var q = new Vector3(R(-1f, 1f), 0f, R(-1f, 1f)) * s * 2f;
                    Put("QNature/" + (Chance(0.5f) ? TreesRed[_rng.Next(5)] : TreesGreen[_rng.Next(5)]), holder, q, R(0f, 360f), Chance(0.5f) ? 0.4f * s : 0.65f * s);
                }
                holder.gameObject.AddComponent<Bob>().Init(0.5f, R(0.3f, 0.6f));
            }
        }
    }
}
