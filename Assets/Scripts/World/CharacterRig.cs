using System.Collections.Generic;
using UnityEngine;

namespace RuneMathMage.World
{
    /// <summary>
    /// Gắn "sự sống" cho model nhân vật dựng bằng Blender: tóc / áo choàng lắc theo quán tính (SpringBones)
    /// và mặt chớp mắt, thỉnh thoảng cười híp mắt (FaceRig). Model nào không có xương Hair_/Cape_ hay blendshape thì bỏ qua.
    /// </summary>
    public static class CharacterRig
    {
        public static void Attach(GameObject model)
        {
            if (model == null) return;
            SpringBones.TryAttach(model);
            FaceRig.TryAttach(model);
            AuraOrbit.TryAttach(model);
        }
    }

    /// <summary>
    /// Lò xo cho chuỗi xương (Hair_*, Cape_*, Skirt_Tail_*): mỗi xương có một "đầu mút" mô phỏng kiểu Verlet —
    /// giữ quán tính, kéo dần về tư thế gốc (độ cứng), rơi nhẹ theo trọng lực, không chui vào đầu / thân (va chạm hình cầu),
    /// rồi xoay xương hướng về đầu mút. Chạy sau hoạt ảnh (LateUpdate), bước cố định 60 Hz để mượt ở mọi FPS.
    /// </summary>
    public class SpringBones : MonoBehaviour
    {
        static readonly string[] Prefixes = { "Hair_", "Cape_", "Skirt_Tail_" };

        class Node
        {
            public Transform t;
            public Quaternion restLocal;
            public Vector3 axis;      // hướng tới xương con (không gian cục bộ)
            public float lenLocal;
            public Vector3 tip, prevTip;
            public float stiff, drag, gravity;
            public bool init;
        }

        struct Col { public Transform a, b; public float up, r; }

        readonly List<Node> _nodes = new List<Node>();
        readonly List<Col> _cols = new List<Col>();
        float _acc, _unit = 1f;
        const float Step = 1f / 60f;

        public static void TryAttach(GameObject model)
        {
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                foreach (var p in Prefixes)
                    if (t.name.StartsWith(p)) { model.AddComponent<SpringBones>(); return; }
        }

        static Transform Find(Transform root, string n)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
            return null;
        }

        static int Depth(Transform t) { int d = 0; while (t.parent != null) { d++; t = t.parent; } return d; }

        void Start()
        {
            var all = new List<Transform>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
                foreach (var p in Prefixes) if (t.name.StartsWith(p)) { all.Add(t); break; }
            all.Sort((x, y) => Depth(x).CompareTo(Depth(y)));   // cha trước con
            foreach (var t in all)
            {
                Transform child = null;
                foreach (Transform c in t) if (all.Contains(c)) { child = c; break; }
                var n = new Node { t = t, restLocal = t.localRotation };
                if (child != null) { n.axis = child.localPosition.normalized; n.lenLocal = child.localPosition.magnitude; }
                else
                {
                    // xương cuối chuỗi: lấy hướng/độ dài của xương cha trong chuỗi (cùng roll nên trục cục bộ giống nhau)
                    var parentNode = _nodes.Find(q => q.t == t.parent);
                    n.axis = parentNode != null ? parentNode.axis : Vector3.up;
                    n.lenLocal = parentNode != null ? parentNode.lenLocal : 0.1f;
                }
                bool cape = t.name.StartsWith("Cape_") || t.name.StartsWith("Skirt_");
                bool ahoge = t.name.StartsWith("Hair_Ahoge");
                n.stiff = ahoge ? 0.16f : cape ? 0.07f : 0.05f;
                n.drag = cape ? 0.16f : 0.12f;
                n.gravity = ahoge ? 0f : cape ? 0.6f : 0.4f;
                _nodes.Add(n);
            }
            // Thước đo: cổ → đầu dài 0.10 đơn vị Blender
            var head = Find(transform, "Head"); var neck = Find(transform, "Neck");
            if (head != null && neck != null) _unit = Mathf.Max(0.001f, Vector3.Distance(head.position, neck.position) / 0.10f / transform.lossyScale.x);
            AddCol(head, neck, 0.32f, 0.43f);
            AddCol(Find(transform, "Torso"), Find(transform, "Abdomen"), 0.06f, 0.15f);
            AddCol(Find(transform, "Hips"), Find(transform, "Body"), 0.02f, 0.15f);
            AddCol(Find(transform, "LowerLeg.L"), Find(transform, "UpperLeg.L"), 0.0f, 0.07f);
            AddCol(Find(transform, "LowerLeg.R"), Find(transform, "UpperLeg.R"), 0.0f, 0.07f);
        }

        void AddCol(Transform a, Transform b, float up, float r)
        {
            if (a != null && b != null) _cols.Add(new Col { a = a, b = b, up = up, r = r });
        }

        void LateUpdate()
        {
            if (_nodes.Count == 0) return;
            _acc = Mathf.Min(_acc + Time.deltaTime, Step * 4f);
            float unit = _unit * transform.lossyScale.x;
            // Xương phải được đặt lại tư thế gốc mỗi khung (hoạt ảnh không chạm vào chúng)
            foreach (var n in _nodes) n.t.localRotation = n.restLocal;
            int steps = 0;
            while (_acc >= Step) { _acc -= Step; steps++; }
            foreach (var n in _nodes)
            {
                var restRot = n.t.parent.rotation * n.restLocal;
                var restDir = restRot * n.axis;
                var root = n.t.position;
                float L = n.lenLocal * n.t.lossyScale.x;
                if (L < 1e-5f) continue;
                var target = root + restDir * L;
                if (!n.init || (n.tip - target).sqrMagnitude > 9f * L * L) { n.tip = n.prevTip = target; n.init = true; }   // dịch chuyển tức thì: bỏ quán tính
                for (int s = 0; s < steps; s++)
                {
                    var vel = (n.tip - n.prevTip) * (1f - n.drag);
                    var next = n.tip + vel + (target - n.tip) * n.stiff + Vector3.down * (n.gravity * 9.8f * unit * Step * Step);
                    foreach (var c in _cols)
                    {
                        var up = (c.a.position - c.b.position).normalized;
                        var center = c.a.position + up * (c.up * unit);
                        float r = c.r * unit;
                        var d = next - center;
                        if (d.sqrMagnitude < r * r && d.sqrMagnitude > 1e-8f) next = center + d.normalized * r;
                    }
                    next = root + (next - root).normalized * L;
                    n.prevTip = n.tip; n.tip = next;
                }
                n.t.rotation = Quaternion.FromToRotation(restDir, n.tip - root) * restRot;
            }
        }
    }

    /// <summary>
    /// Dải hào quang / tinh thể quanh nhân vật model Tripo (mảnh Aura_* tách ra ở Blender, không gắn xương):
    /// Aura_Orbit_* bay vòng quanh trục dọc của nhân vật như vệ tinh (mỗi mảnh một tốc độ, nhấp nhô nhẹ);
    /// Aura_Sway_* (mảnh lớn sau lưng, quay vòng sẽ che mặt) chỉ đung đưa qua lại và nhấp nhô.
    /// Chạy trong LateUpdate, sau hoạt ảnh, để không bị clip đặt lại.
    /// </summary>
    public class AuraOrbit : MonoBehaviour
    {
        class Piece { public Transform t; public Vector3 pos; public Quaternion rot; public bool sway; public float speed, phase; }
        readonly List<Piece> _pieces = new List<Piece>();

        public static void TryAttach(GameObject model)
        {
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("Aura_")) { model.AddComponent<AuraOrbit>(); return; }
        }

        void Start()
        {
            int i = 0;
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("Aura_")) continue;
                bool sway = t.name.StartsWith("Aura_Sway");
                _pieces.Add(new Piece
                {
                    t = t, pos = t.localPosition, rot = t.localRotation, sway = sway,
                    speed = (sway ? 0.7f : 22f + 9f * (i % 4)) * (i % 5 == 4 ? -1f : 1f),
                    phase = i * 1.7f,
                });
                i++;
            }
        }

        void LateUpdate()
        {
            float time = Time.time;
            Vector3 up = transform.up, c = transform.position;
            float bob = 0.035f * transform.lossyScale.y;
            foreach (var p in _pieces)
            {
                if (p.t == null) continue;
                p.t.localPosition = p.pos; p.t.localRotation = p.rot;
                float ang = p.sway ? Mathf.Sin(time * p.speed + p.phase) * 10f : time * p.speed;   // t = 0: đúng vị trí thiết kế
                p.t.RotateAround(c, up, ang);
                p.t.position += up * (Mathf.Sin(time * 1.4f + p.phase) * bob);
            }
        }
    }

    /// <summary>Mặt: chớp mắt ngẫu nhiên (đôi khi chớp 2 lần), thỉnh thoảng cười híp mắt / nháy mắt; Smile() khi ra chiêu.</summary>
    public class FaceRig : MonoBehaviour
    {
        SkinnedMeshRenderer _smr;
        int _bl = -1, _br = -1, _hl = -1, _hr = -1;
        float _nextBlink, _blinkT = -1f, _secondBlink, _nextSmile, _smileUntil, _happyL, _happyR;
        bool _winkOnly;

        public static FaceRig TryAttach(GameObject model)
        {
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var m = smr.sharedMesh;
                if (m != null && m.GetBlendShapeIndex("Blink_L") >= 0)
                {
                    var f = model.AddComponent<FaceRig>();
                    f._smr = smr;
                    f._bl = m.GetBlendShapeIndex("Blink_L"); f._br = m.GetBlendShapeIndex("Blink_R");
                    f._hl = m.GetBlendShapeIndex("Happy_L"); f._hr = m.GetBlendShapeIndex("Happy_R");
                    return f;
                }
            }
            return null;
        }

        void Start()
        {
            _nextBlink = Time.time + Random.Range(1f, 3f);
            _nextSmile = Time.time + Random.Range(6f, 10f);
        }

        /// <summary>Cười híp mắt (^ ^) trong một lúc — gọi khi ra chiêu / thắng.</summary>
        public void Smile(float seconds) { _smileUntil = Time.time + seconds; _winkOnly = false; }

        void Update()
        {
            if (_smr == null) return;
            float now = Time.time;
            if (now >= _nextSmile)
            {
                _smileUntil = now + Random.Range(0.9f, 1.6f);
                _winkOnly = Random.value < 0.4f;
                _nextSmile = now + Random.Range(7f, 13f);
            }
            bool smiling = now < _smileUntil;
            _happyR = Mathf.MoveTowards(_happyR, smiling ? 1f : 0f, Time.deltaTime * 7f);
            _happyL = Mathf.MoveTowards(_happyL, smiling && !_winkOnly ? 1f : 0f, Time.deltaTime * 7f);

            if (_blinkT < 0f && now >= _nextBlink && !smiling) { _blinkT = 0f; _secondBlink = Random.value < 0.25f ? 1f : 0f; }
            float blink = 0f;
            if (_blinkT >= 0f)
            {
                _blinkT += Time.deltaTime;
                const float dur = 0.16f;
                blink = 1f - Mathf.Abs(_blinkT / dur * 2f - 1f);
                if (_blinkT >= dur)
                {
                    if (_secondBlink > 0f) { _secondBlink = 0f; _blinkT = -0.08f; _nextBlink = now + 0.08f; }
                    else { _blinkT = -1f; _nextBlink = now + Random.Range(2.2f, 5f); }
                }
            }
            if (_blinkT < 0f && _blinkT > -0.5f && now >= _nextBlink) _blinkT = 0f;   // nhịp chớp thứ hai
            blink = Mathf.Clamp01(blink);
            Set(_bl, blink * (1f - _happyL)); Set(_br, blink * (1f - _happyR));
            Set(_hl, _happyL); Set(_hr, _happyR);
        }

        void Set(int i, float w) { if (i >= 0) _smr.SetBlendShapeWeight(i, w * 100f); }
    }
}
