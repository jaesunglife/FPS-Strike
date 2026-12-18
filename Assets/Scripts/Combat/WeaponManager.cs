using System.Collections.Generic;
using UnityEngine;

namespace MobileFPS
{
    /// <summary>
    /// Hitscan weapons: firing, ammo, reload, recoil, spread, aim-down-sights, switching,
    /// and a primitive view model attached to the camera.
    /// </summary>
    public class WeaponManager : MonoBehaviour
    {
        class Slot
        {
            public WeaponData Data;
            public int Mag;
            public int Reserve;
            public GameObject Model;
            public Transform Muzzle;
        }

        static readonly Vector3 HipPos = new Vector3(0.22f, -0.22f, 0.45f);
        static readonly Vector3 AdsPos = new Vector3(0f, -0.115f, 0.32f);
        const float SwitchTime = 0.45f;

        readonly List<Slot> slots = new List<Slot>();
        int current;
        PlayerController pc;
        Camera cam;
        Transform holder;
        GameObject flash;
        float baseFov = 70f;
        float nextFireTime, reloadEnd, switchEnd, flashUntil, bloom, kick, sprintBlend;
        bool prevFire;

        public bool IsReloading { get; private set; }
        public bool IsAiming { get; private set; }
        public float AimBlend { get; private set; }
        /// <summary>Current cone of fire in degrees (drives the crosshair size).</summary>
        public float CurrentSpread { get; private set; }
        /// <summary>True when an enemy is under the crosshair.</summary>
        public bool TargetOnEnemy { get; private set; }

        Slot Cur => slots[current];
        public WeaponData CurrentData => Cur.Data;
        public int Mag => Cur.Mag;
        public int Reserve => Cur.Reserve;
        public bool ShowScope => CurrentData.HasScope && AimBlend > 0.95f;
        public float ReloadProgress =>
            IsReloading ? 1f - Mathf.Clamp01((reloadEnd - Time.time) / CurrentData.ReloadTime) : 0f;

        public void Init(PlayerController owner)
        {
            pc = owner;
            cam = owner.Cam;
            baseFov = cam.fieldOfView;

            holder = new GameObject("WeaponHolder").transform;
            holder.SetParent(cam.transform, false);
            holder.localPosition = HipPos;

            foreach (var d in WeaponData.Loadout()) AddWeapon(d);

            flash = WorldFactory.Prim(PrimitiveType.Sphere, "MuzzleFlash", null, Vector3.zero, Vector3.one * 0.1f,
                new Color(1f, 0.85f, 0.35f), false);
            var light = flash.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 6f;
            light.intensity = 3f;
            light.color = new Color(1f, 0.8f, 0.4f);
            flash.SetActive(false);

            Equip(0, true);
        }

        void AddWeapon(WeaponData d)
        {
            var s = new Slot { Data = d, Mag = d.MagSize, Reserve = d.StartReserve };
            var root = new GameObject(d.Name).transform;
            root.SetParent(holder, false);

            Vector3 b = d.BodySize;
            float bodyZ = b.z * 0.3f;
            var dark = new Color(0.1f, 0.1f, 0.1f);
            WorldFactory.Prim(PrimitiveType.Cube, "Body", root, new Vector3(0, 0, bodyZ), b, d.Color, false);
            WorldFactory.Prim(PrimitiveType.Cube, "Grip", root, new Vector3(0, -b.y * 0.5f - 0.05f, -b.z * 0.05f),
                new Vector3(b.x * 0.8f, 0.12f, 0.06f), dark, false).transform.localRotation =
                Quaternion.Euler(15, 0, 0);

            float barrelStart = bodyZ + b.z * 0.5f;
            var barrel = WorldFactory.Prim(PrimitiveType.Cylinder, "Barrel", root,
                new Vector3(0, b.y * 0.15f, barrelStart + d.BarrelLength * 0.5f),
                new Vector3(0.03f, d.BarrelLength * 0.5f, 0.03f), dark, false);
            barrel.transform.localRotation = Quaternion.Euler(90, 0, 0);

            if (d.HasScope)
            {
                var scope = WorldFactory.Prim(PrimitiveType.Cylinder, "Scope", root,
                    new Vector3(0, b.y * 0.5f + 0.035f, bodyZ), new Vector3(0.045f, 0.12f, 0.045f), dark, false);
                scope.transform.localRotation = Quaternion.Euler(90, 0, 0);
            }
            else
            {
                WorldFactory.Prim(PrimitiveType.Cube, "Sight", root, new Vector3(0, b.y * 0.5f + 0.012f, bodyZ),
                    new Vector3(0.02f, 0.025f, 0.03f), dark, false);
            }

            if (d.Automatic)
            {
                WorldFactory.Prim(PrimitiveType.Cube, "Magazine", root,
                    new Vector3(0, -b.y * 0.5f - 0.07f, bodyZ + b.z * 0.2f), new Vector3(b.x * 0.7f, 0.15f, 0.06f),
                    dark, false);
            }

            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(root, false);
            muzzle.localPosition = new Vector3(0, b.y * 0.15f, barrelStart + d.BarrelLength + 0.02f);

            s.Model = root.gameObject;
            s.Muzzle = muzzle;
            slots.Add(s);
        }

        void Equip(int index, bool instant)
        {
            if (index == current && !instant) return;
            IsReloading = false;
            IsAiming = false;
            current = index;
            for (int i = 0; i < slots.Count; i++) slots[i].Model.SetActive(i == current);
            flash.transform.SetParent(Cur.Muzzle, false);
            flash.transform.localPosition = Vector3.zero;
            switchEnd = instant ? 0f : Time.time + SwitchTime;
            if (!instant) SoundFx.Play(SoundFx.Switch, 0.6f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            var gm = GameManager.Instance;
            var input = MobileInput.Instance;
            bool active = gm != null && gm.IsPlaying && !pc.Health.IsDead && input != null;
            var d = CurrentData;

            if (active)
            {
                if (input.SwitchPressed) Equip((current + 1) % slots.Count, false);
                if (input.ReloadPressed) StartReload();
                if (input.AimPressed) IsAiming = !IsAiming;
            }

            if (IsReloading && Time.time >= reloadEnd) FinishReload();
            bool switching = Time.time < switchEnd;

            // Aim down sights
            bool aimEffective = IsAiming && !IsReloading && !switching && !pc.IsSprinting;
            AimBlend = Mathf.MoveTowards(AimBlend, aimEffective ? 1f : 0f, dt * 6f);
            cam.fieldOfView = Mathf.Lerp(baseFov, d.AdsFov, AimBlend);
            pc.LookScale = Mathf.Lerp(1f, Mathf.Clamp(d.AdsFov / baseFov, 0.3f, 1f), AimBlend);

            // Spread
            bloom = Mathf.MoveTowards(bloom, 0f, dt * 6f);
            float spread = Mathf.Lerp(d.HipSpread, d.AdsSpread, AimBlend)
                           + Mathf.Min(pc.MoveAmount, 1.6f) * d.MoveSpread * (1f - AimBlend * 0.7f)
                           + (pc.IsGrounded ? 0f : 3f)
                           + bloom;
            if (pc.IsCrouching) spread *= 0.75f;
            CurrentSpread = spread;

            // Fire
            bool fire = active && input.FireHeld;
            bool wantShot = d.Automatic ? fire : fire && !prevFire;
            prevFire = fire;
            if (wantShot && Time.time >= nextFireTime && !IsReloading && !switching)
            {
                if (Cur.Mag > 0) Shoot();
                else if (Cur.Reserve > 0) StartReload();
                else
                {
                    SoundFx.Play(SoundFx.Dry, 0.6f);
                    nextFireTime = Time.time + 0.3f;
                }
            }

            // Auto-reload when empty
            if (active && Cur.Mag == 0 && Cur.Reserve > 0 && !IsReloading && !switching &&
                Time.time >= nextFireTime)
                StartReload();

            // Is an enemy under the crosshair?
            TargetOnEnemy = false;
            if (active && Combat.Raycast(cam.transform.position, cam.transform.forward, d.Range, pc.transform,
                    out var aimHit))
            {
                var h = Combat.Resolve(aimHit.collider, 1f, out _, out _);
                TargetOnEnemy = h != null && !h.IsDead && h != pc.Health;
            }

            AnimateViewModel(dt, switching);
        }

        void Shoot()
        {
            var d = CurrentData;
            Cur.Mag--;
            nextFireTime = Time.time + 1f / d.FireRate;
            flashUntil = Time.time + 0.05f;
            kick += 0.04f + d.RecoilPitch * 0.01f;
            bloom = Mathf.Min(bloom + d.HipSpread * 0.3f, d.HipSpread * 1.5f);

            SoundFx.Play(d.HeavySound ? SoundFx.ShotHeavy : SoundFx.Shot, 0.8f, Random.Range(0.95f, 1.05f));

            float recoilScale = (1f - AimBlend * 0.4f) * (pc.IsCrouching ? 0.7f : 1f);
            pc.AddRecoil(d.RecoilPitch * recoilScale, Random.Range(-1f, 1f) * d.RecoilYaw * recoilScale);

            bool anyHit = false, killed = false, headshot = false;
            Vector3 origin = cam.transform.position;
            for (int i = 0; i < d.Pellets; i++)
            {
                Vector3 dir = Combat.Spread(cam.transform, CurrentSpread);
                Vector3 end = origin + dir * d.Range;
                if (Combat.Raycast(origin, dir, d.Range, pc.transform, out var hit))
                {
                    end = hit.point;
                    var h = Combat.Resolve(hit.collider, d.HeadshotMultiplier, out float mult, out bool head);
                    if (h != null && !h.IsDead)
                    {
                        // Linear falloff to 50% between half range and full range
                        float falloff = Mathf.Lerp(1f, 0.5f, Mathf.InverseLerp(d.Range * 0.5f, d.Range, hit.distance));
                        h.TakeDamage(d.Damage * mult * falloff, transform.position);
                        anyHit = true;
                        headshot |= head;
                        if (h.IsDead)
                        {
                            killed = true;
                            var enemy = h.GetComponent<EnemyAI>();
                            if (enemy != null && HUD.Instance != null)
                                HUD.Instance.Feed(head ? "HEADSHOT  +" + (enemy.ScoreValue + 50)
                                    : "ENEMY DOWN  +" + enemy.ScoreValue);
                            if (head && GameManager.Instance != null) GameManager.Instance.AddScore(50);
                        }
                        Effects.Impact(hit.point, hit.normal, true);
                    }
                    else
                    {
                        Effects.Impact(hit.point, hit.normal, false);
                    }
                }
                if (i < 3) Effects.Tracer(Cur.Muzzle.position, end, new Color(1f, 0.9f, 0.6f));
            }

            if (anyHit && HUD.Instance != null) HUD.Instance.HitMarker(killed, headshot);
        }

        public void StartReload()
        {
            if (IsReloading || Cur.Mag >= CurrentData.MagSize || Cur.Reserve <= 0) return;
            IsReloading = true;
            IsAiming = false;
            reloadEnd = Time.time + CurrentData.ReloadTime;
            SoundFx.Play(SoundFx.Reload, 0.7f);
        }

        void FinishReload()
        {
            int take = Mathf.Min(CurrentData.MagSize - Cur.Mag, Cur.Reserve);
            Cur.Mag += take;
            Cur.Reserve -= take;
            IsReloading = false;
        }

        /// <summary>Adds two magazines of reserve ammo to every weapon. Returns false if all are full.</summary>
        public bool AddAmmo()
        {
            bool added = false;
            foreach (var s in slots)
            {
                int before = s.Reserve;
                s.Reserve = Mathf.Min(s.Data.MaxReserve, s.Reserve + s.Data.MagSize * 2);
                added |= s.Reserve > before;
            }
            return added;
        }

        void AnimateViewModel(float dt, bool switching)
        {
            sprintBlend = Mathf.MoveTowards(sprintBlend, pc.IsSprinting ? 1f : 0f, dt * 5f);
            kick = Mathf.MoveTowards(kick, 0f, dt * 0.5f);

            Vector3 pos = Vector3.Lerp(HipPos, AdsPos, AimBlend);
            float t = Time.time * (pc.IsSprinting ? 13f : 9f);
            float bob = Mathf.Min(pc.MoveAmount, 1.6f) * (1f - AimBlend * 0.85f);
            pos += new Vector3(Mathf.Sin(t) * 0.012f, -Mathf.Abs(Mathf.Cos(t)) * 0.012f, 0f) * bob;
            pos.z -= kick;

            Quaternion rot = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(10f, -35f, 10f), sprintBlend);
            pos += new Vector3(-0.05f, -0.06f, 0f) * sprintBlend;
            rot *= Quaternion.Euler(-kick * 60f, 0f, 0f);

            if (IsReloading)
            {
                float r = Mathf.Sin(ReloadProgress * Mathf.PI);
                rot *= Quaternion.Euler(30f * r, 0f, -20f * r);
                pos.y -= 0.08f * r;
            }
            if (switching) pos.y -= 0.3f * ((switchEnd - Time.time) / SwitchTime);

            float k = 1f - Mathf.Exp(-20f * dt);
            holder.localPosition = Vector3.Lerp(holder.localPosition, pos, k);
            holder.localRotation = Quaternion.Slerp(holder.localRotation, rot, k);

            Cur.Model.SetActive(!ShowScope);
            bool showFlash = Time.time < flashUntil && !ShowScope;
            if (flash.activeSelf != showFlash) flash.SetActive(showFlash);
            if (showFlash) flash.transform.localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
        }
    }
}
