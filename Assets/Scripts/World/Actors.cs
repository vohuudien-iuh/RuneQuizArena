using System.Collections;
using RuneMathMage.Art;
using UnityEngine;

namespace RuneMathMage.World
{
    /// <summary>
    /// Pháp sư người chơi (CharacterController + model 3D Wizard của Quaternius).
    /// Hoạt ảnh: Idle_Weapon (đứng), Run_Weapon (chạy), Idle_Attacking (niệm chú khi người chơi đang vẽ),
    /// Spell1 (ra chiêu), RecieveHit (bị đánh), Spell2 (mừng thắng), Death (thua).
    /// Không có model → dùng sprite 2D (art vẽ bằng code) để game vẫn chạy.
    /// </summary>
    public class MageActor : MonoBehaviour
    {
        // Nhân vật do người chơi chọn ở sảnh
        readonly RuneMathMage.Data.CharacterDef _char = RuneMathMage.Data.CharacterCatalog.Current;
        string ModelPath => _char.modelPath;
        const float ModelHeight = 1.9f;
        const float ModelYaw = 0f;          // hiệu chỉnh hướng mặt của FBX
        const float SpriteScale = 0.28f;
        const float MoveSpeed = 5.5f;
        /// <summary>Hệ số tốc độ chạy (chế độ AR tăng lên khi đi giữa hai trận).</summary>
        public float SpeedScale { get; set; } = 1f;
        static readonly Color Magic = new Color(0.45f, 0.9f, 1f);

        public bool Channeling { get; set; }
        public bool Locked { get; set; }
        public Vector3 Facing { get; private set; } = Vector3.forward;
        public Color ChannelColor { get; set; } = Magic;
        public bool Uses3DModel => _model != null;
        /// <summary>Điểm tay phải (cầm gậy) cần vươn tới — đặt bởi màn chơi khi người chơi đang vẽ. null = tắt IK.</summary>
        public Vector3? HandTarget { get; set; }

        CharacterController _cc;
        SpriteRenderer _floorCircle, _orbGlow;
        Light _orbLight;
        ParticleSystem _channelFx;
        float _speed01, _vy, _channel01, _t;

        // 3D
        GameObject _model;
        Transform _modelRoot;
        ClipPlayer _anim;
        FlashFx _flashFx;
        Renderer _staff;
        bool _animLocked, _dead;
        Transform _upperArm, _lowerArm, _fist, _staffTip;
        float _ikWeight;
        Vector3 _ikTarget;

        // 2D (dự phòng)
        Transform _visual, _body;
        SpriteRenderer _sprite, _flash;
        Vector3 _poseOffset;
        float _poseTilt;
        Vector3 _squash = Vector3.one;

        /// <summary>Vị trí pha lê đầu gậy (điểm xuất phát của phép).</summary>
        public Vector3 OrbPosition => _orbGlow != null ? _orbGlow.transform.position : transform.position + Vector3.up * 1.8f;
        public Vector3 ChestPosition => transform.position + Vector3.up * 1.1f;

        public static MageActor Create(Transform parent, Vector3 pos)
        {
            var go = new GameObject("Mage");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var m = go.AddComponent<MageActor>();
            m.Build();
            return m;
        }

        void Build()
        {
            _cc = gameObject.AddComponent<CharacterController>();
            _cc.height = 1.8f; _cc.radius = 0.4f; _cc.center = new Vector3(0, 0.95f, 0);
            _cc.stepOffset = 0.3f;

            WorldKit.Sprite("Shadow", transform, ArtLibrary.SoftDot(), new Vector3(0, 0.02f, 0), 1.6f, new Color(0, 0, 0, 0.45f), -3, true);
            _floorCircle = WorldKit.Sprite("CastCircle", transform, ArtLibrary.ArcaneCircle(), new Vector3(0, 0.04f, 0), 2.6f, new Color(1, 1, 1, 0), -2, true);
            _floorCircle.gameObject.AddComponent<Spin>().degreesPerSecond = 40f;

            _modelRoot = new GameObject("Model").transform;
            _modelRoot.SetParent(transform, false);
            _model = ModelKit.Spawn(ModelPath, _modelRoot, ModelHeight, ModelYaw);
            if (_model != null) Setup3D();
            else Setup2D();

            _orbLight = WorldKit.PointLight(_orbGlow.transform, Vector3.zero, Magic, 1.5f, 6f);
            _channelFx = WorldKit.Particles("ChannelMotes", transform, new Vector3(0, 0.1f, 0), new ParticleSpec
            {
                color = Magic, colorB = Color.white, rate = 0, lifetime = 1.2f, speed = 1.6f, size = 0.14f,
                shape = ParticleSystemShapeType.Circle, radius = 1.1f, angle = 0f, sortingOrder = 25
            });
        }

        void Setup3D()
        {
            ModelKit.EnsureUrpMaterials(_model, 0.2f);
            ModelKit.ApplyTexture(_model, _char.bodyTexture, skipRendererContaining: _char.weaponKeyword);
            if (_char.weaponKeyword != null) ModelKit.ApplyTexture(_model, _char.weaponTexture, onlyRendererContaining: _char.weaponKeyword);
            var animator = _model.GetComponentInChildren<Animator>();
            if (animator == null) animator = _model.AddComponent<Animator>();
            _anim = _model.AddComponent<ClipPlayer>();
            _anim.Init(animator, ModelPath);
            _anim.Play(_char.idle, 0f);
            CharacterFx.Attach(_model, _char);   // hiệu ứng hạt riêng của nhân vật (lá, tàn lửa, sao, tuyết, khói tím)
            _flashFx = new FlashFx(_model);
            foreach (var r in _model.GetComponentsInChildren<Renderer>(true))
                if (_char.weaponKeyword != null && r.name.Contains(_char.weaponKeyword)) _staff = r;
            foreach (var t in _model.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "UpperArm.R") _upperArm = t;
                else if (t.name == "LowerArm.R") _lowerArm = t;
                else if (t.name == "Fist.R") _fist = t;
                else if (t.name == "StaffTip") _staffTip = t;   // gậy liền khối với thân (model Tripo): phép tụ ở đầu gậy
            }
            // Đốm sáng pha lê: không gắn vào xương, cập nhật vị trí theo bounds của gậy mỗi khung hình
            _orbGlow = WorldKit.Sprite("OrbGlow", transform, ArtLibrary.SoftDot(), new Vector3(0, 1.9f, 0), 0.6f, new Color(Magic.r, Magic.g, Magic.b, 0.6f), 2);
            _orbGlow.gameObject.AddComponent<Billboard>().upright = false;
        }

        void Setup2D()
        {
            _visual = new GameObject("Visual").transform;
            _visual.SetParent(transform, false);
            _visual.gameObject.AddComponent<Billboard>().tilt = 0.45f;
            _body = new GameObject("Body").transform;
            _body.SetParent(_visual, false);
            var sprite = ArtLibrary.MageWorld();
            _sprite = WorldKit.Sprite("Sprite", _body, sprite, Vector3.zero, SpriteScale, Color.white, 0);
            _flash = WorldKit.Sprite("Flash", _body, ArtLibrary.Silhouette(sprite), Vector3.zero, SpriteScale, new Color(1, 1, 1, 0), 1);
            float w = sprite.rect.width / sprite.pixelsPerUnit, h = sprite.rect.height / sprite.pixelsPerUnit;
            var uv = ArtLibrary.MageOrbUV;
            var orbLocal = new Vector3((uv.x - 0.5f) * w, (uv.y - ArtLibrary.MageFootPivot) * h, -0.02f) * SpriteScale;
            _orbGlow = WorldKit.Sprite("OrbGlow", _body, ArtLibrary.SoftDot(), orbLocal, 0.7f, new Color(Magic.r, Magic.g, Magic.b, 0.6f), 2);
        }

        // ---------------- Di chuyển ----------------
        public void Drive(Vector3 dir, float dt)
        {
            if (Locked || _dead) dir = Vector3.zero;
            dir.y = 0f;
            if (dir.sqrMagnitude > 1f) dir.Normalize();
            if (dir.sqrMagnitude > 0.01f) Facing = Vector3.Slerp(Facing, dir.normalized, 12f * dt);
            _speed01 = Mathf.MoveTowards(_speed01, dir.magnitude, dt * 6f);
            _vy = _cc.isGrounded ? -1f : _vy - 20f * dt;
            _cc.Move((dir * MoveSpeed * SpeedScale + Vector3.up * _vy) * dt);
        }

        /// <summary>Dịch chuyển tức thì (chế độ AR: pháp sư đứng yên trên bàn, thế giới trượt bên dưới).</summary>
        public void Teleport(Vector3 p)
        {
            bool on = _cc.enabled;
            _cc.enabled = false;
            transform.position = p;
            _cc.enabled = on;
            _speed01 = 0f; _vy = 0f;
        }

        public IEnumerator WalkTo(Vector3 target, float maxTime = 4f)
        {
            float t = 0f;
            while (t < maxTime)
            {
                var d = target - transform.position; d.y = 0f;
                if (d.magnitude < 0.25f) break;
                Drive(d.normalized * Mathf.Clamp01(d.magnitude), Time.deltaTime);
                t += Time.deltaTime;
                yield return null;
            }
            _speed01 = 0f;
        }

        public void Face(Vector3 worldPoint)
        {
            var d = worldPoint - transform.position; d.y = 0;
            if (d.sqrMagnitude > 0.01f) Facing = d.normalized;
        }

        // ---------------- Hoạt ảnh ----------------
        void LateUpdate()
        {
            float dt = Time.deltaTime;
            _t += dt;
            _channel01 = Mathf.MoveTowards(_channel01, Channeling ? 1f : 0f, dt * 4f);

            if (_model != null) { Animate3D(dt); ApplyHandIK(dt); }
            else Animate2D();

            float orb = 1.5f + _channel01 * 4.5f + Mathf.Sin(_t * 9f) * 0.5f * _channel01;
            _orbLight.intensity = orb;
            _orbLight.color = Color.Lerp(Magic, ChannelColor, _channel01);
            _orbGlow.transform.localScale = Vector3.one * (0.6f + _channel01 * 0.7f + Mathf.Sin(_t * 7f) * 0.08f);
            _orbGlow.color = Color.Lerp(new Color(Magic.r, Magic.g, Magic.b, 0.55f), ChannelColor, _channel01);
            var cc = ChannelColor;
            _floorCircle.color = new Color(cc.r, cc.g, cc.b, _channel01 * 0.9f);
            _floorCircle.transform.localScale = Vector3.one * (2.2f + _channel01 * 0.6f);
            WorldKit.SetRate(_channelFx, _channel01 * 45f);
            var main = _channelFx.main;
            main.startColor = new ParticleSystem.MinMaxGradient(cc, Color.white);
        }

        void Animate3D(float dt)
        {
            // Xoay người theo hướng di chuyển / hướng boss (kiểu MOBA)
            if (Facing.sqrMagnitude > 0.01f)
                _modelRoot.rotation = Quaternion.Slerp(_modelRoot.rotation, Quaternion.LookRotation(Facing), 10f * dt);

            if (_staff != null)
            {
                var b = _staff.bounds;
                _orbGlow.transform.position = b.center + Vector3.up * b.extents.y * 0.92f;
            }
            else if (_staffTip != null) _orbGlow.transform.position = _staffTip.position;
            else if (_fist != null) _orbGlow.transform.position = _fist.position + Vector3.up * 0.12f; // tay không: phép tụ ở nắm tay

            if (_animLocked || _dead) return;
            if (_channel01 > 0.3f) _anim.Play(_char.channel, 0.2f);
            else if (_speed01 > 0.15f) _anim.Play(_char.run, 0.15f, true, Mathf.Lerp(0.6f, 1.1f, _speed01));
            else _anim.Play(_char.idle, 0.25f);
        }

        /// <summary>
        /// IK hai xương (vai → khuỷu → nắm tay) bằng định lý cosin: mở/gập khuỷu cho đúng khoảng cách,
        /// rồi xoay bắp tay để nắm tay hướng về mục tiêu. Chạy sau hoạt ảnh nên chỉ "bẻ" tay phải, phần còn lại giữ nguyên.
        /// </summary>
        void ApplyHandIK(float dt)
        {
            if (_upperArm == null || _lowerArm == null || _fist == null) return;
            bool on = HandTarget.HasValue && !_dead;
            if (on) _ikTarget = Vector3.Lerp(_ikWeight <= 0.01f ? HandTarget.Value : _ikTarget, HandTarget.Value, 1f - Mathf.Exp(-18f * dt));
            _ikWeight = Mathf.MoveTowards(_ikWeight, on ? 1f : 0f, dt * 5f);
            if (_ikWeight <= 0.001f) return;

            var qa = _upperArm.rotation; var qb = _lowerArm.rotation;
            Vector3 A = _upperArm.position, B = _lowerArm.position, C = _fist.position, T = _ikTarget;
            float ab = (B - A).magnitude, bc = (C - B).magnitude;
            float at = Mathf.Clamp((T - A).magnitude, 0.05f, ab + bc - 0.02f);
            // 1) Góc khuỷu
            float cur = Vector3.Angle(A - B, C - B);
            float want = Mathf.Acos(Mathf.Clamp((ab * ab + bc * bc - at * at) / (2f * ab * bc), -1f, 1f)) * Mathf.Rad2Deg;
            var n = Vector3.Cross(A - B, C - B);
            if (n.sqrMagnitude < 1e-6f) n = _modelRoot.right;
            _lowerArm.rotation = Quaternion.AngleAxis(want - cur, n.normalized) * _lowerArm.rotation;
            // 2) Hướng cả cánh tay về mục tiêu
            C = _fist.position;
            _upperArm.rotation = Quaternion.FromToRotation(C - A, T - A) * _upperArm.rotation;

            if (_ikWeight < 0.999f)
            {
                _upperArm.rotation = Quaternion.Slerp(qa, _upperArm.rotation, _ikWeight);
                _lowerArm.rotation = Quaternion.Slerp(qb, _lowerArm.rotation, _ikWeight);
            }
        }

        void Animate2D()
        {
            float walk = _speed01;
            float bob = Mathf.Abs(Mathf.Sin(_t * 11f)) * 0.09f * walk;
            float sway = Mathf.Sin(_t * 11f) * 3.5f * walk;
            float breathe = 1f + Mathf.Sin(_t * 2.2f) * 0.015f * (1f - walk);
            float lift = _channel01 * (0.14f + Mathf.Sin(_t * 3f) * 0.04f);
            var tremble = _channel01 > 0.5f ? Random.insideUnitSphere * 0.012f : Vector3.zero;
            _body.localPosition = new Vector3(0, bob + lift, 0) + tremble + _poseOffset;
            _body.localRotation = Quaternion.Euler(0, 0, sway - 5f * _channel01 + _poseTilt);
            _body.localScale = new Vector3(_squash.x, _squash.y * breathe, 1f);
        }

        IEnumerator PlayOnce(string clip, float minTime, float speed = 1f)
        {
            _animLocked = true;
            bool done = false;
            if (!_anim.Play(clip, 0.08f, false, speed, () => done = true, true)) done = true;
            float t = 0f;
            while ((!done || t < minTime) && t < 3f) { t += Time.deltaTime; yield return null; }
            _animLocked = false;
        }

        /// <summary>Ra chiêu: vung gậy về phía boss.</summary>
        public IEnumerator PlayCast()
        {
            if (_model != null)
            {
                _animLocked = true;
                _anim.Play(_char.cast, 0.06f, false, 1.4f, null, true);
                var face = _model.GetComponent<FaceRig>();
                if (face != null) face.Smile(0.9f);   // cười híp mắt khi tung phép
                yield return new WaitForSeconds(0.35f);
                _animLocked = false;
                yield break;
            }
            for (float t = 0; t < 0.1f; t += Time.deltaTime) { _squash = new Vector3(1.08f, 0.9f, 1f); _poseTilt = 8f; yield return null; }
            for (float t = 0; t < 0.14f; t += Time.deltaTime)
            {
                float k = t / 0.14f;
                _squash = Vector3.Lerp(new Vector3(0.92f, 1.12f, 1f), Vector3.one, k);
                _poseTilt = Mathf.Lerp(-14f, -6f, k);
                _poseOffset = new Vector3(0, 0.1f * (1 - k), 0);
                yield return null;
            }
            for (float t = 0; t < 0.25f; t += Time.deltaTime) { _poseTilt = Mathf.Lerp(-6f, 0f, t / 0.25f); _squash = Vector3.one; _poseOffset = Vector3.zero; yield return null; }
            _poseTilt = 0f; _squash = Vector3.one; _poseOffset = Vector3.zero;
        }

        /// <summary>Bị đánh: loé đỏ, bật lùi.</summary>
        public IEnumerator PlayHurt()
        {
            var start = transform.position;
            var back = -Facing * 0.9f;
            if (_model != null) { _animLocked = true; _anim.Play("RecieveHit", 0.05f, false, 1f, null, true); }
            for (float t = 0; t < 0.45f; t += Time.deltaTime)
            {
                float k = t / 0.45f;
                FlashColor(new Color(1f, 0.15f, 0.15f), 0.85f * (1f - k));
                if (_model == null) _poseTilt = Mathf.Sin(k * Mathf.PI * 3f) * 12f * (1f - k);
                var target = start + back * Mathf.Sin(k * Mathf.PI * 0.5f);
                _cc.Move(target - transform.position);
                yield return null;
            }
            FlashColor(Color.white, 0f);
            _poseTilt = 0f;
            _animLocked = false;
            yield return WalkTo(start, 0.6f);
        }

        public IEnumerator PlayVictory()
        {
            if (_model != null) { yield return PlayOnce("Spell2", 1.0f); yield break; }
            for (int j = 0; j < 2; j++)
                for (float t = 0; t < 0.45f; t += Time.deltaTime)
                {
                    float k = t / 0.45f;
                    _poseOffset = Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.6f;
                    _squash = k < 0.1f || k > 0.9f ? new Vector3(1.1f, 0.9f, 1) : new Vector3(0.95f, 1.06f, 1);
                    yield return null;
                }
            _poseOffset = Vector3.zero; _squash = Vector3.one;
        }

        public IEnumerator PlayDefeat()
        {
            _dead = true;
            if (_model != null)
            {
                _anim.Play("Death", 0.08f, false, 1f, null, true);
                yield return new WaitForSeconds(1.1f);
                yield break;
            }
            for (float t = 0; t < 0.8f; t += Time.deltaTime)
            {
                float k = t / 0.8f;
                _poseTilt = Mathf.Lerp(0f, 80f, k * k);
                _poseOffset = Vector3.down * 0.3f * k;
                _sprite.color = Color.Lerp(Color.white, new Color(0.5f, 0.5f, 0.6f), k);
                yield return null;
            }
        }

        /// <summary>Chụp chân dung khuôn mặt model 3D (dùng cho HUD). Trả về null nếu không có model.</summary>
        public Texture2D CapturePortrait(int size = 256)
        {
            if (_model == null) return null;
            var head = ModelKit.FindDeep(_model.transform, "Head");
            var b = ModelKit.Bounds(_model);
            Vector3 headPos = head != null ? head.position : new Vector3(b.center.x, b.max.y - b.size.y * 0.18f, b.center.z);
            // Xương "Head" ở cổ → nhắm giữa đầu, lùi camera vừa đủ thấy trọn đầu (mặt ở giữa khung tròn HUD)
            float headTop = Mathf.Min(b.max.y, headPos.y + 0.45f * b.size.y);
            float half = Mathf.Max(0.2f, (headTop - headPos.y) * 0.75f);
            headPos.y += (headTop - headPos.y) * 0.1f;
            float camDist = Mathf.Clamp(half / Mathf.Tan(14f * Mathf.Deg2Rad), 0.8f, 4f);
            var fwd = _modelRoot.forward;
            const int layer = 30;
            var saved = new System.Collections.Generic.List<(GameObject go, int layer)>();
            foreach (var t in _model.GetComponentsInChildren<Transform>(true)) { saved.Add((t.gameObject, t.gameObject.layer)); t.gameObject.layer = layer; }
            var camGo = new GameObject("PortraitCam");
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.1f, 0.25f, 1f);
            cam.cullingMask = 1 << layer;
            cam.fieldOfView = 28f;
            cam.nearClipPlane = 0.05f;
            camGo.transform.position = headPos + fwd * camDist + Vector3.up * 0.05f;
            camGo.transform.LookAt(headPos);
            var keyLight = new GameObject("PortraitLight").AddComponent<Light>();
            keyLight.type = LightType.Point; keyLight.range = 4f; keyLight.intensity = 3f;
            keyLight.transform.position = headPos + fwd * 0.9f + Vector3.up * 0.6f + _modelRoot.right * 0.5f;
            var rt = RenderTexture.GetTemporary(size, size, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "MagePortrait3D" };
            tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
            Destroy(camGo); Destroy(keyLight.gameObject);
            foreach (var (go, l) in saved) if (go != null) go.layer = l;
            return tex;
        }

        public void FlashColor(Color c, float alpha)
        {
            if (_flashFx != null) _flashFx.Set(c, alpha * 1.5f);
            else if (_flash != null) _flash.color = new Color(c.r, c.g, c.b, alpha);
        }
    }

    /// <summary>
    /// Boss: model 3D (Slime / Skeleton / Dragon của Quaternius) có hoạt ảnh Idle/Attack/Hit/Death,
    /// khiên năng lượng lục giác, hào quang và đèn riêng. Không có model → sprite 2D.
    /// </summary>
    public class BossActor : MonoBehaviour
    {
        class ModelDef
        {
            public string path, idle, attack, hit, death, roar;
            public float height, yaw, hover;
            public string tex; // texture dùng chung (atlas), gán lại cho chắc khi FBX không mang theo
        }

        static readonly ModelDef[] Models =
        {
            new ModelDef { path = "Models/Slime", idle = "Slime_Idle", attack = "Slime_Attack", hit = null, death = "Slime_Death", roar = "Slime_Attack", height = 3.4f, yaw = 90f }, // FBX slime nhìn về +X
            new ModelDef { path = "Models/Skeleton", idle = "Skeleton_Idle", attack = "Skeleton_Attack", hit = null, death = "Skeleton_Death", roar = "Skeleton_Spawn", height = 6.2f },
            new ModelDef { path = "Models/Dragon", idle = "Dragon_Flying", attack = "Dragon_Attack", hit = "Dragon_Hit", death = "Dragon_Death", roar = "Dragon_Attack2", height = 6.8f, hover = 0.8f },
            // Sát Thủ và Phù Thuỷ dùng model boss riêng (KayKit Skeletons, CC0), không mượn model nhân vật người chơi
            new ModelDef { path = "Models/SkeletonRogue", idle = "Idle", attack = "Attack", hit = "Hit", death = "Death", roar = "Roar", height = 5.2f,
                tex = "Models/Textures/KayKit_Skeleton_Texture" },
            new ModelDef { path = "Models/SkeletonMage", idle = "Idle", attack = "Attack", hit = "Hit", death = "Death", roar = "Roar", height = 5.8f,
                tex = "Models/Textures/KayKit_Skeleton_Texture" },
            // Boss 2 của trận Ngắn / Dài (Quaternius Ultimate Monsters, CC0)
            new ModelDef { path = "Models/Demon", idle = "Idle", attack = "Weapon", hit = "HitReact", death = "Death", roar = "Punch", height = 5.6f },
            new ModelDef { path = "Models/Orc", idle = "Idle", attack = "Weapon", hit = "HitReact", death = "Death", roar = "Punch", height = 5.8f },
        };

        public int Index { get; private set; }
        public float Height { get; private set; }
        public bool Alive { get; private set; } = true;

        Transform _visual, _body;
        SpriteRenderer _sprite, _flash, _shield;
        Light _light;
        ParticleSystem _aura;
        Color _theme;
        float _t, _shieldAlpha, _shieldTarget;
        Vector3 _poseOffset;
        Vector3 _squash = Vector3.one;
        Quaternion _spin = Quaternion.identity;
        bool _hover;

        // 3D
        GameObject _model;
        ModelDef _def;
        ClipPlayer _anim;
        FlashFx _flashFx;
        bool _animLocked;
        Vector3 _lookAt;

        static readonly float[] Scales = { 0.85f, 1.15f, 1.45f };

        public Vector3 CenterPosition => transform.position + Vector3.up * Height * 0.5f;
        public Vector3 MouthPosition => transform.position + Vector3.up * Height * 0.68f;
        /// <summary>Điểm đặt bảng câu hỏi (phía trước, ngang ngực boss).</summary>
        public Vector3 QuestionAnchor => transform.position + Vector3.up * Height * 0.32f;

        public static BossActor Create(Transform parent, int index, int visual, Vector3 pos, Color theme, Color shieldColor)
        {
            var go = new GameObject("Boss" + (index + 1));
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var b = go.AddComponent<BossActor>();
            b.Build(index, visual, theme, shieldColor);
            return b;
        }

        void Build(int index, int visual, Color theme, Color shieldColor)
        {
            Index = index;
            _theme = theme;
            _lookAt = transform.position + Vector3.back * 10f;

            _visual = new GameObject("Visual").transform;
            _visual.SetParent(transform, false);
            _body = new GameObject("Body").transform;
            _body.SetParent(_visual, false);

            _def = visual < Models.Length ? Models[visual] : null;
            if (_def != null) _model = ModelKit.Spawn(_def.path, _body, _def.height, _def.yaw);

            float footprint;
            if (_model != null)
            {
                ModelKit.EnsureUrpMaterials(_model, 0.45f);
                if (_def.tex != null) ModelKit.ApplyTexture(_model, _def.tex);
                var animator = _model.GetComponentInChildren<Animator>();
                if (animator == null) animator = _model.AddComponent<Animator>();
                _anim = _model.AddComponent<ClipPlayer>();
                _anim.Init(animator, _def.path);
                _anim.Play(_def.idle, 0f);
                _flashFx = new FlashFx(_model);
                Height = _def.height + _def.hover;
                _hover = _def.hover > 0f;
                footprint = 1.6f + _def.height * 0.35f;
            }
            else
            {
                _hover = visual == 2;
                int look = Mathf.Min(visual, 2);
                float scale = Scales[look];
                var sprite = ArtLibrary.BossWorld(look);
                float h = sprite.rect.height / sprite.pixelsPerUnit;
                Height = h * (ArtLibrary.BossTopV - ArtLibrary.BossFootPivot) * scale;
                _visual.gameObject.AddComponent<Billboard>().tilt = 0.25f;
                _sprite = WorldKit.Sprite("Sprite", _body, sprite, Vector3.zero, scale, Color.white, 0);
                _flash = WorldKit.Sprite("Flash", _body, ArtLibrary.Silhouette(sprite), Vector3.zero, scale, new Color(1, 1, 1, 0), 1);
                footprint = 4.5f * scale;
            }

            WorldKit.Sprite("Shadow", transform, ArtLibrary.SoftDot(), new Vector3(0, 0.03f, 0), footprint, new Color(0, 0, 0, 0.5f), -3, true);

            var sc = new Color(shieldColor.r, shieldColor.g, shieldColor.b);
            _shield = WorldKit.Sprite("HexShield", transform, ArtLibrary.HexShieldWorld(sc), new Vector3(0, Height * 0.5f, -0.6f), Height * 1.05f, new Color(1, 1, 1, 0), 5);
            _shield.gameObject.AddComponent<Billboard>().upright = false;

            _light = WorldKit.PointLight(transform, new Vector3(0, Height * 0.6f, -3f), Color.Lerp(theme, Color.white, 0.5f), 3f, Height * 2.5f);
            _aura = WorldKit.Particles("Aura", transform, new Vector3(0, 0.2f, 0), new ParticleSpec
            {
                color = theme, colorB = Color.Lerp(theme, Color.white, 0.4f), rate = 22, lifetime = 2.2f, speed = 1.4f,
                size = 0.2f + Height * 0.03f, shape = ParticleSystemShapeType.Circle, radius = footprint * 0.4f, angle = 0f
            });
        }

        /// <summary>Quay mặt về phía một điểm (người chơi).</summary>
        public void FaceTowards(Vector3 p) => _lookAt = p;

        /// <summary>
        /// Chụp chân dung boss (cả thân, nhìn chính diện) cho bảng tên / thẻ giới thiệu. Bật tạm renderer nếu boss đang ẩn chờ xuất hiện.
        /// Không có model 3D → null (giao diện hiện chữ cái đầu tên).
        /// </summary>
        public Texture2D CapturePortrait(int size = 256)
        {
            if (_model == null) return null;
            const int layer = 30;
            var saved = new System.Collections.Generic.List<(GameObject go, int layer)>();
            foreach (var t in _model.GetComponentsInChildren<Transform>(true)) { saved.Add((t.gameObject, t.gameObject.layer)); t.gameObject.layer = layer; }
            var rends = _model.GetComponentsInChildren<Renderer>(true);
            var wasOn = new bool[rends.Length];
            for (int i = 0; i < rends.Length; i++) { wasOn[i] = rends[i].enabled; rends[i].enabled = true; }
            var scale = transform.localScale; transform.localScale = Vector3.one; // có thể đang phóng to dần khi xuất hiện
            var b = ModelKit.Bounds(_model);
            var fwd = _body.forward; fwd.y = 0f; fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.back;
            var focus = new Vector3(b.center.x, b.min.y + b.size.y * 0.58f, b.center.z);
            float dist = Mathf.Max(b.size.y, b.size.x) * 1.9f + 0.5f;
            var camGo = new GameObject("BossPortraitCam");
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.cullingMask = 1 << layer;
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.05f; cam.farClipPlane = dist * 4f;
            camGo.transform.position = focus + fwd * dist + Vector3.up * b.size.y * 0.08f;
            camGo.transform.LookAt(focus);
            var keyLight = new GameObject("BossPortraitLight").AddComponent<Light>();
            keyLight.type = LightType.Point; keyLight.range = dist * 3f; keyLight.intensity = 4f;
            keyLight.transform.position = camGo.transform.position + Vector3.up * b.size.y * 0.6f + camGo.transform.right * b.size.x * 0.4f;
            var rt = RenderTexture.GetTemporary(size, size, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "BossPortrait3D" };
            tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
            if (Application.isPlaying) { Destroy(camGo); Destroy(keyLight.gameObject); } else { DestroyImmediate(camGo); DestroyImmediate(keyLight.gameObject); }
            transform.localScale = scale;
            for (int i = 0; i < rends.Length; i++) rends[i].enabled = wasOn[i];
            foreach (var (go, l) in saved) if (go != null) go.layer = l;
            return tex;
        }

        public void SetShield(bool visible, bool instant = false)
        {
            _shieldTarget = visible ? 0.85f : 0f;
            if (instant) _shieldAlpha = _shieldTarget;
        }

        void LateUpdate()
        {
            if (!Alive) return;
            _t += Time.deltaTime;
            float hover = _hover ? (_model != null ? _def.hover : 0.6f) + Mathf.Sin(_t * 1.2f) * 0.3f : 0f;
            _body.localPosition = new Vector3(0, hover, 0) + _poseOffset;
            _body.localRotation = _spin;

            if (_model != null)
            {
                var d = _lookAt - transform.position; d.y = 0;
                if (d.sqrMagnitude > 0.01f)
                    _visual.rotation = Quaternion.Slerp(_visual.rotation, Quaternion.LookRotation(d), Time.deltaTime * 4f);
                _body.localScale = _squash;
                if (!_animLocked) _anim.Play(_def.idle, 0.25f);
            }
            else
            {
                float breathe = Mathf.Sin(_t * 1.6f);
                _body.localScale = new Vector3(_squash.x * (1f - breathe * 0.01f), _squash.y * (1f + breathe * 0.02f), 1f);
            }

            _shieldAlpha = Mathf.MoveTowards(_shieldAlpha, _shieldTarget, Time.deltaTime * 2f);
            float pulse = 0.85f + Mathf.Sin(_t * 3f) * 0.15f;
            _shield.color = new Color(1, 1, 1, _shieldAlpha * pulse);
            var toCam = Camera.main != null ? (Camera.main.transform.position - transform.position) : Vector3.back;
            toCam.y = 0; toCam = toCam.sqrMagnitude > 0.01f ? toCam.normalized : Vector3.back;
            _shield.transform.position = transform.position + Vector3.up * (Height * 0.5f + hover) + toCam * 1.2f;
        }

        void Flash(Color c, float a)
        {
            if (_flashFx != null) _flashFx.Set(c, a * 2f);
            else if (_flash != null) _flash.color = new Color(c.r, c.g, c.b, a);
        }

        void PlayClip(string clip, bool loop = false, float speed = 1f)
        {
            if (_anim == null || string.IsNullOrEmpty(clip)) return;
            _animLocked = true;
            _anim.Play(clip, 0.08f, loop, speed, () => _animLocked = false, true);
        }

        public IEnumerator Roar()
        {
            if (_model != null)
            {
                PlayClip(_def.roar, false, Index == 1 ? 1.8f : 1f);
                float t = 0f;
                while (_animLocked && t < 2.2f) { t += Time.deltaTime; yield return null; }
                _animLocked = false;
                yield break;
            }
            for (float t = 0; t < 0.7f; t += Time.deltaTime)
            {
                float k = t / 0.7f;
                float s = 1f + Mathf.Sin(k * Mathf.PI) * 0.1f;
                _squash = new Vector3(s, s, 1);
                _poseOffset = Random.insideUnitSphere * 0.06f * Mathf.Sin(k * Mathf.PI);
                yield return null;
            }
            _squash = Vector3.one; _poseOffset = Vector3.zero;
        }

        /// <summary>Lấy đà rồi lao về phía người chơi (gọi callback ở điểm tung đòn).</summary>
        public IEnumerator PlayAttack(Vector3 target, System.Action onStrike)
        {
            var dir = target - transform.position; dir.y = 0; dir.Normalize();
            if (_model != null) PlayClip(_def.attack, false, 1.1f);
            for (float t = 0; t < 0.3f; t += Time.deltaTime)
            {
                float k = t / 0.3f;
                if (_model == null) _squash = new Vector3(1f + 0.06f * k, 1f - 0.05f * k, 1);
                _poseOffset = -dir * 0.3f * k + Vector3.up * 0.05f;
                Flash(new Color(1f, 0.2f, 0.2f), 0.35f * k);
                yield return null;
            }
            onStrike?.Invoke();
            for (float t = 0; t < 0.14f; t += Time.deltaTime)
            {
                float k = t / 0.14f;
                if (_model == null) _squash = Vector3.Lerp(new Vector3(0.94f, 1.1f, 1), Vector3.one, k);
                _poseOffset = Vector3.Lerp(-dir * 0.3f, dir * 1.4f, k);
                yield return null;
            }
            for (float t = 0; t < 0.35f; t += Time.deltaTime)
            {
                float k = t / 0.35f;
                _poseOffset = Vector3.Lerp(dir * 1.4f, Vector3.zero, k);
                Flash(new Color(1f, 0.2f, 0.2f), 0.35f * (1f - k));
                yield return null;
            }
            _poseOffset = Vector3.zero; _squash = Vector3.one; Flash(Color.white, 0f);
        }

        public IEnumerator PlayHit(bool critical)
        {
            if (_model != null && _def.hit != null) PlayClip(_def.hit, false, 1.6f);
            float dur = critical ? 0.5f : 0.35f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                Flash(Color.white, (critical ? 0.95f : 0.75f) * (1f - k));
                _poseOffset = new Vector3(Mathf.Sin(k * 40f) * 0.25f * (1f - k), 0, 0);
                float s = 1f - Mathf.Sin(k * Mathf.PI) * (critical ? 0.1f : 0.05f);
                _squash = _model != null ? new Vector3(2f - s, s, 2f - s) : new Vector3(2f - s, s, 1);
                yield return null;
            }
            Flash(Color.white, 0f); _poseOffset = Vector3.zero; _squash = Vector3.one;
        }

        // ================== Phản ứng với phép (hiệu ứng riêng từng hệ) ==================
        /// <summary>Bị sét đánh: giật liên hồi, loé vàng/trắng, hoạt ảnh co giật nhanh–chậm.</summary>
        public IEnumerator Electrocute(float dur)
        {
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = t / dur, amp = 0.22f * (1f - k * 0.6f);
                bool on = Mathf.Repeat(t * 22f, 1f) > 0.5f;
                Flash(on ? new Color(1f, 0.95f, 0.4f) : new Color(0.6f, 0.85f, 1f), on ? 0.9f : 0.4f);
                _poseOffset = new Vector3(Random.Range(-amp, amp), Random.Range(-amp, amp) * 0.6f, Random.Range(-amp, amp));
                _squash = Vector3.one * (1f + Random.Range(-0.04f, 0.04f));
                if (_anim != null) _anim.TimeScale = on ? 3f : 0f;
                yield return null;
            }
            if (_anim != null) _anim.TimeScale = 1f;
            Flash(Color.white, 0f); _poseOffset = Vector3.zero; _squash = Vector3.one;
        }

        /// <summary>Đóng băng: đứng hình, phủ màu băng xanh, run nhẹ lúc sắp vỡ.</summary>
        public IEnumerator Freeze(float dur, Color ice)
        {
            if (_anim != null) _anim.TimeScale = 0f;
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                Flash(ice, Mathf.Clamp01(k * 4f) * 0.9f);
                _poseOffset = k > 0.75f ? Random.insideUnitSphere * 0.06f : Vector3.zero;
                yield return null;
            }
            if (_anim != null) _anim.TimeScale = 1f;
            Flash(Color.white, 0f); _poseOffset = Vector3.zero;
        }

        /// <summary>Bốc cháy: loé cam đỏ chập chờn.</summary>
        public IEnumerator Burn(float dur)
        {
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                Flash(new Color(1f, 0.45f + Mathf.PerlinNoise(t * 9f, 0f) * 0.3f, 0.1f), (0.5f + Mathf.PerlinNoise(0f, t * 12f) * 0.6f) * (1f - k));
                yield return null;
            }
            Flash(Color.white, 0f);
        }

        /// <summary>Bị lốc cuốn: nhấc lên, xoay tròn rồi rơi xuống đập đất.</summary>
        public IEnumerator Lift(float height, float dur)
        {
            float up = dur * 0.75f;
            for (float t = 0; t < up; t += Time.deltaTime)
            {
                float k = t / up;
                _poseOffset = Vector3.up * height * Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, k * 1.5f)) + Random.insideUnitSphere * 0.05f;
                _spin = Quaternion.Euler(Mathf.Sin(t * 9f) * 8f, k * k * 900f, Mathf.Cos(t * 7f) * 8f);
                Flash(new Color(0.7f, 1f, 0.8f), 0.25f);
                yield return null;
            }
            var from = _poseOffset;
            for (float t = 0; t < dur - up; t += Time.deltaTime)
            {
                float k = t / (dur - up);
                _poseOffset = Vector3.Lerp(from, Vector3.zero, k * k);
                _spin = Quaternion.Slerp(_spin, Quaternion.identity, k);
                yield return null;
            }
            _poseOffset = Vector3.zero; _spin = Quaternion.identity; Flash(Color.white, 0f);
            _squash = new Vector3(1.15f, 0.82f, 1.15f);
            for (float t = 0; t < 0.25f; t += Time.deltaTime) { _squash = Vector3.Lerp(new Vector3(1.15f, 0.82f, 1.15f), Vector3.one, t / 0.25f); yield return null; }
            _squash = Vector3.one;
        }

        /// <summary>Bị ánh sáng trừng phạt: loé trắng vàng mạnh, bị ép xuống.</summary>
        public IEnumerator Smite(float dur)
        {
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                Flash(new Color(1f, 0.95f, 0.7f), (0.6f + Mathf.Sin(t * 30f) * 0.3f) * (1f - k));
                float s = 1f - Mathf.Sin(k * Mathf.PI) * 0.1f;
                _squash = new Vector3(2f - s, s, 2f - s);
                yield return null;
            }
            Flash(Color.white, 0f); _squash = Vector3.one;
        }

        public float Footprint => 1.6f + Height * 0.35f;

        public IEnumerator BreakShield()
        {
            _shieldTarget = 0f;
            var tr = _shield.transform;
            float baseScale = tr.localScale.x;
            for (float t = 0; t < 0.5f; t += Time.deltaTime)
            {
                float k = t / 0.5f;
                tr.localScale = Vector3.one * baseScale * (1f + k * 0.4f);
                _shieldAlpha = 0.95f * (1f - k);
                yield return null;
            }
            _shieldAlpha = 0f;
            tr.localScale = Vector3.one * baseScale;
        }

        public IEnumerator PlayDeath()
        {
            Alive = false;
            WorldKit.SetRate(_aura, 0f);
            if (_model != null) { _animLocked = true; _anim.Play(_def.death, 0.08f, false, 1f, null, true); }
            var start = _body.localPosition;
            for (float t = 0; t < 1.6f; t += Time.deltaTime)
            {
                float k = t / 1.6f;
                Flash(Color.white, Mathf.Clamp01(k * 1.5f) * (k > 0.7f ? (1f - k) / 0.3f : 1f));
                if (_sprite != null) _sprite.color = new Color(1, 1, 1, 1f - k);
                if (_model != null)
                {
                    if (k > 0.5f) _body.localScale = Vector3.one * Mathf.Lerp(1f, 0.01f, (k - 0.5f) / 0.5f);
                    _body.localPosition = start + Vector3.down * k * 0.5f;
                }
                else
                {
                    _body.localScale = new Vector3(1f + k * 0.3f, 1f - k * 0.6f, 1);
                    _body.localPosition = start + Random.insideUnitSphere * 0.15f * (1f - k);
                }
                _light.intensity = Mathf.Lerp(3f, 9f, Mathf.Sin(k * Mathf.PI));
                yield return null;
            }
            _visual.gameObject.SetActive(false);
            _shield.gameObject.SetActive(false);
            _light.intensity = 0f;
        }
    }
}
