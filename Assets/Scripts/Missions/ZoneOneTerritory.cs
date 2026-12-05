using System;
using SecondEarth.AI;
using SecondEarth.Save;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace SecondEarth.Missions
{
    // Builds the tower, gates and Outpost A after the scene has registered its terrain and NavMesh.
    internal sealed class ZoneOneTerritory
    {
        private readonly GameObject arrivalGate, laterGate, flag, outpost;
        public CapturePoint Capture { get; }
        internal Checkpoint Checkpoint { get; }
        public Vector3 TowerPosition { get; }
        public Vector3 OutpostPosition { get; }

        public ZoneOneTerritory(Transform parent, Terrain terrain, ZoneManager zone, Shader lit, Shader unlit,
            Func<Shader, Color, float, Material> material, Func<Vector3, Transform> buildRefill, bool restored)
        {
            var surface = parent.GetComponent<NavMeshSurface>();
            var filter = new NavMeshQueryFilter { agentTypeID = surface != null ? surface.agentTypeID : 0, areaMask = NavMesh.AllAreas };
            TowerPosition = Place("Zone 1 tower", zone != null ? zone.capturePoint : null, ZoneOneLayout.Tower, true);
            OutpostPosition = Place("Outpost A", zone != null ? zone.outpost : null, ZoneOneLayout.Outpost, true);
            var gatePosition = Place("Zone 2 gate", zone != null ? zone.laterGate : null, ZoneOneLayout.Gate, false);

            var frame = material(lit, new Color(0.17f, 0.22f, 0.26f), 0f);
            var cyan = material(lit, new Color(0.1f, 0.76f, 0.95f), 1.8f);
            var gateLamp = material(lit, new Color(0.92f, 0.19f, 0.12f), 1.3f);
            var beacon = material(lit, Color.white, 2f);
            var tower = Root(parent, "Zone 1 Capture Tower", TowerPosition);
            Part(tower, "Foundation", PrimitiveType.Cylinder, new Vector3(0, 0.15f, 0), new Vector3(2.6f, 0.15f, 2.6f), frame);
            Part(tower, "Mast", PrimitiveType.Cube, new Vector3(0, 2.7f, 0), new Vector3(0.7f, 5.4f, 0.7f), frame);
            Part(tower, "Status Beacon", PrimitiveType.Sphere, new Vector3(0, 5.55f, 0), Vector3.one * 1.25f, beacon);
            Part(tower, "Control Terminal", PrimitiveType.Cube, new Vector3(0, 0.98f, -0.53f), new Vector3(0.65f, 0.43f, 0.32f), beacon);

            var ring = Root(tower, "Capture Progress Ring", TowerPosition).gameObject.AddComponent<LineRenderer>();
            ring.useWorldSpace = false;
            ring.sharedMaterial = material(unlit, new Color(0.3f, 1f, 1f), 0f);
            ring.widthMultiplier = 0.16f;
            ring.shadowCastingMode = ShadowCastingMode.Off;
            Capture = new CapturePoint(TowerPosition, beacon, ring, terrain, restored);

            var humanFlag = Root(tower, "Human Flag", TowerPosition);
            Part(humanFlag, "Flag Cloth", PrimitiveType.Cube, new Vector3(0.87f, 4.7f, 0), new Vector3(1.1f, 0.64f, 0.035f), cyan);
            Part(humanFlag, "Flag Stripe", PrimitiveType.Cube, new Vector3(0.87f, 4.7f, 0), new Vector3(1.1f, 0.12f, 0.05f),
                material(lit, Color.white, 0.7f));
            flag = humanFlag.gameObject;

            var station = buildRefill(OutpostPosition);
            station.name = "Outpost A";
            outpost = station.gameObject;
            var field = material(unlit, new Color(0.2f, 0.85f, 1f, 0.19f), 0f);
            field.SetFloat("_Surface", 1f);
            field.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            field.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            field.SetFloat("_ZWrite", 0f);
            field.SetOverrideTag("RenderType", "Transparent");
            field.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            field.renderQueue = (int)RenderQueue.Transparent;
            Part(station, "Protective Energy Dome", PrimitiveType.Sphere, Vector3.zero, new Vector3(6f, 5.5f, 6f), field);
            Part(station, "Checkpoint Beacon", PrimitiveType.Cube, new Vector3(0, 0.16f, 1.1f),
                new Vector3(0.5f, 0.12f, 0.5f), cyan);
            Checkpoint = new Checkpoint(OutpostPosition, restored);

            var tutorialGate = ZoneManager.GroundPoint(terrain, new Vector3(-7.5f, 0f, -24f));
            arrivalGate = BuildGate(parent, terrain, "Zone 1 Access", tutorialGate, frame, gateLamp);
            laterGate = BuildGate(parent, terrain, "Zone 2 Access", gatePosition, frame, gateLamp);
            var nextFlag = Root(parent, "Next Zone Flag", gatePosition);
            Part(nextFlag, "Post", PrimitiveType.Cube, new Vector3(4.8f, 1.8f, 0), new Vector3(0.18f, 3.6f, 0.18f), frame);
            Part(nextFlag, "Flag", PrimitiveType.Cube, new Vector3(5.45f, 3.2f, 0), new Vector3(1.3f, 0.52f, 0.07f), cyan);
            NextZoneFlag = nextFlag.gameObject;
            SetSecured(restored);
            if (restored) UnlockArrival();

            Vector3 Place(string name, Transform marker, Vector3 planned, bool walkable) =>
                ZoneOneLayout.Resolve(name, terrain, marker != null ? marker.position : planned, filter, walkable, parent);
        }

        private GameObject NextZoneFlag { get; }

        public void UnlockArrival() => arrivalGate.SetActive(false);

        public void SetSecured(bool secured)
        {
            flag.SetActive(secured);
            outpost.SetActive(secured);
            NextZoneFlag.SetActive(secured);
            laterGate.SetActive(!secured);
        }

        private static GameObject BuildGate(Transform parent, Terrain terrain, string name, Vector3 position, Material frame, Material glow)
        {
            var root = Root(parent, name, position);
            // A progression barrier spans the playable terrain so the visible gate cannot be bypassed.
            var barrier = root.gameObject.AddComponent<BoxCollider>();
            float width = terrain.terrainData.size.x;
            barrier.center = new Vector3(terrain.transform.position.x + width * 0.5f - position.x, 26f - position.y, 0);
            barrier.size = new Vector3(width + 12f, 140f, 1.25f);
            Part(root, "Gate Panel", PrimitiveType.Cube, new Vector3(0, 1.75f, 0), new Vector3(11f, 3.5f, 0.45f), frame);
            Part(root, "Closed Signal", PrimitiveType.Cube, new Vector3(0, 2.9f, -0.28f), new Vector3(10.5f, 0.23f, 0.1f), glow);
            return root.gameObject;
        }

        private static Transform Root(Transform parent, string name, Vector3 position)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.position = position;
            return root;
        }

        private static void Part(Transform parent, string name, PrimitiveType shape, Vector3 offset, Vector3 scale, Material material)
        {
            var part = GameObject.CreatePrimitive(shape);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = offset;
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = material;
            var collider = part.GetComponent<Collider>();
            collider.enabled = false;
            UnityEngine.Object.Destroy(collider);
        }
    }
}
