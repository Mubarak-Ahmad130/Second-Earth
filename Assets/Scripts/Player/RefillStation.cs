using UnityEngine;

namespace SecondEarth.Player
{
    // Provides a safe refill area while the station is active.
    public sealed class RefillStation : MonoBehaviour
    {
        [Header("Safe area")]
        [Tooltip("Enable automatic oxygen refill inside the station radius.")]
        [SerializeField] private bool active = true;
        [Tooltip("Horizontal radius of the safe refill area in metres.")]
        [SerializeField, Min(0.5f)] private float radius = 2.15f;

        public bool Contains(Vector3 position)
        {
            var offset = position - transform.position;
            return active && isActiveAndEnabled && Mathf.Abs(offset.y) < 2.3f &&
                Vector3.ProjectOnPlane(offset, Vector3.up).sqrMagnitude <= radius * radius;
        }
    }
}
