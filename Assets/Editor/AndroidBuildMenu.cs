using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.ARCore;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.Management;

namespace RuneMathMage.EditorTools
{
    /// <summary>
    /// Cấu hình và xuất bản Android (.apk) bằng một nút bấm.
    /// Menu: Rune Math Mage → Build Android (APK). Chạy từ dòng lệnh: -executeMethod RuneMathMage.EditorTools.AndroidBuildMenu.BuildFromCommandLine
    /// Chỉ đổi thiết lập riêng của Android, không ảnh hưởng bản Mac.
    /// </summary>
    public static class AndroidBuildMenu
    {
        public const string PackageId = "com.nhom5.runemathmage";
        public const string OutputPath = "Builds/Android/RuneMathMage.apk";

        [MenuItem("Rune Math Mage/Cấu hình Android", priority = 20)]
        public static void Configure()
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageId);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64; // ARCore và Google Play yêu cầu 64-bit
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;

            // Chỉ chơi màn ngang, xoay được hai chiều
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            // Không vẽ lấn vào lỗ camera trước: giao diện không bị che
            PlayerSettings.Android.renderOutsideSafeArea = false;
            PlayerSettings.Android.startInFullscreen = true;
            // Phòng học: cho phép gọi máy chủ http://<IP máy tính>:8000 trong mạng Wi-Fi khi thử ở nhà (Render dùng https)
            PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;

            // ARCore chạy chắc nhất với OpenGL ES 3 (AI nhận diện chữ chạy CPU nên không ảnh hưởng)
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });

            ConfigureAr();

            if (string.IsNullOrEmpty(PlayerSettings.bundleVersion)) PlayerSettings.bundleVersion = "0.1.0";
            AssetDatabase.SaveAssets();
            Debug.Log("[AndroidBuild] Đã cấu hình Android: " + PackageId);
        }

        /// <summary>
        /// Bật ARCore trong XR Plug-in Management (chỉ Android), đặt ARCore là "Không bắt buộc" để máy không hỗ trợ
        /// vẫn cài và chơi chế độ thường được, và thêm AR Background Renderer Feature vào các renderer URP
        /// (thiếu cái này thì nền camera thật hiện màu đen).
        /// </summary>
        [MenuItem("Rune Math Mage/Cấu hình AR (ARCore)", priority = 22)]
        public static void ConfigureAr()
        {
            // --- XR Plug-in Management ---
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget perTarget) || perTarget == null)
            {
                Directory.CreateDirectory("Assets/XR");
                perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(perTarget, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perTarget, true);
            }
            if (!perTarget.HasSettingsForBuildTarget(BuildTargetGroup.Android)) perTarget.CreateDefaultSettingsForBuildTarget(BuildTargetGroup.Android);
            if (!perTarget.HasManagerSettingsForBuildTarget(BuildTargetGroup.Android)) perTarget.CreateDefaultManagerSettingsForBuildTarget(BuildTargetGroup.Android);
            var general = perTarget.SettingsForBuildTarget(BuildTargetGroup.Android);
            general.InitManagerOnStart = true;
            var manager = general.AssignedSettings;
            if (!manager.activeLoaders.Any(l => l != null && l.GetType().Name == "ARCoreLoader"))
                XRPackageMetadataStore.AssignLoader(manager, "UnityEngine.XR.ARCore.ARCoreLoader", BuildTargetGroup.Android);
            EditorUtility.SetDirty(perTarget);
            EditorUtility.SetDirty(general);
            EditorUtility.SetDirty(manager);

            // --- ARCore: không bắt buộc ---
            var arcore = ARCoreSettings.GetOrCreateSettings();
            arcore.requirement = ARCoreSettings.Requirement.Optional;
            EditorUtility.SetDirty(arcore);

            // --- URP: nền camera AR ---
            foreach (var guid in AssetDatabase.FindAssets("t:UniversalRendererData", new[] { "Assets/Settings" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
                if (data == null || data.rendererFeatures.Any(f => f is ARBackgroundRendererFeature)) continue;
                var feature = ScriptableObject.CreateInstance<ARBackgroundRendererFeature>();
                feature.name = "ARBackgroundRendererFeature";
                AssetDatabase.AddObjectToAsset(feature, data);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId);
                var so = new SerializedObject(data);
                var list = so.FindProperty("m_RendererFeatures");
                var map = so.FindProperty("m_RendererFeatureMap");
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(data);
                Debug.Log("[AndroidBuild] Đã thêm AR Background Renderer Feature vào " + path);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[AndroidBuild] Đã cấu hình ARCore (không bắt buộc).");
        }

        [MenuItem("Rune Math Mage/Build Android (APK)", priority = 21)]
        public static void BuildMenu()
        {
            var ok = Build();
            if (ok) EditorUtility.RevealInFinder(OutputPath);
        }

        public static bool Build()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            Configure();
            EditorUserBuildSettings.buildAppBundle = false; // xuất .apk để cài thẳng lên máy

            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = OutputPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            });
            var s = report.summary;
            Debug.Log($"[AndroidBuild] Kết quả: {s.result}, lỗi: {s.totalErrors}, dung lượng: {s.totalSize / (1024f * 1024f):0.0} MB, thời gian: {s.totalTime}");
            return s.result == BuildResult.Succeeded;
        }

        /// <summary>Dùng cho chế độ dòng lệnh (-batchmode): thoát với mã 1 nếu build lỗi.</summary>
        public static void BuildFromCommandLine()
        {
            bool ok = Build();
            EditorApplication.Exit(ok ? 0 : 1);
        }
    }
}
