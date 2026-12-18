using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MobileFPS.EditorTools
{
    /// <summary>One-click project setup: main scene, build settings and Android player settings.</summary>
    public static class MobileFPSSetup
    {
        const string ScenePath = "Assets/Scenes/Main.unity";

        [MenuItem("MobileFPS/Setup Project (Scene + Android Settings)", priority = 0)]
        public static void SetupAll()
        {
            CreateMainScene();
            ApplyAndroidSettings();
        }

        [MenuItem("MobileFPS/Create Main Scene", priority = 20)]
        public static void CreateMainScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
            AddBuildReferences();

            // Saved with the scene so fog shader variants are kept in builds.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 35f;
            RenderSettings.fogEndDistance = 140f;

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Debug.Log("[MobileFPS] Created " + ScenePath + " and added it to Build Settings. Press Play to test.");
        }

        /// <summary>
        /// The game spawns everything from code. An inactive group of primitives and a shadowed light
        /// in the scene make sure their meshes, materials and shader variants are included in builds.
        /// </summary>
        static void AddBuildReferences()
        {
            var group = new GameObject("BuildReferences (inactive)");
            foreach (PrimitiveType t in new[] { PrimitiveType.Cube, PrimitiveType.Sphere, PrimitiveType.Capsule,
                         PrimitiveType.Cylinder })
                GameObject.CreatePrimitive(t).transform.SetParent(group.transform, false);
            var light = new GameObject("Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.Hard;
            light.transform.SetParent(group.transform, false);
            group.SetActive(false);
        }

        [MenuItem("MobileFPS/Apply Android Player Settings", priority = 21)]
        public static void ApplyAndroidSettings()
        {
            PlayerSettings.companyName = "JaeSung";
            PlayerSettings.productName = "Outpost Strike";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.jaesung.outpoststrike");

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

            EnableLegacyInput();
            AssetDatabase.SaveAssets();
            Debug.Log("[MobileFPS] Android player settings applied (landscape, IL2CPP, ARM64).");
        }

        /// <summary>
        /// The game reads touches through the legacy Input Manager. If the project is set to
        /// "Input System Package (New)" only, switch it to "Both".
        /// </summary>
        static void EnableLegacyInput()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            var prop = so.FindProperty("activeInputHandler");
            if (prop == null || prop.intValue != 1) return; // 0 = old, 1 = new, 2 = both
            prop.intValue = 2;
            so.ApplyModifiedProperties();
            Debug.LogWarning("[MobileFPS] Active Input Handling set to 'Both'. Please restart the Unity editor.");
        }
    }
}
