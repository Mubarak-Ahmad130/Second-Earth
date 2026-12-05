using SecondEarth.Core;
using UnityEngine;

namespace SecondEarth.Player
{
    // Orbits the player and sweeps a volume large enough to enclose the near plane.
    internal sealed class ShoulderCamera
    {
        private readonly Camera camera;
        private readonly PlayerMotor player;
        private float pitch = 9f, recoil, armLength;
        public float Yaw { get; private set; }

        public ShoulderCamera(Camera camera, PlayerMotor player)
        {
            this.camera = camera;
            this.player = player;
            Yaw = player.transform.eulerAngles.y;
            camera.nearClipPlane = 0.04f;
            Place(false, 0f);
        }

        public void Look(Vector2 delta, float dt)
        {
            float sensitivity = 0.13f * Settings.Sensitivity;
            Yaw = Mathf.Repeat(Yaw + delta.x * sensitivity, 360f);
            pitch = Mathf.Clamp(pitch - delta.y * sensitivity, -55f, 68f);
            recoil = Mathf.MoveTowards(recoil, 0f, 12f * dt);
        }

        public Ray AimRay => camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

        public void Kick() => recoil = Mathf.Min(4f, recoil + 1.15f);

        public void Place(bool aiming, float dt, bool correctAfterMovement = false)
        {
            if (!correctAfterMovement)
                camera.fieldOfView = dt == 0f ? 54f :
                    Mathf.Lerp(camera.fieldOfView, aiming ? 39f : 56f, 1f - Mathf.Exp(-14f * dt));
            var orbit = Quaternion.Euler(pitch - recoil, Yaw, 0f);
            var pivot = player.transform.position + Vector3.up * player.ViewHeight;
            var offset = orbit * new Vector3(aiming ? 0.67f : 0.78f, 0.06f, aiming ? -2.15f : -4.1f);
            var direction = offset.normalized;

            float near = camera.nearClipPlane;
            float halfHeight = Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * 0.5f) * near;
            float radius = Mathf.Max(0.19f, Mathf.Sqrt(near * near + halfHeight * halfHeight * (1f + camera.aspect * camera.aspect)));
            float limit = offset.magnitude;
            if (Physics.SphereCast(pivot, radius, direction, out var hit, limit,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                limit = Mathf.Max(0f, hit.distance - 0.035f);

            if (correctAfterMovement) armLength = Mathf.Min(armLength, limit);
            else armLength = dt == 0f ? limit :
                Mathf.Min(limit, Mathf.Lerp(armLength, offset.magnitude, 1f - Mathf.Exp(-12f * dt)));
            camera.transform.SetPositionAndRotation(pivot + direction * armLength, orbit);
        }
    }
}
