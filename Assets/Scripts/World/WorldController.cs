using System;
using System.Collections;
using System.Collections.Generic;
using RuneMathMage.Battle;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RuneMathMage.World
{
    /// <summary>
    /// Nét vẽ của người chơi được "vẽ lại" bằng ánh sáng giữa không trung, trước mặt pháp sư.
    /// Khi thi triển, các nét co lại thành quả cầu phép; khi xịt, các nét tắt dần và rơi xuống.
    /// </summary>
    public class AirGlyph : MonoBehaviour
    {
        public float size = 1.3f;
        public Color color = new Color(0.45f, 0.9f, 1f);
        public float aspect = 1f;

        // Mỗi nét 3 lớp: viền tối mỏng (tạo khối, nổi trên nền trời sáng) → hào quang nhạt cộng sáng → lõi chuyển màu, sáng nhất ở đầu bút
        class Stroke { public LineRenderer edge, glow, core, hot; public readonly List<Vector3> pts = new List<Vector3>(); }
        readonly List<Stroke> _strokes = new List<Stroke>();
        Transform _canvas;
        ParticleSystem _tip;
        const float EdgeW = 0.17f, GlowW = 0.36f, CoreW = 0.1f, HotW = 0.032f;   // nét dày, viền tối rõ để nổi trên nền trời / boss sáng

        public bool HasInk => _strokes.Count > 0;
        /// <summary>Vị trí đầu bút hiện tại trong thế giới (dùng cho IK tay cầm gậy).</summary>
        public Vector3 PenPosition => _tip != null ? _tip.transform.position : transform.position;

        public static AirGlyph Create(Transform parent)
        {
            var go = new GameObject("AirGlyph");
            go.transform.SetParent(parent, false);
            var g = go.AddComponent<AirGlyph>();
            g._canvas = new GameObject("Canvas").transform;
            g._canvas.SetParent(go.transform, false);
            g._tip = WorldKit.Particles("PenTip", go.transform, Vector3.zero, new ParticleSpec
            {
                color = Color.white, colorB = g.color, rate = 0, lifetime = 0.45f, speed = 0.35f, size = 0.1f,
                shape = ParticleSystemShapeType.Sphere, radius = 0.04f, sortingOrder = 45
            });
            return g;
        }

        static Material _coreMat, _glowMat, _edgeMat, _hotMat;

        /// <summary>Vật liệu nét (shader RMM/OverlayLine, có chiều sâu thật). 0 = viền, 1 = hào quang, 2 = lõi.</summary>
        static Material LineMat(int kind)
        {
            var cached = kind == 0 ? _edgeMat : kind == 1 ? _glowMat : kind == 2 ? _coreMat : _hotMat;
            if (cached != null) return cached;
            var sh = Resources.Load<Shader>("Shaders/RMM_OverlayLine");
            if (sh == null || !sh.isSupported) return WorldKit.SpriteMat;
            var m = new Material(sh) { name = "RMM_Glyph" + kind };
            m.SetFloat("_Boost", kind == 3 ? 1.8f : kind == 2 ? 1.35f : kind == 1 ? 1.2f : 1f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(kind == 1 ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
            m.renderQueue = 3000 + kind;
            if (kind == 0) _edgeMat = m; else if (kind == 1) _glowMat = m; else if (kind == 2) _coreMat = m; else _hotMat = m;
            return m;
        }

        Vector3 ToLocal(Vector2 uv) => new Vector3((uv.x - 0.5f) * size * aspect, (0.5f - uv.y) * size, 0f);

        static readonly AnimationCurve Taper = new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.12f, 1f), new Keyframe(1f, 1.05f));

        LineRenderer NewLine(string name, float width, int kind)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_canvas, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.alignment = LineAlignment.TransformZ;
            lr.widthMultiplier = width;
            lr.widthCurve = Taper;
            lr.numCapVertices = 5;
            lr.numCornerVertices = 4;
            lr.sharedMaterial = LineMat(kind);
            lr.sortingOrder = 40 + kind;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.positionCount = 0;
            return lr;
        }

        void Paint(Stroke s, Color c, float alpha = 1f)
        {
            // Kiểu nét neon dễ đọc trên mọi nền: viền gần đen đặc · thân màu bão hoà · chỉ trắng sáng ở giữa
            Color.RGBToHSV(c, out var hh, out var ss, out _);
            c = Color.HSVToRGB(hh, Mathf.Max(ss, 0.75f), 1f);
            var deep = Color.Lerp(c, Color.black, 0.82f);
            s.edge.colorGradient = Grad(new Color(deep.r, deep.g, deep.b, 0.95f * alpha), new Color(deep.r, deep.g, deep.b, 0.95f * alpha));
            s.glow.colorGradient = Grad(new Color(c.r, c.g, c.b, 0.32f * alpha), new Color(c.r, c.g, c.b, 0.55f * alpha));
            s.core.colorGradient = Grad(new Color(c.r, c.g, c.b, alpha), new Color(c.r, c.g, c.b, alpha));
            var hot = Color.Lerp(c, Color.white, 0.8f);
            if (s.hot != null) s.hot.colorGradient = Grad(new Color(hot.r, hot.g, hot.b, 0.9f * alpha), new Color(1f, 1f, 1f, alpha));
        }

        static Gradient Grad(Color a, Color b)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(Color.Lerp(a, b, 0.35f), 0.7f), new GradientColorKey(b, 1f) },
                      new[] { new GradientAlphaKey(a.a, 0f), new GradientAlphaKey(b.a, 1f) });
            return g;
        }

        public void BeginStroke(Vector2 uv)
        {
            var s = new Stroke { edge = NewLine("Edge", EdgeW, 0), glow = NewLine("Glow", GlowW, 1), core = NewLine("Core", CoreW, 2), hot = NewLine("Hot", HotW, 3) };
            Paint(s, color);
            _strokes.Add(s);
            AddPoint(uv);
        }

        public void AddPoint(Vector2 uv)
        {
            if (_strokes.Count == 0) { BeginStroke(uv); return; }
            var s = _strokes[_strokes.Count - 1];
            var p = ToLocal(uv);
            if (s.pts.Count > 0 && (s.pts[s.pts.Count - 1] - p).sqrMagnitude < 0.0004f) return;
            s.pts.Add(p);
            var arr = s.pts.ToArray();
            foreach (var lr in new[] { s.edge, s.glow, s.core, s.hot })
            {
                lr.positionCount = arr.Length;
                lr.SetPositions(arr);
            }
            // viền nằm sau lõi một chút (theo hướng nhìn) để không tranh độ sâu
            s.edge.transform.localPosition = new Vector3(0, 0, 0.01f);
            _tip.transform.localPosition = _canvas.localRotation * p;
            _tip.Emit(2);
        }

        public void Clear()
        {
            foreach (var s in _strokes) { Destroy(s.edge.gameObject); Destroy(s.glow.gameObject); Destroy(s.core.gameObject); Destroy(s.hot.gameObject); }
            _strokes.Clear();
            _canvas.localScale = Vector3.one;
            _canvas.localPosition = Vector3.zero;
        }

        public void SetColor(Color c)
        {
            color = c;
            var main = _tip.main;
            main.startColor = new ParticleSystem.MinMaxGradient(Color.white, c);
            foreach (var s in _strokes) Paint(s, c);
        }

        /// <summary>Các nét sáng rực rồi thu về tâm (trở thành quả cầu phép).</summary>
        public IEnumerator Collapse(float duration = 0.25f)
        {
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                float k = t / duration;
                _canvas.localScale = Vector3.one * (1f + 0.15f * Mathf.Sin(k * Mathf.PI) - k);
                foreach (var s in _strokes)
                {
                    s.core.widthMultiplier = CoreW + 0.05f * k;
                    s.core.colorGradient = Grad(Color.Lerp(color, Color.white, 0.4f + 0.6f * k), Color.white);
                }
                yield return null;
            }
            Clear();
        }

        /// <summary>Phép xịt: nét chuyển xám-đỏ, nhấp nháy, rơi xuống rồi biến mất.</summary>
        public IEnumerator Fizzle(float duration = 0.6f)
        {
            var c = new Color(1f, 0.35f, 0.35f);
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                float k = t / duration;
                float a = (1f - k) * (Mathf.Sin(t * 50f) > 0f ? 1f : 0.4f);
                foreach (var s in _strokes)
                {
                    s.core.colorGradient = Grad(new Color(c.r, c.g, c.b, a), new Color(c.r, c.g, c.b, a));
                    s.glow.colorGradient = Grad(new Color(0.4f, 0.4f, 0.4f, 0.2f * a), new Color(0.4f, 0.4f, 0.4f, 0.2f * a));
                    s.edge.colorGradient = Grad(new Color(0.15f, 0.05f, 0.05f, 0.6f * a), new Color(0.15f, 0.05f, 0.05f, 0.6f * a));
                    s.hot.colorGradient = Grad(new Color(1f, 0.7f, 0.7f, 0.6f * a), new Color(1f, 0.7f, 0.7f, 0.6f * a));
                }
                _canvas.localPosition = Vector3.down * 0.6f * k * k;
                yield return null;
            }
            Clear();
        }
    }

    /// <summary>Camera: chế độ khám phá (2.5D nhìn chéo từ trên) và chế độ chiến đấu (qua vai pháp sư).</summary>
    public class CameraRig : MonoBehaviour
    {
        public enum Mode { Explore, Battle }
        public Mode mode = Mode.Explore;
        public Transform follow;
        public BossActor boss;
        /// <summary>Bản đồ ngoài trời: camera thấp hơn, ngước lên nhìn xa phía trước để thấy cảnh khi đi.</summary>
        public bool lookAhead;
        /// <summary>Tâm đường tại z (bản đồ có đường cong): camera đứng trên đường phía sau pháp sư, nhìn theo đường phía trước.</summary>
        public System.Func<float, Vector3> path;

        Camera _cam;
        MageActor _mage;
        Vector3 _heading = Vector3.forward;
        Vector3 _vel;
        Vector3 _look;
        float _trauma;

        void Awake()
        {
            _cam = GetComponent<Camera>();
        }

        /// <summary>Khung nhìn khi đánh: qua vai phải pháp sư (dùng chung cho công cụ chụp xem trước).</summary>
        public static void BattleView(Vector3 p, Vector3 bossPos, float h, out Vector3 pos, out Vector3 look, float side = 1.7f)
        {
            var toBoss = bossPos - p; toBoss.y = 0f;
            var fwd = toBoss.sqrMagnitude > 1e-4f ? toBoss.normalized : Vector3.forward;
            var right = Vector3.Cross(Vector3.up, fwd);
            pos = p - fwd * 3.1f + right * side + Vector3.up * 1.45f;
            look = bossPos + Vector3.up * h * 0.42f + right * side * 0.82f;
        }

        /// <summary>Camera sau lưng pháp sư theo hướng đi heading (dùng chung cho bài test mô phỏng).</summary>
        public static void ChaseView(Vector3 p, Vector3 heading, out Vector3 pos, out Vector3 look)
        {
            var right = Vector3.Cross(Vector3.up, heading);
            pos = p - heading * 4.6f + Vector3.up * 2.4f + right * 0.5f;
            look = p + heading * 8f + Vector3.up * 1.5f;
        }

        /// <summary>Khung nhìn khi đi trên bản đồ thần tiên (dùng chung cho công cụ chụp xem trước).</summary>
        public static void ExploreView(Vector3 p, System.Func<float, Vector3> path, out Vector3 pos, out Vector3 look)
        {
            var fwd = Vector3.forward;
            if (path != null) { fwd = path(p.z + 1.5f) - path(p.z - 1.5f); fwd.y = 0f; fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward; }
            fwd = Vector3.Slerp(Vector3.forward, fwd, 0.55f).normalized; // không xoay hẳn ngang: vẫn thấy lâu đài phía trước
            var right = Vector3.Cross(Vector3.up, fwd);
            pos = p - fwd * 9.5f + right * 2.5f + Vector3.up * 7.5f;
            look = p + fwd * 9f + Vector3.up * 1.2f;
        }

        public void Shake(float amount) => _trauma = Mathf.Clamp01(_trauma + amount);

        public void Snap()
        {
            if (follow != null && follow.TryGetComponent<MageActor>(out var mg)) { _mage = mg; var f = mg.Facing; f.y = 0f; if (f.sqrMagnitude > 1e-4f) _heading = f.normalized; }
            Desired(out var pos, out var look);
            transform.position = pos;
            _look = look;
            transform.rotation = Quaternion.LookRotation(_look - pos);
        }

        void Desired(out Vector3 pos, out Vector3 look)
        {
            var p = follow != null ? follow.position : Vector3.zero;
            if (mode == Mode.Battle && boss != null)
            {
                // Qua vai phải pháp sư: pháp sư ở tiền cảnh bên trái, boss ở giữa-phải
                BattleView(p, boss.transform.position, boss.Height, out pos, out look, lookAhead ? 1.05f : 1.7f); // đường thần tiên hẹp: camera sát vai hơn, không đụng lan can cầu
                _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, 50f, Time.deltaTime * 3f);
            }
            else
            {
                if (lookAhead)
                {
                    // Góc nhìn sau lưng (kiểu game bắn súng góc thứ ba): camera ngay sau, hơi cao hơn đầu pháp sư,
                    // xoay theo hướng pháp sư đang đi (làm mượt để không lắc khi đường cong)
                    if (_mage == null && follow != null) _mage = follow.GetComponent<MageActor>();
                    var f = _mage != null ? _mage.Facing : Vector3.forward; f.y = 0f;
                    if (f.sqrMagnitude > 1e-4f) _heading = Vector3.Slerp(_heading, f.normalized, Mathf.Clamp01(Time.deltaTime * 2.2f)).normalized;
                    ChaseView(p, _heading, out pos, out look);
                    // Có vật chắn giữa pháp sư và camera (tháp, nhà, cây): kéo camera lại gần trước vật chắn
                    var head = p + Vector3.up * 1.6f;
                    var to = pos - head;
                    if (Physics.SphereCast(head, 0.35f, to.normalized, out var hit, to.magnitude, ~(1 << FairyBuilder.WallLayer), QueryTriggerInteraction.Ignore)
                        && (follow == null || !hit.transform.IsChildOf(follow)))
                        pos = head + to.normalized * Mathf.Max(1.5f, hit.distance - 0.2f);
                    _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, 60f, Time.deltaTime * 3f);
                }
                else
                {
                    pos = p + new Vector3(0f, 8.5f, -8.5f);
                    look = p + Vector3.up * 1f + Vector3.forward * 1.5f;
                    _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, 45f, Time.deltaTime * 3f);
                }
            }
        }

        void LateUpdate()
        {
            Desired(out var pos, out var look);
            float smooth = mode == Mode.Battle ? 0.45f : 0.18f;
            transform.position = Vector3.SmoothDamp(transform.position, pos, ref _vel, smooth);
            _look = Vector3.Lerp(_look, look, Time.deltaTime * (mode == Mode.Battle ? 3f : 8f));
            var rot = Quaternion.LookRotation(_look - transform.position);

            if (_trauma > 0f)
            {
                float s = _trauma * _trauma;
                float t = Time.time * 30f;
                rot *= Quaternion.Euler((Mathf.PerlinNoise(t, 0f) - 0.5f) * 6f * s, (Mathf.PerlinNoise(0f, t) - 0.5f) * 6f * s, 0f);
                _trauma = Mathf.Max(0f, _trauma - Time.deltaTime * 1.6f);
            }
            transform.rotation = rot;
        }
    }

    /// <summary>
    /// Quản lý toàn bộ thế giới 2.5D: bản đồ, pháp sư, các boss, camera, ánh sáng/sương mù theo khu vực,
    /// điều khiển di chuyển khi khám phá và các hiệu ứng phép (đạn phép, nổ hạt, loé sáng).
    /// </summary>
    public class WorldController : MonoBehaviour
    {
        public WorldLayout Layout { get; private set; }
        public MageActor Mage { get; private set; }
        public readonly List<BossActor> Bosses = new List<BossActor>();
        public AirGlyph Glyph { get; private set; }
        public CameraRig Rig { get; private set; }
        public Camera Cam { get; private set; }
        /// <summary>Chế độ AR (null khi chơi thường).</summary>
        public ArStage Ar { get; private set; }
        RectTransform _arUi;

        /// <summary>
        /// Tâm đấu trường AR: luôn cách pháp sư một đoạn cố định về phía trước (≈ giữa pháp sư và boss khi đánh),
        /// nên lúc đi giữa hai trận pháp sư "chạy tại chỗ" trên vòng phép, không trượt khỏi màn hình.
        /// </summary>
        public Vector3 ArFocus => Mage.transform.position + ArHeading * ArStage.FocusAhead;

        /// <summary>Hướng nhìn của trận AR: trong trận = pháp sư → boss; lúc chờ = hướng đường đi phía trước.</summary>
        public Vector3 ArHeading
        {
            get
            {
                var p = Mage.transform.position;
                Vector3 d;
                if (Ar != null && ActiveArena < Layout.arenas.Count)
                {
                    // AR: mỗi trận MỘT hướng cố định (chỗ đứng → boss) → cảnh không xoay lắc khi pháp sư dịch chuyển giữa hai trận
                    var a = Layout.arenas[ActiveArena];
                    d = a.bossSpot - a.playerSpot;
                }
                else if (Rig != null && Rig.mode == CameraRig.Mode.Battle && Rig.boss != null) d = Rig.boss.transform.position - p;
                else if (ActiveArena < Layout.arenas.Count && Layout.arenas[ActiveArena].playerSpot.z - p.z < 1f && ActiveArena < Bosses.Count)
                    d = Bosses[ActiveArena].transform.position - p; // sắp vào trận: quay sẵn về phía boss
                else d = Layout.PointAt(p.z + 3f) - Layout.PointAt(p.z);
                d.y = 0f;
                return d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.forward;
            }
        }

        /// <summary>AR: pháp sư không đi bộ. Mỗi khung dịch chuyển (vô hình) dọc đường tới chỗ đứng đánh boss kế tiếp;
        /// rương gợi ý / cổng / boss hiện ra ngay trước mặt khi tới mốc của chúng.</summary>
        const float ArHopSpeed = 30f, ArHopMax = 0.7f;
        void ArAdvance()
        {
            Mage.Drive(Vector3.zero, Time.deltaTime); // đứng yên (vẫn giữ trọng lực)
            if (_autoDelay > 0f) { _autoDelay -= Time.deltaTime; return; }
            if (ActiveArena >= Layout.arenas.Count) return;
            var target = Layout.arenas[ActiveArena].playerSpot;
            var p = Mage.transform.position;
            if (target.z - p.z < 0.05f) return;
            float z = Mathf.Min(target.z, p.z + Mathf.Min(ArHopSpeed * Time.deltaTime, ArHopMax));
            var q = target.z - z < 0.05f ? target : Layout.PointAt(z);
            Mage.Teleport(q + Vector3.up * 0.05f);
            Mage.Face(Mage.transform.position + ArHeading);
        }

        /// <summary>Đấu trường mà người chơi cần tới (chỉ số boss hiện tại).</summary>
        public int ActiveArena { get; set; }
        public bool Exploring { get; set; } = true;
        /// <summary>true: pháp sư tự đi tới boss kế tiếp (người chơi không cần điều khiển).</summary>
        public bool AutoWalk { get; set; } = true;
        float _autoDelay = 1.6f; // chờ một chút lúc bắt đầu / khi cổng đang mở
        public event Action<int> ArenaEntered;

        Vector3? _clickTarget;
        bool _arenaFired;
        Volume _volume;
        Light _fill;
        Light _sun;
        float _savedSunIntensity;
        Color _savedSunColor;
        Quaternion _savedSunRot;
        GameObject _hiddenSceneMap;
        bool _bakedWasHidden, _bakedHiddenByUs;
        static SkyMapScene BakedSky() => FindAnyObjectByType<SkyMapScene>(FindObjectsInactive.Include);

        /// <summary>Đang dùng bản đồ thử nghiệm Vùng đất thần tiên.</summary>
        public bool Fairy { get; private set; }
        // Bản đồ thần tiên: boss ẩn tới khi pháp sư đi tới mốc của nó rồi mới hiện ra
        readonly List<List<(Renderer r, bool on)>> _hiddenBosses = new List<List<(Renderer, bool)>>();
        Color _savedFog, _savedAmbient;
        bool _savedFogOn;
        float _savedFogDensity;
        AmbientMode _savedAmbientMode;
        UnityEngine.Rendering.SphericalHarmonicsL2 _savedProbe;
        CameraClearFlags _savedClear;
        Color _savedBg;

        /// <param name="arUi">Khác null = bật chế độ AR, nút/lời nhắc AR gắn vào đây.</param>
        public static WorldController Create(IReadOnlyList<BossDef> bosses, RectTransform arUi = null)
        {
            var go = new GameObject("World2_5D");
            var w = go.AddComponent<WorldController>();
            w._arUi = arUi;
            w.Build(bosses);
            return w;
        }

        void Build(IReadOnlyList<BossDef> bosses)
        {
            var themes = BossThemes(bosses);
            // Ưu tiên bản đồ đã dựng sẵn trong Scene (Editor: Rune Math Mage → Dựng bản đồ vào Scene)
            var sceneMap = FindAnyObjectByType<MapLayout>();
            Fairy = FairyBuilder.Selected;
            if (sceneMap != null && (Fairy || sceneMap.arenas.Count != bosses.Count))
            {
                // Bản đồ dựng sẵn chỉ có 3 đấu trường: trận khác 3 boss (1–2 hoặc 4–7) thì tạm ẩn và dựng bằng code đúng số phòng
                _hiddenSceneMap = sceneMap.gameObject;
                _hiddenSceneMap.SetActive(false);
                sceneMap = null;
            }
            if (sceneMap != null)
            {
                Layout = sceneMap.ToLayout();
                foreach (var a in Layout.arenas) if (a.exitGate != null) a.exitGate.ResetGate();
                Debug.Log("[World] Dùng bản đồ có sẵn trong Scene: " + sceneMap.name);
            }
            else if (Fairy && FairyBuilder.MapIndex == 2 && BakedSky() != null)
            {
                var baked = BakedSky();
                if (!baked.gameObject.activeSelf) { baked.gameObject.SetActive(true); _bakedWasHidden = true; }
                Layout = baked.ToLayout(themes);
                Debug.Log("[World] Bản đồ: Đảo bay (đã dựng sẵn trong Scene).");
            }
            else if (Fairy && FairyBuilder.MapIndex == 2 && SkyBuilder.Available)
            {
                Layout = SkyBuilder.Build(transform, themes);
                Debug.Log("[World] Bản đồ: Đảo bay.");
            }
            else if (Fairy)
            {
                Layout = FairyBuilder.Build(transform, themes);
                Debug.Log("[World] Bản đồ thử nghiệm: Vùng đất thần tiên.");
            }
            else
            {
                Layout = WorldBuilder.Build(transform, themes);
                Debug.Log("[World] Scene chưa có bản đồ → dựng bằng code lúc chạy.");
            }

            // Chơi map khác: tạm ẩn map Đảo bay dựng sẵn trong Scene
            var bakedOther = BakedSky();
            if (bakedOther != null && Layout.root != bakedOther.transform && bakedOther.gameObject.activeSelf) { bakedOther.gameObject.SetActive(false); _bakedHiddenByUs = true; }
            ReduceShadowCasters(Layout.root);
            Mage = MageActor.Create(transform, Layout.spawn);
            for (int i = 0; i < bosses.Count && i < Layout.arenas.Count; i++)
            {
                var a = Layout.arenas[i];
                Bosses.Add(BossActor.Create(transform, i, bosses[i].visual, a.bossSpot, themes[i], bosses[i].shieldColor));
            }
            Glyph = AirGlyph.Create(transform);

            SetupCameraAndLighting();
            if (Fairy && _arUi == null) for (int i = 0; i < Bosses.Count; i++) HideBoss(i);
        }

        static readonly string[] FlatDecor = { "RockPath", "Pebble", "Grass", "Flower", "Clover", "Plant", "Fern", "Petal", "Mushroom" };

        /// <summary>
        /// Tối ưu bóng đổ: bản đồ có ~1.100 vật thể và gần như vật nào cũng đổ bóng (vẽ thêm một lần cho mỗi tầng bóng).
        /// Đá lót đường nằm sát đất, cỏ / hoa / sỏi nhỏ thì bóng gần như không thấy → tắt đổ bóng (vẫn nhận bóng của cây, nhân vật).
        /// </summary>
        static void ReduceShadowCasters(Transform root)
        {
            if (root == null) return;
            int off = 0;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.shadowCastingMode == ShadowCastingMode.Off) continue;
                bool flat = r.bounds.size.magnitude < 1.5f;
                if (!flat)
                {
                    var mf = r.GetComponent<MeshFilter>();
                    string n = mf != null && mf.sharedMesh != null ? mf.sharedMesh.name : r.name;
                    foreach (var k in FlatDecor) if (n.StartsWith(k)) { flat = true; break; }
                }
                if (flat) { r.shadowCastingMode = ShadowCastingMode.Off; off++; }
            }
            Debug.Log($"[World] Tắt đổ bóng cho {off} vật nhỏ / sát đất");
        }

        public static List<Color> BossThemes(IReadOnlyList<BossDef> bosses)
        {
            var themes = new List<Color>();
            foreach (var b in bosses) themes.Add(new Color(b.shieldColor.r, b.shieldColor.g, b.shieldColor.b));
            return themes;
        }

        void SetupCameraAndLighting()
        {
            if (_arUi != null)
            {
                // AR: camera AR (đi theo điện thoại) thay camera Scene. CameraRig vẫn chạy trên một camera "ma" đã tắt
                // để mọi lệnh Rig.mode / Rig.Shake của trận đấu không phải sửa.
                Ar = ArStage.Create(this, _arUi);
                Ar.transform.SetParent(transform, false);
                Cam = Ar.Camera;
                var data = Cam.GetUniversalAdditionalCameraData();
                if (data != null) data.renderPostProcessing = false; // không chỉnh màu hình camera thật
                var proxy = new GameObject("RigProxy");
                proxy.transform.SetParent(transform, false);
                proxy.AddComponent<Camera>().enabled = false;
                Rig = proxy.AddComponent<CameraRig>();
            }
            else
            {
                Cam = Camera.main;
                if (Cam == null)
                {
                    var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                    Cam = camGo.AddComponent<Camera>();
                }
                _savedClear = Cam.clearFlags; _savedBg = Cam.backgroundColor;
                Cam.clearFlags = CameraClearFlags.SolidColor;
                Cam.nearClipPlane = 0.1f;
                Cam.farClipPlane = 200f;
                var data = Cam.GetUniversalAdditionalCameraData();
                if (data != null) data.renderPostProcessing = true;

                if (!Cam.TryGetComponent<CameraRig>(out var rig)) rig = Cam.gameObject.AddComponent<CameraRig>();
                Rig = rig;
            }
            // Đèn bổ trợ gắn theo camera: làm sáng mặt nhân vật/boss 3D đang nhìn thấy
            var fill = WorldKit.PointLight(Cam.transform, new Vector3(0f, 0.6f, 0.5f), new Color(1f, 0.97f, 0.92f), 2.6f, 20f);
            fill.name = "RMM_FillLight";
            _fill = fill;
            Rig.enabled = true;
            Rig.follow = Mage.transform;
            Rig.lookAhead = Fairy && _arUi == null;
            Rig.path = Fairy ? Layout.PathAt : null;
            Rig.mode = CameraRig.Mode.Explore;
            Rig.Snap();

            // Ánh trăng mờ: phần lớn ánh sáng đến từ đuốc, pha lê, dung nham
            foreach (var l in FindObjectsByType<Light>())
                if (l.type == LightType.Directional) { _sun = l; break; }
            if (_sun != null)
            {
                _savedSunIntensity = _sun.intensity; _savedSunColor = _sun.color; _savedSunRot = _sun.transform.rotation;
                // Game cho học sinh: ánh sáng ban ngày ấm, sáng rõ (thay cho ánh trăng mờ bản cũ)
                _sun.intensity = 2.1f;
                _sun.color = new Color(1f, 0.95f, 0.86f);
                _sun.transform.rotation = Quaternion.Euler(55f, -35f, 0f);
                _sun.shadows = LightShadows.Soft;
            }

            _savedFogOn = RenderSettings.fog; _savedFog = RenderSettings.fogColor; _savedFogDensity = RenderSettings.fogDensity;
            _savedAmbient = RenderSettings.ambientLight; _savedAmbientMode = RenderSettings.ambientMode;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.011f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            if (Fairy)
            {
                // Trời trong: sương rất loãng để thấy lâu đài, vách núi xa; nắng sáng ấm
                RenderSettings.fogDensity = 0.0019f;
                _savedProbe = RenderSettings.ambientProbe;
                FairyBuilder.ApplyAmbient();
                if (_sun != null) { _sun.intensity = 1.35f; _sun.color = new Color(1f, 0.96f, 0.9f); _sun.transform.rotation = Quaternion.Euler(42f, -30f, 0f); }
            }
            ApplyZone(true);
            if (Ar != null) RenderSettings.fog = false; // sương mù phủ lên hình camera thật trông rất xấu

            // Hậu kỳ: bloom cho các nguồn sáng phát quang, vignette, tone ACES
            var volGo = new GameObject("RMM_PostFX");
            volGo.transform.SetParent(transform, false);
            _volume = volGo.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 50;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(0.9f);
            bloom.scatter.Override(0.72f);
            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.14f);
            vig.smoothness.Override(0.5f);
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(Fairy ? TonemappingMode.Neutral : TonemappingMode.ACES); // ACES làm nhạt vùng sáng
            var color = profile.Add<ColorAdjustments>(true);
            // Bản đồ thần tiên ngoài trời đã đủ nắng: không tăng phơi sáng (tránh cháy trắng, bạc màu), tăng tương phản + bão hoà
            // Bản đồ thần tiên: ánh sáng dịu, màu tươi vừa phải (xanh ngọc – xanh dương – tím)
            color.postExposure.Override(Fairy ? 0.05f : 0.65f);
            color.saturation.Override(Fairy ? 26f : 18f);
            color.contrast.Override(Fairy ? 22f : 4f);
            _volume.sharedProfile = profile;
        }

        void ApplyZone(bool instant)
        {
            Zone best = null;
            float z = Mage.transform.position.z;
            foreach (var zn in Layout.zones)
                if (z >= zn.minZ && z <= zn.maxZ) best = zn;
            if (best == null) return;
            float k = instant ? 1f : Time.deltaTime * 1.5f;
            // Làm sáng màu sương/ánh sáng môi trường của từng khu (giữ sắc riêng mỗi đấu trường)
            var fog = Fairy ? best.fog : Color.Lerp(best.fog, new Color(0.55f, 0.66f, 0.92f), 0.55f);
            var amb = Fairy ? best.ambient : Color.Lerp(best.ambient, new Color(0.92f, 0.94f, 1f), 0.55f) * 1.15f;
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, fog, k);
            RenderSettings.ambientLight = Color.Lerp(RenderSettings.ambientLight, amb, k);
            Cam.backgroundColor = RenderSettings.fogColor;
        }

        void Update()
        {
            if (Mage == null) return;
            if (Ar != null && !Ar.Placed) { Mage.Drive(Vector3.zero, Time.deltaTime); UpdateGlyphAnchor(); return; } // chờ đặt đấu trường
            if (Ar != null) { if (Exploring) ArAdvance(); else Mage.Drive(Vector3.zero, Time.deltaTime); }
            else if (Exploring) { if (AutoWalk) HandleAutoWalk(); else HandleExploreInput(); }
            else Mage.Drive(Vector3.zero, Time.deltaTime);
            ApplyZone(false);
            UpdateOccluders();
            UpdateGlyphAnchor();

            if (Exploring && !_arenaFired && ActiveArena < Layout.arenas.Count
                && Mage.transform.position.z > Layout.arenas[ActiveArena].triggerZ)
            {
                _arenaFired = true;
                RevealBoss(ActiveArena);
                ArenaEntered?.Invoke(ActiveArena);
            }
        }

        public void ResetArenaTrigger() => _arenaFired = false;

        List<Renderer> _smallRenderers;
        readonly HashSet<Renderer> _camHidden = new HashSet<Renderer>();

        void LateUpdate()
        {
            if (!Fairy || Ar != null || Mage == null || Cam == null) return;
            if (_smallRenderers == null) _smallRenderers = OccluderCandidates(Layout.root);
            var boss = Rig.mode == CameraRig.Mode.Battle && Rig.boss != null ? Rig.boss : null;
            HideBetween(_smallRenderers, _camHidden, Cam.transform.position,
                boss != null ? new[] { Mage.ChestPosition, Mage.transform.position + Vector3.up * 1.8f, boss.CenterPosition, boss.transform.position + Vector3.up * 0.3f }
                             : new[] { Mage.ChestPosition, Mage.transform.position + Vector3.up * 1.8f });
        }

        /// <summary>Các vật nhỏ/vừa của bản đồ (cây, tường má bậc thang, cột, nhà, đèn...) có thể tạm ẩn khi chắn camera.</summary>
        public static List<Renderer> OccluderCandidates(Transform root)
        {
            var list = new List<Renderer>();
            if (root == null) return list;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r is SpriteRenderer) continue;
                if (r.bounds.size.magnitude > 16f) continue; // đảo, lâu đài, núi: không ẩn
                if (!IsHideable(r.transform, root)) continue;
                list.Add(r);
            }
            return list;
        }

        /// <summary>
        /// Chỉ vật trang trí đứng (cây, bụi, nhà, đèn, cờ, cột rune, đá nhỏ) mới được ẩn khi chắn camera.
        /// Cầu, lan can, bậc thang, mặt đường, quảng trường là kết cấu nhân vật đi trên: KHÔNG BAO GIỜ ẩn.
        /// </summary>
        static readonly HashSet<string> Hideable = new HashSet<string>
        {
            "TreeRound", "TreeTall", "TreeMagic", "Bush", "Cottage", "Windmill", "Lamp", "Banner", "CrystalPedestal",
            "Trunk", "Canopy", "Cone", "TreeGlow", "LampBase", "LampPost", "LampCrystal", "Lantern", "LanternCap",
            "BannerPole", "BannerFlag", "BannerEmblem", "BannerTip", "ObeliskBase", "Obelisk", "ObeliskCrystal",
            "Rock", "Flower", "Stem", "Tuft", "Crystal",
        };

        static readonly string[] HideablePrefix = { "TwistedTree", "CommonTree", "Pine_", "DeadTree", "Bush_", "Fern", "Plant_", "Rock_Medium", "LanternPost", "RuinPillar", "Flower_", "Mushroom" }; // cổng vòm KHÔNG ẩn: camera đi xuyên qua lòng cổng

        public static bool IsHideable(Transform t, Transform root)
        {
            for (; t != null && t != root; t = t.parent)
            {
                if (Hideable.Contains(t.name)) return true;
                foreach (var pre in HideablePrefix) if (t.name.StartsWith(pre)) return true;
            }
            return false;
        }

        /// <summary>Ẩn vật nằm giữa camera và các điểm cần thấy (pháp sư, boss); hiện lại khi không còn chắn.</summary>
        public static void HideBetween(List<Renderer> list, HashSet<Renderer> hidden, Vector3 cam, Vector3[] targets)
        {
            foreach (var r in list)
            {
                if (r == null) continue;
                var b = r.bounds;
                bool block = b.SqrDistance(cam) < 2.6f * 2.6f; // sát ống kính (cành cây, đèn) cũng ẩn
                b.Expand(0.3f);
                foreach (var t in targets)
                {
                    var d = t - cam;
                    float len = d.magnitude;
                    if (len < 0.01f) continue;
                    if (b.IntersectRay(new Ray(cam, d / len), out float dist) && dist < len - 0.5f) { block = true; break; }
                }
                if (block && r.enabled) { r.enabled = false; hidden.Add(r); }
                else if (!block && hidden.Contains(r)) { r.enabled = true; hidden.Remove(r); }
            }
        }

        readonly Dictionary<GameObject, Renderer[]> _occluderRenderers = new Dictionary<GameObject, Renderer[]>();

        /// <summary>Ẩn thanh vòm cổng khi pháp sư đang đi qua (camera theo sau sẽ nhìn xuyên qua cổng), hiện lại khi đã qua.</summary>
        void UpdateOccluders()
        {
            if (Layout.occluders.Count == 0 || Ar != null) return;
            float mz = Mage.transform.position.z;
            foreach (var (go, z) in Layout.occluders)
            {
                if (go == null) continue;
                if (!_occluderRenderers.TryGetValue(go, out var rs)) _occluderRenderers[go] = rs = go.GetComponentsInChildren<Renderer>(true);
                bool show = !(mz > z - 2f && mz < z + 10f);
                if (rs.Length > 0 && rs[0].enabled == show) continue;
                foreach (var r in rs) if (r != null) r.enabled = show;
            }
        }

        void HideBoss(int i)
        {
            while (_hiddenBosses.Count <= i) _hiddenBosses.Add(null);
            var list = new List<(Renderer, bool)>();
            foreach (var r in Bosses[i].GetComponentsInChildren<Renderer>(true)) { list.Add((r, r.enabled)); r.enabled = false; }
            _hiddenBosses[i] = list;
        }

        /// <summary>Boss hiện ra khi pháp sư tới mốc: bung hạt màu boss + phóng to từ nhỏ.</summary>
        void RevealBoss(int i)
        {
            if (i < 0 || i >= _hiddenBosses.Count || _hiddenBosses[i] == null) return;
            foreach (var (r, on) in _hiddenBosses[i]) if (r != null) r.enabled = on;
            _hiddenBosses[i] = null;
            var b = Bosses[i];
            Burst(b.transform.position + Vector3.up * 1.5f, Layout.arenas[i].theme, 70, 6f, 0.35f, 1f);
            StartCoroutine(PopIn(b.transform));
        }

        static IEnumerator PopIn(Transform t)
        {
            var full = t.localScale;
            for (float k = 0f; k < 1f; k += Time.deltaTime / 0.55f)
            {
                float e = 1f + 2.7f * Mathf.Pow(k - 1f, 3f) + 1.7f * Mathf.Pow(k - 1f, 2f); // phóng to có nảy nhẹ
                t.localScale = full * Mathf.Max(0.01f, e);
                yield return null;
            }
            t.localScale = full;
        }

        /// <summary>Tự đi dọc hành lang (trục x = 0) tới chỗ đứng chiến đấu của đấu trường hiện tại.</summary>
        void HandleAutoWalk()
        {
            if (_autoDelay > 0f) { _autoDelay -= Time.deltaTime; Mage.Drive(Vector3.zero, Time.deltaTime); return; }
            if (ActiveArena >= Layout.arenas.Count) { Mage.Drive(Vector3.zero, Time.deltaTime); return; }
            var target = Layout.arenas[ActiveArena].playerSpot;
            var p = Mage.transform.position;
            // Nhắm tới điểm trên tâm đường cách 3 m phía trước (đường cong ở bản đồ thần tiên, x = 0 ở hầm ngục):
            // hướng đi xoay theo khúc cua; gần tới chỗ đứng chiến đấu thì nhắm thẳng vào đó
            var aim = target.z - p.z > 3f ? Layout.PointAt(p.z + 3f) : target;
            var dir = aim - p; dir.y = 0f;
            if (Layout.PathAt == null) dir = new Vector3(Mathf.Clamp(-p.x, -1f, 1f) * 0.6f, 0f, target.z - p.z);
            if (dir.magnitude < 0.3f) { Mage.Drive(Vector3.zero, Time.deltaTime); return; }
            Mage.Drive(dir.normalized * 0.75f, Time.deltaTime);
        }

        void HandleExploreInput()
        {
            var dir = Vector3.zero;
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) dir.z += 1;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) dir.z -= 1;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) dir.x += 1;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) dir.x -= 1;
            }
            if (dir.sqrMagnitude > 0f) _clickTarget = null;

            // Nhấp chuột / chạm vào mặt đất để đi tới
            // Pointer.current = chuột trên máy tính, ngón tay trên điện thoại
            var pointer = Pointer.current;
            if (pointer != null && pointer.press.isPressed && !OverUI(pointer.position.ReadValue()))
            {
                var ray = Cam.ScreenPointToRay(pointer.position.ReadValue());
                if (new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float dist))
                    _clickTarget = ray.GetPoint(dist);
            }
            if (_clickTarget.HasValue && dir.sqrMagnitude == 0f)
            {
                var d = _clickTarget.Value - Mage.transform.position; d.y = 0f;
                if (d.magnitude < 0.3f) _clickTarget = null;
                else dir = d.normalized * Mathf.Clamp01(d.magnitude);
            }
            Mage.Drive(dir, Time.deltaTime);
        }

        static readonly List<RaycastResult> _uiHits = new List<RaycastResult>();
        /// <summary>Điểm màn hình có nằm trên nút/bảng UI không (tự raycast để đúng cả với chạm, kể cả khung đầu tiên).</summary>
        public static bool OverUI(Vector2 screenPos)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            _uiHits.Clear();
            es.RaycastAll(new PointerEventData(es) { position = screenPos }, _uiHits);
            return _uiHits.Count > 0;
        }

        /// <summary>Hạ bảng ấn kí xuống (mét) — khi thẻ câu hỏi che phía trên, để thấy trọn nét vẽ.</summary>
        public float GlyphLower;
        float _glyphDrop;

        void UpdateGlyphAnchor()
        {
            if (Cam == null || Glyph == null) return;
            // Bảng ấn kí lơ lửng trước mặt pháp sư, hướng về camera
            var boss = ActiveArena < Bosses.Count ? Bosses[ActiveArena] : null;
            var fwd = boss != null ? (boss.transform.position - Mage.transform.position) : Vector3.forward;
            fwd.y = 0; fwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward;
            var right = Vector3.Cross(Vector3.up, fwd);
            // Phía trước - bên phải pháp sư (camera nhìn qua vai phải): nằm trong khoảng trống giữa pháp sư và boss trên màn hình,
            // không bị đầu/sừng/tóc của nhân vật che, vẫn ở trước mặt để tay cầm gậy vươn tới như đang vẽ phép lên không trung
            _glyphDrop = Mathf.Lerp(_glyphDrop, GlyphLower, 1f - Mathf.Exp(-Time.deltaTime * 6f));
            Glyph.transform.position = Mage.transform.position + fwd * 1.7f + right * 0.85f + Vector3.up * (1.7f - _glyphDrop);
            Glyph.transform.rotation = Cam.transform.rotation;
        }

        // ================== Chuyển chế độ ==================
        public IEnumerator EnterBattle(int index)
        {
            Exploring = false;
            _clickTarget = null;
            var arena = Layout.arenas[index];
            var boss = Bosses[index];
            Mage.Locked = false;
            if (Ar != null) Mage.Teleport(arena.playerSpot + Vector3.up * 0.05f); // AR: đứng yên tại chỗ, không đi bộ
            else yield return Mage.WalkTo(arena.playerSpot, 5f);
            Mage.Locked = true;
            Mage.Face(boss.transform.position);
            boss.FaceTowards(Mage.transform.position);
            Rig.boss = boss;
            Rig.mode = CameraRig.Mode.Battle;
            boss.SetShield(true);
            yield return new WaitForSeconds(0.5f);
            Rig.Shake(0.6f);
            yield return boss.Roar();
        }

        public void ExitBattle()
        {
            Rig.mode = CameraRig.Mode.Explore;
            Mage.Locked = false;
            Exploring = true;
            _autoDelay = 1.8f; // đợi cổng phép chìm xuống
        }

        // ================== Hiệu ứng ==================
        public void Burst(Vector3 pos, Color color, int count, float speed, float size, float lifetime = 0.8f)
        {
            var ps = WorldKit.Particles("Burst", transform, pos, new ParticleSpec
            {
                color = color, colorB = Color.Lerp(color, Color.white, 0.6f), burst = count, lifetime = lifetime, speed = speed,
                size = size, shape = ParticleSystemShapeType.Sphere, radius = 0.2f, loop = false, euler = Vector3.zero, gravity = 0.3f, sortingOrder = 50
            });
            Destroy(ps.gameObject, lifetime + 0.5f);
        }

        public void FlashLight(Vector3 pos, Color color, float intensity, float range, float duration) =>
            StartCoroutine(FlashLightCo(pos, color, intensity, range, duration));

        IEnumerator FlashLightCo(Vector3 pos, Color color, float intensity, float range, float duration)
        {
            var l = WorldKit.PointLight(transform, pos, color, intensity, range);
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                l.intensity = intensity * (1f - t / duration);
                yield return null;
            }
            Destroy(l.gameObject);
        }

        /// <summary>Đạn phép bay theo đường cong, kèm vệt hạt và đèn chiếu sáng môi trường.</summary>
        public IEnumerator Projectile(Vector3 from, Vector3 to, Sprite sprite, Color color, float size, float duration, float arc)
        {
            var go = new GameObject("Projectile");
            go.transform.SetParent(transform, false);
            go.transform.position = from;
            var visual = WorldKit.Sprite("Sprite", go.transform, sprite, Vector3.zero, size, Color.white, 48);
            visual.gameObject.AddComponent<Billboard>().upright = false;
            var glow = WorldKit.Sprite("Glow", go.transform, Art.ArtLibrary.SoftDot(), Vector3.zero, size * 2.2f, new Color(color.r, color.g, color.b, 0.7f), 47);
            glow.gameObject.AddComponent<Billboard>().upright = false;
            var light = WorldKit.PointLight(go.transform, Vector3.zero, color, 5f, 7f);
            var trail = WorldKit.Particles("Trail", go.transform, Vector3.zero, new ParticleSpec
            {
                color = color, colorB = Color.white, rate = 120, lifetime = 0.45f, speed = 0.3f, size = size * 0.5f,
                shape = ParticleSystemShapeType.Sphere, radius = size * 0.2f, euler = Vector3.zero, sortingOrder = 46
            });

            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                float k = t / duration;
                go.transform.position = Vector3.Lerp(from, to, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * arc;
                visual.transform.localScale = Vector3.one * size * (1f + 0.2f * Mathf.Sin(t * 30f));
                yield return null;
            }
            go.transform.position = to;
            trail.transform.SetParent(transform, true);
            WorldKit.SetRate(trail, 0f);
            Destroy(trail.gameObject, 1f);
            Destroy(go);
        }

        /// <summary>Bong bóng sáng quanh pháp sư (khiên chặn đòn / hồi máu).</summary>
        public IEnumerator MageBubble(Color c)
        {
            var sr = WorldKit.Sprite("Bubble", transform, Art.ArtLibrary.Bubble(), Mage.ChestPosition, 1.2f, c, 35);
            sr.gameObject.AddComponent<Billboard>().upright = false;
            Burst(Mage.ChestPosition, c, 40, 3f, 0.2f);
            for (float t = 0; t < 0.9f; t += Time.deltaTime)
            {
                float k = t / 0.9f;
                sr.transform.position = Mage.ChestPosition;
                sr.transform.localScale = Vector3.one * Mathf.Lerp(1.2f, 3f, Mathf.Sqrt(k));
                sr.color = new Color(c.r, c.g, c.b, 1f - k);
                yield return null;
            }
            Destroy(sr.gameObject);
        }

        void OnDestroy()
        {
            if (_hiddenSceneMap != null) _hiddenSceneMap.SetActive(true);
            var baked = BakedSky();
            if (baked != null)
            {
                if (_bakedWasHidden) baked.gameObject.SetActive(false);
                if (_bakedHiddenByUs) baked.gameObject.SetActive(true);
            }
            if (_fill != null) Destroy(_fill.gameObject);
            if (Rig != null) Rig.enabled = false;
            if (_sun != null)
            {
                _sun.intensity = _savedSunIntensity; _sun.color = _savedSunColor; _sun.transform.rotation = _savedSunRot;
            }
            RenderSettings.fog = _savedFogOn;
            RenderSettings.fogColor = _savedFog;
            RenderSettings.fogDensity = _savedFogDensity;
            RenderSettings.ambientLight = _savedAmbient;
            if (Fairy) RenderSettings.ambientProbe = _savedProbe;
            RenderSettings.ambientMode = _savedAmbientMode;
            if (Cam != null && Ar == null) { Cam.clearFlags = _savedClear; Cam.backgroundColor = _savedBg; }
        }
    }
}
