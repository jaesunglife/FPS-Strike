using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace MobileFPS
{
    /// <summary>
    /// Entry point. Builds the level, NavMesh, player and managers at runtime.
    /// It is created automatically in any scene, so pressing Play in an empty scene works.
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        static bool autoStartNext;
        public static GameBootstrap Current { get; private set; }

        Transform worldRoot;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoCreate()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureExists();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single) EnsureExists();
        }

        static void EnsureExists()
        {
            if (FindAnyObjectByType<GameBootstrap>() == null)
                new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
        }

        void Awake()
        {
            Current = this;
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        IEnumerator Start()
        {
            // Wait one frame so objects from a previous run (restart) are fully destroyed.
            yield return null;
            Build();
        }

        void Build()
        {
            Settings.Load();
            Settings.Apply();

            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.AutoRotation;

            // Disable whatever camera / lights the scene came with; we build our own.
            foreach (var cam in FindObjectsByType<Camera>(FindObjectsSortMode.None))
                cam.gameObject.SetActive(false);
            foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                light.enabled = false;

            worldRoot = new GameObject("World").transform;

            SoundFx.Init(transform);
            LevelInfo level = LevelBuilder.Build(worldRoot);

            Physics.SyncTransforms();
            NavMeshBaker.Bake(level.Bounds);

            gameObject.AddComponent<MobileInput>();
            var gm = gameObject.AddComponent<GameManager>();
            PlayerController.Create(level.PlayerSpawn, level.PlayerYaw, worldRoot);

            var waves = gameObject.AddComponent<WaveManager>();
            waves.Init(level.EnemySpawns, WorldFactory.Group("Enemies", worldRoot),
                WorldFactory.Group("Pickups", worldRoot));
            foreach (var p in level.AmmoPickups) Pickup.Spawn(PickupType.Ammo, p, waves.PickupRoot, 0f);
            foreach (var p in level.HealthPickups) Pickup.Spawn(PickupType.Health, p, waves.PickupRoot, 0f);

            gameObject.AddComponent<HUD>();

            if (autoStartNext)
            {
                autoStartNext = false;
                gm.StartGame();
            }
        }

        /// <summary>Tear everything down and build a fresh round.</summary>
        public static void Restart(bool startImmediately)
        {
            autoStartNext = startImmediately;
            Time.timeScale = 1f;
            NavMesh.RemoveAllNavMeshData();
            if (Current != null)
            {
                if (Current.worldRoot != null) Destroy(Current.worldRoot.gameObject);
                Destroy(Current.gameObject);
            }
            new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
        }
    }
}
