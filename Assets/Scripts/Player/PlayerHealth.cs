using UnityEngine;

namespace MobileFPS
{
    /// <summary>Player-specific health behaviour: damage feedback, hit direction, regeneration, death.</summary>
    public class PlayerHealth : MonoBehaviour
    {
        public float regenDelay = 5f;
        public float regenPerSecond = 10f;

        /// <summary>0..1 strength of the red damage overlay.</summary>
        public float DamageFlash { get; private set; }
        /// <summary>Angle of the last attacker relative to where the player faces (degrees, + = right).</summary>
        public float LastHitAngle { get; private set; }
        /// <summary>Seconds left to show the hit direction indicator.</summary>
        public float HitIndicatorTime { get; private set; }

        Health health;
        Vector3 lastSource;
        float lastDamageTime = -99f;

        void Awake()
        {
            health = GetComponent<Health>();
            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }

        void OnDestroy()
        {
            if (health == null) return;
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
        }

        void OnDamaged(float amount, Vector3 source)
        {
            DamageFlash = Mathf.Min(1f, DamageFlash + amount / 30f);
            lastDamageTime = Time.time;
            lastSource = source;
            HitIndicatorTime = 1f;
            SoundFx.Play(SoundFx.Hurt, 0.7f);
        }

        void OnDied()
        {
            if (GameManager.Instance != null) GameManager.Instance.OnPlayerDied();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            DamageFlash = Mathf.MoveTowards(DamageFlash, 0f, dt * 1.5f);
            HitIndicatorTime = Mathf.MoveTowards(HitIndicatorTime, 0f, dt);

            Vector3 to = lastSource - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f) LastHitAngle = Vector3.SignedAngle(transform.forward, to, Vector3.up);

            var gm = GameManager.Instance;
            if (gm != null && gm.IsPlaying && !health.IsDead && Time.time - lastDamageTime > regenDelay)
                health.Heal(regenPerSecond * dt);
        }
    }
}
