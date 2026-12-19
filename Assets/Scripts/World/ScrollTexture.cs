using UnityEngine;

namespace RuneMathMage.World
{
    /// <summary>Trôi texture (dung nham chảy).</summary>
    public class ScrollTexture : MonoBehaviour
    {
        public Vector2 speed = new Vector2(0f, 0.05f);
        Material _m;
        void Awake() => _m = GetComponent<Renderer>().material;
        void Update()
        {
            var o = speed * Time.time;
            _m.SetTextureOffset("_BaseMap", o);
            if (_m.HasProperty("_EmissionMap")) _m.SetTextureOffset("_EmissionMap", o);
        }
    }
}
