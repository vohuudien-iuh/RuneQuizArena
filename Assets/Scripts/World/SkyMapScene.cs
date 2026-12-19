using System.Collections.Generic;
using UnityEngine;

namespace RuneMathMage.World
{
    /// <summary>
    /// Map Đảo bay đã "nướng" vào Scene (object thật, lưu được, sửa tay được). Giữ đường đi để trận đấu dùng lại:
    /// khi chơi map Đảo bay, WorldController dùng map này thay vì dựng lại bằng code; chỗ đánh boss tính lại theo số boss của trận.
    /// </summary>
    public class SkyMapScene : MonoBehaviour
    {
        public List<Vector3> route = new List<Vector3>();
        public List<int> kinds = new List<int>();

        public WorldLayout ToLayout(IReadOnlyList<Color> bossThemes) => SkyBuilder.LayoutFromRoute(transform, route, kinds, bossThemes);

        void Start()
        {
            // Vòm trời chỉ dùng lúc chơi (trong Scene view nó che cảnh)
            if (Application.isPlaying && SkyDome.Instance == null) SkyDome.Create(transform);
        }
    }
}
