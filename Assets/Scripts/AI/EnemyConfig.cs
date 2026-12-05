using UnityEngine;

namespace SecondEarth.AI
{
    // All encounter variants run the same AI and take their tuning from these assets.
    [CreateAssetMenu(menuName = "SecondEarth/Enemy Config")]
    public sealed class EnemyConfig : ScriptableObject
    {
        public enum Body { Scout, Warrior }

        [Header("Creature")]
        [Tooltip("Selects the procedural silhouette and eye color.")]
        public Body body;
        [Tooltip("Maximum hit points. Uses the shared Health system.")]
        [Min(1f)] public float health = 40f;
        [Tooltip("Damage per successful melee strike.")]
        [Min(1f)] public float damage = 8f;

        [Header("Navigation and sight")]
        [Tooltip("Maximum pursuit speed in meters per second.")]
        [Min(0.1f)] public float speed = 5f;
        [Tooltip("Agent acceleration in meters per second squared.")]
        [Min(0.1f)] public float acceleration = 14f;
        [Tooltip("Patrol speed as a fraction of pursuit speed.")]
        [Range(0.1f, 1f)] public float patrolFraction = 0.45f;
        [Tooltip("Maximum distance for detecting a visible player.")]
        [Min(1f)] public float sightRange = 13f;
        [Tooltip("Seconds to investigate the last seen position before returning to patrol.")]
        [Min(0.1f)] public float searchTime = 3f;

        [Header("Melee")]
        [Tooltip("Maximum distance from the creature's chest to the player's torso when the strike lands.")]
        [Min(0.5f)] public float attackRange = 1.65f;
        [Tooltip("Seconds between the attack telegraph and the strike.")]
        [Min(0.1f)] public float windup = 0.36f;
        [Tooltip("Seconds of recovery after a strike, including a miss.")]
        [Min(0.2f)] public float cooldown = 1.15f;

        internal bool IsValid => System.Enum.IsDefined(typeof(Body), body) && health > 0f && damage > 0f &&
            speed > 0f && acceleration > 0f && patrolFraction > 0f && patrolFraction <= 1f &&
            sightRange >= attackRange && attackRange >= 0.5f && searchTime > 0f && windup > 0f && cooldown >= 0.2f;
    }
}
