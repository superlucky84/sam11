using System;
using System.Linq;
using Sam11.View;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Sam11.Editor
{
    /// <summary>장면과 그래픽 설정을 코드로 만들고 앱을 빌드한다. 메뉴나 명령줄에서 부른다.</summary>
    public static class Build
    {
        private const string ScenePath = "Assets/Scenes/Battlefield.unity";

        [MenuItem("sam11/전장 장면 다시 만들기")]
        public static void Setup()
        {
            Graphics();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var sun = new GameObject("해").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.gameObject.AddComponent<UniversalAdditionalLightData>();

            var eye = new GameObject("카메라") { tag = "MainCamera" };
            Camera camera = eye.AddComponent<Camera>();
            camera.fieldOfView = 34;
            camera.nearClipPlane = .5f;
            camera.farClipPlane = 1100;
            camera.allowMSAA = true;
            eye.AddComponent<AudioListener>();
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.dithering = true;
            CameraRig rig = eye.AddComponent<CameraRig>();

            Volume volume = new GameObject("화면 보정").AddComponent<Volume>();
            var ui = new GameObject("화면 표시").AddComponent<UIDocument>();
            ui.panelSettings = Panel();

            var field = new SerializedObject(new GameObject("전장").AddComponent<Battlefield>());
            field.FindProperty("sun").objectReferenceValue = sun;
            field.FindProperty("volume").objectReferenceValue = volume;
            field.FindProperty("rig").objectReferenceValue = rig;
            field.FindProperty("document").objectReferenceValue = ui;
            field.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
        }

        private static PanelSettings Panel()
        {
            const string path = "Assets/Settings/Panel.asset";
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(path);
            if (panel == null)
            {
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(panel, path);
            }
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>("Assets/Settings/Theme.tss");
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1440, 900);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 1;
            EditorUtility.SetDirty(panel);
            return panel;
        }

        private static void Graphics()
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            var so = new SerializedObject(pipeline);
            so.FindProperty("m_ShadowDistance").floatValue = 260;
            so.FindProperty("m_MainLightShadowmapResolution").intValue = 4096;
            so.FindProperty("m_Cascade4Split").vector3Value = new Vector3(.10f, .25f, .52f);
            so.FindProperty("m_MSAA").intValue = 4;
            so.FindProperty("m_RequireDepthTexture").boolValue = false;
            so.FindProperty("m_RequireOpaqueTexture").boolValue = false;
            so.FindProperty("m_ShadowDepthBias").floatValue = .6f;
            so.FindProperty("m_ShadowNormalBias").floatValue = .6f;
            so.ApplyModifiedPropertiesWithoutUndo();
            GraphicsSettings.defaultRenderPipeline = pipeline;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.runInBackground = true;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
        }

        /// <summary>명령줄에서 -out 경로를 주면 그곳에 빌드한다. 켜 둔 앱을 덮어쓰지 않을 때 쓴다.</summary>
        private static string Out()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-out");
            return i >= 0 ? args[i + 1] : null;
        }

        [MenuItem("sam11/Mac 앱 빌드")]
        public static void Mac()
        {
            Setup();
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Select(s => s.path).ToArray(),
                locationPathName = Out() ?? "Build/sam11.app",
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.None,
            });
            Debug.Log($"[빌드] {report.summary.result} {report.summary.totalTime} {report.summary.totalSize / 1048576} MB");
            if (report.summary.result != BuildResult.Succeeded) throw new Exception("빌드 실패");
        }
    }
}
