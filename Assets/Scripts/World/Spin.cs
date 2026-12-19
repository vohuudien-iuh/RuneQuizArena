using UnityEngine;

namespace RuneMathMage.World
{
    /// <summary>Xoay đều quanh trục Z cục bộ (dùng cho pháp trận nằm ngang).</summary>
    public class Spin : MonoBehaviour
    {
        public float degreesPerSecond = 10f;
        void Update() => transform.Rotate(0f, 0f, degreesPerSecond * Time.deltaTime, Space.Self);
    }
}
