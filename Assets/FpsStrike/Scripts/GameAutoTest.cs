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
                sb.AppendFormat("[AutoTest] t={0:0} wave={1} kills={2} score={3} hp={4:0} shots={5} hits={6} enemies:", atTime, wave, kills, score, hp, shots, hits);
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
