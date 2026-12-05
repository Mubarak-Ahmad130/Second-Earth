using System;
using SecondEarth.Combat;
using SecondEarth.Core;
using SecondEarth.Player;
using UnityEngine;
using UnityEngine.AI;

namespace SecondEarth.AI
{
    // Runs patrol, pursuit and telegraphed melee against a single player target.
    [DisallowMultipleComponent, RequireComponent(typeof(NavMeshAgent), typeof(CapsuleCollider))]
    public sealed class EnemyAI : MonoBehaviour, IDamageable
    {
        public enum State { Patrol, Chase, Attack, SearchReturn, Dead }

        private EnemyConfig config;
        private PlayerMotor target;
        private Health health;
        private NavMeshAgent agent;
        private CapsuleCollider hitbox;
        private CreatureVisuals visuals;
        private Transform[] waypoints;
        private EnemyCounter counter;
        private Action<Vector3> playerHit;
        private NavMeshQueryFilter filter;
        private Vector3 home, lastSeen, sightEnd;
        private int waypoint;
        private float elapsed, remaining, recovery, repath, deathTime;
        private bool visible, returning;

        public State CurrentState { get; private set; }
        internal bool CountsForEncounter => counter != null;
        public float HealthFraction => health == null ? 0f : health.Current / health.Capacity;
        internal Vector3 BarPosition => transform.position + Vector3.up * (hitbox.height + 0.25f);
        internal bool Engaged => CurrentState is State.Chase or State.Attack ||
            (CurrentState == State.SearchReturn && !returning);

        private Vector3 Chest => transform.position + hitbox.center;

        internal bool Initialize(EnemyConfig settings, PlayerMotor player, Transform[] route, NavMeshQueryFilter navigation,
            EnemyCounter roster, Action<Vector3> onPlayerHit, Material template, Material particles, Texture2D dissolve)
        {
            config = settings;
            target = player;
            waypoints = route;
            filter = navigation;
            counter = roster;
            playerHit = onPlayerHit;
            home = transform.position;
            bool warrior = config.body == EnemyConfig.Body.Warrior;
            agent = GetComponent<NavMeshAgent>();
            agent.enabled = false;
            agent.agentTypeID = filter.agentTypeID;
            agent.areaMask = filter.areaMask;
            agent.radius = warrior ? 0.48f : 0.30f;
            agent.height = warrior ? 2.25f : 1.72f;
            agent.acceleration = config.acceleration;
            agent.angularSpeed = warrior ? 330f : 620f;
            agent.stoppingDistance = 0.25f;
            agent.speed = config.speed * config.patrolFraction;
            agent.enabled = true;
            if (!agent.isOnNavMesh)
            {
                agent.enabled = false;
                return false;
            }

            hitbox = GetComponent<CapsuleCollider>();
            hitbox.height = agent.height;
            hitbox.radius = warrior ? 0.59f : 0.35f;
            hitbox.center = Vector3.up * (hitbox.height * 0.5f);
            health = new Health(config.health, config.health);
            health.Died += Die;
            visuals = new CreatureVisuals(transform, warrior, template, particles, dissolve);
            counter?.Register(this);
            return true;
        }

        public bool ApplyDamage(float amount)
        {
            if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing ||
                health == null || !health.IsAlive) return false;
            if (!health.ApplyDamage(amount)) return false;

            AudioManager.Instance.Play("enemy-hit");
            visuals.Flash();
            return true;
        }

        internal void SetMovementAllowed(bool allowed)
        {
            if (agent != null && agent.enabled && agent.isOnNavMesh)
                agent.isStopped = !allowed || CurrentState == State.Attack;
        }

        internal void Tick(float dt)
        {
            if (dt <= 0f || health == null) return;
            if (CurrentState == State.Dead)
            {
                deathTime += dt;
                visuals.SetDeath(deathTime);
                if (deathTime >= CreatureVisuals.DeathDuration) Destroy(gameObject);
                return;
            }
            if (!agent.isOnNavMesh || !target.Health.IsAlive) return;

            elapsed += dt;
            repath -= dt;
            recovery = Mathf.Max(0f, recovery - dt);
            sightEnd = target.transform.position + Vector3.up * (target.ViewHeight * 0.72f);
            float distance = Vector3.Distance(Chest, sightEnd);
            visible = distance <= config.sightRange && HasClearStrikeLine();
            if (visible) lastSeen = target.transform.position;
            bool inReach = visible && distance <= config.attackRange;

            switch (CurrentState)
            {
                case State.Patrol:
                    if (visible) EnterChase();
                    else Patrol();
                    break;
                case State.Chase:
                    if (!visible) EnterSearch();
                    else if (inReach && recovery <= 0f) EnterAttack();
                    else
                    {
                        agent.isStopped = inReach;
                        if (inReach) FaceTarget(dt);
                        else SetDestination(lastSeen, 2.5f);
                    }
                    break;
                case State.Attack:
                    FaceTarget(dt);
                    remaining -= dt;
                    if (remaining <= 0f)
                    {
                        // Re-evaluate both reach and cover at impact, after the telegraph.
                        if (inReach && target.ApplyDamage(config.damage))
                        {
                            playerHit(transform.position);
                            AudioManager.Instance.Play("melee-hit");
                        }
                        recovery = config.cooldown;
                        if (visible) EnterChase();
                        else EnterSearch();
                    }
                    break;
                case State.SearchReturn:
                    if (visible) EnterChase();
                    else SearchOrReturn(dt);
                    break;
            }

            visuals.SetLocomotion(agent.isStopped ? 0f : agent.velocity.magnitude / config.speed, elapsed);
            visuals.SetAttack(CurrentState == State.Attack ? 1f - remaining / config.windup : 0f, recovery, config.cooldown);
            visuals.TickFlash(dt);
        }

        private bool HasClearStrikeLine() =>
            !Physics.Linecast(Chest, sightEnd, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        private void Patrol()
        {
            if (waypoints.Length == 0) return;
            var position = waypoints[waypoint].position;
            if (Reached(position)) waypoint = (waypoint + 1) % waypoints.Length;
            SetDestination(waypoints[waypoint].position, 1.5f);
        }

        private void EnterChase()
        {
            if (CurrentState == State.Patrol || (CurrentState == State.SearchReturn && returning))
                AudioManager.Instance.Play("growl");
            CurrentState = State.Chase;
            agent.speed = config.speed;
            agent.isStopped = false;
            repath = 0f;
        }

        private void EnterAttack()
        {
            CurrentState = State.Attack;
            agent.isStopped = true;
            remaining = config.windup;
        }

        private void EnterSearch()
        {
            CurrentState = State.SearchReturn;
            returning = false;
            remaining = config.searchTime;
            agent.isStopped = false;
            agent.ResetPath();
            repath = 0f;
        }

        private void SearchOrReturn(float dt)
        {
            remaining -= dt;
            if (!returning && remaining <= 0f)
            {
                returning = true;
                agent.speed = config.speed * config.patrolFraction;
                agent.ResetPath();
                repath = 0f;
            }
            var destination = returning ? (waypoints.Length == 0 ? home : waypoints[waypoint].position) : lastSeen;
            if (returning && Reached(destination)) CurrentState = State.Patrol;
            else if (!Reached(destination)) SetDestination(destination, returning ? 1.5f : 2.5f);
        }

        private bool Reached(Vector3 destination) => (destination - transform.position).sqrMagnitude < 0.65f * 0.65f;

        private void SetDestination(Vector3 position, float sampleRadius)
        {
            if (repath > 0f) return;
            repath = 0.2f;
            if (NavMesh.SamplePosition(position, out var sample, sampleRadius, filter))
                agent.SetDestination(sample.position);
        }

        private void FaceTarget(float dt)
        {
            var direction = Vector3.ProjectOnPlane(sightEnd - transform.position, Vector3.up);
            if (direction.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction),
                    agent.angularSpeed * dt);
        }

        private void Die()
        {
            if (CurrentState == State.Dead) return;
            CurrentState = State.Dead;
            agent.enabled = false;
            hitbox.enabled = false;
            visible = false;
            visuals.Burst();
            AudioManager.Instance.Play("enemy-death");
            counter?.ReportDeath(this);
        }

        private void OnDestroy() => visuals?.Dispose();

        private void OnDrawGizmosSelected()
        {
            if (config == null || hitbox == null) return;
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(Chest, config.sightRange);
            Gizmos.color = visible ? Color.green : Color.red;
            Gizmos.DrawLine(Chest, sightEnd);
            Gizmos.DrawWireSphere(Chest, config.attackRange);
            Gizmos.color = Color.cyan;
            for (int i = 0; i < waypoints.Length; i++)
            {
                var point = waypoints[i].position;
                Gizmos.DrawSphere(point, 0.18f);
                Gizmos.DrawLine(point, waypoints[(i + 1) % waypoints.Length].position);
            }
        }
    }
}
