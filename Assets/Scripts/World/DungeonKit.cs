using System.Collections.Generic;
using UnityEngine;

namespace RuneMathMage.World
{
    /// <summary>
    /// Đặt các mảnh dungeon CC0 (Quaternius "LowPoly Modular Dungeon Pack") nằm trong
    /// Assets/ThirdParty/Quaternius/Resources/Dungeon. Mảnh tường/sàn theo lưới 2 m:
    ///  • Wall_Modular: rộng 2 (x) × cao 2 (y, tâm ở giữa) × dày 0.44
    ///  • Floor_Modular: 2 × 2, dày 0.26 (tâm ở giữa)
    ///  • Column: cao 4, gốc ở chân · Arch: rộng 4.1, cao 4 · Arch_bars: song sắt vừa cổng vòm
    /// Material nhập từ FBX được chuyển sang URP/Lit MỘT lần mỗi loại và dùng chung (GPU instancing).
    /// </summary>
    public static class DungeonKit
    {
        const string Folder = "Dungeon/";
        static readonly Dictionary<string, GameObject> Prefabs = new Dictionary<string, GameObject>();
        static readonly Dictionary<Material, Material> Converted = new Dictionary<Material, Material>();
        static bool? _available;

        public static bool Available
        {
            get
            {
                if (!_available.HasValue) _available = Load("Wall_Modular") != null && Load("Floor_Modular") != null;
                return _available.Value;
            }
        }

        public static void ResetCache()
        {
            _available = null;
            Prefabs.Clear();
            Converted.Clear();
        }

        static GameObject Load(string name)
        {
            if (Prefabs.TryGetValue(name, out var p) && p != null) return p;
            p = Resources.Load<GameObject>(Folder + name);
            Prefabs[name] = p;
            return p;
        }

        /// <summary>Đặt một mảnh. yaw: xoay quanh trục đứng. scale: nhân thêm vào tỉ lệ gốc.</summary>
        public static GameObject Place(string name, Transform parent, Vector3 pos, float yaw = 0f, Vector3? scale = null, Color? tint = null)
        {
            var prefab = Load(name);
            if (prefab == null) return null;
            // Bọc trong một "holder" có trục theo thế giới: xoay yaw + scale theo (rộng, cao, sâu) thực,
            // không phụ thuộc phép xoay trục (-90° X) mà FBX từ Blender mang theo.
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            holder.localPosition = pos;
            holder.localRotation = Quaternion.Euler(0f, yaw, 0f);
            if (scale.HasValue) holder.localScale = scale.Value;
            var go = Object.Instantiate(prefab, holder);
            go.name = name + "_mesh";
            go.transform.localPosition = prefab.transform.localPosition;
            go.transform.localRotation = prefab.transform.localRotation;
            go.transform.localScale = prefab.transform.localScale;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = Convert(mats[i], tint);
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            return holder.gameObject;
        }

        static Material Convert(Material src, Color? tint)
        {
            if (src == null) return null;
            if (tint == null && Converted.TryGetValue(src, out var m) && m != null) return m;
            var lit = WorldKit.LitShader;
            Color col = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : (src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white);
            if (tint.HasValue) col = Color.Lerp(col, tint.Value, 0.55f);
            var tex = src.mainTexture;
            m = new Material(lit) { name = "Dg_" + src.name + (tint.HasValue ? "_t" : ""), enableInstancing = true };
            m.SetColor("_BaseColor", col);
            if (tex != null) m.SetTexture("_BaseMap", tex);
            bool fire = src.name.Contains("Fire");
            m.SetFloat("_Smoothness", src.name.Contains("Metal") || src.name.Contains("Iron") || src.name.Contains("Steel") || src.name.Contains("Gold") ? 0.6f : 0.12f);
            if (src.name.Contains("Metal") || src.name.Contains("Iron") || src.name.Contains("Steel") || src.name.Contains("Gold")) m.SetFloat("_Metallic", 0.6f);
            if (fire)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(1f, 0.55f, 0.15f) * 2.5f);
            }
            if (src.name.Contains("Cobweb"))
            {
                // Mạng nhện: bán trong suốt
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = 3000;
                col.a = 0.55f; m.SetColor("_BaseColor", col);
            }
            if (tint == null) Converted[src] = m;
            return m;
        }

        // ================= Khối kiến trúc ghép từ mảnh =================

        /// <summary>Lát sàn bằng Floor_Modular cho hình chữ nhật (tâm cx, cz; rộng w theo x, dài d theo z).</summary>
        public static void Floor(Transform parent, float cx, float cz, float w, float d, System.Random rng)
        {
            int nx = Mathf.Max(1, Mathf.RoundToInt(w / 2f)), nz = Mathf.Max(1, Mathf.RoundToInt(d / 2f));
            float sx = w / (nx * 2f), sz = d / (nz * 2f);
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    float x = cx - w / 2f + (i + 0.5f) * 2f * sx;
                    float z = cz - d / 2f + (j + 0.5f) * 2f * sz;
                    string piece = rng.NextDouble() < 0.12 ? "Floor_BricksSeparate" : "Floor_Modular";
                    Place(piece, parent, new Vector3(x, -0.13f, z), 90f * rng.Next(4), new Vector3(sx, 1f, sz));
                }
        }

        /// <summary>
        /// Dựng một bức tường thẳng từ a tới b (trên mặt đất), cao `rows` hàng (mỗi hàng 2 m),
        /// có cột ở hai đầu và mỗi ~8 m. Bỏ trống đoạn |t - gapCenter| &lt; gapHalf (cửa) nếu gapHalf &gt; 0.
        /// </summary>
        public static void WallLine(Transform parent, Vector3 a, Vector3 b, int rows, float gapCenter = 0f, float gapHalf = 0f, bool columns = true, float rowScale = 1f)
        {
            var dir = b - a; float len = dir.magnitude;
            if (len < 0.1f) return;
            dir /= len;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg - 90f; // trục x của mảnh tường dọc theo hướng tường
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 2f));
            float seg = len / n;
            for (int i = 0; i < n; i++)
            {
                float t = (i + 0.5f) * seg;
                if (gapHalf > 0f && Mathf.Abs(t - gapCenter) < gapHalf) continue;
                var p = a + dir * t;
                for (int r = 0; r < rows; r++)
                    Place("Wall_Modular", parent, p + Vector3.up * ((1f + r * 2f) * rowScale), yaw, new Vector3(seg / 2f, rowScale, 1f));
                // Gờ trên đỉnh tường
                Place("WallCover_Modular", parent, p + Vector3.up * (rows * 2f * rowScale + 1.0f), yaw, new Vector3(seg / 2f, 1f, 1f));
            }
            if (!columns) return;
            int every = Mathf.Max(1, Mathf.RoundToInt(8f / seg));
            for (int i = 0; i <= n; i += every)
            {
                float t = i * seg;
                if (gapHalf > 0f && Mathf.Abs(t - gapCenter) < gapHalf - 0.1f) continue;
                Place(i % 2 == 0 ? "Column" : "Column2", parent, a + dir * t, 0f, new Vector3(1f, rows * 2f / 4.07f, 1f));
            }
            if (n % every != 0) Place("Column", parent, b, 0f, new Vector3(1f, rows * 2f / 4.07f, 1f));
        }
    }
}
