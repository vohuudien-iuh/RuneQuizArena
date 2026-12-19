using System.Collections.Generic;
using UnityEngine;

namespace RuneMathMage.World
{
    /// <summary>
    /// Gắn trên GameObject gốc của bản đồ đã dựng sẵn trong Scene (menu Rune Math Mage → Dựng bản đồ vào Scene).
    /// Lưu các điểm quan trọng (điểm xuất phát, vị trí boss, cổng, vùng sương mù, hình chiếu minimap)
    /// để lúc Play game dùng lại bản đồ này thay vì tự sinh bằng code.
    /// </summary>
    public class MapLayout : MonoBehaviour
    {
        public Vector3 spawn;
        public List<ArenaInfo> arenas = new List<ArenaInfo>();
        public List<Zone> zones = new List<Zone>();
        public List<Rect> footprint = new List<Rect>();

        public void CopyFrom(WorldLayout l)
        {
            spawn = l.spawn;
            arenas = new List<ArenaInfo>(l.arenas);
            zones = new List<Zone>(l.zones);
            footprint = new List<Rect>(l.footprint);
        }

        public WorldLayout ToLayout()
        {
            var l = new WorldLayout { root = transform, spawn = spawn };
            l.arenas.AddRange(arenas);
            l.zones.AddRange(zones);
            l.footprint.AddRange(footprint);
            return l;
        }

        void OnDrawGizmos()
        {
            // Đánh dấu vị trí xuất phát, chỗ đứng chiến đấu và boss trong tab Scene
            Gizmos.color = new Color(0.4f, 0.9f, 1f);
            Gizmos.DrawWireSphere(spawn + Vector3.up, 0.8f);
            foreach (var a in arenas)
            {
                Gizmos.color = new Color(a.theme.r, a.theme.g, a.theme.b, 1f);
                Gizmos.DrawWireCube(a.bossSpot + Vector3.up * 2.5f, new Vector3(3f, 5f, 0.5f));
                Gizmos.color = new Color(0.4f, 0.9f, 1f);
                Gizmos.DrawWireSphere(a.playerSpot + Vector3.up, 0.6f);
                Gizmos.color = Color.yellow;
                Gizmos.DrawLine(new Vector3(-6f, 0.1f, a.triggerZ), new Vector3(6f, 0.1f, a.triggerZ));
            }
        }
    }
}
