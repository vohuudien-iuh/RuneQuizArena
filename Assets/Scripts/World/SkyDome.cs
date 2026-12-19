using UnityEngine;

namespace RuneMathMage.World
{
    /// <summary>
    /// Bầu trời chuyển màu (xanh đậm trên đỉnh → xanh nhạt/tím hồng ở chân trời) cho bản đồ thần tiên.
    /// Quả cầu tô màu theo đỉnh, vẽ TRƯỚC mọi thứ (hàng đợi Background, không ghi chiều sâu) và luôn đi theo camera,
    /// nên không che vật ở xa dù bán kính nhỏ hơn tầm nhìn; shader Sprites/Default không bị sương mù làm nhạt.
    /// </summary>
    public class SkyDome : MonoBehaviour
    {
        public static SkyDome Instance;
        public Camera target;

        static readonly Color Zenith = new Color(0.16f, 0.42f, 0.92f);
        static readonly Color Upper = new Color(0.36f, 0.62f, 0.98f);
        static readonly Color Horizon = new Color(0.78f, 0.88f, 1.00f);
        static readonly Color Glow = new Color(0.95f, 0.9f, 1.0f);  // ánh hồng ấm phía mặt trời
        static readonly Color Below = new Color(0.66f, 0.76f, 1.00f); // = màu sương (biển mây)

        public static SkyDome Create(Transform parent)
        {
            var go = new GameObject("SkyDome");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = BuildMesh(150f, 48, 24);
            var mr = go.AddComponent<MeshRenderer>();
            var mat = new Material(WorldKit.SpriteMat) { name = "RMM_SkyDome", renderQueue = 1000 };
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            Instance = go.AddComponent<SkyDome>();
            return Instance;
        }

        static Mesh BuildMesh(float r, int seg, int rings)
        {
            var v = new Vector3[(seg + 1) * (rings + 1)];
            var c = new Color[v.Length];
            var sunDir = new Vector3(0.45f, 0f, 0.9f).normalized; // hướng ánh hồng (phía trước-phải đường đi)
            for (int j = 0; j <= rings; j++)
            {
                float t = (float)j / rings;            // 0 = đỉnh, 1 = đáy
                float lat = Mathf.PI * t;
                float y = Mathf.Cos(lat), rr = Mathf.Sin(lat);
                for (int i = 0; i <= seg; i++)
                {
                    float a = 2f * Mathf.PI * i / seg;
                    var d = new Vector3(rr * Mathf.Sin(a), y, rr * Mathf.Cos(a));
                    int k = j * (seg + 1) + i;
                    v[k] = d * r;
                    Color col;
                    if (y > 0.55f) col = Color.Lerp(Upper, Zenith, (y - 0.55f) / 0.45f);
                    else if (y > 0.02f) col = Color.Lerp(Horizon, Upper, Mathf.Pow((y - 0.02f) / 0.53f, 0.8f));
                    else col = Color.Lerp(Horizon, Below, Mathf.Clamp01(-y * 6f));
                    float sun = Mathf.Max(0f, Vector3.Dot(new Vector3(d.x, 0f, d.z).normalized, sunDir));
                    float band = Mathf.Clamp01(1f - Mathf.Abs(y - 0.06f) / 0.3f);
                    col = Color.Lerp(col, Glow, sun * sun * band * 0.55f);
                    col.a = 1f;
                    c[k] = QualitySettings.activeColorSpace == ColorSpace.Linear ? col.linear : col; // màu đỉnh không tự đổi gamma

                }
            }
            var tri = new int[seg * rings * 6];
            int n = 0;
            for (int j = 0; j < rings; j++)
                for (int i = 0; i < seg; i++)
                {
                    int a = j * (seg + 1) + i, b = a + seg + 1;
                    tri[n++] = a; tri[n++] = b; tri[n++] = a + 1;
                    tri[n++] = a + 1; tri[n++] = b; tri[n++] = b + 1;
                }
            var m = new Mesh { name = "SkyDome" };
            m.vertices = v; m.colors = c; m.triangles = tri;
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f); // không bao giờ bị loại khỏi khung hình
            return m;
        }

        public void Follow(Camera cam)
        {
            if (cam != null) transform.position = cam.transform.position;
        }

        void LateUpdate()
        {
            Follow(target != null ? target : Camera.main);
        }

        void OnDestroy() { if (Instance == this) Instance = null; }
    }
}
