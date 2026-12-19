using System.Collections;
using UnityEngine;

namespace RuneMathMage.World
{
    /// <summary>Cổng phép chặn đường tới đấu trường kế tiếp.</summary>
    public class Gate : MonoBehaviour
    {
        public bool IsOpen { get; private set; }
        public Color color;
        [SerializeField, HideInInspector] Vector3 _closedPos;
        [SerializeField, HideInInspector] bool _hasClosedPos;

        void Awake() => RememberClosed();

        public void RememberClosed()
        {
            if (_hasClosedPos) return;
            _closedPos = transform.localPosition;
            _hasClosedPos = true;
        }

        /// <summary>Đóng cổng lại (khi chơi lại trên bản đồ có sẵn trong Scene).</summary>
        public void ResetGate()
        {
            RememberClosed();
            IsOpen = false;
            gameObject.SetActive(true);
            transform.localPosition = _closedPos;
            foreach (var c in GetComponentsInChildren<Collider>(true)) c.enabled = true;
        }

        public IEnumerator Open(WorldController world)
        {
            if (IsOpen) yield break;
            IsOpen = true;
            RememberClosed();
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            world.Burst(transform.position + Vector3.up * 1.5f, color, 60, 6f, 0.35f);
            var start = transform.localPosition;
            for (float t = 0; t < 1.6f; t += Time.deltaTime)
            {
                float k = t / 1.6f;
                transform.localPosition = start + Vector3.down * (5f * k * k) + Random.insideUnitSphere * 0.05f * (1f - k);
                yield return null;
            }
            gameObject.SetActive(false);
        }
    }
}
