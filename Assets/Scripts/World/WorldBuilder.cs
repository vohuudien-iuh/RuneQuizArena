using System.Collections;
using System.Collections.Generic;
using RuneMathMage.Art;
using UnityEngine;

namespace RuneMathMage.World
{
    [System.Serializable]
    public class ArenaInfo
    {
        public int index;
        public Vector3 center;
        public Vector3 bossSpot;
        public Vector3 playerSpot;
        public float minZ, maxZ;
        public float triggerZ;
        public Gate exitGate;   // cổng phía sau đấu trường (mở khi hạ boss)
        public Color theme;
    }

    [System.Serializable]
    public class Zone
    {
        public float minZ, maxZ;
        public Color fog, ambient;
    }

    public class WorldLayout
    {
        public Transform root;
        public Vector3 spawn;
        public readonly List<ArenaInfo> arenas = new List<ArenaInfo>();
        public readonly List<Zone> zones = new List<Zone>();
        /// <summary>Hình chiếu sàn đi được (x, z, rộng, dài) — dùng để vẽ minimap.</summary>
        public readonly List<Rect> footprint = new List<Rect>();
        /// <summary>Điểm trên đường đi tại vị trí z (bản đồ có đường cong, dốc). null = đường thẳng x = 0, mặt đất y = 0.</summary>
        public System.Func<float, Vector3> PathAt;
        public Vector3 PointAt(float z) => PathAt != null ? PathAt(z) : new Vector3(0f, 0f, z);
        /// <summary>Vật che tầm nhìn (vd thanh vòm cổng) tại vị trí z: tự ẩn khi pháp sư đi qua.</summary>
        public readonly List<(GameObject go, float z)> occluders = new List<(GameObject, float)>();
    }

    /// <summary>
    /// Dựng bản đồ hầm ngục tuyến tính dọc trục +Z:
    /// Sảnh xuất phát → hành lang → Đấu trường 1 (hầm ngục xanh ngọc) → cổng → hành lang →
    /// Đấu trường 2 (dung nham) → cổng → hành lang → Đấu trường 3 (pha lê, trùm cuối).
    /// </summary>
    public static class WorldBuilder
    {
        const float WallH = 4.5f, LowWallH = 1.0f, WallT = 0.8f, DoorHalf = 2f; // cửa rộng 4 m = vừa cổng vòm Arch của bộ dungeon
        const float DgT = 0.22f; // nửa độ dày mảnh tường dungeon

        static Material _floor, _wall, _pillar, _trim, _lava;
        static bool _dg; // có bộ dungeon CC0 → dựng bằng mảnh thật
        static List<Rect> _footprint;

        public static WorldLayout Build(Transform parent, IReadOnlyList<Color> bossThemes)
        {
            var layout = new WorldLayout();
            var root = new GameObject("Map").transform;
            root.SetParent(parent, false);
            layout.root = root;
            _footprint = layout.footprint;

            _floor = WorldKit.Lit(new Color(0.55f, 0.52f, 0.62f), ArtLibrary.StoneTiles(), new Vector2(1, 1), smoothness: 0.3f);
            _wall = WorldKit.Lit(new Color(0.42f, 0.4f, 0.52f), ArtLibrary.Bricks(), new Vector2(1, 1));
            _pillar = WorldKit.Lit(new Color(0.35f, 0.33f, 0.45f), ArtLibrary.Bricks(), new Vector2(1, 2));
            _trim = WorldKit.Lit(new Color(0.2f, 0.18f, 0.28f), smoothness: 0.5f, metallic: 0.3f);
            _lava = WorldKit.Lit(Color.white, ArtLibrary.Lava(), new Vector2(1, 4), new Color(2.2f, 1.1f, 0.4f));
            DungeonKit.ResetCache();
            _dg = DungeonKit.Available;
            _rng = new System.Random(5);

            // ---- Sảnh xuất phát ----
            var startColor = new Color(0.6f, 0.45f, 1f);
            Room(root, "StartHall", 4f, 7f, 7f, false, true, startColor);
            layout.spawn = new Vector3(0f, 0.05f, 0f);
            Floor(root, "SpawnCircle", new Vector3(0, 0.03f, 0f), 5f, startColor, 0.55f, 8f);
            Brazier(root, new Vector3(-5f, 0, 9f), startColor);
            Brazier(root, new Vector3(5f, 0, 9f), startColor);
            Crystal(root, new Vector3(-5.5f, 0, -1.5f), startColor, 1.2f);
            Crystal(root, new Vector3(5.6f, 0, 0.5f), startColor, 1f);
            if (_dg) StartHallProps(root);
            layout.zones.Add(new Zone { minZ = -10, maxZ = 11, fog = new Color(0.12f, 0.08f, 0.2f), ambient = new Color(0.36f, 0.3f, 0.5f) });

            // ---- Hành lang + đấu trường ----
            float z = 11f;
            int arenaCount = bossThemes.Count;
            var fogs = new[] { new Color(0.05f, 0.14f, 0.15f), new Color(0.2f, 0.07f, 0.06f), new Color(0.06f, 0.08f, 0.24f), new Color(0.15f, 0.07f, 0.24f), new Color(0.06f, 0.18f, 0.1f) };
            var ambients = new[] { new Color(0.34f, 0.5f, 0.5f), new Color(0.58f, 0.36f, 0.32f), new Color(0.34f, 0.38f, 0.64f), new Color(0.48f, 0.36f, 0.62f), new Color(0.34f, 0.56f, 0.4f) };

            for (int i = 0; i < arenaCount; i++)
            {
                var theme = bossThemes[i];
                bool last = i == arenaCount - 1;
                // Đấu trường đầu nhỏ nhất, cuối to nhất (cho Rồng); số chẵn để mảnh tường 2 m chia đều quanh cửa
                float halfW = i == 0 ? 12f : last ? 16f : 14f;
                float halfL = i == 0 ? 11f : last ? 13f : 12f;
                int style = i == 0 ? 0 : last ? 2 : i == 1 ? 1 : i + 1;
                float corridorLen = i == 0 ? 11f : 10f;
                Corridor(root, "Corridor" + i, z, z + corridorLen, theme);
                z += corridorLen;

                float cz = z + halfL;
                Room(root, "Arena" + i, cz, halfW, halfL, true, !last, theme);
                var arena = new ArenaInfo
                {
                    index = style, // kiểu trang trí: 0 ngọc, 1 dung nham, 2 trùm cuối, 3-4 pha lê theo màu boss
                    center = new Vector3(0, 0, cz),
                    bossSpot = new Vector3(0, 0, cz + halfL * 0.42f),
                    playerSpot = new Vector3(0, 0.05f, cz - halfL * 0.3f),
                    minZ = z, maxZ = z + 2 * halfL,
                    triggerZ = z + 3.5f,
                    theme = theme
                };
                Decorate(root, arena, halfW, halfL);
                if (!last) arena.exitGate = MakeGate(root, new Vector3(0, 0, arena.maxZ), bossThemes[i + 1]);
                layout.arenas.Add(arena);

                layout.zones.Add(new Zone { minZ = arena.minZ - corridorLen * 0.5f, maxZ = arena.maxZ + 5f, fog = fogs[style], ambient = ambients[style] });
                z = arena.maxZ;
            }
            // Bầu trời: MỘT tấm ở tận cuối bản đồ (trước đây mỗi đấu trường một tấm → đè lên khu kế tiếp)
            WorldKit.Sprite("BauTroi", root, ArtLibrary.Sky(2), new Vector3(0, 26f, z + 70f), 2.2f, Color.white, -20);
            return layout;
        }

        // ================== Khối kiến trúc ==================
        static void Floor(Transform root, string name, Vector3 pos, float radius, Color color, float alpha, float spin)
        {
            var sr = WorldKit.Sprite(name, root, ArtLibrary.ArcaneCircle(), pos, radius * 2f, new Color(color.r, color.g, color.b, alpha), -5, true);
            sr.gameObject.AddComponent<Spin>().degreesPerSecond = spin;
        }

        static void Slab(Transform root, string name, Vector3 center, Vector3 size, Material mat, float texScale = 4f)
        {
            var go = WorldKit.Box(name, root, center, size, mat);
            // Lặp texture theo kích thước thật để gạch/đá không bị kéo giãn
            var m = new Material(mat);
            var tiling = new Vector2(Mathf.Max(size.x, size.z) / texScale, (size.y > 1f ? size.y : Mathf.Min(size.x, size.z)) / texScale);
            if (size.y <= 1f) tiling = new Vector2(size.x / texScale, size.z / texScale);
            m.SetTextureScale("_BaseMap", tiling);
            m.mainTextureScale = tiling;
            go.GetComponent<Renderer>().sharedMaterial = m;
        }

        static void Wall(Transform root, string name, Vector3 center, Vector3 size, Color trimColor)
        {
            Slab(root, name, center, size, _wall, 3f);
            // Gờ trên đỉnh tường phát sáng nhẹ theo màu khu vực
            var trim = WorldKit.Lit(new Color(0.12f, 0.1f, 0.16f), emission: trimColor * 0.22f);
            WorldKit.Box(name + "_Trim", root, center + Vector3.up * (size.y / 2f + 0.05f), new Vector3(size.x + 0.06f, 0.1f, size.z + 0.06f), trim, false);
        }

        /// <summary>Sàn va chạm vô hình (CharacterController cần mặt đất), hình ảnh do mảnh Floor_Modular đảm nhận.</summary>
        static void GroundCollider(Transform r, Vector3 center, Vector3 size)
        {
            var go = WorldKit.Box("SanVaCham", r, center, size, _floor);
            Object.DestroyImmediate(go.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(go.GetComponent<MeshFilter>());
        }

        static void DungeonRoom(Transform r, float cz, float hx, float hz, bool openSouth, bool openNorth)
        {
            GroundCollider(r, new Vector3(0, -0.1f, cz), new Vector3(hx * 2f, 0.2f, hz * 2f));
            DungeonKit.Floor(r, 0f, cz, hx * 2f, hz * 2f, _rng);
            float zs = cz - hz - DgT, zn = cz + hz + DgT;
            DungeonKit.WallLine(r, new Vector3(-hx - DgT, 0, zs), new Vector3(-hx - DgT, 0, zn), 2);
            DungeonKit.WallLine(r, new Vector3(hx + DgT, 0, zs), new Vector3(hx + DgT, 0, zn), 2);
            // Bắc: tường cao 2 hàng, cửa có cổng vòm. Nam (phía camera): tường thấp 1 hàng, không vòm.
            DungeonKit.WallLine(r, new Vector3(-hx - DgT, 0, zn), new Vector3(hx + DgT, 0, zn), 2, openNorth ? hx + DgT : 0f, openNorth ? DoorHalf : 0f);
            if (openNorth) DungeonKit.Place("Arch", r, new Vector3(0, 0, zn), 0f);
            DungeonKit.WallLine(r, new Vector3(-hx - DgT, 0, zs), new Vector3(hx + DgT, 0, zs), 1, openSouth ? hx + DgT : 0f, openSouth ? DoorHalf : 0f, false, 0.5f); // tường thấp 1 m
            if (openSouth)
            {
                DungeonKit.Place("Column", r, new Vector3(-DoorHalf - 0.3f, 0, zs), 0f, new Vector3(0.8f, 0.36f, 0.8f));
                DungeonKit.Place("Column", r, new Vector3(DoorHalf + 0.3f, 0, zs), 0f, new Vector3(0.8f, 0.36f, 0.8f));
            }
        }

        static void Room(Transform root, string name, float cz, float hx, float hz, bool openSouth, bool openNorth, Color theme)
        {
            var r = new GameObject(name).transform;
            r.SetParent(root, false);
            _footprint?.Add(new Rect(-hx, cz - hz, hx * 2f, hz * 2f));
            if (_dg) { DungeonRoom(r, cz, hx, hz, openSouth, openNorth); return; }
            Slab(r, "Floor", new Vector3(0, -0.1f, cz), new Vector3(hx * 2f, 0.2f, hz * 2f), _floor);
            float y = WallH / 2f;
            Wall(r, "WallW", new Vector3(-hx - WallT / 2f, y, cz), new Vector3(WallT, WallH, hz * 2f + WallT * 2f), theme);
            Wall(r, "WallE", new Vector3(hx + WallT / 2f, y, cz), new Vector3(WallT, WallH, hz * 2f + WallT * 2f), theme);
            // Tường phía nam (phía camera) thấp để không che tầm nhìn — quy ước của game 2.5D
            EndWall(r, "WallS", cz - hz - WallT / 2f, hx, openSouth, theme, LowWallH);
            EndWall(r, "WallN", cz + hz + WallT / 2f, hx, openNorth, theme, WallH);
        }

        static void EndWall(Transform r, string name, float wz, float hx, bool open, Color theme, float height)
        {
            float y = height / 2f;
            if (!open)
            {
                Wall(r, name, new Vector3(0, y, wz), new Vector3(hx * 2f, height, WallT), theme);
                return;
            }
            float seg = hx - DoorHalf;
            Wall(r, name + "L", new Vector3(-DoorHalf - seg / 2f, y, wz), new Vector3(seg, height, WallT), theme);
            Wall(r, name + "R", new Vector3(DoorHalf + seg / 2f, y, wz), new Vector3(seg, height, WallT), theme);
            if (height < WallH) return;
            // Khung cửa
            WorldKit.Prim(PrimitiveType.Cylinder, name + "PostL", r, new Vector3(-DoorHalf - 0.3f, WallH / 2f + 0.3f, wz), new Vector3(0.9f, WallH / 2f + 0.3f, 0.9f), _pillar);
            WorldKit.Prim(PrimitiveType.Cylinder, name + "PostR", r, new Vector3(DoorHalf + 0.3f, WallH / 2f + 0.3f, wz), new Vector3(0.9f, WallH / 2f + 0.3f, 0.9f), _pillar);
        }

        static void Corridor(Transform root, string name, float z0, float z1, Color theme)
        {
            var r = new GameObject(name).transform;
            r.SetParent(root, false);
            float len = z1 - z0, cz = (z0 + z1) / 2f, y = WallH / 2f;
            _footprint?.Add(new Rect(-DoorHalf, z0, DoorHalf * 2f, len));
            if (_dg)
            {
                GroundCollider(r, new Vector3(0, -0.1f, cz), new Vector3(DoorHalf * 2f, 0.2f, len));
                DungeonKit.Floor(r, 0f, cz, DoorHalf * 2f, len, _rng);
                DungeonKit.WallLine(r, new Vector3(-DoorHalf - DgT, 0, z0), new Vector3(-DoorHalf - DgT, 0, z1), 2, 0f, 0f, false);
                DungeonKit.WallLine(r, new Vector3(DoorHalf + DgT, 0, z0), new Vector3(DoorHalf + DgT, 0, z1), 2, 0f, 0f, false);
                for (float tz = z0 + 2.5f; tz < z1 - 1f; tz += 4f)
                {
                    DgTorch(r, new Vector3(-DoorHalf, 2.2f, tz), 90f, theme);
                    DgTorch(r, new Vector3(DoorHalf, 2.2f, tz), -90f, theme);
                }
                if (_rng.NextDouble() < 0.7) DungeonKit.Place("Cobweb", r, new Vector3(-DoorHalf + 0.1f, 3.3f, z0 + 1.2f), 90f);
                if (_rng.NextDouble() < 0.7) DungeonKit.Place("Cobweb2", r, new Vector3(DoorHalf - 0.1f, 3.3f, z1 - 1.5f), -90f);
                return;
            }
            Slab(r, "Floor", new Vector3(0, -0.1f, cz), new Vector3(DoorHalf * 2f, 0.2f, len), _floor);
            Wall(r, "WallW", new Vector3(-DoorHalf - WallT / 2f, y, cz), new Vector3(WallT, WallH, len), theme);
            Wall(r, "WallE", new Vector3(DoorHalf + WallT / 2f, y, cz), new Vector3(WallT, WallH, len), theme);
            // Đuốc treo tường dọc hành lang
            for (float tz = z0 + 3f; tz < z1 - 1f; tz += 5f)
            {
                Torch(r, new Vector3(-DoorHalf + 0.15f, 2.6f, tz), theme);
                Torch(r, new Vector3(DoorHalf - 0.15f, 2.6f, tz), theme);
            }
        }

        static Gate MakeGate(Transform root, Vector3 pos, Color color)
        {
            var go = new GameObject("Gate");
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos;
            if (_dg)
            {
                // Song sắt (Arch_bars) chắn cổng vòm + tấm chắn va chạm vô hình
                DungeonKit.Place("Arch_bars", go.transform, Vector3.zero, 0f, new Vector3(1f, 1.05f, 1f));
                var block = WorldKit.Box("ChanCong", go.transform, new Vector3(0, 1.8f, 0), new Vector3(DoorHalf * 2f, 3.6f, 0.4f), _trim);
                Object.DestroyImmediate(block.GetComponent<MeshRenderer>());
                Object.DestroyImmediate(block.GetComponent<MeshFilter>());
                var glyph = WorldKit.Sprite("GateRune", go.transform, ArtLibrary.ArcaneCircle(), new Vector3(0, 1.7f, -0.15f), 1.6f, new Color(color.r, color.g, color.b, 0.8f), 0);
                glyph.gameObject.AddComponent<Spin>().degreesPerSecond = 20f;
            }
            else
            {
                var mat = WorldKit.Lit(new Color(0.06f, 0.05f, 0.1f), emission: color * 0.2f, smoothness: 0.8f);
                WorldKit.Box("Barrier", go.transform, new Vector3(0, WallH / 2f, 0), new Vector3(DoorHalf * 2f, WallH, 0.5f), mat);
                var rune = WorldKit.Sprite("GateRune", go.transform, ArtLibrary.ArcaneCircle(), new Vector3(0, WallH / 2f, -0.3f), 3.6f, new Color(color.r, color.g, color.b, 0.75f), 0);
                rune.gameObject.AddComponent<Spin>().degreesPerSecond = 20f;
            }
            WorldKit.PointLight(go.transform, new Vector3(0, 2.5f, -1.5f), color, 3f, 9f);
            WorldKit.Particles("GateMotes", go.transform, new Vector3(0, 0.2f, -0.4f), new ParticleSpec
            {
                color = color, rate = 18, lifetime = 2f, speed = 0.8f, size = 0.18f,
                shape = ParticleSystemShapeType.Box, boxSize = new Vector3(DoorHalf * 1.8f, 0.2f, 1f)
            });
            var gate = go.AddComponent<Gate>();
            gate.color = color;
            return gate;
        }

        // ================== Trang trí ==================
        static void Brazier(Transform root, Vector3 pos, Color fire)
        {
            var b = new GameObject("Brazier").transform;
            b.SetParent(root, false);
            b.localPosition = pos;
            WorldKit.Prim(PrimitiveType.Cylinder, "Stand", b, new Vector3(0, 0.55f, 0), new Vector3(0.35f, 0.55f, 0.35f), _trim);
            WorldKit.Prim(PrimitiveType.Cylinder, "Bowl", b, new Vector3(0, 1.15f, 0), new Vector3(0.9f, 0.12f, 0.9f), _trim);
            var core = Color.Lerp(fire, Color.white, 0.5f);
            WorldKit.Particles("Fire", b, new Vector3(0, 1.25f, 0), new ParticleSpec
            {
                color = fire, colorB = core, rate = 45, lifetime = 0.8f, speed = 1.6f, size = 0.45f,
                shape = ParticleSystemShapeType.Cone, radius = 0.25f, angle = 8f
            });
            WorldKit.Particles("Embers", b, new Vector3(0, 1.4f, 0), new ParticleSpec
            {
                color = core, rate = 6, lifetime = 2.2f, speed = 1.8f, size = 0.07f, radius = 0.2f, angle = 25f
            });
            WorldKit.PointLight(b, new Vector3(0, 2f, 0), fire, 4f, 10f, true);
        }

        static void Torch(Transform root, Vector3 pos, Color fire)
        {
            var t = new GameObject("Torch").transform;
            t.SetParent(root, false);
            t.localPosition = pos;
            WorldKit.Box("Holder", t, Vector3.zero, new Vector3(0.18f, 0.5f, 0.18f), _trim, false);
            WorldKit.Particles("Flame", t, new Vector3(0, 0.3f, 0), new ParticleSpec
            {
                color = fire, colorB = Color.Lerp(fire, Color.white, 0.5f), rate = 25, lifetime = 0.6f, speed = 0.9f, size = 0.3f,
                radius = 0.08f, angle = 6f
            });
            WorldKit.PointLight(t, new Vector3(0, 0.6f, 0), fire, 2.2f, 6f, true);
        }

        static void Crystal(Transform root, Vector3 pos, Color color, float scale)
        {
            var c = new GameObject("Crystals").transform;
            c.SetParent(root, false);
            c.localPosition = pos;
            var mat = WorldKit.Lit(color * 0.5f, emission: color * 1.1f, smoothness: 0.9f);
            for (int i = 0; i < 4; i++)
            {
                float h = (1.2f + i * 0.35f) * scale;
                var rot = new Vector3(Random.Range(-18f, 18f), Random.Range(0f, 90f), Random.Range(-18f, 18f));
                var off = new Vector3(Random.Range(-0.5f, 0.5f), h / 2f, Random.Range(-0.5f, 0.5f)) * 1f;
                WorldKit.Box("Shard", c, off, new Vector3(0.35f * scale, h, 0.35f * scale), mat, i == 0, rot);
            }
            WorldKit.PointLight(c, new Vector3(0, 1.2f * scale, 0), color, 2.5f, 7f);
        }

        static void Pillar(Transform root, Vector3 pos, float height, Color theme)
        {
            if (_dg)
            {
                DungeonKit.Place("Column2", root, pos, _rng.Next(4) * 90f, new Vector3(1.25f, height / 4.07f, 1.25f));
                var ring = WorldKit.Lit(new Color(0.15f, 0.12f, 0.2f), emission: theme * 0.9f);
                WorldKit.Prim(PrimitiveType.Cylinder, "PillarRing", root, pos + Vector3.up * (height * 0.72f), new Vector3(1.5f, 0.06f, 1.5f), ring, false);
                return;
            }
            WorldKit.Prim(PrimitiveType.Cylinder, "Pillar", root, pos + Vector3.up * height / 2f, new Vector3(1.3f, height / 2f, 1.3f), _pillar);
            var cap = WorldKit.Lit(new Color(0.15f, 0.12f, 0.2f), emission: theme * 0.9f);
            WorldKit.Prim(PrimitiveType.Cylinder, "PillarRing", root, pos + Vector3.up * (height * 0.7f), new Vector3(1.45f, 0.08f, 1.45f), cap, false);
            WorldKit.Prim(PrimitiveType.Cylinder, "PillarCap", root, pos + Vector3.up * height, new Vector3(1.7f, 0.18f, 1.7f), _trim, false);
        }

        // ================== Làm đẹp: phông nền, phế tích, đá bay, cờ, đá vụn ==================
        static System.Random _rng = new System.Random(5);
        static float R(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

        /// <summary>Phông nền phía sau tường bắc: bầu trời + trăng, phế tích, đá bay / thác dung nham.</summary>
        static void Backdrop(Transform root, ArenaInfo a, float hx, float hz)
        {
            var bd = new GameObject("PhongNen" + a.index).transform;
            bd.SetParent(root, false);
            float back = a.maxZ;
            // LƯU Ý: phía sau tường bắc là hành lang + đấu trường kế tiếp → phế tích chỉ đặt NGOÀI hai bên bản đồ
            // (trước đây đặt phía sau làm tháp/thác dung nham chắn giữa đường từ boss 2 sang boss 3).

            // Phế tích: tháp đổ, cổng vòm, cột gãy — màu tối hoà vào sương
            var ruin = WorldKit.Lit(new Color(0.16f, 0.14f, 0.22f), ArtLibrary.Bricks(), new Vector2(2, 4));
            var window = WorldKit.Lit(Color.black, emission: a.theme * 0.9f);
            for (int i = 0; i < 9; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                float x = side * R(hx + 6f, hx + 22f);
                float z = R(a.minZ - 4f, a.maxZ + 4f);
                float h = R(9f, 22f);
                float w = R(2.2f, 4.5f);
                var tower = WorldKit.Box("Thap", bd, new Vector3(x, h / 2f - 0.5f, z), new Vector3(w, h, w), ruin, false, new Vector3(0, R(-15f, 15f), R(-4f, 4f)));
                // Đỉnh tháp vỡ
                WorldKit.Box("DinhVo", bd, new Vector3(x + R(-0.6f, 0.6f), h - 0.2f, z), new Vector3(w * 0.6f, R(1f, 3f), w * 0.5f), ruin, false, new Vector3(R(-25f, 25f), R(0, 90), R(-25f, 25f)));
                // Cửa sổ phát sáng
                for (int k = 0; k < 3; k++)
                    WorldKit.Box("CuaSo", bd, new Vector3(x, h * (0.35f + k * 0.2f), z - w / 2f - 0.02f), new Vector3(0.5f, 0.9f, 0.05f), window, false);
            }
            // Hai cổng vòm đổ nát hai bên
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * (hx + 7f);
                float zc = a.center.z + hz * 0.4f;
                WorldKit.Box("VomTru", bd, new Vector3(x, 4f, zc - 2.5f), new Vector3(1.4f, 8f, 1.4f), ruin, false);
                WorldKit.Box("VomTru", bd, new Vector3(x, 4f, zc + 2.5f), new Vector3(1.4f, 8f, 1.4f), ruin, false);
                WorldKit.Box("VomDinh", bd, new Vector3(x, 8.4f, zc), new Vector3(1.6f, 1.2f, 6.6f), ruin, false, new Vector3(s * 4f, 0, 0));
            }

            switch (a.index)
            {
                case 1: // Thác dung nham đổ xuống phía sau đấu trường Golem
                    // Thác dung nham đổ xuống NGOÀI hai bên tường (nhìn thấy qua đỉnh tường)
                    foreach (float side in new[] { -1f, 1f })
                        foreach (float dz in new[] { -0.35f, 0.35f })
                        {
                            float x = side * (hx + 5f);
                            float zf = a.center.z + dz * hz * 2f;
                            var fall = WorldKit.Box("ThacDungNham", bd, new Vector3(x, 7f, zf), new Vector3(0.3f, 14f, 2.4f), _lava, false);
                            fall.AddComponent<ScrollTexture>().speed = new Vector2(0f, 0.25f);
                            WorldKit.PointLight(bd, new Vector3(side * (hx + 2f), 3f, zf), new Color(1f, 0.45f, 0.1f), 4f, 12f, true);
                        }
                    WorldKit.Particles("TanLuaTroi", bd, new Vector3(0, 0f, a.center.z), new ParticleSpec
                    {
                        color = new Color(1f, 0.5f, 0.15f), colorB = new Color(1f, 0.9f, 0.4f), rate = 40, lifetime = 6f, speed = 1.6f,
                        size = 0.18f, shape = ParticleSystemShapeType.Box, boxSize = new Vector3(hx * 2f, hz * 2f, 1f), maxParticles = 400
                    });
                    break;

                case 2: // Đá bay lơ lửng quanh đấu trường trùm cuối (như ảnh tham khảo)
                    var rock = WorldKit.Lit(new Color(0.22f, 0.2f, 0.32f), ArtLibrary.StoneTiles(), new Vector2(1, 1));
                    var glowRim = WorldKit.Lit(Color.black, emission: new Color(0.6f, 0.35f, 1f) * 1.4f);
                    for (int i = 0; i < 14; i++)
                    {
                        float ang = i / 14f * Mathf.PI * 2f;
                        var pos = new Vector3(Mathf.Cos(ang) * R(hx + 2f, hx + 14f), R(6f, 15f), a.center.z + Mathf.Sin(ang) * R(hz, hz + 12f) + 4f);
                        var holder = new GameObject("DaBay").transform;
                        holder.SetParent(bd, false);
                        holder.localPosition = pos;
                        float sz = R(0.8f, 2.6f);
                        WorldKit.Box("Da", holder, Vector3.zero, new Vector3(sz * 1.3f, sz, sz), rock, false, new Vector3(R(0, 360), R(0, 360), R(0, 360)));
                        WorldKit.Box("ChopDa", holder, new Vector3(0, -sz * 0.55f, 0), new Vector3(sz * 0.6f, sz * 0.7f, sz * 0.6f), rock, false, new Vector3(180f + R(-20, 20), R(0, 90), R(-20, 20)));
                        WorldKit.Box("VanSang", holder, new Vector3(0, sz * 0.1f, -sz * 0.5f), new Vector3(sz * 0.9f, 0.06f, 0.05f), glowRim, false, new Vector3(0, 0, R(-30, 30)));
                        var hv = holder.gameObject.AddComponent<Hover>();
                        hv.amplitude = R(0.3f, 0.8f); hv.speed = R(0.4f, 1f);
                    }
                    break;
            }
        }

        /// <summary>Đuốc treo tường (model Torch) + lửa hạt + đèn chập chờn. yaw: hướng đuốc nhìn vào phòng.</summary>
        static void DgTorch(Transform root, Vector3 pos, float yaw, Color fire)
        {
            var t = DungeonKit.Place("Torch", root, pos, yaw, new Vector3(1.3f, 1.3f, 1.3f));
            if (t == null) return;
            var flamePos = new Vector3(0f, 1.15f, 0.05f);
            WorldKit.Particles("Lua", t.transform, flamePos, new ParticleSpec
            {
                color = new Color(1f, 0.55f, 0.15f), colorB = Color.Lerp(fire, Color.white, 0.4f), rate = 28, lifetime = 0.55f, speed = 0.9f,
                size = 0.32f, radius = 0.06f, angle = 6f
            });
            WorldKit.PointLight(t.transform, flamePos + new Vector3(0, 0.2f, 0.4f), Color.Lerp(new Color(1f, 0.6f, 0.25f), fire, 0.35f), 2.6f, 7f, true);
        }

        static readonly string[] FloorProps = { "Barrel", "Barrel2", "Crate", "Chest", "Bucket", "Bag_Coins", "Coin_Pile", "Skull", "Vase" };

        /// <summary>Đồ đạc dungeon: thùng, rương, đầu lâu dọc tường; cờ + đuốc + kiếm treo; mạng nhện góc trần; bẫy gai.</summary>
        static void ArenaProps(Transform root, ArenaInfo a, float hx, float hz)
        {
            var r = new GameObject("DoDac").transform;
            r.SetParent(root, false);
            var c = a.center;
            // Dọc hai tường bên
            for (int s = -1; s <= 1; s += 2)
            {
                float wallX = s * hx;
                for (float z = c.z - hz + 2.5f; z < c.z + hz - 2f; z += R(2.2f, 3.6f))
                {
                    if (_rng.NextDouble() < 0.45) continue;
                    string p = FloorProps[_rng.Next(FloorProps.Length)];
                    DungeonKit.Place(p, r, new Vector3(wallX - s * R(0.7f, 1.4f), 0f, z), R(0f, 360f));
                }
                // Cờ, đuốc, kiếm treo trên tường
                for (int k = 0; k < 3; k++)
                {
                    float z = c.z - hz * 0.6f + k * hz * 0.6f;
                    DungeonKit.Place("Banner_wall", r, new Vector3(wallX - s * 0.05f, 3.9f, z), s > 0 ? 90f : -90f);
                    DgTorch(r, new Vector3(wallX, 2.2f, z + hz * 0.3f), s > 0 ? -90f : 90f, a.theme);
                }
                DungeonKit.Place("Sword_WallMount", r, new Vector3(wallX - s * 0.05f, 2.6f, c.z - hz * 0.9f), s > 0 ? -90f : 90f);
                // Mạng nhện ở góc trên
                DungeonKit.Place(s > 0 ? "Cobweb" : "Cobweb2", r, new Vector3(wallX - s * 0.2f, 3.4f, c.z + hz - 0.6f), s > 0 ? -90f : 90f);
                DungeonKit.Place(s > 0 ? "Cobweb2" : "Cobweb", r, new Vector3(wallX - s * 0.2f, 3.4f, c.z - hz + 0.6f), s > 0 ? -90f : 90f);
            }
            // Dọc tường bắc (sau lưng boss)
            for (float x = -hx + 2f; x < hx - 1.5f; x += R(2.5f, 4f))
            {
                if (Mathf.Abs(x) < DoorHalf + 2.5f || _rng.NextDouble() < 0.4) continue;
                DungeonKit.Place(FloorProps[_rng.Next(FloorProps.Length)], r, new Vector3(x, 0f, c.z + hz - R(0.8f, 1.5f)), R(0f, 360f));
            }
            if (a.index == 1)
            {
                // Đấu trường dung nham: bẫy gai ở các góc
                foreach (var p in new[] { new Vector3(-hx + 2.2f, 0, c.z - hz + 2.2f), new Vector3(hx - 2.2f, 0, c.z - hz + 2.2f), new Vector3(-hx + 2.2f, 0, c.z + hz - 2.2f), new Vector3(hx - 2.2f, 0, c.z + hz - 2.2f) })
                    DungeonKit.Place("Spikes", r, p, 0f);
            }
            // Rương báu lấp lánh sau lưng boss
            var chest = DungeonKit.Place("Chest_Gold", r, new Vector3(R(-3f, 3f), 0f, c.z + hz - 1.4f), 180f + R(-20f, 20f));
            if (chest != null) WorldKit.PointLight(chest.transform, new Vector3(0, 1.2f, -0.6f), new Color(1f, 0.85f, 0.4f), 1.5f, 4f);
        }

        static void StartHallProps(Transform root)
        {
            var r = new GameObject("DoDacSanh").transform;
            r.SetParent(root, false);
            var fire = DungeonKit.Place("Woodfire", r, new Vector3(-4.2f, 0, 6.5f), 0f, new Vector3(1.4f, 1.4f, 1.4f));
            if (fire != null)
            {
                WorldKit.Particles("LuaTrai", fire.transform, new Vector3(0, 0.5f, 0), new ParticleSpec
                {
                    color = new Color(1f, 0.5f, 0.12f), colorB = new Color(1f, 0.9f, 0.5f), rate = 40, lifetime = 0.7f, speed = 1.4f, size = 0.4f, radius = 0.25f, angle = 10f
                });
                WorldKit.PointLight(fire.transform, new Vector3(0, 1.2f, 0), new Color(1f, 0.6f, 0.25f), 4f, 10f, true);
            }
            DungeonKit.Place("Chest", r, new Vector3(4.6f, 0, 7.5f), -120f);
            DungeonKit.Place("Barrel", r, new Vector3(5.6f, 0, 5.8f), 20f);
            DungeonKit.Place("Barrel2", r, new Vector3(5.4f, 0, 4.4f), 70f);
            DungeonKit.Place("Crate", r, new Vector3(-5.6f, 0, 2.5f), 15f);
            DungeonKit.Place("Pedestal", r, new Vector3(-5.6f, 0, -2.5f), 0f, new Vector3(0.6f, 0.5f, 0.6f));
            DungeonKit.Place("Vase", r, new Vector3(-5.6f, 1.1f, -3.6f), 0f);
            DungeonKit.Place("Banner_wall", r, new Vector3(-7f + 0.05f, 3.9f, 4f), -90f);
            DungeonKit.Place("Banner_wall", r, new Vector3(7f - 0.05f, 3.9f, 4f), 90f);
            DgTorch(r, new Vector3(-7f, 2.2f, 8f), 90f, new Color(0.6f, 0.45f, 1f));
            DgTorch(r, new Vector3(7f, 2.2f, 8f), -90f, new Color(0.6f, 0.45f, 1f));
        }

        /// <summary>Đá vụn rải dọc chân tường cho sàn bớt trơn.</summary>
        static void Rubble(Transform root, Vector3 c, float hx, float hz, int seed)
        {
            var mat = WorldKit.Lit(new Color(0.3f, 0.28f, 0.36f), ArtLibrary.StoneTiles(), new Vector2(0.5f, 0.5f));
            var r = new GameObject("DaVun").transform;
            r.SetParent(root, false);
            for (int i = 0; i < 26; i++)
            {
                bool side = i % 2 == 0;
                float x = side ? (i % 4 == 0 ? -1 : 1) * R(hx - 2.5f, hx - 0.8f) : R(-hx + 1f, hx - 1f);
                float z = side ? c.z + R(-hz + 1f, hz - 1f) : c.z + (i % 3 == 0 ? -1 : 1) * R(hz - 2f, hz - 0.8f);
                if (Mathf.Abs(x) < 3.5f) continue; // chừa lối đi giữa
                float s = R(0.25f, 0.8f);
                WorldKit.Box("Da", r, new Vector3(x, s * 0.3f, z), new Vector3(s * R(0.8f, 1.5f), s * 0.7f, s), mat, false, new Vector3(R(-20, 20), R(0, 360), R(-20, 20)));
            }
        }

        /// <summary>Cờ treo trên tường hai bên, mang biểu tượng ấn kí màu của khu.</summary>
        static void Banners(Transform root, ArenaInfo a, float hx, float hz)
        {
            var cloth = WorldKit.Lit(new Color(a.theme.r * 0.35f, a.theme.g * 0.2f, a.theme.b * 0.45f) + new Color(0.12f, 0.03f, 0.1f), smoothness: 0.1f);
            var rod = WorldKit.Lit(new Color(0.5f, 0.38f, 0.15f), smoothness: 0.6f, metallic: 0.8f);
            var r = new GameObject("Co").transform;
            r.SetParent(root, false);
            for (int s = -1; s <= 1; s += 2)
                for (int k = 0; k < 2; k++)
                {
                    float z = a.center.z + (k == 0 ? -hz * 0.35f : hz * 0.35f);
                    float x = s * (hx - 0.15f);
                    var holder = new GameObject("CoTreo").transform;
                    holder.SetParent(r, false);
                    holder.localPosition = new Vector3(x, 3.1f, z);
                    holder.localRotation = Quaternion.Euler(0, s * -90f, 0);
                    WorldKit.Box("Thanh", holder, new Vector3(0, 1.05f, 0), new Vector3(1.8f, 0.08f, 0.08f), rod, false);
                    WorldKit.Box("Vai", holder, new Vector3(0, 0f, 0f), new Vector3(1.5f, 2.1f, 0.04f), cloth, false);
                    WorldKit.Box("DuoiCo", holder, new Vector3(0, -1.2f, 0f), new Vector3(1.06f, 0.5f, 0.04f), cloth, false, new Vector3(0, 0, 45f));
                    // local +Z hướng vào trong phòng → biểu tượng đặt phía trước tấm vải
                    WorldKit.Sprite("BieuTuong", holder, ArtLibrary.ArcaneCircle(), new Vector3(0, 0.1f, 0.05f), 1.1f, new Color(a.theme.r, a.theme.g, a.theme.b, 0.85f), 1);
                }
        }

        static void Decorate(Transform root, ArenaInfo a, float hx, float hz)
        {
            var r = new GameObject("ArenaDecor" + a.index).transform;
            r.SetParent(root, false);
            var c = a.center;
            var theme = a.theme;

            // Pháp trận lớn giữa sàn đấu (như vòng sáng dưới chân boss trong ảnh tham khảo)
            Floor(r, "ArenaCircle", c + new Vector3(0, 0.03f, 1.5f), Mathf.Min(hx, hz) - 1.5f, theme, 0.5f, 4f);
            Floor(r, "BossCircle", a.bossSpot + new Vector3(0, 0.04f, 0), 3.2f, theme, 0.8f, -12f);

            // Cột đá quanh đấu trường
            for (int side = -1; side <= 1; side += 2)
                for (int k = 0; k < 3; k++)
                    Pillar(r, new Vector3(side * (hx - 2f), 0, c.z - hz + 4f + k * (hz * 2f - 8f) / 2f), WallH + 1.5f, theme);

            Backdrop(r, a, hx, hz);
            if (_dg) ArenaProps(r, a, hx, hz);
            else
            {
                Rubble(r, a.center, hx, hz, a.index * 31 + 7);
                Banners(r, a, hx, hz);
            }
            Brazier(r, new Vector3(-4.5f, 0, a.bossSpot.z + 1.5f), theme);
            Brazier(r, new Vector3(4.5f, 0, a.bossSpot.z + 1.5f), theme);

            switch (a.index)
            {
                case 0: // Hầm ngục xanh ngọc: vũng slime phát sáng
                    for (int i = 0; i < 9; i++)
                    {
                        var p = c + new Vector3(Random.Range(-hx + 3f, hx - 3f), 0.035f, Random.Range(-hz + 2f, hz - 2f));
                        if (Mathf.Abs(p.x) < 3f) continue;
                        WorldKit.Sprite("Puddle", r, ArtLibrary.SoftDot(), p, Random.Range(1.5f, 3f), new Color(0.3f, 1f, 0.5f, 0.55f), -4, true);
                    }
                    Crystal(r, new Vector3(-hx + 1.8f, 0, c.z + hz - 2f), new Color(0.3f, 1f, 0.8f), 1.1f);
                    Crystal(r, new Vector3(hx - 1.8f, 0, c.z - hz + 2.5f), new Color(0.3f, 1f, 0.8f), 0.9f);
                    break;

                case 1: // Dung nham: hai dòng lava hai bên + tàn lửa bay
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var lava = WorldKit.Box("LavaRiver", r, new Vector3(side * (hx - 4.8f), 0.01f, c.z), new Vector3(2.2f, 0.05f, hz * 2f - 1f), _lava, false);
                        lava.AddComponent<ScrollTexture>().speed = new Vector2(0f, -0.06f);
                        for (int k = -1; k <= 1; k++)
                            WorldKit.PointLight(r, new Vector3(side * (hx - 4.8f), 1f, c.z + k * hz * 0.6f), new Color(1f, 0.45f, 0.1f), 3f, 8f, true);
                    }
                    WorldKit.Particles("AshEmbers", r, c + new Vector3(0, 0.2f, 0), new ParticleSpec
                    {
                        color = new Color(1f, 0.6f, 0.2f), colorB = new Color(1f, 0.85f, 0.4f), rate = 30, lifetime = 4f, speed = 1.2f,
                        size = 0.09f, shape = ParticleSystemShapeType.Box, boxSize = new Vector3(hx * 2f, hz * 2f, 1f), maxParticles = 300
                    });
                    break;

                default: // Pha lê: cụm pha lê tím + cột sáng
                    var purple = new Color(0.75f, 0.45f, 1f);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Crystal(r, new Vector3(side * (hx - 3.5f), 0, c.z - hz + 3f), purple, 1.5f);
                        Crystal(r, new Vector3(side * (hx - 3f), 0, c.z + hz - 3f), purple, 1.8f);
                        var beamMat = WorldKit.Lit(theme * 0.3f, emission: theme * 1.2f);
                        WorldKit.Prim(PrimitiveType.Cylinder, "LightBeam", r, new Vector3(side * 6.5f, 6f, a.bossSpot.z + 2f), new Vector3(0.25f, 6f, 0.25f), beamMat, false);
                    }
                    WorldKit.Particles("Motes", r, c + new Vector3(0, 0.5f, 0), new ParticleSpec
                    {
                        color = theme, colorB = purple, rate = 25, lifetime = 5f, speed = 0.5f, size = 0.12f,
                        shape = ParticleSystemShapeType.Box, boxSize = new Vector3(hx * 2f, hz * 2f, 2f), maxParticles = 300
                    });
                    break;
            }
        }
    }
}
