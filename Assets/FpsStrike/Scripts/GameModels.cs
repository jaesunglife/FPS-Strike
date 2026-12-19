using System.Collections.Generic;
using UnityEngine;

namespace FpsStrike
{
    /// <summary>
    /// 실제 총과 사람 체형에 가깝게 만든 코드 모델.
    /// Resources/FpsStrike/Models 에 프리팹을 넣으면 코드 모델 대신 그 모델을 씁니다:
    ///   Rifle, Pistol, Shotgun (총구가 +Z, 손잡이가 원점 근처, 총구 위치에 "Muzzle" 자식, 조준점에 "Sight" 자식이 있으면 사용)
    ///   Enemy_assault, Enemy_shotgun, Enemy_sniper, Enemy_heavy 또는 공통 Enemy (발이 원점, 앞이 +Z, 키 약 1.8m)
    ///   적 프리팹에 Animator가 있으면 Speed(float), Crouch(bool), Die(trigger), MoveX/MoveZ(float, 몸 기준 이동 속도),
    ///   CrouchMove(bool)+MoveAnim(float, 웅크려 걷기 빠르기), DieType(int: 0 앞 1 뒤 2 오른쪽 3 왼쪽 4 앞 헤드샷 5 뒤 헤드샷 6 웅크려 헤드샷) 파라미터가 있을 때 값을 넣어 줍니다.
    /// </summary>
    public partial class Game
    {
        readonly List<Transform> forearms = new List<Transform>();   // 정조준 때 화면 아래로 빼는 1인칭 팔뚝
        Material mGunMetal, mGunPolymer, mGunTan, mGunRubber, mGlass, mDot, mGlove, mSleeve, mWood;

        void InitGunMaterials()
        {
            mGunMetal = Gfx.Metal(new Color(0.11f, 0.115f, 0.125f), 0.75f, 0.55f);
            mGunPolymer = Gfx.Lit(new Color(0.13f, 0.13f, 0.12f), null, 0.22f);
            mGunTan = Gfx.Lit(new Color(0.53f, 0.46f, 0.34f), null, 0.18f);
            mGunRubber = Gfx.Lit(new Color(0.07f, 0.07f, 0.07f), null, 0.05f);
            mGlass = Gfx.Sprite(new Color(0.55f, 0.75f, 0.8f, 0.12f));
            mDot = Gfx.Additive(Gfx.SoftDot(), new Color(1f, 0.1f, 0.05f, 1f));
            mGlove = Gfx.Lit(new Color(0.2f, 0.19f, 0.16f), null, 0.1f);
            mSleeve = Gfx.Lit(Color.white, Gfx.Camo(new Color(0.42f, 0.4f, 0.3f), new Color(0.3f, 0.29f, 0.2f), new Color(0.55f, 0.5f, 0.38f), 3), 0.05f);
            mWood = Gfx.Lit(new Color(0.42f, 0.25f, 0.14f), null, 0.3f);
        }

        // ---------- 부품 도우미 (총 모델 공간: 총구 +Z) ----------
        static GameObject P(Transform par, Vector3 size, Vector3 pos, Material m, float rx = 0, float ry = 0, float rz = 0)
        {
            var o = Gfx.Obj("p", Gfx.Cube, m, par, pos, size, false);
            o.transform.localRotation = Quaternion.Euler(rx, ry, rz);
            return o;
        }
        static GameObject Cyl(Transform par, float r, float len, Vector3 pos, Material m, int sides = 0)
        {
            var o = Gfx.Obj("c", Gfx.Cylinder, m, par, pos, new Vector3(r * 2, len / 2, r * 2), false);
            o.transform.localRotation = Quaternion.Euler(90, 0, 0);
            return o;
        }
        static void Rail(Transform par, float y, float z0, float z1, float w, Material m)
        {
            P(par, new Vector3(w, 0.008f, z1 - z0), new Vector3(0, y, (z0 + z1) / 2), m);
            for (float z = z0 + 0.006f; z < z1 - 0.004f; z += 0.012f) P(par, new Vector3(w + 0.004f, 0.005f, 0.005f), new Vector3(0, y + 0.006f, z), m);
        }

        /// <summary>장갑 낀 손: 손바닥 + 손가락 네 개 + 엄지. grip=true면 손잡이를 감싸는 모양.</summary>
        GameObject armsPf; bool armsLoaded;

        /// <summary>군인 캐릭터에서 떼어 낸 1인칭 손·아래팔(Resources/FpsStrike/Models/Arms). 있으면 코드 손 대신 씁니다.</summary>
        bool ModelHand(Transform par, Vector3 pos, bool left)
        {
            if (!armsLoaded) { armsLoaded = true; armsPf = Resources.Load<GameObject>("FpsStrike/Models/Arms"); }
            if (armsPf == null) return false;
            // 권총의 왼손은 소총용 받침 손(손바닥이 위) 대신 오른손을 좌우로 뒤집어 손잡이를 함께 감쌉니다.
            bool mirror = left && par.name == "Pistol";
            string sd = left && !mirror ? "L" : "R";
            var hand = armsPf.transform.Find(sd + "_Hand"); var wristSrc = armsPf.transform.Find(sd + "_Wrist");
            if (hand == null || wristSrc == null) return false;
            var h = new GameObject("hand").transform; h.SetParent(par, false); h.localPosition = pos;
            if (mirror) h.localScale = new Vector3(-1, 1, 1);
            Instantiate(hand.gameObject, h, false).name = "hand";
            // 아래팔은 손목을 축으로 돌림: 평소(-22도)에는 원래 자세, 정조준(-52도)에는 30도 아래로
            var wrist = Empty(h, wristSrc.localPosition);
            wrist.localRotation = Quaternion.Euler(-22, 0, 0);
            var undo = Empty(wrist, Vector3.zero); undo.localRotation = Quaternion.Euler(22, 0, 0);
            var fa = wristSrc.Find(sd + "_Forearm");
            if (fa != null) Instantiate(fa.gameObject, undo, false).name = "forearm";
            forearms.Add(wrist);
            return true;
        }

        void Hand(Transform par, Vector3 pos, float rx, float ry, bool left)
        {
            if (ModelHand(par, pos, left)) return;
            var h = new GameObject("hand").transform; h.SetParent(par, false); h.localPosition = pos; h.localRotation = Quaternion.Euler(rx, ry, 0);
            float sx = left ? -1 : 1;
            P(h, new Vector3(0.028f, 0.075f, 0.06f), new Vector3(0.022f * sx, 0, 0), mGlove);
            for (int i = 0; i < 4; i++) P(h, new Vector3(0.05f, 0.016f, 0.018f), new Vector3(-0.004f * sx, 0.026f - i * 0.018f, 0.038f), mGlove, 0, 0, 0);
            P(h, new Vector3(0.016f, 0.016f, 0.05f), new Vector3(-0.012f * sx, 0.03f, 0.015f), mGlove, 0, 20 * sx, 0);
            // 팔뚝과 소매
            // 팔뚝은 손목 관절에 붙여 회전(정조준 때 아래로 젖힘)
            var wrist = Empty(h, new Vector3(0.03f * sx, -0.01f, -0.03f));
            wrist.localRotation = Quaternion.Euler(-22, 0, 0);
            var fa = Gfx.Obj("forearm", Gfx.Capsule, mSleeve, wrist, new Vector3(0, 0, -0.14f), new Vector3(0.052f, 0.14f, 0.052f), false);
            fa.transform.localRotation = Quaternion.Euler(90, 0, 0);
            forearms.Add(wrist);   // 팔뚝이 아래로 빠져 정조준 시야를 덜 가림
            P(h, new Vector3(0.07f, 0.06f, 0.03f), new Vector3(0.026f * sx, -0.005f, -0.035f), mGlove); // 장갑 손목
        }

        GameObject TryOverride(string name, Transform par, out Transform muzzle, out Transform sight)
        {
            muzzle = sight = null;
            var pf = Resources.Load<GameObject>("FpsStrike/Models/" + name);
            if (pf == null) return null;
            var o = Instantiate(pf, par, false);
            o.name = name;
            foreach (var r in o.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }
            foreach (var c in o.GetComponentsInChildren<Collider>()) Destroy(c);
            muzzle = FindDeep(o.transform, "Muzzle");
            sight = FindDeep(o.transform, "Sight");
            return o;
        }

        static Transform FindDeep(Transform t, string n)
        {
            if (t.name == n) return t;
            foreach (Transform c in t) { var f = FindDeep(c, n); if (f != null) return f; }
            return null;
        }

        void ApplyOverride(Weapon w, GameObject o, Transform muzzle, Transform sight)
        {
            // w.model은 Build*()가 끝난 뒤에 채워지므로, 총 모델 루트(override의 부모) 기준으로 계산합니다.
            var root = o.transform.parent;
            if (muzzle != null) w.tip = root.InverseTransformPoint(muzzle.position);
            if (sight != null) { var sp = root.InverseTransformPoint(sight.position); w.sightY = sp.y; w.sightZ = sp.z; }
        }

        // ---------- 돌격소총: 실제 소총 구조(상/하부 리시버, 곡선 탄창, 레일, 도트 조준경) ----------
        GameObject BuildRifle(Weapon w)
        {
            var g = NewModel("Rifle"); var t = g.transform;
            w.tip = new Vector3(0, 0.03f, 0.7f); w.sightY = 0.101f; w.sightZ = 0.03f; w.adsZ = 0.2f;
            var ov = TryOverride("Rifle", t, out var mz, out var st);
            if (ov != null) { ApplyOverride(w, ov, mz, st); Hand(t, new Vector3(0.0f, -0.07f, -0.06f), 18, 0, false); Hand(t, new Vector3(-0.004f, 0.0f, 0.32f), 0, 10, true); return Finish(g); }

            var M = mGunMetal; var Pl = mGunPolymer;
            P(t, new Vector3(0.058f, 0.055f, 0.30f), new Vector3(0, 0.03f, 0.05f), M);                 // 상부 리시버
            P(t, new Vector3(0.054f, 0.045f, 0.22f), new Vector3(0, -0.017f, 0.02f), M);               // 하부 리시버
            P(t, new Vector3(0.06f, 0.07f, 0.08f), new Vector3(0, -0.055f, 0.085f), M);                 // 탄창 삽입구
            P(t, new Vector3(0.036f, 0.075f, 0.072f), new Vector3(0, -0.115f, 0.088f), Pl, -6);         // 곡선 탄창
            P(t, new Vector3(0.035f, 0.07f, 0.07f), new Vector3(0, -0.18f, 0.102f), Pl, -14);
            P(t, new Vector3(0.034f, 0.065f, 0.068f), new Vector3(0, -0.24f, 0.122f), Pl, -22);
            P(t, new Vector3(0.04f, 0.012f, 0.08f), new Vector3(0, -0.276f, 0.137f), Pl, -24);
            P(t, new Vector3(0.034f, 0.11f, 0.046f), new Vector3(0, -0.08f, -0.065f), Pl, 18);          // 손잡이
            P(t, new Vector3(0.008f, 0.006f, 0.065f), new Vector3(0, -0.058f, 0.0f), M);                // 방아쇠울
            P(t, new Vector3(0.006f, 0.022f, 0.006f), new Vector3(0, -0.047f, 0.012f), M, 10);         // 방아쇠
            P(t, new Vector3(0.002f, 0.02f, 0.05f), new Vector3(0.03f, 0.036f, 0.07f), mGunRubber);     // 배출구
            Cyl(t, 0.008f, 0.02f, new Vector3(0.033f, 0.04f, -0.02f), M);                                // 노리쇠 보조
            P(t, new Vector3(0.05f, 0.01f, 0.02f), new Vector3(0, 0.06f, -0.105f), M);                  // 장전 손잡이
            Rail(t, 0.062f, -0.09f, 0.2f, 0.022f, M);                                                   // 상부 레일
            // 총열 덮개(팔각) + 레일
            var hg = Cyl(t, 0.03f, 0.30f, new Vector3(0, 0.03f, 0.35f), Pl); hg.transform.localRotation = Quaternion.Euler(90, 22.5f, 0);
            for (int i = 0; i < 6; i++) P(t, new Vector3(0.062f, 0.008f, 0.02f), new Vector3(0, 0.03f, 0.23f + i * 0.045f), mGunRubber, 0, 0, 90); // 미끄럼 방지 홈
            Rail(t, 0.062f, 0.21f, 0.49f, 0.022f, M);
            Cyl(t, 0.009f, 0.2f, new Vector3(0, 0.03f, 0.58f), M);                                       // 총열
            P(t, new Vector3(0.024f, 0.03f, 0.025f), new Vector3(0, 0.035f, 0.515f), M);                 // 가스 블록
            Cyl(t, 0.014f, 0.05f, new Vector3(0, 0.03f, 0.685f), M);                                     // 소염기
            for (int i = 0; i < 3; i++) P(t, new Vector3(0.03f, 0.004f, 0.006f), new Vector3(0, 0.03f, 0.672f + i * 0.012f), mGunRubber);
            Cyl(t, 0.016f, 0.16f, new Vector3(0, 0.03f, -0.18f), M);                                     // 완충기 튜브
            P(t, new Vector3(0.044f, 0.07f, 0.15f), new Vector3(0, 0.012f, -0.28f), Pl);                // 개머리판
            P(t, new Vector3(0.046f, 0.085f, 0.02f), new Vector3(0, 0.005f, -0.36f), mGunRubber);       // 개머리 패드
            // 도트 조준경: 받침 + 얇은 기둥 + 위쪽 테, 가운데는 뚫려 있어 시야를 가리지 않음
            P(t, new Vector3(0.03f, 0.012f, 0.06f), new Vector3(0, 0.072f, 0.03f), M);
            P(t, new Vector3(0.006f, 0.046f, 0.045f), new Vector3(0.022f, 0.1f, 0.03f), M);
            P(t, new Vector3(0.006f, 0.046f, 0.045f), new Vector3(-0.022f, 0.1f, 0.03f), M);
            P(t, new Vector3(0.05f, 0.006f, 0.045f), new Vector3(0, 0.125f, 0.03f), M);
            P(t, new Vector3(0.04f, 0.004f, 0.045f), new Vector3(0, 0.079f, 0.03f), M);
            var gl = Gfx.Obj("glass", Gfx.Quad, mGlass, t, new Vector3(0, 0.101f, 0.05f), new Vector3(0.038f, 0.042f, 1f), false);
            var dot = Gfx.Obj("dot", Gfx.Quad, mDot, t, new Vector3(0, 0.101f, 0.049f), Vector3.one * 0.006f, false);
            // 손
            Hand(t, new Vector3(0.0f, -0.07f, -0.06f), 18, 0, false);
            Hand(t, new Vector3(-0.02f, 0.0f, 0.32f), 0, 10, true);
            return Finish(g);
        }

        // ---------- 권총: 폴리머 프레임, 슬라이드 홈, 3점 가늠쇠 ----------
        GameObject BuildPistol(Weapon w)
        {
            var g = NewModel("Pistol"); var t = g.transform;
            w.tip = new Vector3(0, 0.018f, 0.165f); w.sightY = 0.058f; w.sightZ = 0.0f; w.adsZ = 0.56f;   // 높은 가늠자: 슬라이드가 조준점 아래로 내려가 적을 덜 가림
            var ov = TryOverride("Pistol", t, out var mz, out var st);
            if (ov != null) { ApplyOverride(w, ov, mz, st); Hand(t, new Vector3(0, -0.06f, -0.01f), 15, 0, false); Hand(t, new Vector3(-0.025f, -0.065f, 0.005f), 15, 25, true); return Finish(g); }
            var M = mGunMetal; var Pl = mGunPolymer;
            P(t, new Vector3(0.025f, 0.032f, 0.185f), new Vector3(0, 0.018f, 0.07f), M);                 // 슬라이드
            for (int i = 0; i < 6; i++) P(t, new Vector3(0.031f, 0.022f, 0.003f), new Vector3(0, 0.016f, -0.012f + i * 0.007f), mGunRubber); // 후퇴 홈
            P(t, new Vector3(0.002f, 0.012f, 0.03f), new Vector3(0.015f, 0.024f, 0.09f), mGunRubber);   // 배출구
            Cyl(t, 0.006f, 0.01f, new Vector3(0, 0.018f, 0.163f), mGunRubber);                            // 총구
            P(t, new Vector3(0.027f, 0.022f, 0.16f), new Vector3(0, -0.008f, 0.065f), Pl);               // 프레임
            Rail(t, -0.02f, 0.09f, 0.14f, 0.02f, Pl);
            P(t, new Vector3(0.03f, 0.1f, 0.05f), new Vector3(0, -0.06f, -0.004f), Pl, 15);              // 손잡이
            P(t, new Vector3(0.007f, 0.005f, 0.05f), new Vector3(0, -0.03f, 0.045f), Pl);                // 방아쇠울
            P(t, new Vector3(0.005f, 0.018f, 0.005f), new Vector3(0, -0.022f, 0.04f), M, 10);
            // 가늠자(가운데가 파인 두 기둥)와 가늠쇠
            P(t, new Vector3(0.008f, 0.024f, 0.008f), new Vector3(0.008f, 0.046f, 0.0f), M);
            P(t, new Vector3(0.008f, 0.024f, 0.008f), new Vector3(-0.008f, 0.046f, 0.0f), M);
            P(t, new Vector3(0.004f, 0.024f, 0.005f), new Vector3(0, 0.046f, 0.155f), M);
            Gfx.Obj("dot", Gfx.Quad, mDot, t, new Vector3(0, 0.055f, 0.152f), Vector3.one * 0.003f, false);
            Hand(t, new Vector3(0, -0.06f, -0.01f), 15, 0, false);
            Hand(t, new Vector3(-0.025f, -0.065f, 0.005f), 15, 25, true);
            return Finish(g);
        }

        // ---------- 산탄총: 펌프식, 튜브 탄창, 고스트링 가늠자 ----------
        GameObject BuildShotgun(Weapon w)
        {
            var g = NewModel("Shotgun"); var t = g.transform;
            w.tip = new Vector3(0, 0.025f, 0.7f); w.sightY = 0.075f; w.sightZ = 0.0f; w.adsZ = 0.34f;   // 높인 조준선: 총몸이 조준점 아래로 내려감
            var ov = TryOverride("Shotgun", t, out var mz, out var st);
            if (ov != null) { ApplyOverride(w, ov, mz, st); Hand(t, new Vector3(0, -0.07f, -0.08f), 18, 0, false); Hand(t, new Vector3(-0.004f, -0.03f, 0.3f), 0, 10, true); return Finish(g); }
            var M = mGunMetal; var Pl = mGunPolymer;
            P(t, new Vector3(0.05f, 0.065f, 0.24f), new Vector3(0, 0.008f, 0.03f), M);                   // 리시버
            P(t, new Vector3(0.002f, 0.025f, 0.07f), new Vector3(0.026f, 0.015f, 0.05f), mGunRubber);    // 배출구
            Cyl(t, 0.012f, 0.52f, new Vector3(0, 0.025f, 0.41f), M);                                      // 총열
            Cyl(t, 0.011f, 0.4f, new Vector3(0, -0.006f, 0.35f), M);                                      // 튜브 탄창
            var pump = P(t, new Vector3(0.042f, 0.042f, 0.17f), new Vector3(0, -0.004f, 0.3f), Pl);      // 펌프
            for (int i = 0; i < 7; i++) P(t, new Vector3(0.044f, 0.044f, 0.006f), new Vector3(0, -0.004f, 0.23f + i * 0.023f), mGunRubber);
            P(t, new Vector3(0.006f, 0.03f, 0.008f), new Vector3(0, 0.052f, 0.66f), M);                  // 가늠쇠 기둥
            P(t, new Vector3(0.01f, 0.01f, 0.01f), new Vector3(0, 0.069f, 0.66f), mGunTan);              // 가늠쇠 구슬
            Gfx.Obj("bead", Gfx.Quad, mDot, t, new Vector3(0, 0.075f, 0.654f), Vector3.one * 0.005f, false);
            // 고스트링 가늠자: 리시버 위 받침에 올린 뚫린 고리
            P(t, new Vector3(0.03f, 0.02f, 0.03f), new Vector3(0, 0.05f, 0.0f), M);
            P(t, new Vector3(0.006f, 0.03f, 0.01f), new Vector3(0.014f, 0.075f, 0.0f), M);
            P(t, new Vector3(0.006f, 0.03f, 0.01f), new Vector3(-0.014f, 0.075f, 0.0f), M);
            P(t, new Vector3(0.034f, 0.005f, 0.01f), new Vector3(0, 0.092f, 0.0f), M);
            P(t, new Vector3(0.034f, 0.005f, 0.01f), new Vector3(0, 0.061f, 0.0f), M);
            P(t, new Vector3(0.034f, 0.1f, 0.045f), new Vector3(0, -0.06f, -0.11f), Pl, 18);             // 손잡이
            P(t, new Vector3(0.044f, 0.075f, 0.2f), new Vector3(0, -0.01f, -0.24f), Pl, -4);             // 개머리판
            P(t, new Vector3(0.046f, 0.09f, 0.02f), new Vector3(0, -0.017f, -0.345f), mGunRubber, -4);
            P(t, new Vector3(0.008f, 0.006f, 0.06f), new Vector3(0, -0.035f, -0.03f), M);
            Hand(t, new Vector3(0, -0.07f, -0.08f), 18, 0, false);
            Hand(t, new Vector3(-0.022f, -0.03f, 0.3f), 0, 10, true);
            return Finish(g);
        }

        // ---------- 적: 사람 체형 ----------
        public class Rig
        {
            public Transform hipL, hipR, kneeL, kneeR, shL, shR, elL, elR, helmet;
            public Quaternion shRBase = Quaternion.identity;
            public Material[] mats; public Color[] cols;
            public Animator anim; public bool animSpeed, animCrouch, animDie, animMove, animCrouchMove, animDieType;
            public float crouchWalkSpeed = 1.1f; // 웅크려 걷기 동작의 앞 걸음 속도(m/s)
            public float crouchDrop = 0.42f;   // 웅크리면 머리가 내려가는 높이(m)
            public bool model; public Transform muzzle;   // 실제 모델 프리팹인지, 총구 위치
        }

        static readonly Dictionary<string, Material> camoCache = new Dictionary<string, Material>();

        Rig BuildHuman(string type, EType T, Transform root)
        {
            var rig = new Rig();
            // 실제 모델 프리팹이 있으면 그걸 씁니다
            var pf = Resources.Load<GameObject>("FpsStrike/Models/Enemy_" + type) ?? Resources.Load<GameObject>("FpsStrike/Models/Enemy");
            if (pf != null)
            {
                var o = Instantiate(pf, root, false);
                foreach (var c in o.GetComponentsInChildren<Collider>()) Destroy(c);
                var list = new List<Material>();
                foreach (var r in o.GetComponentsInChildren<Renderer>()) { list.AddRange(r.materials); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; }
                rig.mats = list.ToArray(); rig.cols = new Color[rig.mats.Length];
                for (int i = 0; i < rig.mats.Length; i++) rig.cols[i] = rig.mats[i].HasProperty("_Color") ? rig.mats[i].color : Color.white;
                rig.anim = o.GetComponentInChildren<Animator>();
                if (rig.anim != null)
                    foreach (var p in rig.anim.parameters)
                    {
                        if (p.name == "Speed" && p.type == AnimatorControllerParameterType.Float) rig.animSpeed = true;
                        if (p.name == "Crouch" && p.type == AnimatorControllerParameterType.Bool) rig.animCrouch = true;
                        if (p.name == "Die" && p.type == AnimatorControllerParameterType.Trigger) rig.animDie = true;
                        if (p.name == "MoveZ" && p.type == AnimatorControllerParameterType.Float) rig.animMove = true;
                        if (p.name == "CrouchMove" && p.type == AnimatorControllerParameterType.Bool) rig.animCrouchMove = true;
                        if (p.name == "DieType" && p.type == AnimatorControllerParameterType.Int) rig.animDieType = true;
                    }
                rig.helmet = FindDeep(o.transform, "Helmet");
                rig.muzzle = FindDeep(o.transform, "Muzzle");
                var cdm = FindDeep(o.transform, "CrouchDrop");   // MixamoSetup이 웅크림 동작에서 잰 값
                if (cdm != null) rig.crouchDrop = cdm.localPosition.y;
                var cws = FindDeep(o.transform, "CrouchWalkSpeed");
                if (cws != null && cws.localPosition.y > 0.1f) rig.crouchWalkSpeed = cws.localPosition.y;
                rig.model = true;
                // 병과마다 같은 모델을 쓰면 병과 색으로 살짝 물들여 구분합니다 (Enemy_병과 프리팹은 그대로)
                if (pf.name == "Enemy")
                    for (int i = 0; i < rig.mats.Length; i++)
                        if (rig.mats[i].HasProperty("_Color") && rig.mats[i].name.IndexOf("Gun", System.StringComparison.OrdinalIgnoreCase) < 0)
                        {
                            // 텍스처가 있는 캐릭터(군인)는 텍스처를 살려 은은하게, 중장갑병만 어둡게
                            bool tex = rig.mats[i].mainTexture != null;
                            var c = Color.Lerp(rig.cols[i], T.color, tex ? 0.2f : 0.55f);
                            if (tex && type == "heavy") c *= 0.6f;
                            c.a = rig.cols[i].a;
                            rig.mats[i].color = c; rig.cols[i] = c;
                        }
                // 코드 애니메이션용 빈 관절(모델에는 영향 없음)
                rig.hipL = Empty(root, Vector3.zero); rig.hipR = Empty(root, Vector3.zero); rig.kneeL = Empty(root, Vector3.zero); rig.kneeR = Empty(root, Vector3.zero);
                rig.shR = Empty(root, Vector3.zero);
                return rig;
            }

            string key = type;
            if (!camoCache.TryGetValue(key, out var camoBase))
            {
                Color a = T.color, b = T.color * 0.62f, c = Color.Lerp(T.color, new Color(0.7f, 0.62f, 0.48f), 0.45f);
                a.a = b.a = c.a = 1;
                camoBase = Gfx.Lit(new Color(0.8f, 0.8f, 0.8f), Gfx.Camo(a, b, c, 4), 0.05f);   // 회색 바탕이라 피격 시 밝게 번쩍임
                camoCache[key] = camoBase;
            }
            var mCamo = new Material(camoBase);
            var mGear = Gfx.Lit(type == "heavy" ? new Color(0.1f, 0.1f, 0.11f) : new Color(0.23f, 0.22f, 0.17f), null, 0.12f);
            var mSkin = Gfx.Lit(new Color(0.62f, 0.45f, 0.35f), null, 0.25f);
            var mBlack = Gfx.Lit(new Color(0.06f, 0.06f, 0.06f), null, 0.3f);
            var mLens = Gfx.Unlit(type == "sniper" ? new Color(1f, 0.2f, 0.12f) : new Color(0.15f, 0.2f, 0.22f));
            rig.mats = new[] { mCamo, mGear, mSkin }; rig.cols = new[] { mCamo.color, mGear.color, mSkin.color };

            GameObject Cap(Transform par, Vector3 pos, Vector3 sc, Material m) => Gfx.Obj("c", Gfx.Capsule, m, par, pos, sc);
            GameObject Bx(Transform par, Vector3 pos, Vector3 sc, Material m, float rx = 0) { var o = Gfx.Obj("b", Gfx.Cube, m, par, pos, sc); o.transform.localRotation = Quaternion.Euler(rx, 0, 0); return o; }
            GameObject Sph(Transform par, Vector3 pos, Vector3 sc, Material m) => Gfx.Obj("s", Gfx.Sphere, m, par, pos, sc);

            // 다리: 엉덩이 관절 -> 허벅지, 무릎 관절 -> 정강이, 군화
            for (int side = -1; side <= 1; side += 2)
            {
                var hip = Empty(root, new Vector3(0.1f * side, 0.93f, 0));
                Cap(hip, new Vector3(0, -0.22f, 0), new Vector3(0.16f, 0.24f, 0.17f), mCamo);
                Bx(hip, new Vector3(0.075f * side, -0.2f, 0.0f), new Vector3(0.04f, 0.1f, 0.08f), mGear);            // 허벅지 주머니
                var knee = Empty(hip, new Vector3(0, -0.45f, 0));
                Sph(knee, new Vector3(0, 0, 0.04f), new Vector3(0.11f, 0.1f, 0.06f), mGear);                         // 무릎 보호대
                Cap(knee, new Vector3(0, -0.21f, 0), new Vector3(0.13f, 0.22f, 0.14f), mCamo);
                Bx(knee, new Vector3(0, -0.43f, 0.035f), new Vector3(0.12f, 0.1f, 0.25f), mBlack);                   // 군화
                if (side < 0) { rig.hipL = hip; rig.kneeL = knee; } else { rig.hipR = hip; rig.kneeR = knee; }
            }
            // 몸통
            Bx(root, new Vector3(0, 0.98f, 0), new Vector3(0.32f, 0.16f, 0.2f), mCamo);                                // 골반
            Bx(root, new Vector3(0, 1.0f, 0.01f), new Vector3(0.34f, 0.04f, 0.22f), mBlack);                           // 허리띠
            Cap(root, new Vector3(0, 1.25f, 0), new Vector3(0.36f, 0.24f, 0.23f), mCamo);                              // 상체
            Bx(root, new Vector3(0, 1.27f, 0.005f), new Vector3(0.4f, 0.34f, 0.27f), mGear);                           // 방탄조끼
            for (int i = -1; i <= 1; i++) Bx(root, new Vector3(i * 0.11f, 1.2f, 0.15f), new Vector3(0.09f, 0.12f, 0.05f), mGear); // 탄창 주머니
            Bx(root, new Vector3(0.1f, 1.37f, 0.145f), new Vector3(0.08f, 0.06f, 0.03f), mBlack);                       // 무전기
            Bx(root, new Vector3(0, 1.25f, -0.2f), new Vector3(0.3f, 0.36f, 0.14f), mGear);                            // 배낭
            // 목과 머리
            Cyl(root, 0.055f, 0.1f, new Vector3(0, 1.52f, 0), mSkin).transform.localRotation = Quaternion.identity;
            Sph(root, new Vector3(0, 1.65f, 0.01f), new Vector3(0.2f, 0.24f, 0.22f), mSkin);                          // 머리
            Sph(root, new Vector3(0, 1.6f, 0.04f), new Vector3(0.205f, 0.14f, 0.2f), mBlack);                          // 복면(아래 얼굴)
            Sph(root, new Vector3(0, 1.665f, 0.098f), new Vector3(0.04f, 0.04f, 0.03f), mSkin);                         // 코
            var helmet = Sph(root, new Vector3(0, 1.735f, -0.005f), new Vector3(0.27f, 0.19f, 0.29f), mCamo).transform; // 헬멧
            var gog = Bx(helmet, new Vector3(0, -0.12f, 0.42f), new Vector3(0.75f, 0.28f, 0.15f), mBlack);              // 고글(헬멧 기준 좌표)
            Gfx.Obj("lens", Gfx.Cube, mLens, gog.transform, new Vector3(0, 0, 0.3f), new Vector3(0.9f, 0.7f, 0.5f), false);
            rig.helmet = helmet;
            // 팔: 어깨 -> 위팔, 팔꿈치 -> 아래팔, 손. 소총을 든 자세
            var shL = Empty(root, new Vector3(-0.22f, 1.43f, 0));
            Sph(shL, Vector3.zero, new Vector3(0.14f, 0.12f, 0.14f), mGear);
            Cap(shL, new Vector3(0, -0.15f, 0), new Vector3(0.11f, 0.16f, 0.11f), mCamo);
            var elL = Empty(shL, new Vector3(0, -0.3f, 0));
            Cap(elL, new Vector3(0, -0.13f, 0), new Vector3(0.095f, 0.14f, 0.095f), mCamo);
            Bx(elL, new Vector3(0, -0.29f, 0), new Vector3(0.07f, 0.09f, 0.05f), mBlack);
            var shR = Empty(root, new Vector3(0.22f, 1.43f, 0));
            Sph(shR, Vector3.zero, new Vector3(0.14f, 0.12f, 0.14f), mGear);
            Cap(shR, new Vector3(0, -0.15f, 0), new Vector3(0.11f, 0.16f, 0.11f), mCamo);
            var elR = Empty(shR, new Vector3(0, -0.3f, 0));
            Cap(elR, new Vector3(0, -0.13f, 0), new Vector3(0.095f, 0.14f, 0.095f), mCamo);
            Bx(elR, new Vector3(0, -0.29f, 0), new Vector3(0.07f, 0.09f, 0.05f), mBlack);
            // 왼손은 총열 덮개, 오른손은 손잡이를 잡도록 맞춘 각도
            shL.localRotation = Quaternion.Euler(-60, 0, 24); elL.localRotation = Quaternion.Euler(-8, 0, 0);
            shR.localRotation = Quaternion.Euler(-10, 10, -32); elR.localRotation = Quaternion.Euler(-64, 0, 0);
            rig.shL = shL; rig.shR = shR; rig.elL = elL; rig.elR = elR; rig.shRBase = shR.localRotation;
            // 들고 있는 총
            var gun = Empty(root, new Vector3(0.05f, 1.2f, 0.3f));
            float L = type == "sniper" ? 1.1f : type == "shotgun" ? 0.85f : type == "heavy" ? 0.95f : 0.8f;
            float Wd = type == "heavy" ? 0.11f : 0.06f;
            Bx(gun, new Vector3(0, 0, 0), new Vector3(Wd, 0.08f, L * 0.45f), mBlack);
            Cyl(gun, 0.014f, L * 0.45f, new Vector3(0, 0.02f, L * 0.42f), mBlack);
            Bx(gun, new Vector3(0, -0.06f, -L * 0.3f), new Vector3(Wd * 0.8f, 0.1f, L * 0.25f), mBlack);
            if (type != "shotgun") Bx(gun, new Vector3(0, -0.09f, 0.05f), new Vector3(0.035f, 0.13f, 0.06f), mBlack, -14);
            if (type == "sniper") { Cyl(gun, 0.025f, 0.28f, new Vector3(0, 0.08f, 0.02f), mBlack); }
            if (type == "heavy") { Bx(gun, new Vector3(0, -0.12f, 0.08f), new Vector3(0.12f, 0.12f, 0.12f), mGear); }
            return rig;
        }

        static Transform Empty(Transform par, Vector3 pos)
        {
            var t = new GameObject("j").transform; t.SetParent(par, false); t.localPosition = pos; return t;
        }
    }
}
