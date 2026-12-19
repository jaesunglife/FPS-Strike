using System.IO;
using UnityEngine;

namespace FpsStrike
{
    /// <summary>
    /// 자동 플레이 점검 모드. 실행 인자에 -autotest 가 있을 때만 켜집니다 (평소 플레이에는 영향 없음).
    ///   FpsStrike.app --args -autotest [-autotestOut 폴더] [-autotestTime 초]
    /// 메뉴를 건너뛰고 바로 시작, 무적, 창이 뒤에 있어도 계속 진행, 보이는 적을 자동 조준·사격합니다.
    /// 10/30/60초에 스크린샷을 남기고, 5초마다 적 상태(위치, 끼임 시간, 엄폐 단계)를 로그에 적은 뒤 종료합니다.
    /// </summary>
    public partial class Game
    {
        static readonly bool autoTest = HasArg("-autotest");
        float atTime, atLogT;
        int atShot;
        static readonly float[] AtShots = { 10f, 30f, 60f };

        static bool HasArg(string a)
        {
            foreach (var s in System.Environment.GetCommandLineArgs()) if (s == a) return true;
            return false;
        }

        static string ArgValue(string a, string def)
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == a) return args[i + 1];
            return def;
        }

        System.Collections.IEnumerator AtCapture(string file)
        {
            yield return new WaitForEndOfFrame();
            var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(file, tex.EncodeToPNG());
            Destroy(tex);
            Debug.Log("[AutoTest] screenshot " + file);
        }

        // ---------- 연출 스크린샷: 가까운 적 3명(한 명은 웅크림)과 무기별 정조준 ----------
        bool atDeathShot;
        float atCoverCrouchT, atAimT; Enemy atAimE; string atAimName; float atAimY;
        readonly System.Collections.Generic.HashSet<string> atTaken = new System.Collections.Generic.HashSet<string>();
        float atCrouchWalkT;

        /// <summary>처음 한 번: 그 적을 0.5초 바라본 뒤 스크린샷.</summary>
        void AtAimShot(Enemy e, string name, float y)
        {
            if (atAimE != null || atTaken.Contains(name)) return;
            atTaken.Add(name); atAimE = e; atAimName = name; atAimY = y; atAimT = 0;
        }
        int scStep = -1; float scT, scYaw; readonly System.Collections.Generic.List<Enemy> scEnemies = new System.Collections.Generic.List<Enemy>();
        readonly System.Collections.Generic.List<Vector2> scPos = new System.Collections.Generic.List<Vector2>();
        static readonly string[] ScWeapon = { "rifle", "pistol", "shotgun" };

        void Shot(string name)
        {
            string dir = ArgValue("-autotestOut", Path.Combine(Application.temporaryCachePath, "autotest"));
            Directory.CreateDirectory(dir);
            StartCoroutine(AtCapture(Path.Combine(dir, name + ".png")));
        }

        /// <summary>처음 몇 초 동안 연출 장면을 찍습니다. 진행 중이면 true.</summary>
        bool Showcase()
        {
            if (scStep >= 99) return false;
            scT += dt;
            Controls.Fire = false;
            if (scStep == -1)
            {
                if (scT < 0.8f) return true;
                // 9m 앞까지 발목 높이와 가슴 높이가 모두 트인 방향을 고릅니다.
                scYaw = yaw;
                for (int k = 0; k < 32; k++)
                {
                    float a = yaw + k * Mathf.PI / 16f, sx = Mathf.Sin(a), cz = Mathf.Cos(a), rx = cz, rz = -sx;
                    bool ok = true;
                    foreach (float side in new[] { -2.2f, 0f, 2.2f })
                        foreach (float h in new[] { 0.25f, 1.4f })
                        {
                            var from = new Vector3(px + rx * side * 0.3f, h, pz + rz * side * 0.3f);
                            var to = new Vector3(px + sx * 9.5f + rx * side, h, pz + cz * 9.5f + rz * side);
                            if (!ClearLine(from, to)) ok = false;
                        }
                    if (ok) { scYaw = a; break; }
                }
                yaw = scYaw; pitch = -0.03f;
                float fx = Mathf.Sin(scYaw), fz = Mathf.Cos(scYaw), qx = fz, qz = -fx;
                interT = 30f; // 연출 중에는 웨이브 시작을 미룹니다
                scEnemies.Add(MakeEnemy("assault", px + fx * 6.5f, pz + fz * 6.5f));
                scEnemies.Add(MakeEnemy("heavy", px + fx * 8.5f - qx * 2.2f, pz + fz * 8.5f - qz * 2.2f));
                scEnemies.Add(MakeEnemy("sniper", px + fx * 5f + qx * 2.0f, pz + fz * 5f + qz * 2.0f));
                foreach (var e in scEnemies) scPos.Add(new Vector2(e.x, e.z));
                Debug.Log("[AutoTest] showcase yaw=" + (scYaw * Mathf.Rad2Deg).ToString("0"));
                scStep = 0; scT = 0;
                return true;
            }
            // 연출 적은 제자리에 붙잡아 두고, 세 번째 적은 웅크리게 합니다.
            for (int i = 0; i < scEnemies.Count; i++)
            {
                var e = scEnemies[i];
                if (!e.alive) continue;
                e.cd = Mathf.Max(e.cd, 1f);
                e.x = scPos[i].x; e.z = scPos[i].y;
                e.yaw = Mathf.Atan2(px - e.x, pz - e.z);
                if (i == 2) { e.crouchK = 1f; e.yaw += Mathf.PI * 0.5f; } // 옆모습으로 웅크린 자세 확인
            }
            yaw = scYaw;
            int ph = (scStep - 2) % 3, wi = (scStep - 2) / 3;   // 무기마다: 0 꺼내기, 1 기본 화면, 2 정조준
            Controls.Ads = scStep >= 2 && ph == 2;
            switch (scStep)
            {
                case 0: if (scT > 0.15f) { scStep = 1; scT = 0; } break;
                case 1: if (scT > 0.5f) { Shot("close-enemies"); scStep = 2; scT = 0; } break;
                // 소총 재장전 중, 달리는 중 1인칭 화면
                case 50: if (scT > 0.5f) { magAmmo[0] = 5; StartReload(); scStep = 51; scT = 0; } break;
                case 51: if (scT > 0.45f) { Shot("reload"); scStep = 52; scT = 0; } break;
                case 52: if (reloadT <= 0 && scT > 0.3f) { scStep = 53; scT = 0; } break;
                case 53:
                    Controls.Ads = false; Controls.Sprint = true; Controls.Move = new Vector2(0, 1);
                    if (scT > 0.7f) { Shot("run"); Controls.Sprint = false; Controls.Move = Vector2.zero; scStep = 54; scT = 0; }
                    break;
                // 보급품 세 종류를 2.5m 앞에 떨어뜨려 내려다봄
                case 54:
                    if (scT > 0.3f)
                    {
                        float fx = Mathf.Sin(scYaw), fz = Mathf.Cos(scYaw), qx = fz, qz = -fx;
                        DropPickup(px + fx * 2.6f - qx * 0.9f, pz + fz * 2.6f - qz * 0.9f, PickType.Health);
                        DropPickup(px + fx * 2.6f, pz + fz * 2.6f, PickType.Ammo);
                        DropPickup(px + fx * 2.6f + qx * 0.9f, pz + fz * 2.6f + qz * 0.9f, PickType.Nade);
                        scStep = 55; scT = 0;
                    }
                    break;
                case 55:
                    if (scT > 0.8f) { Shot("pickups"); interT = 2.5f; scStep = 99; Debug.Log("[AutoTest] showcase done"); return false; }
                    break;
                default:
                    if (wi >= 3) { Controls.Ads = false; SelectWeapon(0, true); scStep = 50; scT = 0; break; }
                    if (ph == 0) { if (scT > 0.05f) { if (cur != wi) SelectWeapon(wi, true); scStep++; scT = 0; } }
                    else if (ph == 1) { if (scT > 0.8f) { Shot("hip-" + ScWeapon[wi]); scStep++; scT = 0; } }
                    else if (scT > 1.1f) { Shot("ads-" + ScWeapon[wi]); scStep++; scT = 0; }
                    break;
            }
            // 가운데 적의 가슴을 겨눕니다 (보급품 장면은 아래를 봄).
            if (scStep >= 54) { Controls.Fire = false; pitch = -0.42f; }
            else if (scEnemies.Count > 0)
            {
                var c = scEnemies[0];
                float dx = c.x - px, dz = c.z - pz, d = Mathf.Sqrt(dx * dx + dz * dz);
                pitch = Mathf.Atan2(1.25f * c.s - (py + eye), d);
            }
            return true;
        }

        /// <summary>Controls.Read() 직후에 불립니다. 입력을 덮어써서 자동으로 플레이합니다.</summary>
        void AutoTestTick()
        {
            if (!autoTest) return;
            Application.runInBackground = true;
            god = true;
            if (state == St.Menu) { if (menuReady) StartGame(); return; }
            if (state == St.Pause) { ResumeGame(); return; }
            if (state != St.Play) return;

            atTime += dt;
            Controls.Look = Controls.PadLook = Vector2.zero;
            Controls.Pause = false;

            if (Showcase()) return;
            // 탄약이 떨어져 점검이 멈추지 않게 예비 탄약을 채웁니다
            for (int i = 0; i < weapons.Length; i++) if (weapons[i].res > 0 && resAmmo[i] < weapons[i].mag) resAmmo[i] = weapons[i].res;

            // 처음 쓰러지는 적 (사망 애니메이션 확인용)
            if (!atDeathShot)
                foreach (var e in enemies)
                    if (!e.alive && e.deathT > 0.6f) { atDeathShot = true; Shot("enemy-dying"); break; }
            // 사망 종류별로 한 장씩 (쓰러지는 도중)
            foreach (var e in enemies)
                if (!e.alive && e.dieType >= 0 && e.deathT > 0.4f && e.deathT < 1.2f && !atTaken.Contains("die-" + e.dieType)
                    && ClearLine(new Vector3(px, py + eye, pz), new Vector3(e.x, 0.6f, e.z)))
                { atTaken.Add("die-" + e.dieType); Shot("enemy-die" + e.dieType); Debug.Log("[AutoTest] death type " + e.dieType); }

            // 엄폐물 뒤에서 웅크린 적, 웅크려 걷는 적, 걷는 적 (처음 한 번씩: 그쪽을 0.5초 바라본 뒤 찍음)
            var eyeQ = new Vector3(px, py + eye, pz);
            foreach (var e in enemies)
            {
                if (!e.alive) continue;
                float d2 = (e.x - px) * (e.x - px) + (e.z - pz) * (e.z - pz);
                if (e.hasCover && e.crouchK > 0.95f && Vector2.Distance(new Vector2(e.x, e.z), e.cover) < 0.7f)
                {
                    atCoverCrouchT += dt;
                    if (d2 < 35 * 35) AtAimShot(e, "enemy-cover", 0.8f);
                }
                if (e.crouchMoving)
                {
                    atCrouchWalkT += dt;
                    if (d2 < 20 * 20 && ClearLine(eyeQ, new Vector3(e.x, 0.8f, e.z))) AtAimShot(e, "enemy-crouchwalk", 0.9f);
                }
                if (atTime > 12 && d2 > 6 * 6 && d2 < 22 * 22 && !e.crouchMoving && e.crouchK < 0.1f && ClearLine(eyeQ, new Vector3(e.x, 1.0f, e.z)))
                    AtAimShot(e, "enemy-walking", 1.1f);
            }
            if (atAimE != null)
            {
                atAimT += dt;
                float dx = atAimE.x - px, dz = atAimE.z - pz;
                yaw = Mathf.Atan2(dx, dz); pitch = Mathf.Atan2(atAimY - (py + eye), Mathf.Sqrt(dx * dx + dz * dz));
                Controls.Fire = false;
                if (atAimT > 0.5f)
                {
                    Shot(atAimName);
                    Debug.Log($"[AutoTest] {atAimName} shot: dist={Mathf.Sqrt(dx * dx + dz * dz):0.0} los={atAimE.los} crouch={atAimE.crouchK:0.0} crouchMove={atAimE.crouchMoving}");
                    atAimE = null;
                }
                return;
            }

            // 가장 가까운, 보이는 적을 조준합니다.
            Enemy best = null; float bd = 1e9f;
            var eyeP = new Vector3(px, py + eye, pz);
            foreach (var e in enemies)
            {
                if (!e.alive) continue;
                float d = (e.x - px) * (e.x - px) + (e.z - pz) * (e.z - pz);
                if (d < bd && ClearLine(eyeP, new Vector3(e.x, 1.2f * e.s, e.z))) { bd = d; best = e; }
            }
            if (best != null)
            {
                float dx = best.x - px, dz = best.z - pz, dist = Mathf.Sqrt(dx * dx + dz * dz);
                float ty = Mathf.Atan2(dx, dz), tp = Mathf.Atan2(1.2f * best.s - (py + eye), dist);
                yaw = Mathf.LerpAngle(yaw * Mathf.Rad2Deg, ty * Mathf.Rad2Deg, dt * 6f) * Mathf.Deg2Rad;
                pitch = Mathf.Lerp(pitch, tp, dt * 6f);
                Controls.Fire = Mathf.Abs(Mathf.DeltaAngle(yaw * Mathf.Rad2Deg, ty * Mathf.Rad2Deg)) < 4f;
            }
            else
            {
                // 아무도 안 보이면 천천히 둘러보며 가끔 벽에 쏩니다 (탄흔 확인용).
                yaw += dt * 0.5f; pitch = Mathf.Lerp(pitch, -0.05f, dt * 2f);
                Controls.Fire = Mathf.Repeat(atTime, 4f) < 0.4f;
            }

            atLogT -= dt;
            if (atLogT <= 0)
            {
                atLogT = 5f;
                var sb = new System.Text.StringBuilder();
                sb.AppendFormat("[AutoTest] t={0:0} wave={1} kills={2} score={3} hp={4:0} shots={5} hits={6} coverCrouch={7:0.0}s coverGiveUps={8} crouchWalk={9:0.0}s enemies:", atTime, wave, kills, score, hp, shots, hits, atCoverCrouchT, coverGiveUps, atCrouchWalkT);
                foreach (var e in enemies)
                    if (e.alive) sb.AppendFormat(" {0}({1:0.0},{2:0.0} hp{3:0} stuck{4:0.0} cover{5}{6} crouch{7:0.0} path{8}/{9})",
                        e.type, e.x, e.z, e.hp, e.stuckT, e.hasCover ? "Y" : "N", e.coverState, e.crouchK, e.pathIdx, e.path.Count);
                Debug.Log(sb.ToString());
            }

            if (atShot < AtShots.Length && atTime >= AtShots[atShot])
            {
                string dir = ArgValue("-autotestOut", Path.Combine(Application.temporaryCachePath, "autotest"));
                Directory.CreateDirectory(dir);
                string file = Path.Combine(dir, "fps-" + Mathf.RoundToInt(AtShots[atShot]) + "s.png");
                StartCoroutine(AtCapture(file));
                atShot++;
            }

            float.TryParse(ArgValue("-autotestTime", "62"), out float limit);
            if (atTime >= limit) { Debug.Log("[AutoTest] done"); Application.Quit(); }
        }
    }
}
