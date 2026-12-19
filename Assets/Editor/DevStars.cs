using UnityEditor;
using UnityEngine;

namespace RuneMathMage.EditorTools
{
    /// <summary>
    /// Đặt nhanh tổng số sao của người chơi trên máy này (để thử mở khoá nhân vật).
    /// Nhân vật đang dùng mà chưa đủ sao sẽ tự về Hoả Long khi vào game.
    /// </summary>
    public static class DevStars
    {
        const string StarsKey = "rmm_stars";   // trùng Progress.StarsKey

        [MenuItem("Rune Math Mage/Số sao người chơi/Đặt 0 sao", priority = 60)] static void S0() => Set(0);
        [MenuItem("Rune Math Mage/Số sao người chơi/Đặt 25 sao", priority = 61)] static void S25() => Set(25);
        [MenuItem("Rune Math Mage/Số sao người chơi/Đặt 60 sao", priority = 62)] static void S60() => Set(60);

        static void Set(int stars)
        {
            PlayerPrefs.SetInt(StarsKey, stars);
            PlayerPrefs.Save();
            Debug.Log($"[Sao] Đã đặt {stars} sao. Bấm Play (hoặc Play lại) để thấy.");
        }
    }
}
