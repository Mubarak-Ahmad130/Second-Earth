using System;
using UnityEngine;

namespace SecondEarth.Player
{
    // Tracks oxygen and reports time spent at zero to the gameplay coordinator.
    public sealed class OxygenSystem
    {
        public const float Maximum = 100f;
        public const float WarningThreshold = 25f;
        public float Current { get; private set; }
        public bool IsLow => Current < WarningThreshold;
        public event Action<float> Changed;
        public event Action<float> DepletedFor;

        public OxygenSystem(float initial = Maximum) => Current = Mathf.Clamp(initial, 0f, Maximum);

        public void Tick(float seconds, bool moving, bool sprinting, bool combat, bool refilling)
        {
            if (seconds <= 0f) return;
            if (refilling)
            {
                Set(Current + 10f * seconds);
                return;
            }

            float movementRate = sprinting ? 0.8f : moving ? 0.4f : 0.2f;
            float rate = combat ? 1f : movementRate;
            float timeAtZero = seconds - Current / rate;
            Set(Current - rate * seconds);
            if (timeAtZero > 0f) DepletedFor?.Invoke(timeAtZero);
        }

        public bool UseTank()
        {
            if (Current >= Maximum) return false;
            Set(Current + 40f);
            return true;
        }

        private void Set(float value)
        {
            float clamped = Mathf.Clamp(value, 0f, Maximum);
            if (Current == clamped) return;
            Current = clamped;
            Changed?.Invoke(Current);
        }
    }
}
