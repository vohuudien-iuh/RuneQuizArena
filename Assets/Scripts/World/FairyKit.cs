using System.Collections.Generic;
using UnityEngine;

namespace RuneMathMage.World
{
    /// <summary>
    /// Bộ model "Vùng đất thần tiên" dựng bằng Blender (Tools/Blender/build_kit.py) → Assets/Art/FairyKit/Resources/FairyKit/*.fbx.
    /// Vật liệu trong FBX đặt tên M_&lt;Tên&gt;; khi đặt model, mỗi vật liệu được đổi sang vật liệu URP tương ứng do bản đồ cung cấp
    /// (cùng bảng màu, có phát sáng cho tinh thể/đèn) để màu đồng bộ và không phụ thuộc cách Unity nhập vật liệu FBX.
    /// Quy ước Blender: gốc ở chân model, mặt trước quay về −Y (sau khi nhập: quay về −Z, khớp nhà/cổng của bản đồ).
    /// </summary>
    public static class FairyKit
    {
        const string Folder = "FairyKit/";
        static readonly Dictionary<string, GameObject> Prefabs = new Dictionary<string, GameObject>();
        static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();

        public static bool Available => Load("Cottage") != null;

        public static void SetMaterial(string name, Material m) => Mats[name] = m;
        public static void Reset() { Prefabs.Clear(); Mats.Clear(); }

        static GameObject Load(string name)
        {
            if (Prefabs.TryGetValue(name, out var p) && p != null) return p;
            p = Resources.Load<GameObject>(Folder + name);
            Prefabs[name] = p;
            return p;
        }

        static Material Map(Material src)
        {
            if (src == null) return null;
            string n = src.name.Replace(" (Instance)", "");
            int i = n.IndexOf("M_");
            if (i >= 0) n = n.Substring(i + 2);
            int dot = n.IndexOf('.');
            if (dot >= 0) n = n.Substring(0, dot);
            return Mats.TryGetValue(n, out var m) ? m : src;
        }

        /// <summary>Đặt model tên name tại pos (cục bộ trong parent), xoay yaw quanh trục đứng, phóng đều scale.</summary>
        public static GameObject Place(string name, Transform parent, Vector3 pos, float yaw = 0f, float scale = 1f)
        {
            var prefab = Load(name);
            if (prefab == null) return null;
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            holder.localPosition = pos;
            holder.localRotation = Quaternion.Euler(0f, yaw + 180f, 0f); // model Blender quay mặt về +Z → xoay để mặt trước về −Z
            holder.localScale = Vector3.one * scale;
            var go = Object.Instantiate(prefab, holder);
            go.name = name + "_mesh";
            go.transform.localPosition = Vector3.zero;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int k = 0; k < mats.Length; k++) mats[k] = Map(mats[k]);
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            return holder.gameObject;
        }
    }
}
