using System.Collections.Generic;
using UnityEngine;

namespace MobileFPS
{
    /// <summary>
    /// All on-screen UI with IMGUI (no UI package needed): crosshair, health, ammo, wave info,
    /// minimap, hit markers, damage feedback, scope, touch controls and the menus.
    /// </summary>
    public class HUD : MonoBehaviour
    {
        public static HUD Instance { get; private set; }

        string bannerTitle, bannerSub;
        float bannerUntil, hitMarkerUntil;
        bool hitKill, hitHead, settingsOpen;
        readonly List<KeyValuePair<string, float>> feed = new List<KeyValuePair<string, float>>();
        GUIStyle buttonStyle, sliderStyle, thumbStyle;

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void ShowBanner(string title, string sub, float duration)
        {
            bannerTitle = title;
            bannerSub = sub;
            bannerUntil = Time.unscaledTime + duration;
        }

        public void HitMarker(bool kill, bool head)
        {
            hitKill = kill;
            hitHead = head;
            hitMarkerUntil = Time.unscaledTime + (kill ? 0.35f : 0.12f);
            SoundFx.Play(kill ? SoundFx.Kill : SoundFx.Hit, 0.5f);
        }

        public void Feed(string text)
        {
            feed.Add(new KeyValuePair<string, float>(text, Time.unscaledTime + 2.5f));
            if (feed.Count > 5) feed.RemoveAt(0);
        }

        void EnsureStyles()
        {
            if (buttonStyle != null) return;
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 28, fontStyle = FontStyle.Bold };
            sliderStyle = new GUIStyle(GUI.skin.horizontalSlider) { fixedHeight = 24 };
            thumbStyle = new GUIStyle(GUI.skin.horizontalSliderThumb) { fixedHeight = 40, fixedWidth = 40 };
        }

        void OnGUI()
        {
            EnsureStyles();
            UiLayout.ApplyMatrix();

            var input = MobileInput.Instance;
            if (input != null && input.Error != null)
            {
                UiDraw.Text(new Rect(20, 20, 1200, 40), input.Error, UiDraw.Style(22, TextAnchor.UpperLeft, true),
                    Color.red);
            }

            var gm = GameManager.Instance;
            var pc = PlayerController.Instance;
            if (gm == null || pc == null) return;

            switch (gm.State)
            {
                case GameState.Menu:
                    DrawMainMenu(gm);
                    break;
                case GameState.Playing:
                    DrawHud(gm, pc);
                    if (input != null) input.DrawControls();
                    break;
                case GameState.Paused:
                    DrawHud(gm, pc);
                    DrawPauseMenu(gm);
                    break;
                default:
                    DrawEndScreen(gm);
                    break;
            }
        }

        // ------------------------------------------------------------------ HUD

        void DrawHud(GameManager gm, PlayerController pc)
        {
            float W = UiLayout.Width, H = UiLayout.Height, L = UiLayout.SafeLeft, R = UiLayout.SafeRight;
            var wm = pc.Weapons;
            var ph = pc.PlayerHealth;
            var hp = pc.Health;
            var white = Color.white;

            // Damage / low health overlay
            float hpFrac = hp.Current / hp.Max;
            float low = hpFrac < 0.3f ? (0.3f - hpFrac) / 0.3f * (0.5f + 0.5f * Mathf.Sin(Time.time * 6f)) * 0.25f : 0f;
            float overlay = ph.DamageFlash * 0.35f + low;
            if (overlay > 0.01f) UiDraw.Rect(new Rect(0, 0, W, H), new Color(0.8f, 0f, 0f, overlay));

            Vector2 c = new Vector2(W / 2f, H / 2f);
            if (wm.ShowScope) DrawScope(W, H);
            else DrawCrosshair(c, wm, pc.Cam);

            // Hit marker
            if (Time.unscaledTime < hitMarkerUntil)
            {
                Color hc = hitKill ? new Color(1f, 0.2f, 0.2f) : hitHead ? new Color(1f, 0.85f, 0.2f) : white;
                DrawX(c, 10f, 20f, hc);
            }

            // Hit direction indicator
            if (ph.HitIndicatorTime > 0f)
            {
                Matrix4x4 m = GUI.matrix;
                GUIUtility.RotateAroundPivot(ph.LastHitAngle, c * UiLayout.Scale);
                UiDraw.Rect(new Rect(c.x - 40, c.y - 170, 80, 12), new Color(1f, 0.1f, 0.1f, ph.HitIndicatorTime * 0.8f));
                GUI.matrix = m;
            }

            // Minimap (top-left)
            DrawMinimap(new Rect(L + 12, 12, 170, 170), pc);

            // Health bar
            var hpRect = new Rect(L + 196, 20, 280, 24);
            UiDraw.Rect(hpRect, new Color(0, 0, 0, 0.5f));
            Color hpColor = hpFrac > 0.5f ? new Color(0.3f, 0.85f, 0.35f)
                : hpFrac > 0.25f ? new Color(0.95f, 0.75f, 0.2f) : new Color(0.95f, 0.25f, 0.2f);
            UiDraw.Rect(new Rect(hpRect.x + 2, hpRect.y + 2, (hpRect.width - 4) * hpFrac, hpRect.height - 4), hpColor);
            UiDraw.Text(new Rect(hpRect.x, hpRect.y + 26, 280, 26), "HP " + Mathf.CeilToInt(hp.Current),
                UiDraw.Style(20, TextAnchor.UpperLeft, true), white);
            string stance = pc.IsCrouching ? "CROUCH" : pc.IsSprinting ? "SPRINT" : "";
            if (stance != "")
                UiDraw.Text(new Rect(hpRect.x + 100, hpRect.y + 26, 180, 26), stance,
                    UiDraw.Style(18, TextAnchor.UpperLeft), new Color(1, 1, 1, 0.7f));

            // Wave info (top centre)
            var waves = WaveManager.Instance;
            if (waves != null && waves.Wave > 0)
            {
                string waveText = "WAVE " + waves.Wave + " / " + waves.TotalWaves;
                UiDraw.Text(new Rect(c.x - 200, 12, 400, 34), waveText, UiDraw.Style(26, TextAnchor.UpperCenter, true), white);
                string sub = waves.InIntermission
                    ? "Next wave in " + Mathf.CeilToInt(waves.IntermissionLeft)
                    : "Enemies left: " + waves.EnemiesRemaining;
                UiDraw.Text(new Rect(c.x - 200, 44, 400, 28), sub, UiDraw.Style(20, TextAnchor.UpperCenter),
                    new Color(1, 1, 1, 0.85f));
            }

            // Score + ammo (top right; leaves room for the pause button)
            float right = R - 100;
            UiDraw.Text(new Rect(right - 300, 12, 300, 30), "SCORE " + gm.Score,
                UiDraw.Style(24, TextAnchor.UpperRight, true), white);
            Color ammoColor = wm.Mag == 0 ? new Color(1f, 0.3f, 0.3f)
                : wm.Mag <= wm.CurrentData.MagSize / 4 ? new Color(1f, 0.8f, 0.3f) : white;
            UiDraw.Text(new Rect(right - 300, 44, 300, 44), wm.Mag + " / " + wm.Reserve,
                UiDraw.Style(36, TextAnchor.UpperRight, true), ammoColor);
            UiDraw.Text(new Rect(right - 300, 90, 300, 26), wm.CurrentData.Name,
                UiDraw.Style(20, TextAnchor.UpperRight), new Color(1, 1, 1, 0.8f));

            // Kill feed
            float fy = 122;
            for (int i = feed.Count - 1; i >= 0; i--)
            {
                if (Time.unscaledTime > feed[i].Value)
                {
                    feed.RemoveAt(i);
                    continue;
                }
            }
            foreach (var f in feed)
            {
                UiDraw.Text(new Rect(right - 300, fy, 300, 24), f.Key, UiDraw.Style(18, TextAnchor.UpperRight, true),
                    new Color(1f, 0.9f, 0.4f));
                fy += 24;
            }

            // Reload / empty prompt
            if (wm.IsReloading)
            {
                var r = new Rect(c.x - 80, c.y + 60, 160, 8);
                UiDraw.Rect(r, new Color(0, 0, 0, 0.5f));
                UiDraw.Rect(new Rect(r.x, r.y, r.width * wm.ReloadProgress, r.height), white);
                UiDraw.Text(new Rect(c.x - 100, c.y + 72, 200, 26), "RELOADING",
                    UiDraw.Style(18, TextAnchor.UpperCenter, true), white);
            }
            else if (wm.Mag == 0 && wm.Reserve == 0)
            {
                UiDraw.Text(new Rect(c.x - 150, c.y + 60, 300, 26), "NO AMMO - SWITCH WEAPON",
                    UiDraw.Style(18, TextAnchor.UpperCenter, true), new Color(1f, 0.3f, 0.3f));
            }

            // Banner
            if (Time.unscaledTime < bannerUntil && !string.IsNullOrEmpty(bannerTitle))
            {
                UiDraw.Text(new Rect(c.x - 400, 150, 800, 60), bannerTitle, UiDraw.Style(48, TextAnchor.MiddleCenter, true), white);
                UiDraw.Text(new Rect(c.x - 400, 205, 800, 34), bannerSub, UiDraw.Style(22, TextAnchor.MiddleCenter),
                    new Color(1, 1, 1, 0.85f));
            }
        }

        void DrawCrosshair(Vector2 c, WeaponManager wm, Camera cam)
        {
            float fov = cam.fieldOfView;
            float gap = 360f * Mathf.Tan(wm.CurrentSpread * Mathf.Deg2Rad) / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            gap = Mathf.Clamp(gap, 4f, 120f);
            float a = 1f - wm.AimBlend * 0.7f;
            Color col = wm.TargetOnEnemy ? new Color(1f, 0.25f, 0.25f, a) : new Color(1f, 1f, 1f, 0.9f * a);
            const float len = 12f, th = 2f;
            UiDraw.Rect(new Rect(c.x - gap - len, c.y - th / 2, len, th), col);
            UiDraw.Rect(new Rect(c.x + gap, c.y - th / 2, len, th), col);
            UiDraw.Rect(new Rect(c.x - th / 2, c.y - gap - len, th, len), col);
            UiDraw.Rect(new Rect(c.x - th / 2, c.y + gap, th, len), col);
            UiDraw.Rect(new Rect(c.x - 1.5f, c.y - 1.5f, 3, 3), new Color(col.r, col.g, col.b, 1f));
        }

        void DrawX(Vector2 c, float inner, float outer, Color col)
        {
            Matrix4x4 m = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, c * UiLayout.Scale);
            float len = outer - inner;
            UiDraw.Rect(new Rect(c.x - outer, c.y - 1.5f, len, 3), col);
            UiDraw.Rect(new Rect(c.x + inner, c.y - 1.5f, len, 3), col);
            UiDraw.Rect(new Rect(c.x - 1.5f, c.y - outer, 3, len), col);
            UiDraw.Rect(new Rect(c.x - 1.5f, c.y + inner, 3, len), col);
            GUI.matrix = m;
        }

        void DrawScope(float W, float H)
        {
            float x = (W - H) / 2f;
            GUI.DrawTexture(new Rect(x, 0, H, H), UiDraw.ScopeTex);
            UiDraw.Rect(new Rect(0, 0, x + 1, H), Color.black);
            UiDraw.Rect(new Rect(x + H - 1, 0, x + 2, H), Color.black);
        }

        void DrawMinimap(Rect r, PlayerController pc)
        {
            UiDraw.Rect(r, new Color(0f, 0f, 0f, 0.45f));
            Color border = new Color(1, 1, 1, 0.4f);
            UiDraw.Rect(new Rect(r.x, r.y, r.width, 2), border);
            UiDraw.Rect(new Rect(r.x, r.yMax - 2, r.width, 2), border);
            UiDraw.Rect(new Rect(r.x, r.y, 2, r.height), border);
            UiDraw.Rect(new Rect(r.xMax - 2, r.y, 2, r.height), border);

            Vector2 mc = r.center;
            const float range = 45f;
            float half = r.width * 0.5f - 6f;
            float scale = half / range;
            float yaw = pc.Yaw * Mathf.Deg2Rad;
            Vector3 fwd = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw));
            Vector3 right = new Vector3(Mathf.Cos(yaw), 0, -Mathf.Sin(yaw));
            Vector3 p = pc.transform.position;

            foreach (var pk in Pickup.All)
                if (pk != null) Blip(pk.transform.position, new Color(1f, 0.85f, 0.2f), 5f);
            foreach (var e in EnemyAI.All)
                if (e != null && !e.IsDead) Blip(e.transform.position, new Color(1f, 0.2f, 0.2f), 7f);

            // Player marker (points up = facing direction)
            UiDraw.Rect(new Rect(mc.x - 3, mc.y - 3, 6, 6), Color.white);
            UiDraw.Rect(new Rect(mc.x - 1, mc.y - 11, 2, 8), Color.white);

            void Blip(Vector3 world, Color col, float size)
            {
                Vector3 d = world - p;
                Vector2 m = new Vector2(Vector3.Dot(d, right), -Vector3.Dot(d, fwd)) * scale;
                m.x = Mathf.Clamp(m.x, -half, half);
                m.y = Mathf.Clamp(m.y, -half, half);
                UiDraw.Rect(new Rect(mc.x + m.x - size / 2, mc.y + m.y - size / 2, size, size), col);
            }
        }

        // ------------------------------------------------------------------ Menus

        Rect CenterRect(float y, float w, float h) => new Rect(UiLayout.Width / 2f - w / 2f, y, w, h);

        void Dim(float a) => UiDraw.Rect(new Rect(0, 0, UiLayout.Width, UiLayout.Height), new Color(0, 0, 0, a));

        void DrawMainMenu(GameManager gm)
        {
            Dim(0.55f);
            if (settingsOpen)
            {
                DrawSettings();
                return;
            }

            UiDraw.Text(CenterRect(90, 900, 80), "OUTPOST STRIKE", UiDraw.Style(68, TextAnchor.MiddleCenter, true), Color.white);
            UiDraw.Text(CenterRect(170, 900, 34), "Hold the outpost against " +
                (WaveManager.Instance != null ? WaveManager.Instance.TotalWaves : 5) + " enemy waves",
                UiDraw.Style(24, TextAnchor.MiddleCenter), new Color(1, 1, 1, 0.85f));

            if (GUI.Button(CenterRect(270, 320, 76), "START", buttonStyle)) gm.StartGame();
            if (GUI.Button(CenterRect(366, 320, 76), "SETTINGS", buttonStyle)) settingsOpen = true;

            UiDraw.Text(CenterRect(470, 600, 30), "Best score: " + gm.BestScore,
                UiDraw.Style(22, TextAnchor.MiddleCenter), new Color(1f, 0.9f, 0.4f));

            bool touch = MobileInput.Instance != null && MobileInput.Instance.ShowTouchControls;
            string help = touch
                ? "Left: move (push up to sprint)   Right: drag to aim   Buttons: fire, aim, reload, jump, crouch, swap"
                : "WASD move  Shift sprint  Mouse aim  LMB fire  RMB aim  R reload  Space jump  C crouch  Q swap  Esc pause";
            UiDraw.Text(CenterRect(560, 1200, 30), help, UiDraw.Style(18, TextAnchor.MiddleCenter), new Color(1, 1, 1, 0.75f));
        }

        void DrawPauseMenu(GameManager gm)
        {
            Dim(0.6f);
            if (settingsOpen)
            {
                DrawSettings();
                return;
            }

            UiDraw.Text(CenterRect(110, 600, 70), "PAUSED", UiDraw.Style(56, TextAnchor.MiddleCenter, true), Color.white);
            if (GUI.Button(CenterRect(220, 320, 70), "RESUME", buttonStyle)) gm.Resume();
            if (GUI.Button(CenterRect(305, 320, 70), "RESTART", buttonStyle)) gm.Restart(true);
            if (GUI.Button(CenterRect(390, 320, 70), "SETTINGS", buttonStyle)) settingsOpen = true;
            if (GUI.Button(CenterRect(475, 320, 70), "MAIN MENU", buttonStyle)) gm.Restart(false);
        }

        void DrawEndScreen(GameManager gm)
        {
            bool won = gm.State == GameState.Victory;
            Dim(won ? 0.5f : 0.65f);
            UiDraw.Text(CenterRect(110, 900, 80), won ? "OUTPOST HELD" : "YOU WERE ELIMINATED",
                UiDraw.Style(60, TextAnchor.MiddleCenter, true), won ? new Color(0.5f, 1f, 0.5f) : new Color(1f, 0.35f, 0.3f));

            var waves = WaveManager.Instance;
            int t = Mathf.FloorToInt(gm.PlayTime);
            string stats = "Score " + gm.Score + "    Kills " + gm.Kills + "    Wave " + (waves != null ? waves.Wave : 0) +
                           "    Time " + (t / 60) + ":" + (t % 60).ToString("00");
            UiDraw.Text(CenterRect(200, 1000, 40), stats, UiDraw.Style(28, TextAnchor.MiddleCenter), Color.white);
            if (gm.NewBest)
                UiDraw.Text(CenterRect(245, 600, 34), "NEW BEST SCORE!", UiDraw.Style(26, TextAnchor.MiddleCenter, true),
                    new Color(1f, 0.85f, 0.3f));

            if (GUI.Button(CenterRect(320, 320, 76), "PLAY AGAIN", buttonStyle)) gm.Restart(true);
            if (GUI.Button(CenterRect(410, 320, 76), "MAIN MENU", buttonStyle)) gm.Restart(false);
        }

        void DrawSettings()
        {
            UiDraw.Text(CenterRect(80, 600, 60), "SETTINGS", UiDraw.Style(48, TextAnchor.MiddleCenter, true), Color.white);
            var label = UiDraw.Style(24, TextAnchor.MiddleLeft, true);

            Rect row = CenterRect(170, 560, 40);
            UiDraw.Text(row, "Look sensitivity  " + Settings.Sensitivity.ToString("0.00"), label, Color.white);
            Settings.Sensitivity = GUI.HorizontalSlider(new Rect(row.x, row.y + 50, row.width, 40),
                Settings.Sensitivity, 0.2f, 3f, sliderStyle, thumbStyle);

            row.y += 120;
            UiDraw.Text(row, "Volume  " + Mathf.RoundToInt(Settings.Volume * 100) + "%", label, Color.white);
            Settings.Volume = GUI.HorizontalSlider(new Rect(row.x, row.y + 50, row.width, 40),
                Settings.Volume, 0f, 1f, sliderStyle, thumbStyle);
            Settings.Apply();

            row.y += 120;
            if (GUI.Button(new Rect(row.x, row.y, row.width, 60), "Invert Y: " + (Settings.InvertY ? "ON" : "OFF"), buttonStyle))
                Settings.InvertY = !Settings.InvertY;

            if (GUI.Button(CenterRect(row.y + 90, 320, 70), "BACK", buttonStyle))
            {
                Settings.Save();
                settingsOpen = false;
            }
        }
    }
}
