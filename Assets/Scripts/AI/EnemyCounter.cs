using System;
using System.Collections.Generic;

namespace SecondEarth.AI
{
    // Tracks registered encounter members and exposes the clear condition for Phase 4.
    public sealed class EnemyCounter
    {
        private readonly HashSet<EnemyAI> living = new();
        private bool sealedRoster;
        public int Alive => living.Count;
        public int Defeated { get; private set; }
        public bool IsCleared { get; private set; }
        public event Action Cleared;

        internal void Register(EnemyAI enemy)
        {
            if (!sealedRoster) living.Add(enemy);
        }

        internal void SealRoster(bool complete) => sealedRoster = complete;

        internal void ReportDeath(EnemyAI enemy)
        {
            if (!living.Remove(enemy)) return;
            Defeated++;
            if (!sealedRoster || Alive != 0 || IsCleared) return;
            IsCleared = true;
            Cleared?.Invoke();
        }
    }
}
