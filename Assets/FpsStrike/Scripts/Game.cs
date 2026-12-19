using UnityEngine;

namespace FpsStrike
{
    /// <summary>
    /// FPS 스트라이크 본체. 상태 흐름(메뉴, 플레이, 일시정지, 게임 오버)과 웨이브를 관리합니다.
    /// 맵, 플레이어, 무기, 적, 효과, HUD는 같은 partial class의 다른 파일에 있습니다.
    /// </summary>
    public partial class Game : MonoBehaviour
    {
        public static Game I;
        public enum St { Menu, Play, Pause, Over }
        public St state = St.Menu;

        public int wave, score, kills, heads, shots, hits, toSpawn;
        float spawnT, interT, gameTime, menuTime, overT;
        public bool god;
        int hi;
        float sens = 1f;
        float dt;
        float ignoreLookT;
        bool wasLocked;

        Camera cam, vmCam;
        Transform camT;

        void Awake()
        {
            I = this;
            hi = PlayerPrefs.GetInt("fpsStrikeHi", 0);
            sens = PlayerPrefs.GetFloat("fpsStrikeSens", 1f);
            Application.targetFrameRate = 120;
            QualitySettings.vSyncCount = 1;
            QualitySettings.shadowDistance = 90f;
            Gfx.Init();
            SetupCameras();
            LoadStage(0);
            BuildFx();
            BuildWeapons();
            Sound.Init(gameObject);
            InitHud();
            px = 0; pz = 20; yaw = Mathf.PI;
        }

        void SetupCameras()
        {
            cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = go.AddComponent<Camera>();
            }
            cam.orthographic = false;
            cam.fieldOfView = 75; cam.nearClipPlane = 0.05f; cam.farClipPlane = 600;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.cullingMask = ~(1 << Gfx.VmLayer);
            cam.depth = 0;
            camT = cam.transform;

            var vg = new GameObject("ViewModel Camera");
            vg.transform.SetParent(camT, false);
            vmCam = vg.AddComponent<Camera>();
            vmCam.clearFlags = CameraClearFlags.Depth;
            vmCam.cullingMask = 1 << Gfx.VmLayer;
            vmCam.fieldOfView = 58; vmCam.nearClipPlane = 0.01f; vmCam.farClipPlane = 10;
            vmCam.depth = 1;
        }

        void Update()
        {
            dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            Controls.Read();
            AutoTestTick();

            switch (state)
            {
                case St.Play:
                    if (Controls.Pause) { PauseGame(); break; }
                    gameTime += dt;
                    UpdatePlayer();
                    UpdateWeapon();
                    for (int i = enemies.Count - 1; i >= 0; i--) if (i < enemies.Count) UpdateEnemy(enemies[i]);
                    UpdateNades();
                    UpdatePickups();
                    UpdateWaves();
                    hurtT = Mathf.Max(0, hurtT - dt);
                    // 에디터나 브라우저에서 Esc로 커서 잠금이 풀리면 일시정지
                    bool lockedNow = Cursor.lockState == CursorLockMode.Locked;
                    if (wasLocked && !lockedNow && Application.isFocused) PauseGame();
                    wasLocked = lockedNow;
                    break;
                case St.Menu:
                    menuTime += dt;
                    yaw = Mathf.PI + menuTime * 0.08f; pitch = -0.06f; py = 0; px = Mathf.Sin(menuTime * 0.08f) * 6; pz = 20; eye = 1.65f;
                    if (Controls.WeaponSlot > 0) SelectMenuStage(Controls.WeaponSlot - 1);
                    if (Controls.Confirm && menuReady) StartGame();
                    break;
                case St.Pause:
                    if (Controls.Click || Controls.Confirm || Controls.Pause) ResumeGame();
                    break;
                case St.Over:
                    overT += dt;
                    for (int i = enemies.Count - 1; i >= 0; i--) if (i < enemies.Count && !enemies[i].alive) UpdateEnemy(enemies[i]);
                    eye = Mathf.Lerp(eye, 0.3f, dt * 3);
                    if (overT > 1.5f && Controls.Confirm) StartGame();
                    break;
            }
            UpdateFx();
            UpdateCamera();
        }

        bool menuReady => menuTime > 0.3f;

        void SelectMenuStage(int s)
        {
            menuStage = Mathf.Clamp(s, 0, StageNames.Length - 1);
            LoadStage(menuStage);
        }

        void StartGame()
        {
            LoadStage(menuStage);
            pendingStage = -1;
            ClearWorld();
            ResetPlayer();
            wave = score = kills = heads = shots = hits = toSpawn = 0;
            spawnT = 0; interT = 2.5f; gameTime = 0; overT = 0;
            state = St.Play;
            wasLocked = false;
            LockCursor(true);
            ignoreLookT = 0.2f;
            Banner("STAGE " + (stage + 1) + "  " + StageNames[stage], stageHints[stage]);
            for (int i = 0; i < 4; i++) DropPickup(pickupSpots[i].x, pickupSpots[i].y, PickType.Ammo);
        }

        void PauseGame()
        {
            if (state != St.Play) return;
            state = St.Pause;
            wasLocked = false;
            LockCursor(false);
        }

        void ResumeGame()
        {
            if (state != St.Pause) return;
            state = St.Play;
            wasLocked = false;
            LockCursor(true);
            ignoreLookT = 0.15f;
            gameTime = Mathf.Max(gameTime, 0.6f);
        }

        void GameOver()
        {
            state = St.Over; overT = 0;
            LockCursor(false);
            if (score > hi) { hi = score; PlayerPrefs.SetInt("fpsStrikeHi", hi); PlayerPrefs.Save(); }
        }

        static void LockCursor(bool on)
        {
            Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !on;
        }

        void OnApplicationFocus(bool focus)
        {
            if (!focus && state == St.Play && !autoTest) PauseGame();
        }

        // ---------------- 웨이브 ----------------
        void UpdateWaves()
        {
            if (interT > 0)
            {
                interT -= dt;
                if (interT <= 0)
                {
                    if (pendingStage >= 0) { EnterNextStage(); interT = 3.5f; return; }   // 새 맵을 둘러볼 시간
                    NextWave();
                }
                return;
            }
            if (toSpawn > 0)
            {
                spawnT -= dt;
                int maxAlive = Mathf.Min(4 + wave, 11);
                if (spawnT <= 0 && AliveCount(null) < maxAlive) { SpawnEnemy(); toSpawn--; spawnT = Random.Range(0.8f, 1.6f); }
            }
            else if (AliveCount(null) == 0 && wave > 0) WaveClear();
        }

        static readonly string[] waveHints = { "붉은 전갈단 접근 중", "산탄병 출현", "저격수 주의 - 붉은 조준선", "중장갑병 출현" };

        void NextWave()
        {
            wave++;
            toSpawn = 4 + wave * 2;
            spawnT = 0.5f;
            string sub = waveHints[Mathf.Min(wave - 1, 3)] + (wave > 4 ? " - 적 강화" : "");
            Banner("WAVE " + wave + "  (" + StageWave + "/" + WAVES_PER_STAGE + ")", sub);
            Sound.Play("wave", 0.8f);
        }

        void WaveClear()
        {
            int bonus = 250 * wave;
            if (StageWave >= WAVES_PER_STAGE)
            {
                // 스테이지 클리어: 잠시 뒤 다음 맵으로
                bonus += 1000 * (stage + 1);
                AddScore(bonus);
                pendingStage = stage + 1;
                int next = pendingStage % StageNames.Length;
                Banner("STAGE " + (stage + 1) + " 클리어", "보너스 +" + bonus + " - 다음 작전지: " + StageNames[next]);
                Sound.Play("wave", 0.9f);
                interT = 6f;
                return;
            }
            AddScore(bonus);
            Banner("WAVE 클리어", "보너스 +" + bonus + " - 보급품 투하");
            interT = 8f;
            var idx = new System.Collections.Generic.List<int>();
            for (int i = 0; i < pickupSpots.Length; i++) idx.Add(i);
            for (int i = idx.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (idx[i], idx[j]) = (idx[j], idx[i]); }
            DropPickup(pickupSpots[idx[0]].x, pickupSpots[idx[0]].y, PickType.Health);
            DropPickup(pickupSpots[idx[1]].x, pickupSpots[idx[1]].y, PickType.Ammo);
            DropPickup(pickupSpots[idx[2]].x, pickupSpots[idx[2]].y, PickType.Ammo);
            DropPickup(pickupSpots[idx[3]].x, pickupSpots[idx[3]].y, wave % 2 == 1 ? PickType.Nade : PickType.Health);
            if (nades < 2) nades++;
        }

        /// <summary>다음 맵을 만들고 플레이어를 시작 지점으로 옮깁니다. 체력은 가득, 수류탄은 최소 2개.</summary>
        void EnterNextStage()
        {
            int s = pendingStage; pendingStage = -1;
            LoadStage(s);
            px = 0; py = 0; pz = 36; vx = vy = vz = 0; yaw = Mathf.PI; pitch = 0; onGround = true; crouch = false;
            hp = 100; if (nades < 2) nades = 2;
            for (int i = 0; i < 4; i++) DropPickup(pickupSpots[i].x, pickupSpots[i].y, PickType.Ammo);
            Banner("STAGE " + (stage + 1) + "  " + StageNames[stage], stageHints[stage]);
            ignoreLookT = 0.2f;
        }

        void AddScore(int n)
        {
            score += n;
            if (score > hi) { hi = score; PlayerPrefs.SetInt("fpsStrikeHi", hi); }
        }

        void ClearWorld()
        {
            foreach (var e in enemies) { Destroy(e.go); if (e.laser != null) Destroy(e.laser.gameObject); }
            enemies.Clear();
            foreach (var p in pickups) { Destroy(p.go); Destroy(p.ring); if (p.icon != null) Destroy(p.icon); }
            pickups.Clear();
            foreach (var n in grenades) { Destroy(n.go); if (n.ring != null) Destroy(n.ring); }
            grenades.Clear();
            foreach (var d in debris) if (d.t != null) Destroy(d.t.gameObject);
            debris.Clear();
            dmgNums.Clear();
            if (holes != null) foreach (var h in holes) if (h != null) h.transform.localScale = Vector3.zero;
        }

        // ---------------- 디버그 (에디터 콘솔/테스트용) ----------------
        public void DebugKillAll() { foreach (var e in enemies.ToArray()) if (e.alive) KillEnemy(e, false); }
        public void DebugSpawn(string type) { MakeEnemy(type, px + Mathf.Sin(yaw) * 15, pz + Mathf.Cos(yaw) * 15); }
    }
}
