using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RuneMathMage.EditorTools
{
    /// <summary>
    /// Xuất bản web (WebGL) để chơi bằng link (đặt trên itch.io): menu Rune Math Mage ▸ Build Web (WebGL),
    /// hoặc dòng lệnh: -executeMethod RuneMathMage.EditorTools.WebBuildMenu.BuildFromCommandLine
    /// (KHÔNG chạy dòng lệnh khi Editor đang mở chính project này).
    /// Nén gzip + "decompression fallback" để chạy được trên mọi nơi đặt file (itch.io không cần cấu hình gì thêm).
    /// </summary>
    public static class WebBuildMenu
    {
        public const string OutputPath = "Builds/Web/RuneMathMage";

        public static void Configure()
        {
            PlayerSettings.WebGL.template = "PROJECT:RuneFull";       // Assets/WebGLTemplates/RuneFull: tràn màn hình, chữ tiếng Việt
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;              // lần sau mở lại không tải lại toàn bộ
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.nameFilesAsHashes = false;
            PlayerSettings.runInBackground = true;
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;
        }

        [MenuItem("Rune Math Mage/Build Web (WebGL)", priority = 22)]
        public static void BuildMenu()
        {
            if (Build()) EditorUtility.RevealInFinder(OutputPath);
        }

        public static bool Build()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);
            Configure();
            Directory.CreateDirectory(OutputPath);
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = OutputPath,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
                options = BuildOptions.None,
            });
            var s = report.summary;
            Debug.Log($"[WebBuild] Kết quả: {s.result}, lỗi: {s.totalErrors}, dung lượng: {s.totalSize / (1024f * 1024f):0.0} MB, thời gian: {s.totalTime}");
            return s.result == BuildResult.Succeeded;
        }

        public static void BuildFromCommandLine()
        {
            bool ok = Build();
            EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
