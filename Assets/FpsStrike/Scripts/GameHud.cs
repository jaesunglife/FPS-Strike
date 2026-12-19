using System.Collections.Generic;
using UnityEngine;

namespace FpsStrike
{
    /// <summary>HUD와 메뉴 화면 (IMGUI). 한글은 Black Han Sans 글꼴(OFL)로 그립니다.</summary>
    public partial class Game
    {
        Font font;
        Texture2D texWhite, texPanel, texAmber, texRed, texVig, texDim, texCard, texDot;
        GUIStyle stBig, stMid, stSmall, stBody, stBtn, stTitle;
        float uiScale = 1;
        readonly List<Vector2> dmgIndicators = new List<Vector2>(); // x: 각도, y: 남은 시간
        class FeedItem { public string text; public float t; }
        readonly List<FeedItem> feed = new List<FeedItem>();
        string bannerA = "", bannerB = ""; float bannerT;
        float hitT; bool hitHead, hitKill;
        float hpGhost = 100, hpPrev = 100, healT;   // 체력 막대: 방금 잃은 만큼 흰색으로 남았다가 줄어듦, 회복하면 초록 번쩍임

        static readonly Color Amber = new Color(1f, 0.7f, 0.25f), Amber2 = new Color(1f, 0.85f, 0.54f), Red = new Color(1f, 0.33f, 0.23f);

        void InitHud()
        {
            font = Resources.Load<Font>("FpsStrike/Fonts/BlackHanSans-Regular");
            texWhite = Gfx.Solid(Color.white);
            texPanel = Gfx.Solid(new Color(0.05f, 0.055f, 0.07f, 0.62f));
            texAmber = Gfx.Solid(Amber);
            texRed = Gfx.Solid(new Color(1f, 0.24f, 0.16f, 0.9f));
            texDim = Gfx.Solid(new Color(0, 0, 0, 0.72f));
            texCard = Gfx.Solid(new Color(0.055f, 0.06f, 0.07f, 0.94f));
            texVig = Gfx.Vignette();
            texDot = Gfx.Circle(16, Color.white, false);
        }

        void Feed(string s)
        {
            feed.Insert(0, new FeedItem { text = s, t = 4f });
            if (feed.Count > 5) feed.RemoveAt(feed.Count - 1);
        }

        void Banner(string a, string b) { bannerA = a; bannerB = b; bannerT = 2.4f; }

        void HitMarker(bool head, bool kill)
        {
            hitT = kill ? 0.26f : 0.14f; hitHead = head || kill; hitKill = kill;
            Sound.Play(head ? "head" : "hit", 0.7f);
        }

        void MakeStyles()
        {
            uiScale = Mathf.Max(0.6f, Screen.height / 720f);
            if (stBig != null && Mathf.Abs(stBig.fontSize - Mathf.RoundToInt(44 * uiScale)) < 1) return;
            GUIStyle S(int size, TextAnchor a, Color c)
            {
                var st = new GUIStyle(GUI.skin.label) { font = font, fontSize = Mathf.RoundToInt(size * uiScale), alignment = a, wordWrap = false, richText = true };
                st.normal.textColor = c; st.padding = new RectOffset(0, 0, 0, 0); st.margin = new RectOffset(0, 0, 0, 0);
                return st;
            }
            stTitle = S(56, TextAnchor.MiddleLeft, Color.white);
            stBig = S(44, TextAnchor.MiddleLeft, Color.white);
            stMid = S(22, TextAnchor.MiddleLeft, Color.white);
            stSmall = S(15, TextAnchor.MiddleLeft, new Color(1, 1, 1, 0.9f));
            stBody = S(15, TextAnchor.UpperLeft, new Color(0.93f, 0.92f, 0.88f));
            stBody.wordWrap = true;
            stBtn = new GUIStyle(GUI.skin.button) { font = font, fontSize = Mathf.RoundToInt(22 * uiScale) };
            stBtn.normal.background = texAmber; stBtn.hover.background = Gfx.Solid(Amber2); stBtn.active.background = Gfx.Solid(new Color(0.9f, 0.6f, 0.2f));
            stBtn.normal.textColor = stBtn.hover.textColor = stBtn.active.textColor = new Color(0.07f, 0.07f, 0.07f);
        }

        void Txt(Rect r, string s, GUIStyle st, TextAnchor? a = null, Color? c = null)
        {
            var old = st.alignment; var oc = st.normal.textColor;
            if (a.HasValue) st.alignment = a.Value;
            if (c.HasValue) st.normal.textColor = c.Value;
            // 그림자
            var sc = st.normal.textColor;
            if (s.IndexOf("<color", System.StringComparison.Ordinal) < 0)
            {
                st.normal.textColor = new Color(0, 0, 0, sc.a * 0.7f);
                GUI.Label(new Rect(r.x + 1.5f * uiScale, r.y + 1.5f * uiScale, r.width, r.height), s, st);
                st.normal.textColor = sc;
            }
            GUI.Label(r, s, st);
            st.alignment = old; st.normal.textColor = oc;
        }

        void Fill(Rect r, Texture2D t) => GUI.DrawTexture(r, t);
        void FillC(Rect r, Color c) { var o = GUI.color; GUI.color = c; GUI.DrawTexture(r, texWhite); GUI.color = o; }

        void OnGUI()
        {
            MakeStyles();
            float u = uiScale, W = Screen.width, H = Screen.height;
            GUI.depth = 0;

            if (state == St.Play || state == St.Pause || (state == St.Over && overT < 1f)) DrawHud(u, W, H);

            if (state == St.Menu) DrawMenu(u, W, H);
            else if (state == St.Pause) DrawPause(u, W, H);
            else if (state == St.Over && overT > 0.9f) DrawOver(u, W, H);
        }

        void DrawHud(float u, float W, float H)
        {
            float hdt = state == St.Play ? Time.unscaledDeltaTime : 0;
            // 피격 붉은 테두리
            float vig = Mathf.Max(hurtT * 2, hp < 35 ? 0.35f + Mathf.Sin(gameTime * 4) * 0.15f : 0);
            if (vig > 0) { var o = GUI.color; GUI.color = new Color(1, 1, 1, Mathf.Clamp01(vig)); GUI.DrawTexture(new Rect(0, 0, W, H), texVig); GUI.color = o; }

            // 왼쪽 위: 웨이브
            var r = new Rect(16 * u, 14 * u, 190 * u, 78 * u);
            Fill(r, texPanel); FillC(new Rect(r.x, r.y, 3 * u, r.height), Amber);
            Txt(new Rect(r.x + 14 * u, r.y + 4 * u, r.width, 20 * u), "STAGE " + (stage + 1) + "  " + StageNames[stage], stSmall, null, Amber2);
            Txt(new Rect(r.x + 14 * u, r.y + 24 * u, r.width, 28 * u), "WAVE " + Mathf.Max(1, wave) + " <size=" + Mathf.RoundToInt(15 * u) + "><color=#ffffffaa>(" + Mathf.Max(1, StageWave) + "/" + WAVES_PER_STAGE + ")</color></size>", stMid, null, Amber);
            Txt(new Rect(r.x + 14 * u, r.y + 52 * u, r.width, 20 * u), "남은 적 " + (toSpawn + AliveCount(null)), stSmall);

            DrawRadar(new Rect(16 * u, 102 * u, 150 * u, 150 * u));

            // 오른쪽 위: 점수와 처치 기록
            Txt(new Rect(W - 316 * u, 12 * u, 300 * u, 34 * u), score.ToString("N0"), stMid, TextAnchor.MiddleRight);
            Txt(new Rect(W - 316 * u, 44 * u, 300 * u, 18 * u), "최고 " + hi.ToString("N0"), stSmall, TextAnchor.MiddleRight, new Color(1, 1, 1, 0.7f));
            for (int i = 0; i < feed.Count; i++)
            {
                var f = feed[i]; f.t -= hdt;
                var fr = new Rect(W - 316 * u, (70 + i * 28) * u, 300 * u, 24 * u);
                var o = GUI.color; GUI.color = new Color(1, 1, 1, Mathf.Clamp01(f.t));
                float tw = stSmall.CalcSize(new GUIContent(f.text)).x + 20 * u;
                FillC(new Rect(fr.xMax - tw, fr.y, tw, fr.height), new Color(0, 0, 0, 0.5f));
                FillC(new Rect(fr.xMax - 3 * u, fr.y, 3 * u, fr.height), Red);
                Txt(new Rect(fr.x, fr.y, fr.width - 10 * u, fr.height), f.text, stSmall, TextAnchor.MiddleRight);
                GUI.color = o;
            }
            feed.RemoveAll(f => f.t <= 0);

            // 왼쪽 아래: 체력 (숫자, 색이 바뀌는 막대, 방금 잃은 체력 흔적)
            if (hp > hpPrev + 0.5f) healT = 0.6f;
            hpPrev = hp;
            if (hpGhost < hp) hpGhost = hp; else hpGhost = Mathf.MoveTowards(hpGhost, hp, hdt * (hurtT > 0 ? 8 : 40));
            healT = Mathf.Max(0, healT - hdt);
            float hpK = Mathf.Clamp01(hp / 100f);
            Color hpCol = hpK > 0.6f ? new Color(0.36f, 0.86f, 0.42f) : hpK > 0.3f ? new Color(1f, 0.78f, 0.25f) : Red;
            bool danger = hp < 35;
            r = new Rect(16 * u, H - 112 * u, 300 * u, 96 * u);
            Fill(r, texPanel); FillC(new Rect(r.x, r.y, 3 * u, r.height), danger ? Red : hpCol);
            // 십자 아이콘
            float ix = r.x + 16 * u, iy = r.y + 12 * u, isz = 26 * u, ith = 9 * u;
            FillC(new Rect(ix + (isz - ith) / 2, iy, ith, isz), hpCol); FillC(new Rect(ix, iy + (isz - ith) / 2, isz, ith), hpCol);
            Txt(new Rect(ix + 36 * u, r.y + 4 * u, 200 * u, 44 * u), Mathf.CeilToInt(hp) + " <size=" + Mathf.RoundToInt(18 * u) + "><color=#ffffff88>/ 100</color></size>", stBig, null, danger ? Red : Color.white);
            Txt(new Rect(r.x + 14 * u, r.y + 6 * u, r.width - 28 * u, 20 * u), danger && Mathf.Sin(gameTime * 8) > 0 ? "위험" : "체력", stSmall, TextAnchor.MiddleRight, danger ? Red : new Color(1, 1, 1, 0.6f));
            var bar = new Rect(r.x + 14 * u, r.y + 54 * u, 272 * u, 14 * u);
            FillC(bar, new Color(1, 1, 1, 0.12f));
            FillC(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(hpGhost / 100f), bar.height), new Color(1, 1, 1, 0.55f));
            FillC(new Rect(bar.x, bar.y, bar.width * hpK, bar.height), healT > 0 ? Color.Lerp(hpCol, Color.white, healT) : hpCol);
            for (int k = 1; k < 4; k++) FillC(new Rect(bar.x + bar.width * k / 4f - u, bar.y, 2 * u, bar.height), new Color(0, 0, 0, 0.45f));   // 25 단위 눈금
            Txt(new Rect(r.x + 14 * u, r.y + 72 * u, 250 * u, 18 * u), "수류탄 " + (nades > 0 ? nades + "개" : "없음"), stSmall, null, Amber2);

            // 오른쪽 아래: 무기와 탄약
            var w = weapons[cur];
            r = new Rect(W - 236 * u, H - 124 * u, 220 * u, 108 * u);
            Fill(r, texPanel); FillC(new Rect(r.x, r.y, 3 * u, r.height), Amber);
            Txt(new Rect(r.x, r.y + 4 * u, r.width - 12 * u, 20 * u), w.name, stSmall, TextAnchor.MiddleRight, Amber2);
            string res = resAmmo[cur] < 0 ? "무한" : resAmmo[cur].ToString();
            bool low = magAmmo[cur] <= Mathf.CeilToInt(w.mag * 0.25f);
            Txt(new Rect(r.x, r.y + 24 * u, r.width - 12 * u, 46 * u), magAmmo[cur] + " <size=" + Mathf.RoundToInt(22 * u) + "><color=#ffffff99>/ " + res + "</color></size>", stBig, TextAnchor.MiddleRight, low ? Red : Color.white);
            string rel = reloadT > 0 ? "재장전 중" : magAmmo[cur] == 0 ? (resAmmo[cur] != 0 ? "R 재장전" : "탄약 없음") : "";
            Txt(new Rect(r.x, r.y + 70 * u, r.width - 12 * u, 16 * u), rel, stSmall, TextAnchor.MiddleRight, Red);
            string[] slot = { "1 소총", "2 권총", "3 산탄" };
            for (int i = 0; i < 3; i++)
            {
                var sr = new Rect(r.x + 12 * u + i * 68 * u, r.y + 86 * u, 62 * u, 18 * u);
                FillC(sr, i == cur ? Amber : new Color(0, 0, 0, 0.45f));
                Txt(sr, slot[i], stSmall, TextAnchor.MiddleCenter, i == cur ? new Color(0.07f, 0.07f, 0.07f) : new Color(1, 1, 1, 0.55f));
            }

            // 조준선
            float cx = W / 2, cy = H / 2;
            if (ads < 0.6f)
            {
                float gap = 4 + CurrentSpread * H / (2 * Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad / 2));
                float L = 10 * u, T = 2 * u;
                var col = new Color(1, 1, 1, 0.95f);
                FillC(new Rect(cx - gap - L, cy - T / 2, L, T), col); FillC(new Rect(cx + gap, cy - T / 2, L, T), col);
                FillC(new Rect(cx - T / 2, cy - gap - L, T, L), col); FillC(new Rect(cx - T / 2, cy + gap, T, L), col);
            }
            FillC(new Rect(cx - 1.5f * u, cy - 1.5f * u, 3 * u, 3 * u), Color.white);

            // 명중 표시
            if (hitT > 0)
            {
                hitT -= hdt;
                var m = GUI.matrix; var c = hitHead ? Red : Color.white; float s = hitKill ? 1.4f : 1f;
                for (int k = 0; k < 2; k++)
                {
                    GUIUtility.RotateAroundPivot(k == 0 ? 45 : -45, new Vector2(cx, cy));
                    FillC(new Rect(cx - 15 * u * s, cy - 1 * u, 9 * u * s, 2 * u), c);
                    FillC(new Rect(cx + 6 * u * s, cy - 1 * u, 9 * u * s, 2 * u), c);
                    GUI.matrix = m;
                }
            }

            // 피격 방향
            for (int i = dmgIndicators.Count - 1; i >= 0; i--)
            {
                var d = dmgIndicators[i]; d.y -= hdt; dmgIndicators[i] = d;
                if (d.y <= 0) { dmgIndicators.RemoveAt(i); continue; }
                var m = GUI.matrix;
                GUIUtility.RotateAroundPivot(d.x * Mathf.Rad2Deg, new Vector2(cx, cy));
                FillC(new Rect(cx - 50 * u, cy - 170 * u, 100 * u, 6 * u), new Color(1f, 0.24f, 0.16f, Mathf.Clamp01(d.y)));
                FillC(new Rect(cx - 30 * u, cy - 176 * u, 60 * u, 6 * u), new Color(1f, 0.24f, 0.16f, Mathf.Clamp01(d.y) * 0.7f));
                GUI.matrix = m;
            }

            DrawDamageNumbers(u, hdt);

            // 적 수류탄 경고: 가까이 떨어지면 방향과 함께 표시
            foreach (var n in grenades)
            {
                if (!n.enemy) continue;
                var land = n.ring != null ? n.ring.transform.position : n.p;
                float dd = Vector2.Distance(new Vector2(land.x, land.z), new Vector2(px, pz));
                if (dd > 9) continue;
                float ang = Mathf.Atan2(land.x - px, land.z - pz) - yaw;
                var m = GUI.matrix;
                GUIUtility.RotateAroundPivot(ang * Mathf.Rad2Deg, new Vector2(cx, cy));
                float blink = 0.6f + 0.4f * Mathf.Sin(gameTime * 18);
                Txt(new Rect(cx - 60 * u, cy - 120 * u, 120 * u, 26 * u), "수류탄!", stMid, TextAnchor.MiddleCenter, new Color(1f, 0.3f, 0.2f, blink));
                GUI.matrix = m;
            }

            // 웨이브 알림
            if (bannerT > 0)
            {
                bannerT -= hdt;
                float a = Mathf.Clamp01(bannerT / 0.4f);
                Txt(new Rect(0, H * 0.26f, W, 70 * u), bannerA, stTitle, TextAnchor.MiddleCenter, new Color(Amber.r, Amber.g, Amber.b, a));
                Txt(new Rect(0, H * 0.26f + 70 * u, W, 28 * u), bannerB, stMid, TextAnchor.MiddleCenter, new Color(1, 1, 1, a));
            }
        }

        void DrawRadar(Rect r)
        {
            FillC(r, new Color(0.04f, 0.05f, 0.06f, 0.55f));
            float R = r.width / 2, S = R / 40f, cx = r.center.x, cy = r.center.y;
            float c = Mathf.Cos(yaw), s = Mathf.Sin(yaw);
            Vector2 Map(float x, float z)
            {
                float dx = x - px, dz = z - pz;
                float rx = dx * c - dz * s, rf = dx * s + dz * c;   // 오른쪽, 앞
                return new Vector2(cx + rx * S, cy - rf * S);
            }
            bool Inside(Vector2 p, float m) => p.x > r.x + m && p.x < r.xMax - m && p.y > r.y + m && p.y < r.yMax - m;
            // 엄폐물: 앞 방향이 위로 오도록 회전해서 그립니다
            var mat = GUI.matrix;
            GUIUtility.RotateAroundPivot(-yaw * Mathf.Rad2Deg, new Vector2(cx, cy));
            foreach (var b in boxes)
            {
                float mx = (b.x0 + b.x1) / 2, mz = (b.z0 + b.z1) / 2;
                if (Mathf.Abs(mx - px) + Mathf.Abs(mz - pz) > 52) continue;
                var p0 = new Vector2(cx + (b.x0 - px) * S, cy - (b.z1 - pz) * S);
                var rr = new Rect(p0.x, p0.y, (b.x1 - b.x0) * S, (b.z1 - b.z0) * S);
                // 회전 전 기준으로 레이더 원 밖이면 생략
                if (Vector2.Distance(rr.center, new Vector2(cx, cy)) > R - 4) continue;
                FillC(rr, new Color(1f, 0.86f, 0.67f, 0.22f));
            }
            GUI.matrix = mat;
            foreach (var p in pickups)
            {
                var q = Map(p.x, p.z); if (!Inside(q, 3)) continue;
                FillC(new Rect(q.x - 2, q.y - 2, 4, 4), p.type == PickType.Health ? Red : p.type == PickType.Ammo ? Amber : new Color(0.56f, 1f, 0.38f));
            }
            foreach (var e in enemies)
            {
                if (!e.alive) continue;
                var q = Map(e.x, e.z); if (!Inside(q, 3)) continue;
                float sz = e.type == "heavy" ? 8 : 6;
                var o = GUI.color; GUI.color = e.type == "sniper" ? new Color(1f, 0.16f, 0.16f) : new Color(1f, 0.48f, 0.25f);
                GUI.DrawTexture(new Rect(q.x - sz / 2, q.y - sz / 2, sz, sz), texDot); GUI.color = o;
            }
            // 나
            var o2 = GUI.color; GUI.color = Amber;
            GUI.DrawTexture(new Rect(cx - 4, cy - 4, 8, 8), texDot); GUI.color = o2;
            FillC(new Rect(cx - 1, cy - 12, 2, 8), Amber);
            FillC(new Rect(r.x, r.y, r.width, 1), new Color(1f, 0.7f, 0.25f, 0.5f)); FillC(new Rect(r.x, r.yMax - 1, r.width, 1), new Color(1f, 0.7f, 0.25f, 0.5f));
            FillC(new Rect(r.x, r.y, 1, r.height), new Color(1f, 0.7f, 0.25f, 0.5f)); FillC(new Rect(r.xMax - 1, r.y, 1, r.height), new Color(1f, 0.7f, 0.25f, 0.5f));
        }

        Rect Card(float u, float W, float H, float w, float h)
        {
            Fill(new Rect(0, 0, W, H), texDim);
            var r = new Rect((W - w * u) / 2, (H - h * u) / 2, w * u, h * u);
            Fill(r, texCard);
            FillC(new Rect(r.x, r.y, 60 * u, 4 * u), Amber);
            return r;
        }

        void DrawMenu(float u, float W, float H)
        {
            var r = Card(u, W, H, 580, 520);
            float x = r.x + 30 * u, y = r.y + 26 * u, cw = r.width - 60 * u;
            Txt(new Rect(x, y, cw, 60 * u), "FPS <color=#ffb23f>STRIKE</color>", stTitle); y += 64 * u;
            // 시작 스테이지 고르기 (숫자키 1 2 3)
            float bw = (cw - 20 * u) / 3f;
            for (int i = 0; i < StageNames.Length; i++)
            {
                var br = new Rect(x + i * (bw + 10 * u), y, bw, 40 * u);
                bool sel = i == menuStage;
                FillC(br, sel ? new Color(1f, 0.7f, 0.25f, 0.9f) : new Color(1, 1, 1, 0.08f));
                Txt(br, (i + 1) + "  " + StageNames[i], stSmall, TextAnchor.MiddleCenter, sel ? Color.black : Color.white);
                if (GUI.Button(br, GUIContent.none, GUIStyle.none) && menuReady) SelectMenuStage(i);
            }
            y += 50 * u;
            GUI.Label(new Rect(x, y, cw, 70 * u), stageDesc[menuStage] + " 스테이지마다 웨이브 3개를 버티면 다음 작전지로 이동한다.", stBody); y += 78 * u;
            string[] keys = {
                "<color=#ffd98a>WASD</color>  이동    <color=#ffd98a>Shift</color>  달리기    <color=#ffd98a>Space</color>  점프    <color=#ffd98a>C</color>  앉기",
                "<color=#ffd98a>마우스</color>  조준    <color=#ffd98a>왼쪽 클릭</color>  사격    <color=#ffd98a>오른쪽 클릭</color>  정조준",
                "<color=#ffd98a>R</color>  재장전    <color=#ffd98a>1 2 3 / 휠 / Q</color>  무기 교체    <color=#ffd98a>G</color>  수류탄",
                "<color=#ffd98a>Esc</color>  일시정지    게임패드도 됩니다 (RT 사격, LT 조준, A 점프)" };
            foreach (var k in keys) { Txt(new Rect(x, y, cw, 22 * u), k, stSmall); y += 24 * u; }
            y += 10 * u;
            Txt(new Rect(x, y, 60 * u, 22 * u), "감도", stSmall);
            float ns = GUI.HorizontalSlider(new Rect(x + 60 * u, y + 6 * u, cw - 130 * u, 20 * u), sens, 0.3f, 2.5f);
            if (Mathf.Abs(ns - sens) > 0.001f) { sens = ns; PlayerPrefs.SetFloat("fpsStrikeSens", sens); }
            Txt(new Rect(x + cw - 60 * u, y, 60 * u, 22 * u), sens.ToString("0.00"), stSmall, TextAnchor.MiddleRight);
            y += 40 * u;
            if (GUI.Button(new Rect(x, y, 150 * u, 50 * u), "출격", stBtn) && menuReady) StartGame();
            if (hi > 0) Txt(new Rect(x + 170 * u, y, 200 * u, 50 * u), "최고 " + hi.ToString("N0"), stSmall, null, new Color(1, 1, 1, 0.7f));
            Txt(new Rect(x + 170 * u, y + 26 * u, cw - 170 * u, 24 * u), "Enter 키로도 시작", stSmall, TextAnchor.MiddleRight, new Color(1, 1, 1, 0.4f));
        }

        void DrawPause(float u, float W, float H)
        {
            var r = Card(u, W, H, 420, 200);
            Txt(new Rect(r.x, r.y + 30 * u, r.width, 56 * u), "일시정지", stBig, TextAnchor.MiddleCenter);
            Txt(new Rect(r.x, r.y + 96 * u, r.width, 24 * u), "화면을 클릭하면 계속합니다", stSmall, TextAnchor.MiddleCenter);
            Txt(new Rect(r.x, r.y + 130 * u, r.width, 24 * u), "감도 " + sens.ToString("0.00") + "  (메뉴에서 바꿀 수 있어요)", stSmall, TextAnchor.MiddleCenter, new Color(1, 1, 1, 0.5f));
        }

        void DrawOver(float u, float W, float H)
        {
            var r = Card(u, W, H, 480, 432);
            float x = r.x + 30 * u, y = r.y + 26 * u, cw = r.width - 60 * u;
            Txt(new Rect(x, y, cw, 56 * u), "작전 <color=#ffb23f>실패</color>", stBig); y += 70 * u;
            int acc = shots > 0 ? Mathf.RoundToInt(hits * 100f / shots) : 0;
            string[,] rows = { { "작전지", "STAGE " + (stage + 1) + " " + StageNames[stage] }, { "도달 웨이브", wave.ToString() }, { "점수", score.ToString("N0") }, { "처치", kills.ToString() }, { "헤드샷", heads.ToString() }, { "명중률", acc + "%" }, { "최고 기록", hi.ToString("N0") } };
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                Txt(new Rect(x, y, cw, 28 * u), rows[i, 0], stMid);
                Txt(new Rect(x, y, cw, 28 * u), rows[i, 1], stMid, TextAnchor.MiddleRight, Amber);
                y += 32 * u;
            }
            y += 14 * u;
            if (GUI.Button(new Rect(x, y, 180 * u, 50 * u), "다시 출격", stBtn) && overT > 1.5f) StartGame();
            if (GUI.Button(new Rect(x + 196 * u, y, 120 * u, 50 * u), "메뉴", stBtn) && overT > 1.5f) { ClearWorld(); state = St.Menu; menuTime = 0; }
        }
    }
}
