using UnityEngine;
using UnityEngine.AI;

namespace SecondEarth.AI
{
    // Shares the fixed Phase 4 coordinates and terrain repair rules between setup and play.
    public static class ZoneOneLayout
    {
        public const string TowerMarker = "Capture Tower Placement";
        public const string OutpostMarker = "Outpost A Placement";
        public const string GateMarker = "Zone 2 Gate Placement";
        public static readonly Vector3 Tower = new(-19f, 0f, 18f);
        public static readonly Vector3 Outpost = new(-13.5f, 0f, 27f);
        public static readonly Vector3 Gate = new(7f, 0f, 41f);

        public static Vector3 Resolve(string name, Terrain terrain, Vector3 planned, NavMeshQueryFilter filter,
            bool walkable, Object context)
        {
            var floor = ZoneManager.GroundPoint(terrain, planned);
            if (!walkable) return floor;
            if (ZoneManager.TrySampleGround(terrain, floor, filter, 2f, out var point)) return point;
            for (int step = 0; step <= 8; step++)
            {
                var candidate = Vector3.Lerp(floor, new Vector3(-27f, 0f, 0f), step / 8f);
                if (!ZoneManager.TrySampleGround(terrain, candidate, filter, 3f, out point)) continue;
                Debug.Log($"{name}: repaired placement {floor:F2} to {point:F2} on the Mars NavMesh.", context);
                return point;
            }
            Debug.LogError($"{name}: no ground NavMesh near {floor:F2} or toward Zone 1. Using terrain at {floor:F2}.", context);
            return floor;
        }
    }
}
