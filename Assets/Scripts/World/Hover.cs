using UnityEngine;

namespace RuneMathMage.World
{
    /// <summary>Lơ lửng lên xuống.</summary>
    public class Hover : MonoBehaviour
    {
        public float amplitude = 0.2f, speed = 1.5f;
        Vector3 _base; float _seed;
        void Start() { _base = transform.localPosition; _seed = Random.value * 10f; }
        void Update() => transform.localPosition = _base + Vector3.up * Mathf.Sin(Time.time * speed + _seed) * amplitude;
    }
}
