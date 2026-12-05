using System;
using System.Collections.Generic;
using SecondEarth.Player;
using SecondEarth.UI;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace SecondEarth.AI
{
    // Assembles Zone 1 from scene-authored waypoint groups and owns its encounter roster.
    [DisallowMultipleComponent]
    public sealed class ZoneManager : MonoBehaviour
    {
        [Header("Zone 1 encounters")]
        [Tooltip("Patrol groups. Each group's first child is the spawn and subsequent children complete the loop.")]
        public Transform[] scoutRoutes;
        [Tooltip("Warrior patrol group beside the capture tower.")]
        public Transform warriorRoute;
        [Tooltip("Terrain placement marker for the Zone 1 tower.")]
        public Transform capturePoint;
        [Header("Capture progression")]
        [Tooltip("NavMesh-snapped marker for the Outpost A refill and checkpoint.")]
        public Transform outpost;
        [Tooltip("Terrain marker for the Zone 2 gate on the route past Outpost A.")]
        public Transform laterGate;
        [Tooltip("Shared Scout tuning asset.")]
        public EnemyConfig scout;
        [Tooltip("Shared Warrior tuning asset.")]
        public EnemyConfig warrior;
        [Tooltip("URP Lit template retaining the emission and alpha clip variants for creature effects.")]
        public Material creatureMaterial;

        private readonly List<EnemyAI> enemies = new();
        private PlayerMotor player;
        private CombatHud combatHud;
        private Material particles;
        private Texture2D dissolve;
        private NavMeshQueryFilter filter;
        public EnemyCounter Counter { get; } = new();

        public bool HasCaptureLayout() => capturePoint != null && outpost != null && laterGate != null &&
            capturePoint.parent == outpost.parent && capturePoint.parent == laterGate.parent &&
            outpost != laterGate && outpost != capturePoint && laterGate != capturePoint &&
            outpost.position.z > capturePoint.position.z && laterGate.position.z > outpost.position.z &&
            Vector3.Distance(outpost.position, capturePoint.position) > CapturePoint.Radius + 2f;

        internal bool InCombat
        {
            get
            {
                foreach (var enemy in enemies)
                    if (enemy != null && enemy.Engaged) return true;
                return false;
            }
        }

        public bool HasCompleteLayout()
        {
            if (scout == null || warrior == null || !scout.IsValid || !warrior.IsValid ||
                scout.body != EnemyConfig.Body.Scout || warrior.body != EnemyConfig.Body.Warrior ||
                creatureMaterial == null || capturePoint == null || !capturePoint.IsChildOf(transform) ||
                scoutRoutes == null || scoutRoutes.Length is < 3 or > 4) return false;

            var routes = new HashSet<Transform>();
            foreach (var route in Routes())
                if (route == null || !route.IsChildOf(transform) || route.childCount < 2 || !routes.Add(route)) return false;
            return true;
        }

        public IEnumerable<Transform> Routes()
        {
            if (scoutRoutes != null)
                foreach (var route in scoutRoutes) yield return route;
            yield return warriorRoute;
        }

        internal Vector3? EncounterTarget(Vector3 from)
        {
            Vector3? nearest = null;
            float distance = float.PositiveInfinity;
            foreach (var enemy in enemies)
            {
                if (enemy == null || enemy.HealthFraction <= 0f || !enemy.CountsForEncounter) continue;
                var position = enemy.transform.position;
                float sqrDistance = (position - from).sqrMagnitude;
                if (sqrDistance >= distance) continue;
                nearest = position;
                distance = sqrDistance;
            }
            return nearest;
        }

        internal void Build(Terrain terrain, PlayerMotor target, CombatHud hud, Shader particleShader)
        {
            var surface = GetComponent<NavMeshSurface>();
            if (!HasCompleteLayout() || surface == null || surface.navMeshData == null)
            {
                Debug.LogError("Zone 1 is missing its encounter layout or baked NavMesh. Run SecondEarth > Auto Setup Everything.", this);
                return;
            }

            player = target;
            combatHud = hud;
            particles = new Material(particleShader);
            dissolve = CreatureVisuals.MakeDissolveTexture();
            filter = new NavMeshQueryFilter { agentTypeID = surface.agentTypeID, areaMask = NavMesh.AllAreas };
            int expected = scoutRoutes.Length + 1;
            foreach (var route in Routes())
            {
                var waypoints = new Transform[route.childCount];
                for (int i = 0; i < waypoints.Length; i++) waypoints[i] = route.GetChild(i);
                var floor = GroundPoint(terrain, waypoints[0].position);
                if (TrySampleGround(terrain, floor, filter, 1.5f, out var spawn) ||
                    TrySampleGround(terrain, floor, filter, 12f, out spawn))
                    Spawn(route.name, route == warriorRoute ? warrior : scout, spawn, waypoints, Counter);
                else
                    Debug.LogError($"Zone 1 spawn '{route.name}' has no nearby ground NavMesh at {floor:F2}.", route);
            }
            Counter.SealRoster(Counter.Alive == expected);
        }

        public bool CanSpawnTestEnemy => player != null && player.Health.IsAlive && !Counter.IsCleared;

        public bool SpawnTestEnemy()
        {
            if (!CanSpawnTestEnemy) return false;
            var forward = player.transform.forward;
            var origin = player.transform.position;
            var terrain = transform.Find("Mars Terrain").GetComponent<Terrain>();
            foreach (float angle in new[] { 0f, 45f, -45f, 90f, -90f, 180f })
            {
                var preferred = GroundPoint(terrain, origin + Quaternion.Euler(0f, angle, 0f) * forward * 5f);
                if (!TrySampleGround(terrain, preferred, filter, 1.5f, out var spawn)) continue;
                if (Physics.CheckCapsule(spawn + Vector3.up * 0.48f, spawn + Vector3.up * 1.36f,
                    0.35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                return Spawn("Test Scout", scout, spawn, Array.Empty<Transform>(), null);
            }
            return false;
        }

        private bool Spawn(string name, EnemyConfig config, Vector3 position, Transform[] route, EnemyCounter counter)
        {
            var root = new GameObject(name);
            root.SetActive(false);
            root.transform.SetParent(transform);
            root.transform.position = position;
            var enemy = root.AddComponent<EnemyAI>();
            root.GetComponent<NavMeshAgent>().enabled = false;
            root.SetActive(true);
            if (!enemy.Initialize(config, player, route, filter, counter, combatHud.PlayerHit, creatureMaterial, particles, dissolve))
            {
                Destroy(root);
                Debug.LogError($"Could not bind '{name}' to the Zone 1 NavMesh.", this);
                return false;
            }
            enemies.Add(enemy);
            combatHud.Track(enemy);
            return true;
        }

        internal void Tick(float dt)
        {
            if (player == null) return;
            for (int i = 0; i < enemies.Count && player.Health.IsAlive; i++)
                if (enemies[i] != null) enemies[i].Tick(dt);
            enemies.RemoveAll(enemy => enemy == null);
        }

        internal void RemoveTestEnemies()
        {
            foreach (var enemy in enemies)
            {
                if (enemy == null || enemy.CountsForEncounter) continue;
                enemy.gameObject.SetActive(false);
                Destroy(enemy.gameObject);
            }
        }

        internal void SetMovementAllowed(bool allowed)
        {
            foreach (var enemy in enemies)
                if (enemy != null) enemy.SetMovementAllowed(allowed);
        }

        public static Vector3 GroundPoint(Terrain terrain, Vector3 point)
        {
            point.y = terrain.SampleHeight(point) + terrain.transform.position.y;
            return point;
        }

        public static bool TrySampleGround(Terrain terrain, Vector3 point, NavMeshQueryFilter filter, float radius, out Vector3 position)
        {
            var floor = GroundPoint(terrain, point);
            if (NavMesh.SamplePosition(floor, out var hit, radius, filter) &&
                Mathf.Abs(hit.position.y - GroundPoint(terrain, hit.position).y) < 1.25f)
            {
                position = hit.position;
                return true;
            }
            position = default;
            return false;
        }

        private void OnDestroy()
        {
            if (particles != null) Destroy(particles);
            if (dissolve != null) Destroy(dissolve);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            foreach (var route in Routes())
            {
                if (route == null) continue;
                for (int i = 0; i < route.childCount; i++)
                {
                    var point = route.GetChild(i).position;
                    Gizmos.DrawWireSphere(point, 0.22f);
                    Gizmos.DrawLine(point, route.GetChild((i + 1) % route.childCount).position);
                }
            }
            if (capturePoint != null) Gizmos.DrawWireSphere(capturePoint.position, CapturePoint.Radius);
            if (outpost != null) Gizmos.DrawWireSphere(outpost.position, 2f);
            if (laterGate != null) Gizmos.DrawWireCube(laterGate.position + Vector3.up * 2f, new Vector3(12f, 4f, 1f));
        }
    }
}
