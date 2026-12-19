using UnityEngine;

namespace RuneMathMage.World
{
    /// <summary>Đèn lửa chập chờn.</summary>
    public class Flicker : MonoBehaviour
    {
        public float baseIntensity = 2f;
        Light _l;
        float _seed;

        void Awake() { _l = GetComponent<Light>(); _seed = Random.value * 100f; }

        void Update()
        {
            float t = Time.time * 8f + _seed;
            _l.intensity = baseIntensity * (0.82f + 0.18f * (Mathf.Sin(t) * 0.5f + Mathf.Sin(t * 2.7f) * 0.3f + 0.5f));
        }
    }
}
