using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FpsStrike.EditorTools
{
    /// <summary>
    /// 프로젝트를 처음 열면 한 번 자동으로 실행되어 씬, 재질, 빌드 설정을 만듭니다.
    /// 메뉴: FPS Strike > 프로젝트 자동 설정 / Mac으로 빌드 / Windows로 빌드 / WebGL로 빌드
    /// </summary>
    [InitializeOnLoad]
    public static class FpsStrikeSetup
    {
        const string Root = "Assets/FpsStrike";
        const string ScenePath = Root + "/Scenes/FpsStrike.unity";
        const string ResDir = Root + "/Resources/FpsStrike";

        static FpsStrikeSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (SessionState.GetBool("FpsStrike.Checked", false)) return;
                SessionState.SetBool("FpsStrike.Checked", true);
                if (!File.Exists(ScenePath) || !File.Exists(ResDir + "/Lit.mat")) Run(false);
            };
        }

        [MenuItem("FPS Strike/프로젝트 자동 설정", priority = 1)]
        public static void RunMenu() => Run(true);

        static void Run(bool fromMenu)
        {
            EnsureFolder(Root + "/Scenes");
            EnsureFolder(ResDir);
            EnsureMaterials();
            ConfigurePlayer();
            EnsureScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            const string msg = "설정을 마쳤습니다. 열려 있는 FpsStrike 씬에서 ▶ 플레이를 누르세요.";
            Debug.Log("[FPS Strike] " + msg);
            if (fromMenu) EditorUtility.DisplayDialog("FPS Strike", msg, "확인");
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/'), name = Path.GetFileName(path);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        /// <summary>
        /// 게임이 코드로 복제해 쓰는 원본 재질. Resources 안에 두면 빌드에 셰이더가 반드시 포함됩니다.
        /// </summary>
        static void EnsureMaterials()
        {
            Mat("Lit", "Standard", m => { m.SetFloat("_Glossiness", 0.08f); m.SetFloat("_Metallic", 0f); });
            Mat("Sprite", "Sprites/Default", null);
            Mat("Unlit", "Unlit/Color", null);
            Mat("Additive", "Legacy Shaders/Particles/Additive", null);
            Mat("Sky", "Skybox/Procedural", null);

            // 런타임에 Shader.Find로 찾는 셰이더도 빌드에 들어가도록 "항상 포함" 목록에 추가합니다.
            var gs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (gs == null || gs.Length == 0) return;
            var so = new SerializedObject(gs[0]);
            var arr = so.FindProperty("m_AlwaysIncludedShaders");
            if (arr == null) return;
            foreach (var name in new[] { "Sprites/Default", "Unlit/Color", "Legacy Shaders/Particles/Additive", "Skybox/Procedural" })
            {
                var sh = Shader.Find(name);
                if (sh == null) continue;
                bool found = false;
                for (int i = 0; i < arr.arraySize; i++) if (arr.GetArrayElementAtIndex(i).objectReferenceValue == sh) found = true;
                if (found) continue;
                arr.InsertArrayElementAtIndex(arr.arraySize);
                arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = sh;
            }
            so.ApplyModifiedProperties();
        }

        static void Mat(string name, string shader, System.Action<Material> init)
        {
            string path = ResDir + "/" + name + ".mat";
            if (File.Exists(path)) return;
            var sh = Shader.Find(shader);
            if (sh == null) { Debug.LogWarning("[FPS Strike] 셰이더를 찾지 못했습니다: " + shader); return; }
            var m = new Material(sh);
            init?.Invoke(m);
            AssetDatabase.CreateAsset(m, path);
        }

        static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "JaeSung";
            PlayerSettings.productName = "FPS Strike";
            PlayerSettings.defaultScreenWidth = 1600; PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.defaultWebScreenWidth = 1280; PlayerSettings.defaultWebScreenHeight = 720;
            PlayerSettings.runInBackground = false;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);

            // 새 Input System이 꺼져 있으면 "둘 다" 사용으로 바꿉니다 (에디터 재시작 필요).
            // 꺼져 있어도 게임은 기존 입력 방식으로 동작하므로 바로 플레이해도 됩니다.
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets != null && assets.Length > 0)
            {
                var so = new SerializedObject(assets[0]);
                var p = so.FindProperty("activeInputHandler");
                if (p != null && p.intValue == 0)
                {
                    p.intValue = 2;
                    so.ApplyModifiedProperties();
                    Debug.LogWarning("[FPS Strike] 입력 방식을 '둘 다'로 바꿨습니다. 게임패드를 쓰려면 Unity 에디터를 한 번 다시 시작해 주세요.");
                }
            }
        }

        static void EnsureScene()
        {
            if (!File.Exists(ScenePath))
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var cam = new GameObject("Main Camera").AddComponent<Camera>();
                cam.tag = "MainCamera";
                cam.gameObject.AddComponent<AudioListener>();
                cam.transform.position = new Vector3(0, 1.65f, 36);
                cam.transform.rotation = Quaternion.Euler(0, 180, 0);
                new GameObject("FPS Strike").AddComponent<FpsStrike.Game>();
                // 안개를 씬에 켜 두어야 빌드할 때 안개 셰이더가 빠지지 않습니다.
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogStartDistance = 35; RenderSettings.fogEndDistance = 170;
                var sky = AssetDatabase.LoadAssetAtPath<Material>(ResDir + "/Sky.mat");
                if (sky != null) RenderSettings.skybox = sky;
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            else if (EditorSceneManager.GetActiveScene().path != ScenePath && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        [MenuItem("FPS Strike/Mac으로 빌드", priority = 20)]
        public static void BuildMac() => Build(BuildTarget.StandaloneOSX, "Builds/Mac/FpsStrike.app");

        [MenuItem("FPS Strike/Windows로 빌드", priority = 21)]
        public static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, "Builds/Windows/FpsStrike.exe");

        [MenuItem("FPS Strike/WebGL로 빌드", priority = 22)]
        public static void BuildWebGL() => Build(BuildTarget.WebGL, "Builds/WebGL");

        static void Build(BuildTarget target, string path)
        {
            Run(false);
            var opts = new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = path, target = target, options = BuildOptions.None };
            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log("[FPS Strike] 빌드 결과: " + report.summary.result + " -> " + Path.GetFullPath(path));
            if (report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorUtility.RevealInFinder(path);
        }
    }
}
