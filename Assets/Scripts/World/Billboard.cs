using UnityEngine;

namespace RuneMathMage.World
{
    /// <summary>Sprite luôn quay về phía camera. Upright: chỉ xoay quanh trục Y (nhân vật đứng thẳng).</summary>
    public class Billboard : MonoBehaviour
    {
        public bool upright = true;
        [Range(0f, 1f)] public float tilt = 0f; // 0 = đứng thẳng, 1 = ngả hẳn theo góc nhìn camera
        static Camera _cam;

        void LateUpdate()
        {
            if (_cam == null) _cam = Camera.main;
            if (_cam == null) return;
            if (upright)
            {
                float pitch = _cam.transform.eulerAngles.x;
                if (pitch > 180f) pitch -= 360f;
                transform.rotation = Quaternion.Euler(pitch * tilt, _cam.transform.eulerAngles.y, 0f);
            }
            else transform.rotation = _cam.transform.rotation;
        }
    }
}
