using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace RuneMathMage.World
{
    /// <summary>
    /// Nạp model 3D (FBX trong Assets/ThirdParty/Quaternius/Resources/Models) và chuẩn hoá kích thước.
    /// Nếu không có file, trả về null → nhân vật dùng lại art 2D (game vẫn chạy được).
    /// </summary>
    public static class ModelKit
    {
        public static GameObject Spawn(string resourcePath, Transform parent, float targetHeight, float yawOffset = 0f)
        {
            var prefab = Resources.Load<GameObject>(resourcePath);
            if (prefab == null) return null;

            var holder = new GameObject(prefab.name + "_Holder").transform;
            holder.SetParent(parent, false);
            var go = Object.Instantiate(prefab, holder);
            go.name = prefab.name;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.Euler(0f, yawOffset, 0f) * go.transform.localRotation;

            // Chuẩn hoá chiều cao + đặt chân chạm đất. Nhân vật Blender (Chars/…) đo theo lưới thật để chân chạm đất đúng;
            // model khác giữ cách đo cũ theo renderer (kích thước boss đã chỉnh theo cách đó).
            bool exact = resourcePath.StartsWith("Chars/");
            var b = exact ? MeshBounds(go) : Bounds(go);
            if (b.size.y > 0.0001f)
            {
                float s = targetHeight / b.size.y;
                go.transform.localScale *= s;
                b = exact ? MeshBounds(go) : Bounds(go);
                go.transform.position += new Vector3(holder.position.x - b.center.x, holder.position.y - b.min.y, holder.position.z - b.center.z);
            }

            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
            }
            CharacterRig.Attach(go);   // tóc/áo choàng lắc + chớp mắt (chỉ model có xương Hair_/Cape_, blendshape Blink_)
            return go;
        }

        /// <summary>
        /// Khung bao theo hình lưới thật ở tư thế gốc. Renderer.bounds của SkinnedMeshRenderer là khung Unity tính lúc nhập
        /// (rộng hơn thân thật) → đặt khung đó chạm đất thì chân lơ lửng. Mesh.bounds đọc được cả khi lưới không bật Read/Write.
        /// </summary>
        public static Bounds MeshBounds(GameObject go)
        {
            bool any = false;
            var b = new Bounds(go.transform.position, Vector3.zero);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                Mesh mesh = null;
                if (r is SkinnedMeshRenderer smr) mesh = smr.sharedMesh;
                else if (r.TryGetComponent<MeshFilter>(out var mf)) mesh = mf.sharedMesh;
                if (mesh == null) continue;
                var mb = mesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var w = r.transform.TransformPoint(c);
                    if (!any) { b = new Bounds(w, Vector3.zero); any = true; } else b.Encapsulate(w);
                }
            }
            return any ? b : Bounds(go);
        }

        public static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        /// <summary>Gán texture cho mọi material (FBX của Quaternius tham chiếu texture rời).</summary>
        public static void ApplyTexture(GameObject go, string texturePath, string onlyRendererContaining = null, string skipRendererContaining = null)
        {
            if (string.IsNullOrEmpty(texturePath)) return;   // model mang sẵn vật liệu màu (nhân vật Blender)
            var tex = Resources.Load<Texture2D>(texturePath);
            if (tex == null) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (onlyRendererContaining != null && !r.name.Contains(onlyRendererContaining)) continue;
                if (skipRendererContaining != null && r.name.Contains(skipRendererContaining)) continue;
                foreach (var m in r.materials)
                {
                    if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
                    m.mainTexture = tex;
                }
            }
        }

        /// <summary>Chuyển material nhập từ FBX sang URP/Lit (phòng khi importer tạo shader không hỗ trợ URP).</summary>
        public static void EnsureUrpMaterials(GameObject go, float smoothness = 0.25f)
        {
            var lit = WorldKit.LitShader;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.materials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    if (m.shader != lit)
                    {
                        var col = m.HasProperty("_Color") ? m.GetColor("_Color") : (m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white);
                        var tex = m.mainTexture;
                        var n = new Material(lit) { name = m.name };
                        n.SetColor("_BaseColor", col);
                        if (tex != null) n.SetTexture("_BaseMap", tex);
                        mats[i] = m = n;
                    }
                    m.SetFloat("_Smoothness", smoothness);
                    m.EnableKeyword("_EMISSION");
                    if (!m.HasProperty("_EmissionColor") || m.GetColor("_EmissionColor").maxColorComponent <= 0f)
                        m.SetColor("_EmissionColor", Color.black);
                }
                r.materials = mats;
            }
        }

        public static Transform FindDeep(Transform root, string nameContains)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.Contains(nameContains)) return t;
            return null;
        }
    }

    /// <summary>
    /// Phát hoạt ảnh bằng Playables API: 2 kênh trộn để chuyển mượt (crossfade) giữa các clip trong FBX.
    /// Clip được tìm theo hậu tố tên (vd "Idle", "Walk", "Spell1").
    /// </summary>
    public class ClipPlayer : MonoBehaviour
    {
        PlayableGraph _graph;
        AnimationMixerPlayable _mixer;
        AnimationClipPlayable _a, _b;
        bool _aActive = true;
        float _fade, _fadeTime;
        readonly Dictionary<string, AnimationClip> _clips = new Dictionary<string, AnimationClip>();
        string _current;
        bool _loop;
        System.Action _onDone;
        float _speed = 1f;
        /// <summary>Hệ số tốc độ toàn cục (0 = đứng hình — dùng cho hiệu ứng đóng băng).</summary>
        public float TimeScale = 1f;

        public string Current => _current;
        public bool HasClip(string key) => Find(key) != null;

        public void Init(Animator animator, string resourcePath)
        {
            foreach (var c in Resources.LoadAll<AnimationClip>(resourcePath))
                if (!c.name.StartsWith("__preview__")) _clips[c.name] = c;
            animator.applyRootMotion = false;
            _graph = PlayableGraph.Create(name + "_Anim");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            var output = AnimationPlayableOutput.Create(_graph, "Anim", animator);
            _mixer = AnimationMixerPlayable.Create(_graph, 2);
            output.SetSourcePlayable(_mixer);
            _graph.Play();
        }

        public IEnumerable<string> ClipNames => _clips.Keys;

        AnimationClip Find(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (_clips.TryGetValue(key, out var exact)) return exact;
            AnimationClip best = null;
            foreach (var kv in _clips)
            {
                // Tên clip dạng "CharacterArmature|Idle" → so khớp phần cuối
                var n = kv.Key;
                int bar = n.LastIndexOf('|');
                var tail = bar >= 0 ? n.Substring(bar + 1) : n;
                if (tail == key) return kv.Value;
                if (best == null && tail.EndsWith(key)) best = kv.Value;
            }
            return best;
        }

        /// <summary>Phát clip; loop = lặp lại; onDone gọi khi clip không lặp chạy hết.</summary>
        public bool Play(string key, float fade = 0.18f, bool loop = true, float speed = 1f, System.Action onDone = null, bool restart = false)
        {
            var clip = Find(key);
            if (clip == null || !_graph.IsValid()) return false;
            if (!restart && _current == key && _loop == loop) { _speed = speed; return true; }

            var next = AnimationClipPlayable.Create(_graph, clip);
            next.SetApplyFootIK(false);
            next.SetSpeed(speed);
            int slot = _aActive ? 1 : 0;
            var old = slot == 0 ? _a : _b;
            _graph.Disconnect(_mixer, slot);
            if (old.IsValid()) old.Destroy();
            _graph.Connect(next, 0, _mixer, slot);
            if (slot == 0) _a = next; else _b = next;
            _aActive = slot == 0;
            _fade = 0f; _fadeTime = Mathf.Max(0.01f, fade);
            _current = key; _loop = loop; _onDone = onDone; _speed = speed;
            return true;
        }

        void Update()
        {
            if (!_graph.IsValid()) return;
            _fade = Mathf.Min(1f, _fade + Time.deltaTime / _fadeTime);
            _mixer.SetInputWeight(_aActive ? 0 : 1, _fade);
            _mixer.SetInputWeight(_aActive ? 1 : 0, 1f - _fade);

            var cur = _aActive ? _a : _b;
            if (!cur.IsValid()) return;
            cur.SetSpeed(_speed * TimeScale);
            float len = cur.GetAnimationClip().length;
            double t = cur.GetTime();
            if (_loop)
            {
                if (t >= len) cur.SetTime(t % len);
            }
            else if (t >= len)
            {
                cur.SetTime(len);
                cur.SetSpeed(0);
                var cb = _onDone; _onDone = null;
                cb?.Invoke();
            }
        }

        void OnDestroy()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }
    }

    /// <summary>Hiệu ứng loé sáng cho model 3D: cộng màu phát sáng lên mọi renderer qua MaterialPropertyBlock.</summary>
    public class FlashFx
    {
        readonly List<(Renderer r, Color baseEmission)> _parts = new List<(Renderer, Color)>();
        readonly MaterialPropertyBlock _mpb = new MaterialPropertyBlock();
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        public FlashFx(GameObject root)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var m = r.sharedMaterial;
                var e = m != null && m.HasProperty(EmissionId) ? m.GetColor(EmissionId) : Color.black;
                _parts.Add((r, e));
            }
        }

        public void Set(Color c, float amount)
        {
            foreach (var (r, e) in _parts)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(EmissionId, e + c * amount);
                r.SetPropertyBlock(_mpb);
            }
        }
    }
}
