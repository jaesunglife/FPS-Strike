using UnityEngine;

namespace MobileFPS
{
    /// <summary>Stats for one weapon. Tweak the numbers here to rebalance.</summary>
    public class WeaponData
    {
        public string Name;
        public float Damage;
        public int Pellets = 1;
        public float FireRate;          // shots per second
        public bool Automatic;
        public int MagSize;
        public int StartReserve;
        public int MaxReserve;
        public float ReloadTime;
        public float Range = 150f;
        public float HipSpread;         // degrees
        public float AdsSpread;         // degrees
        public float MoveSpread;        // extra degrees while moving
        public float RecoilPitch;       // degrees per shot
        public float RecoilYaw;
        public float AdsFov;
        public bool HasScope;
        public float HeadshotMultiplier = 2f;
        public bool HeavySound;
        public Color Color;
        public Vector3 BodySize;        // view model body (x width, y height, z length)
        public float BarrelLength;

        public static WeaponData[] Loadout() => new[] { Rifle(), Pistol(), Shotgun(), Sniper() };

        public static WeaponData Rifle() => new WeaponData
        {
            Name = "Carbine", Damage = 24, FireRate = 10, Automatic = true, MagSize = 30, StartReserve = 120,
            MaxReserve = 240, ReloadTime = 2.0f, HipSpread = 2.4f, AdsSpread = 0.5f, MoveSpread = 2f,
            RecoilPitch = 0.9f, RecoilYaw = 0.35f, AdsFov = 50, Color = new Color(0.22f, 0.24f, 0.22f),
            BodySize = new Vector3(0.07f, 0.11f, 0.55f), BarrelLength = 0.2f
        };

        public static WeaponData Pistol() => new WeaponData
        {
            Name = "Sidearm", Damage = 30, FireRate = 5, Automatic = false, MagSize = 12, StartReserve = 60,
            MaxReserve = 96, ReloadTime = 1.4f, HipSpread = 1.8f, AdsSpread = 0.5f, MoveSpread = 1.2f,
            RecoilPitch = 1.6f, RecoilYaw = 0.3f, AdsFov = 58, Color = new Color(0.15f, 0.15f, 0.16f),
            BodySize = new Vector3(0.05f, 0.1f, 0.2f), BarrelLength = 0.04f
        };

        public static WeaponData Shotgun() => new WeaponData
        {
            Name = "Scattergun", Damage = 14, Pellets = 8, FireRate = 1.4f, Automatic = false, MagSize = 6,
            StartReserve = 24, MaxReserve = 48, ReloadTime = 2.4f, Range = 45f, HipSpread = 6f, AdsSpread = 4.5f,
            MoveSpread = 1f, RecoilPitch = 4f, RecoilYaw = 1f, AdsFov = 60, HeavySound = true,
            Color = new Color(0.35f, 0.25f, 0.16f), BodySize = new Vector3(0.08f, 0.1f, 0.5f), BarrelLength = 0.25f
        };

        public static WeaponData Sniper() => new WeaponData
        {
            Name = "Marksman", Damage = 120, FireRate = 1f, Automatic = false, MagSize = 5, StartReserve = 20,
            MaxReserve = 30, ReloadTime = 2.8f, Range = 250f, HipSpread = 6f, AdsSpread = 0.05f, MoveSpread = 3f,
            RecoilPitch = 5f, RecoilYaw = 0.5f, AdsFov = 20, HasScope = true, HeadshotMultiplier = 2.5f,
            HeavySound = true, Color = new Color(0.25f, 0.28f, 0.2f), BodySize = new Vector3(0.07f, 0.1f, 0.7f),
            BarrelLength = 0.35f
        };
    }
}
