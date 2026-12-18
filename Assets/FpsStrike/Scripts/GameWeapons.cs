using System.Collections.Generic;
using UnityEngine;

namespace FpsStrike
{
    public class Weapon
    {
        public string name, snd;
        public bool auto;
        public float interval, dmg, head, rel, spread, adsSpread, recoil, fov, range;
        public int mag, res, maxRes, pellets;   // res < 0 = 무한
        public Vector3 hip;
        public GameObject model;
        public Vector3 tip;
        public float sightY;
    }

    /// <summary>무기 3종, 1인칭 총 모델, 사격, 재장전, 정조준, 수류탄.</summary>
    public partial class Game
    {
        Weapon[] weapons;
        int[] magAmmo, resAmmo;
        int cur;
        float fireT, reloadT, switchT, ads, spreadAdd, recoilP, recoilY, kick, flashT;
        public int nades = 2;
        bool lastTrigger;
        Transform vmRoot;
        GameObject muzzle;
        Light flashLight, vmFlash;
        Material gm, gm2, gwood, glove, sleeve;

        void BuildWeapons()
        {
            gm = Gfx.Lit(new Color(0.17f, 0.18f, 0.2f), null, 0.35f);
            gm2 = Gfx.Lit(new Color(0.55f, 0.48f, 0.36f));
            gwood = Gfx.Lit(new Color(0.43f, 0.27f, 0.16f));
            glove = Gfx.Lit(new Color(0.23f, 0.23f, 0.2f));
            sleeve = Gfx.Lit(new Color(0.35f, 0.39f, 0.28f));

            vmRoot = new GameObject("ViewModel").transform;
            vmRoot.SetParent(vmCam.transform, false);

            weapons = new[] {
                new Weapon { name = "K-7 돌격소총", auto = true, interval = 0.1f, dmg = 26, head = 2.2f, mag = 30, res = 120, maxRes = 270, rel = 1.9f, spread = 0.016f, adsSpread = 0.003f, recoil = 0.011f, pellets = 1, fov = 52, hip = new Vector3(0.2f, -0.22f, 0.5f), snd = "rifle", range = 200 },
                new Weapon { name = "P-9 권총", auto = false, interval = 0.15f, dmg = 36, head = 2.5f, mag = 12, res = -1, maxRes = -1, rel = 1.3f, spread = 0.014f, adsSpread = 0.004f, recoil = 0.02f, pellets = 1, fov = 62, hip = new Vector3(0.17f, -0.18f, 0.42f), snd = "pistol", range = 150 },
                new Weapon { name = "M-8 산탄총", auto = false, interval = 0.8f, dmg = 15, head = 1.6f, mag = 6, res = 18, maxRes = 42, rel = 2.4f, spread = 0.075f, adsSpread = 0.055f, recoil = 0.06f, pellets = 9, fov = 64, hip = new Vector3(0.2f, -0.22f, 0.48f), snd = "shotgun", range = 60 },
            };
            weapons[0].model = BuildRifle(weapons[0]);
            weapons[1].model = BuildPistol(weapons[1]);
            weapons[2].model = BuildShotgun(weapons[2]);

            muzzle = Gfx.Obj("Muzzle", Gfx.Quad, Gfx.Additive(Gfx.FlashStar(), new Color(1, 0.85f, 0.6f, 1)), vmRoot, Vector3.zero, Vector3.one * 0.26f, false);
            Gfx.SetLayer(muzzle, Gfx.VmLayer);
            muzzle.SetActive(false);

            var fl = new GameObject("MuzzleLight");
            flashLight = fl.AddComponent<Light>();
            flashLight.type = LightType.Point; flashLight.color = new Color(1f, 0.75f, 0.45f); flashLight.range = 12; flashLight.intensity = 0;
            var vf = new GameObject("VmFlash"); vf.transform.SetParent(vmCam.transform, false); vf.transform.localPosition = new Vector3(0, 0, 0.8f);
            vmFlash = vf.AddComponent<Light>(); vmFlash.type = LightType.Point; vmFlash.color = new Color(1f, 0.7f, 0.3f); vmFlash.range = 2; vmFlash.intensity = 0;
            vmFlash.cullingMask = 1 << Gfx.VmLayer;

            magAmmo = new int[3]; resAmmo = new int[3];
            ResetWeapons();
        }

        void ResetWeapons()
        {
            for (int i = 0; i < weapons.Length; i++) { magAmmo[i] = weapons[i].mag; resAmmo[i] = weapons[i].res; }
            nades = 2; fireT = reloadT = 0; ads = 0; spreadAdd = 0; recoilP = recoilY = 0;
            SelectWeapon(0, true);
        }

        void SelectWeapon(int i, bool force = false)
        {
            if ((i == cur && !force) || i < 0 || i >= weapons.Length) return;
            cur = i; reloadT = 0; switchT = 0.35f;
            for (int k = 0; k < weapons.Length; k++) weapons[k].model.SetActive(k == i);
        }

        // ---------- 1인칭 모델 (three.js 웹 버전과 같은 치수, 총구가 +Z) ----------
        GameObject VB(Transform g, float w, float h, float d, float x, float y, float z, Material m, float rxDeg = 0)
        {
            var o = Gfx.Obj("p", Gfx.Cube, m, g, new Vector3(x, y, z), new Vector3(w, h, d), false);
            o.transform.localRotation = Quaternion.Euler(rxDeg, 0, 0);
            return o;
        }
        GameObject VC(Transform g, float r, float len, float x, float y, float z, Material m)
        {
            var o = Gfx.Obj("c", Gfx.Cylinder, m, g, new Vector3(x, y, z), new Vector3(r * 2, len / 2, r * 2), false);
            o.transform.localRotation = Quaternion.Euler(90, 0, 0);
            return o;
        }
        void Arms(Transform g, float gx, float gy, float gz, float fx, float fy, float fz)
        {
            VB(g, 0.07f, 0.09f, 0.09f, gx, gy, gz, glove);
            VB(g, 0.09f, 0.09f, 0.4f, gx + 0.04f, gy - 0.06f, gz - 0.22f, sleeve, -20);
            VB(g, 0.08f, 0.06f, 0.1f, fx, fy, fz, glove);
            var s = VB(g, 0.09f, 0.09f, 0.42f, fx - 0.12f, fy - 0.08f, fz - 0.22f, sleeve, -17);
            s.transform.localRotation = Quaternion.Euler(-17, 29, 0);
        }
        GameObject NewModel(string n) { var g = new GameObject(n); g.transform.SetParent(vmRoot, false); return g; }
        GameObject Finish(GameObject g) { Gfx.SetLayer(g, Gfx.VmLayer); g.SetActive(false); return g; }

        GameObject BuildRifle(Weapon w)
        {
            var g = NewModel("Rifle"); var t = g.transform;
            VB(t, 0.07f, 0.09f, 0.42f, 0, 0, 0.08f, gm); VB(t, 0.075f, 0.08f, 0.26f, 0, -0.003f, 0.4f, gm2); VC(t, 0.014f, 0.26f, 0, 0.01f, 0.64f, gm);
            VB(t, 0.05f, 0.15f, 0.08f, 0, -0.11f, 0.12f, gm, -14); VB(t, 0.045f, 0.12f, 0.06f, 0, -0.1f, -0.06f, gm, 17);
            VB(t, 0.06f, 0.09f, 0.22f, 0, -0.02f, -0.23f, gm2); VB(t, 0.022f, 0.04f, 0.4f, 0, 0.065f, 0.18f, gm);
            VB(t, 0.012f, 0.03f, 0.012f, 0, 0.09f, 0.36f, gm); VB(t, 0.03f, 0.028f, 0.02f, 0, 0.087f, 0f, gm);
            Arms(t, 0, -0.1f, -0.07f, 0, -0.06f, 0.38f);
            w.tip = new Vector3(0, 0.01f, 0.78f); w.sightY = 0.09f;
            return Finish(g);
        }
        GameObject BuildPistol(Weapon w)
        {
            var g = NewModel("Pistol"); var t = g.transform;
            VB(t, 0.04f, 0.045f, 0.2f, 0, 0, 0.08f, gm); VB(t, 0.036f, 0.03f, 0.17f, 0, -0.035f, 0.07f, gm2); VB(t, 0.035f, 0.11f, 0.05f, 0, -0.09f, 0, gm2, 11);
            VB(t, 0.008f, 0.012f, 0.008f, 0, 0.028f, 0.17f, gm); VB(t, 0.02f, 0.012f, 0.008f, 0, 0.028f, -0.01f, gm);
            Arms(t, 0, -0.1f, -0.02f, 0, -0.08f, 0.03f);
            w.tip = new Vector3(0, 0, 0.19f); w.sightY = 0.034f;
            return Finish(g);
        }
        GameObject BuildShotgun(Weapon w)
        {
            var g = NewModel("Shotgun"); var t = g.transform;
            VB(t, 0.07f, 0.09f, 0.3f, 0, 0, 0.02f, gm); VC(t, 0.02f, 0.55f, 0, 0.02f, 0.44f, gm); VC(t, 0.017f, 0.45f, 0, -0.025f, 0.38f, gm);
            VB(t, 0.07f, 0.06f, 0.18f, 0, -0.03f, 0.38f, gwood); VB(t, 0.065f, 0.1f, 0.28f, 0, -0.04f, -0.25f, gwood, -6); VB(t, 0.04f, 0.11f, 0.05f, 0, -0.09f, -0.08f, gwood, 17);
            VB(t, 0.01f, 0.015f, 0.01f, 0, 0.04f, 0.69f, gm2);
            Arms(t, 0, -0.1f, -0.09f, 0, -0.07f, 0.38f);
            w.tip = new Vector3(0, 0.02f, 0.72f); w.sightY = 0.045f;
            return Finish(g);
        }

        // ---------- 매 프레임 ----------
        public float CurrentSpread
        {
            get
            {
                var w = weapons[cur];
                float sp = Mathf.Lerp(w.spread, w.adsSpread, ads) + spreadAdd + (hSpeed > 0.5f ? hSpeed * 0.004f : 0) + (onGround ? 0 : 0.04f);
                return crouch ? sp * 0.7f : sp;
            }
        }

        void UpdateWeapon()
        {
            var w = weapons[cur];
            fireT -= dt;
            if (switchT > 0) switchT -= dt;
            if (reloadT > 0) { reloadT -= dt; if (reloadT <= 0) FinishReload(); }

            if (Controls.WeaponSlot > 0) SelectWeapon(Controls.WeaponSlot - 1);
            if (Controls.NextWeapon) SelectWeapon((cur + 1) % 3);
            if (Controls.PrevWeapon) SelectWeapon((cur + 2) % 3);
            if (Controls.Reload) StartReload();
            if (Controls.Grenade) ThrowNade();
            w = weapons[cur];

            bool wantAds = Controls.Ads && reloadT <= 0 && !sprinting;
            ads = Mathf.Lerp(ads, wantAds ? 1 : 0, Mathf.Min(1, dt * 12));

            bool trigger = Controls.Fire;
            if (trigger && fireT <= 0 && reloadT <= 0 && switchT <= 0 && !sprinting && (w.auto || !lastTrigger)) Shoot();
            lastTrigger = trigger;
            spreadAdd = Mathf.Max(0, spreadAdd - dt * (trigger ? 0.02f : 0.12f));

            float rec = Mathf.Min(1, dt * (trigger && w.auto ? 3 : 9));
            recoilP -= recoilP * rec; recoilY -= recoilY * rec;

            float targetFov = Mathf.Lerp(75, w.fov, ads) + (sprinting ? 6 : 0);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, Mathf.Min(1, dt * 14));

            // 총 모델 자세
            var hip = w.hip; var adsPos = new Vector3(0, -w.sightY, 0.36f);
            var p = Vector3.Lerp(hip, adsPos, ads);
            float bobA = (1 - ads * 0.85f) * Mathf.Min(1, hSpeed / 5f);
            p.x += Mathf.Cos(bob * 0.5f) * 0.012f * bobA;
            p.y += Mathf.Abs(Mathf.Sin(bob * 0.5f)) * 0.014f * bobA;
            kick = Mathf.Max(0, kick - dt * 12);
            p.z -= kick * (w.pellets > 1 ? 0.09f : 0.06f) * (ads > 0.5f ? 0.5f : 1);
            float rx = -kick * (w.pellets > 1 ? 9f : 4.5f), rz = 0;   // 각도(도)
            if (sprinting) { p.x -= 0.05f; p.y -= 0.04f; rz = 20; rx = 8; }
            if (reloadT > 0) { float t = 1 - reloadT / w.rel; float k = Mathf.Sin(Mathf.Min(1, t) * Mathf.PI); p.y -= 0.12f * k; rx += 34 * k; rz += 23 * k; }
            if (switchT > 0) { p.y -= switchT * 0.6f; rx += switchT * 86; }
            var lp = vmRoot.localPosition;
            vmRoot.localPosition = new Vector3(Mathf.Lerp(lp.x, p.x, Mathf.Min(1, dt * 18)), Mathf.Lerp(lp.y, p.y, Mathf.Min(1, dt * 18)), Mathf.Lerp(lp.z, p.z, Mathf.Min(1, dt * 25)));
            var e = vmRoot.localEulerAngles;
            float ex = Mathf.LerpAngle(e.x, rx, Mathf.Min(1, dt * 15)), ez = Mathf.LerpAngle(e.z, rz, Mathf.Min(1, dt * 10));
            float ey = Mathf.LerpAngle(e.y, -Controls.Look.x * 0.03f, 0.2f);
            vmRoot.localRotation = Quaternion.Euler(ex, ey, ez);

            // 총구 불꽃
            flashT -= dt;
            bool fl = flashT > 0;
            muzzle.SetActive(fl);
            flashLight.intensity = fl ? 2.5f : 0;
            vmFlash.intensity = fl ? 3f : 0;
            if (fl)
            {
                muzzle.transform.localPosition = w.model.transform.localPosition + w.tip;
                muzzle.transform.localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
                float sc = w.pellets > 1 ? 1.6f : cur == 1 ? 0.7f : 1.1f;
                muzzle.transform.localScale = Vector3.one * 0.26f * sc * Random.Range(0.8f, 1.2f);
            }
        }

        Vector3 MuzzleWorld()
        {
            var w = weapons[cur];
            // 총 모델은 1인칭 카메라 기준 공간에 있으므로 같은 위치의 월드 카메라 공간으로 옮깁니다.
            var local = vmCam.transform.InverseTransformPoint(w.model.transform.TransformPoint(w.tip));
            return camT.TransformPoint(local);
        }

        readonly Dictionary<Enemy, Vector2> hitDmg = new Dictionary<Enemy, Vector2>();
        Vector3 lastShotDir;

        void Shoot()
        {
            var w = weapons[cur];
            if (magAmmo[cur] <= 0)
            {
                Sound.Play("empty", 0.6f); fireT = 0.25f;
                if (resAmmo[cur] != 0) StartReload();
                return;
            }
            magAmmo[cur]--; fireT = w.interval; shots++;
            Sound.Play(w.snd, 0.85f);
            flashT = 0.05f; kick = 1;
            shake = Mathf.Min(0.6f, shake + (w.pellets > 1 ? 0.28f : cur == 1 ? 0.06f : 0.08f));
            cam.fieldOfView += w.pellets > 1 ? 2.5f : 1.0f;
            EjectShell(w.pellets > 1);
            recoilP += w.recoil * (ads > 0.5f ? 0.6f : 1) * Random.Range(0.8f, 1.2f);
            recoilY += Random.Range(-1f, 1f) * w.recoil * 0.4f;

            Vector3 o = camT.position, fwd = camT.forward, right = camT.right, up = camT.up;
            float spread = w.pellets > 1 ? Mathf.Lerp(w.spread, w.adsSpread, ads) : CurrentSpread;
            var tip = MuzzleWorld();
            bool anyHit = false, anyHead = false, killed = false;
            hitDmg.Clear();
            for (int p = 0; p < w.pellets; p++)
            {
                float a1 = Random.value * Mathf.PI * 2, r1 = Mathf.Sqrt(Random.value) * spread;
                var dir = (fwd + right * (Mathf.Cos(a1) * r1) + up * (Mathf.Sin(a1) * r1)).normalized;
                float best = WorldRay(o, dir, w.range, out int wHit);
                Enemy be = null; bool bh = false;
                foreach (var e in enemies)
                {
                    if (!e.alive) continue;
                    float s = e.s;
                    // 머리: 구
                    var hc = new Vector3(e.x, 1.62f * s, e.z); float hr = 0.21f * s;
                    var l = hc - o; float tc = Vector3.Dot(l, dir);
                    if (tc > 0 && tc < best)
                    {
                        float d2 = l.sqrMagnitude - tc * tc;
                        if (d2 < hr * hr) { float th = tc - Mathf.Sqrt(hr * hr - d2); if (th < best) { best = th; be = e; bh = true; } }
                    }
                    // 몸통: 상자
                    var bb = new Box { x0 = e.x - 0.32f * s, x1 = e.x + 0.32f * s, y0 = 0, y1 = 1.44f * s, z0 = e.z - 0.32f * s, z1 = e.z + 0.32f * s };
                    float tb = RayBox(o.x, o.y, o.z, dir.x, dir.y, dir.z, bb, best);
                    if (tb < best) { best = tb; be = e; bh = false; }
                }
                var hp = o + dir * best;
                lastShotDir = dir;
                if (w.pellets == 1 || p < 3) Tracer(tip, hp, new Color(1f, 0.91f, 0.69f), 0.05f);
                if (be != null)
                {
                    anyHit = true; if (bh) anyHead = true;
                    float falloff = w.pellets > 1 ? Mathf.Clamp(1.3f - best / 25f, 0.35f, 1f) : Mathf.Clamp(1.15f - best / 120f, 0.7f, 1f);
                    float dmg = w.dmg * (bh ? w.head : 1) * falloff;
                    hitDmg.TryGetValue(be, out var rec);
                    hitDmg[be] = new Vector2(rec.x + dmg, (rec.y > 0 || bh) ? 1 : 0);
                    Emit(hp, bh ? 10 : 6, bh ? new Color(1f, 0.88f, 0.63f) : new Color(0.6f, 0.19f, 0.13f), 2.2f, 0.5f, 0.35f, true);
                }
                else if (wHit != 0)
                {
                    BulletHole(hp, dir, wHit);
                    Emit(hp, 6, new Color(1f, 0.82f, 0.5f), 3f, 1f, 0.25f, true);
                    Emit(hp, 4, wHit == 2 ? new Color(0.69f, 0.54f, 0.38f) : new Color(0.54f, 0.5f, 0.44f), 1.2f, 1.2f, 0.6f, false);
                }
            }
            float force = cur == 1 ? 1.6f : 1.3f;
            foreach (var kv in hitDmg) if (DamageEnemy(kv.Key, kv.Value.x, kv.Value.y > 0, fwd, w.pellets > 1 ? 0.45f * kv.Value.x / w.dmg : force)) killed = true;
            if (anyHit) { hits++; HitMarker(anyHead, killed); }
            spreadAdd = Mathf.Min(0.05f, spreadAdd + (w.auto ? 0.006f : 0.012f));
            foreach (var e in enemies) if (e.alive && Mathf.Abs(e.x - px) + Mathf.Abs(e.z - pz) < 45) e.seen = true;
            if (magAmmo[cur] == 0 && resAmmo[cur] != 0) autoReloadT = 0.25f;
        }

        float autoReloadT;

        void StartReload()
        {
            var w = weapons[cur];
            if (reloadT > 0 || magAmmo[cur] >= w.mag || resAmmo[cur] == 0 || switchT > 0) return;
            reloadT = w.rel;
            Sound.Play("reload", 0.7f);
        }

        void FinishReload()
        {
            var w = weapons[cur];
            int need = w.mag - magAmmo[cur];
            int take = resAmmo[cur] < 0 ? need : Mathf.Min(need, resAmmo[cur]);
            magAmmo[cur] += take;
            if (resAmmo[cur] > 0) resAmmo[cur] -= take;
        }

        void LateUpdate()
        {
            if (state != St.Play || autoReloadT <= 0) return;
            autoReloadT -= dt;
            if (autoReloadT <= 0 && magAmmo[cur] == 0 && reloadT <= 0) StartReload();
        }

        // ---------- 수류탄 ----------
        class Nade { public GameObject go, ring; public Vector3 p, v; public float t; public bool enemy; }
        readonly List<Nade> grenades = new List<Nade>();
        Material nadeMat;

        void ThrowNade()
        {
            if (nades <= 0 || state != St.Play) return;
            nades--;
            if (nadeMat == null) nadeMat = Gfx.Lit(new Color(0.24f, 0.29f, 0.16f));
            var f = camT.forward;
            var go = Gfx.Obj("Grenade", Gfx.Sphere, nadeMat, null, Vector3.zero, Vector3.one * 0.18f);
            const float sp = 17f;
            var n = new Nade { go = go, p = new Vector3(px, EyeY - 0.1f, pz) + f * 0.5f, v = f * sp + new Vector3(vx * 0.5f, 4f, vz * 0.5f), t = 2f };
            grenades.Add(n);
            Sound.Play("pin", 0.7f);
            kick = Mathf.Max(kick, 0.3f);
        }

        Material nadeRingMat;

        void EnemyThrowNade(Enemy e)
        {
            if (nadeMat == null) nadeMat = Gfx.Lit(new Color(0.24f, 0.29f, 0.16f));
            if (nadeRingMat == null) nadeRingMat = Gfx.Sprite(new Color(1f, 0.15f, 0.1f, 0.35f));
            var from = new Vector3(e.x, 1.6f * e.s, e.z);
            var to = new Vector3(e.lastSeen.x + Random.Range(-1.5f, 1.5f), 0.2f, e.lastSeen.y + Random.Range(-1.5f, 1.5f));
            float dist = Vector2.Distance(new Vector2(from.x, from.z), new Vector2(to.x, to.z));
            float T = Mathf.Clamp(dist / 11f, 0.8f, 1.7f);
            const float g = 20f;
            var v = new Vector3((to.x - from.x) / T, (to.y - from.y + 0.5f * g * T * T) / T, (to.z - from.z) / T);
            var go = Gfx.Obj("EnemyGrenade", Gfx.Sphere, nadeMat, null, from, Vector3.one * 0.18f);
            var ring = Gfx.Obj("NadeWarn", Gfx.Cylinder, nadeRingMat, null, to, new Vector3(13f, 0.005f, 13f), false);
            grenades.Add(new Nade { go = go, ring = ring, p = from, v = v, t = T + 1.1f, enemy = true });
            Sound.Play("pin", 0.8f, RelPan(e.x, e.z));
            e.armThrow = 0.4f;
        }

        void UpdateNades()
        {
            const float r = 0.09f;
            for (int i = grenades.Count - 1; i >= 0; i--)
            {
                var n = grenades[i];
                n.t -= dt;
                n.v.y -= 20 * dt;
                var np = n.p + n.v * dt;
                foreach (var b in boxes)
                {
                    if (np.x > b.x0 - r && np.x < b.x1 + r && np.y > b.y0 - r && np.y < b.y1 + r && np.z > b.z0 - r && np.z < b.z1 + r)
                    {
                        bool inX = !(n.p.x > b.x0 - r && n.p.x < b.x1 + r), inY = !(n.p.y > b.y0 - r && n.p.y < b.y1 + r), inZ = !(n.p.z > b.z0 - r && n.p.z < b.z1 + r);
                        if (inY) { n.v.y *= -0.35f; n.v.x *= 0.7f; n.v.z *= 0.7f; np.y = n.p.y; }
                        else if (inX) { n.v.x *= -0.4f; np.x = n.p.x; }
                        else if (inZ) { n.v.z *= -0.4f; np.z = n.p.z; }
                        else { n.v.x *= -0.4f; n.v.z *= -0.4f; np.x = n.p.x; np.z = n.p.z; }
                    }
                }
                if (np.y < r) { np.y = r; n.v.y *= -0.35f; n.v.x *= 0.7f; n.v.z *= 0.7f; }
                np.x = Mathf.Clamp(np.x, -ARENA, ARENA); np.z = Mathf.Clamp(np.z, -ARENA, ARENA);
                n.p = np;
                n.go.transform.position = np;
                n.go.transform.Rotate(dt * 460, 0, 0);
                if (n.ring != null)
                {
                    float gy = GroundAt(np.x, np.z, 0.1f, np.y, 0.05f);
                    n.ring.transform.position = new Vector3(np.x, gy + 0.03f, np.z);
                    float pulse = 1 + Mathf.Sin(gameTime * 14) * 0.08f;
                    n.ring.transform.localScale = new Vector3(13f * pulse, 0.005f, 13f * pulse);
                }
                if (n.t <= 0) { Explode(n.p, n.enemy); Destroy(n.go); if (n.ring != null) Destroy(n.ring); grenades.RemoveAt(i); }
            }
        }

        void Explode(Vector3 c, bool byEnemy = false)
        {
            const float R = 6.5f;
            Blast(c + Vector3.up * 0.3f, 2.6f);
            Emit(c + Vector3.up * 0.2f, 60, new Color(1f, 0.63f, 0.25f), 7, 3, 0.6f, true);
            Emit(c + Vector3.up * 0.2f, 40, new Color(0.35f, 0.29f, 0.23f), 4, 4, 1.2f, false);
            float d = Vector2.Distance(new Vector2(c.x, c.z), new Vector2(px, pz));
            Sound.Play("boom", Mathf.Clamp(1.4f / (1 + d * 0.05f), 0.2f, 1f), RelPan(c.x, c.z));
            shake = Mathf.Min(1, shake + Mathf.Clamp01(1 - d / 25f) * 0.8f);
            foreach (var e in enemies.ToArray())
            {
                if (!e.alive) continue;
                float de = Vector2.Distance(new Vector2(e.x, e.z), new Vector2(c.x, c.z));
                if (de < R && ClearLine(c + Vector3.up * 0.4f, new Vector3(e.x, 1f * e.s, e.z)))
                    {
                        float ed = (180 * (1 - de / R) + 40) * (byEnemy ? 0.4f : 1f);
                        var pushDir = new Vector3(e.x - c.x, 0, e.z - c.z);
                        if (!DamageEnemy(e, ed, false, pushDir, 7f * (1 - de / R) + 2) && !byEnemy) HitMarker(false, false);
                    }
            }
            float dp = Vector3.Distance(new Vector3(px, py + 1, pz), c);
            if (dp < R && ClearLine(c + Vector3.up * 0.4f, new Vector3(px, ChestY, pz))) DamagePlayer(Mathf.Round((byEnemy ? 65 : 70) * (1 - dp / R) + (byEnemy ? 8 : 0)), c.x, c.z);
        }
    }
}
