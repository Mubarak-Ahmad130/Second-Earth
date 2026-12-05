using SecondEarth.Combat;
using SecondEarth.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SecondEarth.Player
{
    // Moves the capsule in camera space and animates the suit from actual displacement.
    public sealed class PlayerMotor : MonoBehaviour, IDamageable
    {
        private const float Standing = 1.95f;
        private const float Crouched = 1.25f;
        private CharacterController capsule;
        private Transform suit;
        private ICharacterVisuals visuals;
        private float verticalSpeed, strideTime, stepDistance;
        private bool crouchRequested;
        public Health Health { get; private set; }
        public float Speed { get; private set; }
        public bool Sprinting { get; private set; }
        internal float ViewHeight => capsule.height - 0.43f;

        internal void Initialize(Transform avatar, Health health)
        {
            Health = health;
            suit = avatar;
            visuals = new CharacterVisuals(avatar);
            capsule = gameObject.AddComponent<CharacterController>();
            capsule.radius = 0.42f;
            capsule.stepOffset = 0.32f;
            capsule.minMoveDistance = 0f;
            SetHeight(Standing);
        }

        public bool ApplyDamage(float amount) => Health != null && Health.ApplyDamage(amount);

        internal void Tick(Keyboard keys, float yaw, Vector3 aimPoint, bool aim, bool firing, float dt)
        {
            if (dt <= 0f) return;
            if (keys?.cKey.wasPressedThisFrame == true) crouchRequested = !crouchRequested;
            if (crouchRequested) SetHeight(Crouched);
            else if (capsule.height < Standing && CanStand()) SetHeight(Standing);

            float x = Axis(keys?.aKey.isPressed == true, keys?.dKey.isPressed == true);
            float z = Axis(keys?.sKey.isPressed == true, keys?.wKey.isPressed == true);
            var direction = Quaternion.Euler(0f, yaw, 0f) * Vector3.ClampMagnitude(new Vector3(x, 0f, z), 1f);
            bool crouched = capsule.height < Standing;
            bool running = !crouched && !aim && (keys?.leftShiftKey.isPressed == true || keys?.rightShiftKey.isPressed == true);
            float speed = crouched ? 2f : running ? 7f : 4f;

            var facing = aim || firing ? Vector3.ProjectOnPlane(aimPoint - transform.position, Vector3.up) : direction;
            if (facing.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(facing), 1f - Mathf.Exp(-15f * dt));

            if (capsule.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
            if (capsule.isGrounded && !crouched && keys?.spaceKey.wasPressedThisFrame == true) verticalSpeed = 6.5f;
            verticalSpeed -= 19f * dt;
            var before = transform.position;
            var hit = capsule.Move((direction * speed + Vector3.up * verticalSpeed) * dt);
            if ((hit & CollisionFlags.Above) != 0 && verticalSpeed > 0f) verticalSpeed = 0f;

            Speed = Vector3.ProjectOnPlane(transform.position - before, Vector3.up).magnitude / dt;
            Sprinting = running && Speed > 0.12f;
            strideTime += Speed * dt * 0.29f;
            if (capsule.isGrounded && Speed > 0.12f)
            {
                stepDistance += Speed * dt;
                if (stepDistance >= (Sprinting ? 2.6f : 1.65f))
                {
                    stepDistance = 0f;
                    PlayFootstep();
                }
            }
            else stepDistance = 0f;
            visuals.SetLocomotion(capsule.isGrounded ? Speed / 4f : 0f, strideTime);
            var scale = suit.localScale;
            scale.y = Mathf.Lerp(scale.y, crouched ? 0.66f : 1f, 1f - Mathf.Exp(-14f * dt));
            suit.localScale = scale;
        }

        private void PlayFootstep()
        {
            var position = transform.position;
            string sound = "step-sand";
            if (Physics.Raycast(position + Vector3.up * 0.25f, Vector3.down, out var ground, 0.75f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (ground.collider is TerrainCollider)
                {
                    if (MarsWorld.OnServicePad(position)) sound = "step-metal";
                    else if (ground.normal.y < 0.86f) sound = "step-rock";
                }
                else sound = ground.collider.name == "Basalt" ? "step-rock" : "step-metal";
            }
            AudioManager.Instance.Play(sound);
        }

        private bool CanStand()
        {
            float radius = capsule.radius - capsule.skinWidth;
            var origin = transform.position + Vector3.up * (Crouched - radius);
            return !Physics.SphereCast(origin, radius, Vector3.up, out _, Standing - Crouched,
                       Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && !Physics.CheckSphere(origin + Vector3.up * (Standing - Crouched), radius,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        private void SetHeight(float height)
        {
            capsule.height = height;
            capsule.center = Vector3.up * (height * 0.5f);
        }

        private static int Axis(bool negative, bool positive) => (positive ? 1 : 0) - (negative ? 1 : 0);
    }
}
