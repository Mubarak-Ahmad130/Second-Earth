using System;
using SecondEarth.Combat;
using UnityEngine;

namespace SecondEarth.Player
{
    // Owns hit points independently of the source of damage or healing.
    public sealed class Health : IDamageable
    {
        public const float Maximum = 100f;
        public float Capacity { get; }
        public float Current { get; private set; }
        public bool IsAlive => Current > 0f;
        public event Action<float> Changed;
        public event Action Died;

        public Health(float initial = Maximum, float capacity = Maximum)
        {
            Capacity = Mathf.Max(1f, capacity);
            Current = Mathf.Clamp(initial, 0f, Capacity);
        }

        public bool ApplyDamage(float amount)
        {
            if (!IsAlive || amount <= 0f) return false;
            Current = Mathf.Max(0f, Current - amount);
            Changed?.Invoke(Current);
            if (!IsAlive) Died?.Invoke();
            return true;
        }

        public bool UseMedkit()
        {
            if (!IsAlive || Current >= Capacity) return false;
            Current = Mathf.Min(Capacity, Current + 35f);
            Changed?.Invoke(Current);
            return true;
        }
    }
}
