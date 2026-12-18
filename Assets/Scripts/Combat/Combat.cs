using System.Collections.Generic;
using UnityEngine;

namespace MobileFPS
{
    public static class Combat
    {
        static readonly RaycastHit[] buffer = new RaycastHit[32];

        /// <summary>Raycast that skips colliders belonging to <paramref name="ignoreRoot"/> (the shooter).</summary>
        public static bool Raycast(Vector3 origin, Vector3 dir, float range, Transform ignoreRoot, out RaycastHit best)
        {
            int n = Physics.RaycastNonAlloc(origin, dir, buffer, range, ~0, QueryTriggerInteraction.Ignore);
            best = default;
            float bestDist = float.MaxValue;
            bool found = false;
            for (int i = 0; i < n; i++)
            {
                var h = buffer[i];
                if (ignoreRoot != null && h.collider.transform.IsChildOf(ignoreRoot)) continue;
                if (h.distance < bestDist)
                {
                    bestDist = h.distance;
                    best = h;
                    found = true;
                }
            }
            return found;
        }

        /// <summary>Random direction inside a cone of <paramref name="spreadDeg"/> around basis.forward.</summary>
        public static Vector3 Spread(Transform basis, float spreadDeg)
        {
            Vector2 r = Random.insideUnitCircle * Mathf.Tan(spreadDeg * Mathf.Deg2Rad);
            return (basis.forward + basis.right * r.x + basis.up * r.y).normalized;
        }

        /// <summary>Resolve a hit collider to a Health and a damage multiplier.</summary>
        public static Health Resolve(Collider c, float headshotMultiplier, out float multiplier, out bool head)
        {
            multiplier = 1f;
            head = false;
            var hb = c.GetComponent<HitBox>();
            if (hb != null)
            {
                if (hb.IsHead)
                {
                    multiplier = headshotMultiplier;
                    head = true;
                }
                return hb.Owner;
            }
            return c.GetComponentInParent<Health>();
        }
    }

    public static class Effects
    {
        static readonly Queue<GameObject> holes = new Queue<GameObject>();

        public static void Tracer(Vector3 from, Vector3 to, Color color, float width = 0.025f)
        {
            var go = new GameObject("Tracer");
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.SetPosition(0, from);
            lr.SetPosition(1, to);
            lr.startWidth = width;
            lr.endWidth = width * 0.5f;
            lr.sharedMaterial = WorldFactory.Mat(color);
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            Object.Destroy(go, 0.04f);
        }

        public static void Impact(Vector3 point, Vector3 normal, bool flesh)
        {
            var spark = WorldFactory.Prim(PrimitiveType.Sphere, "Spark", null, point + normal * 0.02f,
                Vector3.one * (flesh ? 0.2f : 0.12f),
                flesh ? new Color(0.7f, 0.05f, 0.05f) : new Color(1f, 0.85f, 0.5f), false);
            Object.Destroy(spark, 0.06f);

            if (flesh) return;
            var hole = WorldFactory.Prim(PrimitiveType.Cube, "BulletHole", null, point + normal * 0.006f,
                new Vector3(0.08f, 0.08f, 0.01f), new Color(0.08f, 0.08f, 0.08f), false);
            hole.transform.rotation = Quaternion.LookRotation(normal);
            Object.Destroy(hole, 8f);
            holes.Enqueue(hole);
            while (holes.Count > 40)
            {
                var old = holes.Dequeue();
                if (old != null) Object.Destroy(old);
            }
        }

        public static void Flash(Vector3 position, float size = 0.15f)
        {
            var f = WorldFactory.Prim(PrimitiveType.Sphere, "Flash", null, position, Vector3.one * size,
                new Color(1f, 0.8f, 0.3f), false);
            Object.Destroy(f, 0.05f);
        }
    }
}
