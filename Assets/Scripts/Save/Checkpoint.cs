using UnityEngine;

namespace SecondEarth.Save
{
    // Detects entry into an active checkpoint without writing a save every frame.
    internal sealed class Checkpoint
    {
        private readonly Vector3 position;
        private bool wasInside;

        public Checkpoint(Vector3 position, bool restored)
        {
            this.position = position;
            wasInside = restored;
        }

        public bool Entered(Vector3 player)
        {
            bool inside = (player - position).sqrMagnitude <= 2f * 2f;
            bool entered = inside && !wasInside;
            wasInside = inside;
            return entered;
        }
    }
}
