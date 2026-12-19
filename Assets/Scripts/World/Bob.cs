using UnityEngine;

namespace RuneMathMage.World
{
    /// <summary>Lơ lửng lên xuống nhẹ (đảo nổi, bậc đá trong thế giới phép thuật).</summary>
    public class Bob : MonoBehaviour
    {
        // Lưu vào Scene (map Đảo bay nướng sẵn): thiếu thì lúc chạy vị trí gốc thành (0,0,0) → đảo xa bị kéo về điểm xuất phát
        [SerializeField] float _amp, _speed, _phase;
        [SerializeField] Vector3 _base;
        [SerializeField] bool _hasBase;

        public void Init(float amplitude, float speed)
        {
            _amp = amplitude; _speed = speed; _phase = Random.value * 6.28f;
            _base = transform.localPosition; _hasBase = true;
        }

        void Awake()
        {
            if (!_hasBase) { _base = transform.localPosition; _hasBase = true; } // bản nướng cũ chưa lưu vị trí gốc
            if (_speed <= 0f) { _amp = 0.5f; _speed = 0.45f; }
        }

        void Update() => transform.localPosition = _base + Vector3.up * Mathf.Sin(Time.time * _speed + _phase) * _amp;
    }
}
