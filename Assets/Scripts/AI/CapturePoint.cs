using UnityEngine;

namespace SecondEarth.AI
{
    public enum CaptureState { Locked, Hostile, Ready, Capturing, Captured }

    // Owns the uninterrupted capture timer and keeps the tower indicator in sync.
    internal sealed class CapturePoint
    {
        public const float Radius = 4.5f;
        public const float Duration = 15f;
        private readonly Vector3 position;
        private readonly Material beacon;
        private readonly LineRenderer ring;
        private readonly Vector3[] ringPoints = new Vector3[65];
        private float seconds;

        public CaptureState State { get; private set; }
        public float Progress => seconds / Duration;

        public CapturePoint(Vector3 position, Material beacon, LineRenderer ring, Terrain terrain, bool captured)
        {
            this.position = position;
            this.beacon = beacon;
            this.ring = ring;
            for (int i = 0; i < ringPoints.Length; i++)
            {
                float angle = i / (float)(ringPoints.Length - 1) * Mathf.PI * 2f;
                var point = position + new Vector3(Mathf.Sin(angle) * Radius, 0, Mathf.Cos(angle) * Radius);
                ringPoints[i] = ZoneManager.GroundPoint(terrain, point) - position + Vector3.up * 0.28f;
            }
            SetState(captured ? CaptureState.Captured : CaptureState.Locked);
        }

        public bool Contains(Vector3 player)
        {
            var offset = player - position;
            return Mathf.Abs(offset.y) < 3f && new Vector2(offset.x, offset.z).sqrMagnitude <= Radius * Radius;
        }

        public void Unlock()
        {
            if (State == CaptureState.Locked) SetState(CaptureState.Hostile);
        }

        public void ClearHostiles()
        {
            if (State == CaptureState.Hostile) SetState(CaptureState.Ready);
        }

        public void Interrupt()
        {
            if (State == CaptureState.Capturing) SetState(CaptureState.Ready);
        }

        public bool Tick(Vector3 player, bool interact, float dt)
        {
            if (!Contains(player))
            {
                Interrupt();
                return false;
            }
            if (State == CaptureState.Ready && interact)
            {
                SetState(CaptureState.Capturing);
                return false;
            }
            if (State != CaptureState.Capturing) return false;
            seconds = Mathf.Min(Duration, seconds + dt);
            if (seconds < Duration)
            {
                DrawRing(Progress);
                return false;
            }
            SetState(CaptureState.Captured);
            return true;
        }

        private void SetState(CaptureState state)
        {
            State = state;
            seconds = state == CaptureState.Captured ? Duration : 0f;
            Color color = state switch
            {
                CaptureState.Hostile => new Color32(255, 59, 59, 255),
                CaptureState.Ready => new Color32(255, 191, 20, 255),
                CaptureState.Capturing => new Color32(53, 224, 255, 255),
                CaptureState.Captured => new Color32(61, 255, 138, 255),
                _ => new Color32(61, 69, 82, 255)
            };
            beacon.SetColor("_BaseColor", color);
            beacon.SetColor("_EmissionColor", color * 2f);
            ring.startColor = ring.endColor = color;
            ring.enabled = state == CaptureState.Capturing;
            if (ring.enabled) DrawRing(0f);
        }

        private void DrawRing(float progress)
        {
            float end = progress * (ringPoints.Length - 1);
            int wholeSegments = Mathf.Min(ringPoints.Length - 2, Mathf.FloorToInt(end));
            ring.positionCount = wholeSegments + 2;
            for (int i = 0; i <= wholeSegments; i++) ring.SetPosition(i, ringPoints[i]);
            ring.SetPosition(wholeSegments + 1,
                Vector3.Lerp(ringPoints[wholeSegments], ringPoints[wholeSegments + 1], end - wholeSegments));
        }
    }
}
