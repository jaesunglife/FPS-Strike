using System.Collections.Generic;
using UnityEngine;

namespace MobileFPS
{
    public class LevelInfo
    {
        public Vector3 PlayerSpawn;
        public float PlayerYaw;
        public readonly List<Vector3> EnemySpawns = new List<Vector3>();
        public readonly List<Vector3> AmmoPickups = new List<Vector3>();
        public readonly List<Vector3> HealthPickups = new List<Vector3>();
        public Bounds Bounds;
    }

    /// <summary>
    /// Generates an original walled "outpost" arena out of primitives:
    /// roofless buildings, crates, cover walls, pillars and a raised platform with a ramp.
    /// </summary>
    public static class LevelBuilder
    {
        const float Half = 45f;

        static readonly Color GroundColor = new Color(0.55f, 0.52f, 0.45f);
        static readonly Color RoadColor = new Color(0.36f, 0.36f, 0.37f);
        static readonly Color WallColor = new Color(0.45f, 0.45f, 0.48f);
        static readonly Color BuildingColor = new Color(0.64f, 0.61f, 0.55f);
        static readonly Color CrateBrown = new Color(0.47f, 0.34f, 0.2f);
        static readonly Color CrateGreen = new Color(0.3f, 0.38f, 0.25f);
        static readonly Color CoverColor = new Color(0.52f, 0.52f, 0.5f);
        static readonly Color PillarColor = new Color(0.4f, 0.4f, 0.42f);

        // x, z, radius of areas kept free of random props
        static readonly List<Vector3> reserved = new List<Vector3>();

        public static LevelInfo Build(Transform root)
        {
            var info = new LevelInfo();
            var rng = new System.Random(1234);
            reserved.Clear();

            BuildLighting(root);

            var geo = WorldFactory.Group("Geometry", root);

            // Ground + roads
            WorldFactory.Box("Ground", geo, new Vector3(0, -0.5f, 0), new Vector3(Half * 2 + 2, 1, Half * 2 + 2),
                GroundColor);
            WorldFactory.Box("RoadNS", geo, new Vector3(0, 0.005f, 0), new Vector3(6, 0.01f, Half * 2), RoadColor,
                false);
            WorldFactory.Box("RoadEW", geo, new Vector3(0, 0.006f, 0), new Vector3(Half * 2, 0.01f, 6), RoadColor,
                false);

            // Perimeter walls
            float wallH = 5f;
            WorldFactory.Box("WallN", geo, new Vector3(0, wallH / 2, Half), new Vector3(Half * 2 + 2, wallH, 1),
                WallColor);
            WorldFactory.Box("WallS", geo, new Vector3(0, wallH / 2, -Half), new Vector3(Half * 2 + 2, wallH, 1),
                WallColor);
            WorldFactory.Box("WallE", geo, new Vector3(Half, wallH / 2, 0), new Vector3(1, wallH, Half * 2 + 2),
                WallColor);
            WorldFactory.Box("WallW", geo, new Vector3(-Half, wallH / 2, 0), new Vector3(1, wallH, Half * 2 + 2),
                WallColor);

            // Player spawn (south, facing north)
            info.PlayerSpawn = new Vector3(0, 0.05f, -38f);
            info.PlayerYaw = 0f;
            Reserve(0, -38, 7);

            // Buildings
            Building(geo, new Vector3(-20, 0, -12), 12, 10, 4f);
            Building(geo, new Vector3(21, 0, 10), 10, 14, 4.5f);
            Building(geo, new Vector3(-18, 0, 24), 14, 10, 4f);
            Building(geo, new Vector3(14, 0, -22), 9, 9, 3.5f);

            // Central plaza: ring of low walls around a tower
            Reserve(0, 0, 7);
            WorldFactory.Box("Tower", geo, new Vector3(0, 3.5f, 0), new Vector3(2.5f, 7f, 2.5f), PillarColor);
            WorldFactory.Box("PlazaN", geo, new Vector3(0, 0.6f, 5), new Vector3(5, 1.2f, 0.6f), CoverColor);
            WorldFactory.Box("PlazaS", geo, new Vector3(0, 0.6f, -5), new Vector3(5, 1.2f, 0.6f), CoverColor);
            WorldFactory.Box("PlazaE", geo, new Vector3(5, 0.6f, 0), new Vector3(0.6f, 1.2f, 5), CoverColor);
            WorldFactory.Box("PlazaW", geo, new Vector3(-5, 0.6f, 0), new Vector3(0.6f, 1.2f, 5), CoverColor);

            // Raised platform with ramp (south-east)
            Reserve(30, -30, 9);
            WorldFactory.Box("Platform", geo, new Vector3(30, 1.25f, -30), new Vector3(8, 2.5f, 8), WallColor);
            float rampLen = 7f, rise = 2.5f;
            float rampAngle = Mathf.Atan2(rise, rampLen) * Mathf.Rad2Deg;
            var ramp = WorldFactory.Box("Ramp", geo, new Vector3(26f - rampLen / 2f, rise / 2f - 0.1f, -30),
                new Vector3(Mathf.Sqrt(rampLen * rampLen + rise * rise), 0.3f, 3f), CoverColor);
            ramp.transform.localRotation = Quaternion.Euler(0, 0, rampAngle);
            Reserve(22.5f, -30, 3);

            // Pillars
            var pillarSpots = new[]
            {
                new Vector2(-32, -30), new Vector2(-34, 8), new Vector2(34, 32), new Vector2(-6, 34),
                new Vector2(32, -6), new Vector2(8, 18)
            };
            foreach (var p in pillarSpots)
            {
                WorldFactory.Box("Pillar", geo, new Vector3(p.x, 3.5f, p.y), new Vector3(1.6f, 7f, 1.6f),
                    PillarColor);
                Reserve(p.x, p.y, 2);
            }

            // Random cover walls
            int placed = 0;
            for (int i = 0; i < 200 && placed < 14; i++)
            {
                float x = Range(rng, -Half + 5, Half - 5);
                float z = Range(rng, -Half + 5, Half - 5);
                float len = Range(rng, 4f, 6f);
                if (!IsFree(x, z, len * 0.6f)) continue;
                bool rotate = rng.NextDouble() < 0.5;
                var w = WorldFactory.Box("CoverWall", geo, new Vector3(x, 0.6f, z), new Vector3(len, 1.2f, 0.6f),
                    CoverColor);
                if (rotate) w.transform.localRotation = Quaternion.Euler(0, 90, 0);
                Reserve(x, z, len * 0.6f);
                placed++;
            }

            // Random crates (some stacked)
            placed = 0;
            for (int i = 0; i < 300 && placed < 36; i++)
            {
                float x = Range(rng, -Half + 3, Half - 3);
                float z = Range(rng, -Half + 3, Half - 3);
                float s = Range(rng, 1.2f, 2.2f);
                if (!IsFree(x, z, s)) continue;
                Color c = rng.NextDouble() < 0.5 ? CrateBrown : CrateGreen;
                var crate = WorldFactory.Box("Crate", geo, new Vector3(x, s / 2f, z), Vector3.one * s, c);
                crate.transform.localRotation = Quaternion.Euler(0, Range(rng, 0, 90), 0);
                if (rng.NextDouble() < 0.3)
                {
                    float s2 = s * 0.6f;
                    var top = WorldFactory.Box("Crate", geo, new Vector3(x, s + s2 / 2f, z), Vector3.one * s2, c);
                    top.transform.localRotation = Quaternion.Euler(0, Range(rng, 0, 90), 0);
                }
                Reserve(x, z, s);
                placed++;
            }

            // Enemy spawn points along the north / east / west edges
            var spawns = new[]
            {
                new Vector2(-40, 40), new Vector2(-20, 40), new Vector2(0, 40), new Vector2(20, 40),
                new Vector2(40, 40), new Vector2(40, 20), new Vector2(40, 0), new Vector2(40, -15),
                new Vector2(-40, 20), new Vector2(-40, 0), new Vector2(-40, -15), new Vector2(30, 28),
                new Vector2(-30, 34)
            };
            foreach (var s in spawns) info.EnemySpawns.Add(new Vector3(s.x, 0f, s.y));

            // Starting pickups
            info.AmmoPickups.Add(new Vector3(-20, 0, -12));
            info.AmmoPickups.Add(new Vector3(21, 0, 10));
            info.HealthPickups.Add(new Vector3(-18, 0, 24));
            info.HealthPickups.Add(new Vector3(30, 2.5f, -30));

            info.Bounds = new Bounds(new Vector3(0, 5, 0), new Vector3(Half * 2 + 4, 20, Half * 2 + 4));
            return info;
        }

        static void BuildLighting(Transform root)
        {
            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(root, false);
            sunGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.15f;
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.shadows = LightShadows.Hard;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.62f, 0.68f, 0.75f);
            RenderSettings.fogStartDistance = 35f;
            RenderSettings.fogEndDistance = 140f;
        }

        /// <summary>Roofless building with a door gap in the middle of each wall.</summary>
        static void Building(Transform parent, Vector3 center, float width, float depth, float height)
        {
            var b = WorldFactory.Group("Building", parent);
            b.localPosition = center;
            const float t = 0.4f, door = 2.6f;
            float y = height / 2f;

            // north/south walls (along x)
            float segX = (width - door) / 2f;
            float offX = door / 2f + segX / 2f;
            foreach (float z in new[] { depth / 2f, -depth / 2f })
            {
                WorldFactory.Box("Wall", b, new Vector3(-offX, y, z), new Vector3(segX, height, t), BuildingColor);
                WorldFactory.Box("Wall", b, new Vector3(offX, y, z), new Vector3(segX, height, t), BuildingColor);
            }

            // east/west walls (along z)
            float segZ = (depth - door) / 2f;
            float offZ = door / 2f + segZ / 2f;
            foreach (float x in new[] { width / 2f, -width / 2f })
            {
                WorldFactory.Box("Wall", b, new Vector3(x, y, -offZ), new Vector3(t, height, segZ), BuildingColor);
                WorldFactory.Box("Wall", b, new Vector3(x, y, offZ), new Vector3(t, height, segZ), BuildingColor);
            }

            Reserve(center.x, center.z, Mathf.Max(width, depth) * 0.75f);
        }

        static void Reserve(float x, float z, float r) => reserved.Add(new Vector3(x, z, r));

        static bool IsFree(float x, float z, float r)
        {
            foreach (var a in reserved)
            {
                float dx = a.x - x, dz = a.y - z, min = a.z + r + 1f;
                if (dx * dx + dz * dz < min * min) return false;
            }
            return true;
        }

        static float Range(System.Random rng, float min, float max) =>
            min + (float)rng.NextDouble() * (max - min);
    }
}
