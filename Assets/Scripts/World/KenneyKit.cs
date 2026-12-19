using System.Collections.Generic;
using UnityEngine;

namespace RuneMathMage.World
{
    /// <summary>
    /// Đặt model của bộ Kenney "Fantasy Town Kit" (CC0) trong Assets/ThirdParty/Kenney/Resources/FantasyTown.
    /// Mọi model dùng chung một ảnh bảng màu (Textures/colormap.png), nên chỉ cần MỘT vật liệu URP/Lit cho cả bộ.
    /// Lưới gốc của bộ: 1 ô = 1 đơn vị, tường cao 1 và nằm ở mép +X của ô (xoay yaw để đặt sang mép khác).
    /// </summary>
    public static class KenneyKit
    {
        const string Folder = "FantasyTown/";
        static readonly Dictionary<string, GameObject> Prefabs = new Dictionary<string, GameObject>();
        static Material _mat, _matB, _matN;

        public static bool Available => Load("tree") != null;

        public static void ResetCache() { Prefabs.Clear(); _mat = null; _matB = null; _matN = null; }

        /// <summary>Bảng màu cho đá: giữ màu xám đá (không đổi sang kem như tường), chỉ đổi lá xanh.</summary>
        static Material MatN
        {
            get
            {
                if (_matN != null) return _matN;
                var tex = Remap(Resources.Load<Texture2D>(Folder + "Textures/colormap"), false);
                _matN = WorldKit.Lit(Color.white, tex, Vector2.one, smoothness: 0.12f);
                _matN.name = "Kenney_Nature";
                _matN.enableInstancing = true;
                return _matN;
            }
        }

        static GameObject Load(string name)
        {
            if (Prefabs.TryGetValue(name, out var p) && p != null) return p;
            p = Resources.Load<GameObject>(Folder + name);
            Prefabs[name] = p;
            return p;
        }

        /// <summary>Bảng màu thứ hai của bộ (variation-a): ô đỏ thành xanh lam/tím → mái nhà, mái tháp màu xanh.</summary>
        static Material MatB
        {
            get
            {
                if (_matB != null) return _matB;
                var tex = Remap(Resources.Load<Texture2D>(Folder + "Textures/variation-a"));
                if (tex == null) return Mat;
                _matB = WorldKit.Lit(Color.white, tex, Vector2.one, smoothness: 0.12f);
                _matB.name = "Kenney_VariationA";
                _matB.enableInstancing = true;
                return _matB;
            }
        }

        static Material Mat
        {
            get
            {
                if (_mat != null) return _mat;
                var tex = Remap(Resources.Load<Texture2D>(Folder + "Textures/colormap"));
                _mat = WorldKit.Lit(Color.white, tex, Vector2.one, smoothness: 0.12f);
                _mat.name = "Kenney_Colormap";
                _mat.enableInstancing = true;
                return _mat;
            }
        }

        /// <summary>
        /// Đổi tông bảng màu cho giống ảnh mẫu "vùng đất thần tiên": tường trắng tím → kem ấm, mái đỏ → cam,
        /// xanh ngọc (lá cây, hàng rào cây) → xanh lá tươi; các màu khác tăng độ rực nhẹ. Đá xám (tối hơn tường) giữ nguyên.
        /// Ảnh gốc không đọc được (thiếu isReadable) thì dùng nguyên bản.
        /// </summary>
        static Texture2D Remap(Texture2D src, bool walls = true)
        {
            if (src == null || !src.isReadable) return src;
            var px = src.GetPixels32();
            for (int i = 0; i < px.Length; i++)
            {
                Color c = px[i];
                Color.RGBToHSV(c, out float h, out float s, out float v);
                if (walls && s < 0.32f && v > 0.6f && (h > 0.55f && h < 0.8f || s < 0.08f))
                    c = Color.HSVToRGB(0.1f, 0.2f + (1f - v) * 0.25f, Mathf.Min(1f, 0.55f + v * 0.47f)); // tường (cả dải trắng và tím xám) → kem ấm
                else if ((h < 0.035f || h > 0.95f) && s > 0.35f)
                    c = Color.HSVToRGB(0.065f, Mathf.Min(1f, s * 1.08f), Mathf.Min(1f, v * 1.06f));     // mái đỏ → cam
                else if (h > 0.4f && h < 0.53f && s > 0.25f)
                    c = Color.HSVToRGB(0.29f, Mathf.Min(1f, s * 1.2f), Mathf.Min(1f, v * 1.02f));       // ngọc → xanh lá
                else if (s > 0.25f)
                    c = Color.HSVToRGB(h, Mathf.Min(1f, s * 1.12f), v);
                c.a = px[i].a / 255f;
                px[i] = c;
            }
            var t = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, name = src.name + "_fairy" };
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        /// <summary>Đặt một model. scale nhân đều 3 trục; collider: thêm hộp va chạm theo khung bao (nhà, tháp, đá lớn).</summary>
        public static GameObject Place(string name, Transform parent, Vector3 pos, float yaw = 0f, float scale = 1f, bool collider = false, int palette = 0)
        {
            var prefab = Load(name);
            if (prefab == null) return null;
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            holder.localPosition = pos;
            holder.localRotation = Quaternion.Euler(0f, yaw, 0f);
            holder.localScale = Vector3.one * scale;
            var go = Object.Instantiate(prefab, holder);
            go.name = name + "_mesh";
            go.transform.localPosition = prefab.transform.localPosition;
            go.transform.localRotation = prefab.transform.localRotation;
            go.transform.localScale = prefab.transform.localScale;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                var m = name.StartsWith("rock") ? MatN : palette == 1 ? MatB : Mat;
                for (int i = 0; i < mats.Length; i++) mats[i] = m;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            if (collider)
            {
                var b = ModelKit.Bounds(go);
                var box = holder.gameObject.AddComponent<BoxCollider>();
                box.center = holder.InverseTransformPoint(b.center);
                var s = b.size / Mathf.Max(0.001f, scale);
                box.size = new Vector3(s.x, s.y, s.z);
            }
            return holder.gameObject;
        }
    }
}
