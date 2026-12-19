using System.IO;
using RuneMathMage.Battle;
using RuneMathMage.UI;
using RuneMathMage.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace RuneMathMage.EditorTools
{
    /// <summary>
    /// Chụp xem trước các bảng giao diện trận đấu (banner TRẬN ĐẤU BẮT ĐẦU, bảng tên boss, thẻ giới thiệu boss, đếm ngược)
    /// trên nền ảnh bản đồ, đúng độ phân giải 1920×1080 như CanvasScaler trong game. Ảnh lưu ở Logs/UiPreview.
    /// Dòng lệnh: -executeMethod RuneMathMage.EditorTools.UiPreview.RunFromCommandLine
    /// </summary>
    public static class UiPreview
    {
        const string OutDir = "Logs/UiPreview";

        [MenuItem("Rune Math Mage/Chụp xem trước giao diện trận đấu", priority = 42)]
        public static void Run()
        {
            if (Directory.Exists(OutDir)) Directory.Delete(OutDir, true);
            Directory.CreateDirectory(OutDir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var cam = new GameObject("UiCam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.4f, 0.6f, 0.95f);
            cam.targetTexture = rt; cam.orthographic = true;
            var canvasGo = new GameObject("Canvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 5f;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
            var root = canvasGo.transform;

            // Nền: ảnh chụp bản đồ (nếu có)
            var bgPath = File.Exists("Logs/MapPreview/hero.png") ? "Logs/MapPreview/hero.png" : null;
            if (bgPath != null)
            {
                var tex = new Texture2D(2, 2); tex.LoadImage(File.ReadAllBytes(bgPath));
                var raw = new GameObject("Bg").AddComponent<RawImage>();
                raw.transform.SetParent(root, false); raw.texture = tex;
                UIKit.Stretch(raw.rectTransform);
            }

            // Chân dung boss thật (nếu dựng được model trong chế độ biên tập)
            var bosses = GameConfig.CreateBosses(4, 20);
            Texture2D shot = null;
            GameObject bossHolder = null;
            try
            {
                bossHolder = new GameObject("BossHolder");
                bossHolder.transform.position = new Vector3(0f, -500f, 0f);
                var actor = BossActor.Create(bossHolder.transform, 0, bosses[0].visual, bossHolder.transform.position, Color.cyan, bosses[0].shieldColor);
                shot = actor.CapturePortrait(256);
            }
            catch (System.Exception e) { Debug.LogWarning("[UiPreview] Không chụp được chân dung boss: " + e.Message); }
            var b = bosses[0];

            // 1) Banner bắt đầu + bảng tên boss
            var plate = BossPlate.Build(root);
            plate.Set("BOSS 1", b.name, "Đánh bại boss để qua phòng", shot, b.attributeColor);
            var nv = NoticeView.Build(root);
            nv.Set("TRẬN ĐẤU BẮT ĐẦU", "Lớp 4 · Lịch sử và Địa lí · 4 boss · đánh hết máu boss để qua phòng", false);
            Save(cam, rt, canvas, "1_bat_dau");

            // 2) Đếm ngược
            nv.Set("3", "Chuẩn bị...", false);
            Save(cam, rt, canvas, "2_dem_nguoc");
            nv.root.gameObject.SetActive(false);

            // 3) Thẻ giới thiệu boss
            plate.root.gameObject.SetActive(false);
            var card = BattleCard.Build(root, null);
            BattleBanners.Chip(card.row1, UIKit.Circle, $"Hệ {b.attribute}", Color.Lerp(b.attributeColor, new Color(0.2f, 0.11f, 0.45f), 0.3f), Color.white, 34);
            BattleBanners.Chip(card.row1, BattleBanners.Heart, $"{b.maxHp} máu", new Color(0.8f, 0.22f, 0.36f), Color.white, 34);
            BattleBanners.Chip(card.row1, BattleBanners.Clock, $"{b.secondsPerQuestion:0} giây", new Color(0.2f, 0.11f, 0.45f), Color.white, 34);
            BattleBanners.Chip(card.row2, BattleBanners.Bolt(), $"Khắc chế: {GameConfig.ElementName(b.weakness)}", new Color(1f, 0.74f, 0.2f), new Color(0.3f, 0.15f, 0.02f), 34);
            BattleBanners.Chip(card.row2, UiIcons.Star, GameConfig.SpecialText(b), new Color(0.28f, 0.48f, 0.95f), Color.white, 34);
            card.SetPortrait(shot, b.attributeColor, b.name);
            card.SetBossMode(true);
            card.title.text = $"{b.title.ToUpper()} · {b.name}";
            string gold = UIKit.Hex(Palette.Gold);
            card.body.text = $"Cần <color=#{gold}>{b.questionsToDefeat} câu đúng</color> để hạ boss";
            UIKit.SetButtonText(card.button, "Chiến đấu!");
            Save(cam, rt, canvas, "3_the_boss");

            // 4) Thẻ hạ boss
            card.ClearChipsImmediate();
            card.SetResultMode();
            card.title.text = $"ĐÃ HẠ {b.name.ToUpper()}!";
            var chipBg = new Color(0.2f, 0.11f, 0.45f);
            BattleBanners.Chip(card.row1, BattleBanners.Clock, "00:15", chipBg, Color.white, 34);
            BattleBanners.Chip(card.row1, BattleBanners.Heart, "6/7", new Color(0.8f, 0.22f, 0.36f), Color.white, 34);
            BattleBanners.Chip(card.row1, UiIcons.Star, "1687 điểm", new Color(1f, 0.74f, 0.2f), new Color(0.3f, 0.15f, 0.02f), 34);
            card.body.text = "Tiến tới boss tiếp theo!";
            UIKit.SetButtonText(card.button, "Tiếp tục");
            for (int i = 0; i < 3; i++)
            {
                var star = UIKit.Image(card.panel, "Star", i < 2 ? Palette.Gold : new Color(1f, 1f, 1f, 0.15f), UiIcons.Star);
                UIKit.Place(star.rectTransform, new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 96, -5), new Vector2(84, 84));
            }
            Save(cam, rt, canvas, "4_ha_boss");

            if (bossHolder != null) Object.DestroyImmediate(bossHolder);
            cam.targetTexture = null;
            rt.Release();
            Debug.Log("[UiPreview] Đã chụp " + Directory.GetFiles(OutDir).Length + " ảnh vào " + OutDir);
        }

        static void Save(Camera cam, RenderTexture rt, Canvas canvas, string name)
        {
            Canvas.ForceUpdateCanvases();
            foreach (var lg in canvas.GetComponentsInChildren<LayoutGroup>(true))
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)lg.transform);
            Canvas.ForceUpdateCanvases();
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(OutDir, name + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        public static void RunFromCommandLine()
        {
            try { Run(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}
