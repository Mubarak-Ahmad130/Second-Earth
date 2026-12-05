using System;
using SecondEarth.Core;
using SecondEarth.Player;
using UnityEngine;

namespace SecondEarth.Combat
{
    // Runs the rifle's magazine, cooldown and scaled effects for one player.
    internal sealed class WeaponController
    {
        public const int Capacity = 30;
        private const float Range = 100f;
        private readonly Inventory inventory;
        private readonly Transform muzzle;
        private readonly ParticleSystem flash, sparks;
        private readonly Light flashLight;
        private readonly LineRenderer tracer;
        private float cooldown, reload, flashTime, tracerTime, combatTime;
        public int Magazine { get; private set; } = Capacity;
        public bool Reloading => reload > 0;
        public bool InCombat => combatTime > 0;
        public event Action Changed;
        public event Action Hit;
        public event Action Fired;

        public WeaponController(Inventory inventory, Transform muzzle, Material glow, Material particle, int magazine = Capacity)
        {
            this.inventory = inventory;
            Magazine = Mathf.Clamp(magazine, 0, Capacity);
            this.muzzle = muzzle;
            flash = MakeParticles(muzzle, "Muzzle Flash", particle, new Color(1f, 0.62f, 0.23f), 0.07f, 0.095f, 4f);
            sparks = MakeParticles(muzzle, "Impact Sparks", particle, new Color(1f, 0.77f, 0.43f), 0.17f, 0.035f, 5f);
            flashLight = muzzle.gameObject.AddComponent<Light>();
            flashLight.type = LightType.Point;
            flashLight.color = new Color(1f, 0.52f, 0.17f);
            flashLight.range = 4f;
            flashLight.intensity = 3.5f;
            flashLight.enabled = false;

            tracer = muzzle.gameObject.AddComponent<LineRenderer>();
            tracer.sharedMaterial = glow;
            tracer.useWorldSpace = true;
            tracer.startWidth = 0.033f;
            tracer.endWidth = 0.012f;
            tracer.positionCount = 2;
            tracer.enabled = false;
        }

        public Vector3 AimPoint(Ray ray) => Cast(ray, Range, out var hit) ? hit.point : ray.GetPoint(Range);

        public void Tick(bool fire, bool reloadPressed, Ray aim, float dt)
        {
            if (dt <= 0f) return;
            cooldown -= dt;
            combatTime -= dt;
            flashTime -= dt;
            tracerTime -= dt;
            flashLight.enabled = flashTime > 0f;
            tracer.enabled = tracerTime > 0f;

            if (Reloading)
            {
                reload = Mathf.Max(0f, reload - dt);
                if (!Reloading)
                {
                    Magazine += inventory.TakeRounds(Capacity - Magazine);
                    Changed?.Invoke();
                }
                return;
            }

            if (reloadPressed && Magazine < Capacity && inventory.Reserve > 0)
            {
                reload = 1.25f;
                AudioManager.Instance.Play("reload");
                Changed?.Invoke();
                return;
            }

            if (fire && cooldown <= 0f && Magazine > 0) Shoot(aim);
        }

        public void ClearEffects()
        {
            flashLight.enabled = tracer.enabled = false;
            flash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void Shoot(Ray aim)
        {
            Magazine--;
            cooldown = 0.16f;
            combatTime = 1f;
            flashTime = 0.045f;
            tracerTime = 0.065f;

            var target = AimPoint(aim);
            var origin = muzzle.position;
            var direction = target - origin;
            // Trace from the rifle base first so a muzzle inside cover cannot shoot through it.
            var start = muzzle.parent.position;
            var barrel = origin - start;
            bool blocked = Cast(new Ray(start, barrel.normalized), barrel.magnitude, out var impact);
            if (blocked || Cast(new Ray(origin, direction.normalized), direction.magnitude + 0.025f, out impact))
            {
                target = impact.point;
                sparks.transform.SetPositionAndRotation(target + impact.normal * 0.025f, Quaternion.LookRotation(impact.normal));
                sparks.Emit(15);
                var damageable = impact.collider.GetComponentInParent<IDamageable>();
                if (damageable?.ApplyDamage(18f) == true) Hit?.Invoke();
            }

            flash.Emit(9);
            flashLight.enabled = true;
            tracer.SetPosition(0, blocked ? start : origin);
            tracer.SetPosition(1, target);
            tracer.enabled = true;
            AudioManager.Instance.Play("rifle");
            Fired?.Invoke();
            Changed?.Invoke();
        }

        private static bool Cast(Ray ray, float distance, out RaycastHit hit) =>
            Physics.Raycast(ray, out hit, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        internal static ParticleSystem MakeParticles(Transform parent, string name, Material material,
            Color color, float lifetime, float size, float speed)
        {
            var item = new GameObject(name);
            item.transform.SetParent(parent, false);
            var system = item.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.startColor = color;
            main.startLifetime = lifetime;
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.45f, size);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.3f, speed);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 35f;
            shape.radius = 0.035f;
            item.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
            system.Play();
            return system;
        }
    }
}
