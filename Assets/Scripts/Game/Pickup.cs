using System.Collections.Generic;
using UnityEngine;

namespace MobileFPS
{
    public enum PickupType { Ammo, Health }

    /// <summary>Ammo box or medkit. Collected by walking over it.</summary>
    public class Pickup : MonoBehaviour
    {
        public static readonly List<Pickup> All = new List<Pickup>();

        public PickupType Type { get; private set; }
        float expireAt;
        Vector3 basePos;

        /// <param name="lifetime">Seconds before it disappears; 0 = never.</param>
        public static Pickup Spawn(PickupType type, Vector3 position, Transform parent, float lifetime)
        {
            var go = new GameObject(type + "Pickup");
            go.transform.SetParent(parent, false);
            go.transform.position = position + Vector3.up * 0.5f;
            var t = go.transform;

            if (type == PickupType.Ammo)
            {
                WorldFactory.Prim(PrimitiveType.Cube, "Box", t, Vector3.zero, new Vector3(0.5f, 0.3f, 0.35f),
                    new Color(0.35f, 0.42f, 0.2f), false);
                WorldFactory.Prim(PrimitiveType.Cube, "Band", t, Vector3.zero, new Vector3(0.52f, 0.08f, 0.37f),
                    new Color(0.95f, 0.8f, 0.2f), false);
            }
            else
            {
                var red = new Color(0.85f, 0.1f, 0.1f);
                WorldFactory.Prim(PrimitiveType.Cube, "Box", t, Vector3.zero, Vector3.one * 0.45f,
                    new Color(0.95f, 0.95f, 0.95f), false);
                WorldFactory.Prim(PrimitiveType.Cube, "Cross", t, Vector3.zero, new Vector3(0.3f, 0.1f, 0.47f), red, false);
                WorldFactory.Prim(PrimitiveType.Cube, "Cross", t, Vector3.zero, new Vector3(0.1f, 0.3f, 0.47f), red, false);
                WorldFactory.Prim(PrimitiveType.Cube, "Cross", t, Vector3.zero, new Vector3(0.47f, 0.1f, 0.3f), red, false);
                WorldFactory.Prim(PrimitiveType.Cube, "Cross", t, Vector3.zero, new Vector3(0.47f, 0.3f, 0.1f), red, false);
            }

            var p = go.AddComponent<Pickup>();
            p.Type = type;
            p.basePos = go.transform.position;
            p.expireAt = lifetime > 0f ? Time.time + lifetime : float.MaxValue;
            return p;
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Update()
        {
            transform.Rotate(0f, 90f * Time.deltaTime, 0f, Space.World);
            transform.position = basePos + Vector3.up * (Mathf.Sin(Time.time * 2f) * 0.1f);
            if (Time.time > expireAt)
            {
                Destroy(gameObject);
                return;
            }

            var pc = PlayerController.Instance;
            if (pc == null || pc.Health.IsDead) return;
            Vector3 d = pc.transform.position - basePos;
            if (Mathf.Abs(d.y) > 2.2f) return;
            d.y = 0f;
            if (d.sqrMagnitude > 1.6f * 1.6f) return;

            if (Type == PickupType.Ammo)
            {
                if (!pc.Weapons.AddAmmo()) return;
                if (HUD.Instance != null) HUD.Instance.Feed("+AMMO");
            }
            else
            {
                if (pc.Health.Current >= pc.Health.Max - 0.5f) return;
                pc.Health.Heal(50f);
                if (HUD.Instance != null) HUD.Instance.Feed("+HEALTH");
            }
            SoundFx.Play(SoundFx.PickupSound, 0.7f);
            Destroy(gameObject);
        }
    }
}
