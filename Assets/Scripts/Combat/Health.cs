using System;
using UnityEngine;

namespace MobileFPS
{
    /// <summary>Hit points for the player and enemies.</summary>
    public class Health : MonoBehaviour
    {
        public float Max = 100f;
        public float Current { get; private set; }
        public bool IsDead => Current <= 0f;

        /// <summary>(amount, attacker position)</summary>
        public event Action<float, Vector3> Damaged;
        public event Action Died;

        void Awake()
        {
            Current = Max;
        }

        public void Init(float max)
        {
            Max = max;
            Current = max;
        }

        public void TakeDamage(float amount, Vector3 sourcePosition)
        {
            if (IsDead || amount <= 0f) return;
            Current = Mathf.Max(0f, Current - amount);
            Damaged?.Invoke(amount, sourcePosition);
            if (Current <= 0f) Died?.Invoke();
        }

        public void Heal(float amount)
        {
            if (IsDead || amount <= 0f) return;
            Current = Mathf.Min(Max, Current + amount);
        }
    }
}
