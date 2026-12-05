using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SecondEarth.Core
{
    // Builds the same Mars terrain and props from a seed on every launch.
    public sealed class MarsWorld
    {
        public static readonly Vector3[] Landmarks = {
            new(0, 0, -34), new(-27, 0, 0), new(-10, 0, 34),
            new(26, 0, 49), new(45, 0, 71), new(64, 0, 96)
        };
        private static readonly Color Rust = new(0.39f, 0.13f, 0.08f);
        private static readonly Color Sand = new(0.68f, 0.32f, 0.16f);
        private static readonly Vector3 HangarSite = new(9, 0, -35);
        private readonly Transform root;

        // The pad is decorative, so footsteps identify its footprint without adding a collider.
        internal static bool OnServicePad(Vector3 position) =>
            Mathf.Abs(position.x - HangarSite.x) <= 3.5f && Mathf.Abs(position.z - HangarSite.z) <= 3f;
        private readonly System.Random random = new(2150);
        private readonly Shader lit;
        private readonly Shader unlit;
        private readonly Shader terrainShader;
        private readonly Shader particleShader;

        public MarsWorld(Transform root, Shader lit, Shader unlit, Shader terrainShader = null, Shader particleShader = null)
        {
            this.root = root;
            this.lit = lit;
            this.unlit = unlit != null ? unlit : lit;
            this.terrainShader = terrainShader;
            this.particleShader = particleShader != null ? particleShader : lit;
        }

        public Camera MakeCamera(VolumeProfile profile)
        {
            var camera = new GameObject("Cinematic Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            camera.transform.SetParent(root);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.16f, 0.075f, 0.095f);
            camera.farClipPlane = 900f;
            camera.fieldOfView = 54f;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            if (profile != null)
            {
                var volume = new GameObject("Mars Post Processing").AddComponent<Volume>();
                volume.transform.SetParent(root);
                volume.isGlobal = true;
                volume.sharedProfile = profile;
            }
            return camera;
        }

        public void Build(bool landing = false)
        {
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.45f, 0.20f, 0.17f);
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.006f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.53f, 0.33f, 0.36f);
            RenderSettings.ambientEquatorColor = new Color(0.36f, 0.19f, 0.16f);
            RenderSettings.ambientGroundColor = new Color(0.20f, 0.09f, 0.10f);
            var sun = new GameObject("Dusk Sun").AddComponent<Light>();
            sun.transform.SetParent(root);
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(18, 132, 0);
            sun.color = new Color(1, 0.65f, 0.43f);
            sun.intensity = 2.1f;
            sun.shadows = LightShadows.Soft;

            BuildTerrainAndCover(CreateTerrainData(), decorate: true, cullRocks: landing);
            if (!landing) ParticleCloud("Airborne Dust", new Vector3(5, 12, -7), new Vector3(108, 24, 88), 105, new Color(1, 0.48f, 0.24f, 0.55f));
        }

        // The Editor bake and the runtime scene use the same seeded collision geometry.
        public Terrain BuildTerrainAndCover(TerrainData data, bool decorate, bool cullRocks = false)
        {
            var corner = TerrainCorner;
            if (decorate)
                data.terrainLayers = new[] {
                    new TerrainLayer { diffuseTexture = TextureFor(Sand, Rust), tileSize = new Vector2(12, 12) }
                };
            var terrain = Terrain.CreateTerrainGameObject(data);
            terrain.name = "Mars Terrain";
            terrain.transform.SetParent(root);
            terrain.transform.position = corner;
            var terrainSurface = terrain.GetComponent<Terrain>();
            terrainSurface.drawInstanced = true;
            if (terrainShader != null) terrainSurface.materialTemplate = new Material(terrainShader);
            var rock = MaterialFor(Rust);
            var lightRock = MaterialFor(Sand);
            for (int i = 0; i < 250; i++)
            {
                var point = new Vector3(Range(-165, 165), 0, Range(-149, 176));
                if (RouteDistance(point) < 10f) continue;
                float size = Range(0.45f, 4.8f);
                point.y = terrainSurface.SampleHeight(point) + corner.y + size * 0.08f;
                var chunk = Primitive("Basalt", PrimitiveType.Cube, point, new Vector3(size, size * Range(0.42f, 0.9f), size * 0.75f), i % 4 == 0 ? lightRock : rock);
                // Keep collision on its original layer while culling distant renderers.
                if (cullRocks) CullVisual(chunk);
                chunk.transform.rotation = Quaternion.Euler(Range(-26, 26), Range(0, 360), Range(-24, 24));
            }

            BuildOutpost(new Vector3(20, 0, 21), terrainSurface, corner.y);
            BuildOutpost(Landmarks[2], terrainSurface, corner.y);
            BuildOutpost(Landmarks[4], terrainSurface, corner.y);
            return terrainSurface;
        }

        public static Vector3 TerrainCorner => new(-180, -12, -165);

        public static TerrainData CreateTerrainData()
        {
            const int resolution = 257;
            const float extent = 360f;
            var corner = TerrainCorner;
            var data = new TerrainData { heightmapResolution = resolution, size = new Vector3(extent, 64, extent) };
            var heights = new float[resolution, resolution];
            for (int z = 0; z < resolution; z++)
            for (int x = 0; x < resolution; x++)
            {
                var position = new Vector3(corner.x + extent * x / (resolution - 1), 0, corner.z + extent * z / (resolution - 1));
                float noise = Mathf.PerlinNoise(position.x * 0.011f + 7, position.z * 0.011f + 19);
                float ridge = 1 - Mathf.Abs(2 * Mathf.PerlinNoise(position.x * 0.023f + 3, position.z * 0.023f) - 1);
                float grit = Mathf.PerlinNoise(position.x * 0.071f + 14, position.z * 0.071f);
                float height = 6 + noise * 22 + ridge * ridge * 10 + grit * 3;
                height += Crater(position, new Vector3(67, 0, -28), 25) + Crater(position, new Vector3(-72, 0, 50), 28);
                heights[z, x] = Mathf.Clamp01(Mathf.Lerp(12, height, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(8, 23, RouteDistance(position)))) / 64f);
            }
            data.SetHeights(0, 0, heights);
            return data;
        }

        public GameObject Ship(Vector3 at)
        {
            var ship = new GameObject("Ares Lander");
            ship.transform.SetParent(root);
            ship.transform.position = at;
            var metal = MaterialFor(new Color(0.17f, 0.21f, 0.27f));
            var rim = MaterialFor(new Color(0.29f, 0.48f, 0.53f), 1.2f);
            Part(ship.transform, "Hull", PrimitiveType.Capsule, new Vector3(0, 1.8f, 0), new Vector3(5.2f, 2.9f, 5.2f), metal);
            Part(ship.transform, "Cockpit", PrimitiveType.Sphere, new Vector3(0, 2.3f, -2.2f), new Vector3(2.4f, 1.1f, 0.9f), rim);
            foreach (float side in new[] { -1f, 1f })
            {
                Part(ship.transform, "Wing", PrimitiveType.Cube, new Vector3(side * 3, 1.45f, 0), new Vector3(3, 0.45f, 2.3f), metal);
                Part(ship.transform, "Engine", PrimitiveType.Cylinder, new Vector3(side * 3.7f, 0.9f, 0), new Vector3(1.1f, 0.6f, 1.1f), rim);
            }
            Part(ship.transform, "Hatch", PrimitiveType.Cube, new Vector3(0, 1.15f, -2.3f), new Vector3(1.08f, 1.6f, 0.18f), metal);
            return ship;
        }

        public GameObject Soldier(Vector3 at)
        {
            var soldier = new GameObject("Colonist");
            soldier.transform.SetParent(root);
            soldier.transform.position = at;
            var suit = MaterialFor(new Color(0.53f, 0.48f, 0.39f));
            var dark = MaterialFor(new Color(0.09f, 0.12f, 0.16f));
            var visor = MaterialFor(new Color(0.12f, 0.7f, 0.85f), 2.5f);
            Part(soldier.transform, "Suit", PrimitiveType.Capsule, new Vector3(0, 1.04f, 0), new Vector3(0.62f, 0.48f, 0.40f), suit);
            Part(soldier.transform, "Helmet", PrimitiveType.Sphere, new Vector3(0, 1.69f, 0), Vector3.one * 0.51f, suit);
            Part(soldier.transform, "Visor", PrimitiveType.Sphere, new Vector3(0, 1.70f, -0.20f), new Vector3(0.43f, 0.21f, 0.19f), visor);
            Part(soldier.transform, "Oxygen Tank", PrimitiveType.Capsule, new Vector3(0, 1.12f, 0.26f), new Vector3(0.35f, 0.42f, 0.27f), dark);
            foreach (float side in new[] { -1f, 1f })
            {
                string limbSide = side < 0 ? " Left" : " Right";
                Part(soldier.transform, "Arm" + limbSide, PrimitiveType.Capsule, new Vector3(side * 0.38f, 1.08f, 0), new Vector3(0.17f, 0.34f, 0.19f), suit);
                Part(soldier.transform, "Leg" + limbSide, PrimitiveType.Capsule, new Vector3(side * 0.17f, 0.41f, 0), new Vector3(0.23f, 0.4f, 0.23f), dark);
            }
            return soldier;
        }

        public void Sky(bool orbit, Shader skyShader = null)
        {
            var earth = MaterialFor(Color.white, flat: true);
            var image = new Texture2D(256, 128);
            for (int y = 0; y < image.height; y++)
            for (int x = 0; x < image.width; x++)
            {
                float nx = x / 256f, ny = y / 128f;
                float continent = Mathf.PerlinNoise(nx * 7 + 3, ny * 5 + 9) + Mathf.PerlinNoise(nx * 18, ny * 12) * 0.26f;
                float clouds = Mathf.PerlinNoise(nx * 14 + 4, ny * 16);
                var ground = continent > 0.66f ? new Color(0.26f, 0.49f, 0.36f) : new Color(0.075f, 0.25f, 0.56f);
                float polar = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.34f, 0.5f, Mathf.Abs(ny - 0.5f)));
                float shade = Mathf.Lerp(0.28f, 1f, Mathf.Clamp01(Mathf.Sin(nx * 2 * Mathf.PI + 0.45f) + 0.43f));
                image.SetPixel(x, y, Color.Lerp(ground, new Color(0.76f, 0.86f, 0.90f), Mathf.Max(polar, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.58f, 0.89f, clouds)))) * shade);
            }
            image.Apply();
            if (earth != null)
            {
                if (earth.HasProperty("_BaseMap")) earth.SetTexture("_BaseMap", image);
                else if (earth.HasProperty("_MainTex")) earth.SetTexture("_MainTex", image);
            }
            if (orbit)
            {
                Primitive("Earth", PrimitiveType.Sphere, Vector3.zero, Vector3.one * 10, earth);
                var stars = MaterialFor(new Color(0.65f, 0.78f, 1f), flat: true);
                for (int i = 0; i < 65; i++)
                    Primitive("Star", PrimitiveType.Sphere, new Vector3(Range(-42, 42), Range(-26, 26), 22), Vector3.one * Range(0.04f, 0.15f), stars);
                return;
            }
            var skyMaterial = skyShader != null
                ? new Material(skyShader)
                : MaterialFor(new Color(0.25f, 0.09f, 0.13f), 1.4f);
            // The custom shader already renders the back faces of the dome.
            // A Lit fallback needs its culling flipped to render from the inside.
            if (skyMaterial != null && skyShader == null && skyMaterial.HasProperty("_Cull"))
                skyMaterial.SetFloat("_Cull", (float)CullMode.Front);
            if (skyMaterial != null)
            {
                var dome = Primitive("Mars Sky", PrimitiveType.Sphere, Vector3.zero, Vector3.one * 1120, skyMaterial);
                dome.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                Object.Destroy(dome.GetComponent<Collider>());
            }
            Primitive("Earth", PrimitiveType.Sphere, new Vector3(56, 69, 218), Vector3.one * 32, earth);
            var moon = MaterialFor(new Color(0.53f, 0.37f, 0.35f), flat: true);
            Primitive("Phobos", PrimitiveType.Sphere, new Vector3(127, 91, 190), Vector3.one * 9, moon);
            Primitive("Deimos", PrimitiveType.Sphere, new Vector3(-80, 72, 234), Vector3.one * 6, moon);
            Primitive("Sun Disk", PrimitiveType.Sphere, new Vector3(-72, 56, 242), Vector3.one * 27,
                MaterialFor(new Color(1.3f, 0.41f, 0.09f), flat: true));
        }

        public ParticleSystem ParticleCloud(string name, Vector3 position, Vector3 dimensions, float rate, Color color)
        {
            var cloud = new GameObject(name).AddComponent<ParticleSystem>();
            cloud.transform.SetParent(root, false);
            cloud.transform.position = position;
            cloud.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = cloud.main;
            main.startLifetime = 4f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.15f);
            main.startColor = color;
            main.startSpeed = 1.1f;
            main.maxParticles = 500;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emitter = cloud.emission;
            emitter.rateOverTime = rate;
            var shape = cloud.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = dimensions;
            var material = CreateMaterial(particleShader, particleShader == lit ? color : Color.white);
            if (material != null) cloud.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
            cloud.Play();
            return cloud;
        }

        // Adds noninteractive scenery clear of the mission markers and baked collision.
        internal void DressLanding(Terrain terrain, Vector3 outpost)
        {
            var navy = MaterialFor(new Color32(11, 16, 32, 255));
            var oxide = MaterialFor(new Color32(122, 46, 29, 255));
            var sand = MaterialFor(new Color32(217, 160, 102, 255));
            var lamp = MaterialFor(new Color32(53, 224, 255, 255), 2.6f);
            var hangar = Group("Ares Field Hangar", HangarSite);
            Dress(hangar, "Service back wall", PrimitiveType.Cube, new Vector3(0, 1.9f, 2.8f), new Vector3(7, 3.8f, 0.3f), navy);
            Dress(hangar, "Service canopy", PrimitiveType.Cube, new Vector3(0, 3.9f, 0), new Vector3(7, 0.35f, 6), oxide);
            for (int side = -1; side <= 1; side += 2)
                Dress(hangar, "Support", PrimitiveType.Cube, new Vector3(side * 3.3f, 1.9f, 0), new Vector3(0.26f, 3.8f, 6), navy);
            Dress(hangar, "Service lamp", PrimitiveType.Cube, new Vector3(0, 3.64f, -2.8f), new Vector3(5, 0.07f, 0.15f), lamp);
            Dress(hangar, "Landing pad", PrimitiveType.Cube, new Vector3(0, 0.03f, 0), new Vector3(7, 0.06f, 6), navy);
            var rover = Group("Survey Rover", new Vector3(8, 0, -28));
            Dress(rover, "Chassis", PrimitiveType.Cube, new Vector3(0, 0.75f, 0), new Vector3(1.55f, 0.53f, 2.65f), sand);
            Dress(rover, "Cab", PrimitiveType.Cube, new Vector3(0, 1.17f, -0.44f), new Vector3(1.28f, 0.54f, 0.86f), navy);
            for (int side = -1; side <= 1; side += 2)
            for (int axle = -1; axle <= 1; axle += 2)
                Dress(rover, "Wheel", PrimitiveType.Cylinder, new Vector3(side * 0.86f, 0.4f, axle * 0.84f),
                    new Vector3(0.79f, 0.16f, 0.79f), navy).transform.localRotation = Quaternion.Euler(0, 0, 90);

            var wreck = Group("Abandoned Survey Shuttle", new Vector3(-38, 0, 5));
            wreck.localRotation = Quaternion.Euler(11, 38, -18);
            Dress(wreck, "Burned Hull", PrimitiveType.Capsule, new Vector3(0, 0.96f, 0), new Vector3(2.7f, 2.8f, 1.65f), oxide)
                .transform.localRotation = Quaternion.Euler(90, 0, 0);
            Dress(wreck, "Broken Foil", PrimitiveType.Cube, new Vector3(1.9f, 0.65f, 0.6f), new Vector3(2.4f, 0.16f, 1.6f), navy);
            var relic = Group("Alien Survey Stones", new Vector3(-34, 0, 14));
            for (int i = 0; i < 4; i++)
            {
                float height = 2.5f + i * 0.65f;
                Dress(relic, "Basalt Spire", PrimitiveType.Cube, new Vector3(i * 1.7f, height * 0.5f, i * 0.4f),
                    new Vector3(0.9f, height, 0.85f), oxide).transform.localRotation = Quaternion.Euler(0, i * 27, -9);
            }
            var relay = Group("Outpost Supply Relay", outpost + new Vector3(-5.2f, 0, 0));
            Dress(relay, "Dish mast", PrimitiveType.Cylinder, new Vector3(0, 1.45f, 0), new Vector3(0.24f, 1.45f, 0.24f), navy);
            Dress(relay, "Dish", PrimitiveType.Sphere, new Vector3(0, 3.05f, 0), new Vector3(1.75f, 0.28f, 1.75f), sand)
                .transform.localRotation = Quaternion.Euler(27, 0, -25);
            Dress(relay, "Relay lamp", PrimitiveType.Sphere, new Vector3(0, 3.45f, 0), Vector3.one * 0.24f, lamp);
            for (int i = 0; i < 3; i++)
            {
                var cargo = Group("Marked Cargo", new Vector3(6 + i * 1.4f, 0, -31));
                Dress(cargo, "Cargo crate", PrimitiveType.Cube, new Vector3(0, 0.41f, 0), new Vector3(0.8f, 0.82f, 0.8f), navy);
                Dress(cargo, "Fuel barrel", PrimitiveType.Cylinder, new Vector3(0, 0.45f, 1), new Vector3(0.46f, 0.45f, 0.46f), oxide);
                Dress(cargo, "Cargo stripe", PrimitiveType.Cube, new Vector3(0, 0.6f, -0.406f), new Vector3(0.65f, 0.09f, 0.02f), sand);
            }

            Transform Group(string name, Vector3 position)
            {
                var item = new GameObject(name).transform;
                item.SetParent(root, false);
                item.position = SecondEarth.AI.ZoneManager.GroundPoint(terrain, position);
                return item;
            }
        }

        private GameObject Dress(Transform parent, string name, PrimitiveType shape, Vector3 offset, Vector3 scale, Material material)
        {
            var item = Part(parent, name, shape, offset, scale, material);
            var collider = item.GetComponent<Collider>();
            collider.enabled = false;
            Object.Destroy(collider);
            int layer = LayerMask.NameToLayer(MarsAtmosphere.DecorationLayer);
            if (layer >= 0) item.layer = layer;
            return item;
        }

        private static void CullVisual(GameObject item)
        {
            int layer = LayerMask.NameToLayer(MarsAtmosphere.DecorationLayer);
            if (layer < 0) return;
            var visual = new GameObject("Basalt mesh") { layer = layer };
            visual.transform.SetParent(item.transform, false);
            visual.AddComponent<MeshFilter>().sharedMesh = item.GetComponent<MeshFilter>().sharedMesh;
            var renderer = item.GetComponent<MeshRenderer>();
            visual.AddComponent<MeshRenderer>().sharedMaterial = renderer.sharedMaterial;
            renderer.enabled = false;
        }

        private void BuildOutpost(Vector3 position, Terrain terrain, float baseHeight)
        {
            position.y = terrain.SampleHeight(position) + baseHeight;
            var frame = MaterialFor(new Color(0.15f, 0.16f, 0.19f));
            var neon = MaterialFor(new Color(0.12f, 0.67f, 0.82f), 2.5f);
            Primitive("Habitat", PrimitiveType.Cube, position + new Vector3(0, 1.8f, 0), new Vector3(9, 3.6f, 5), frame);
            Primitive("Window Band", PrimitiveType.Cube, position + new Vector3(0, 2.35f, -2.52f), new Vector3(7, 0.3f, 0.08f), neon);
            Primitive("Antenna", PrimitiveType.Cylinder, position + new Vector3(3, 5.3f, 0), new Vector3(0.16f, 2.2f, 0.16f), frame);
            Primitive("Beacon", PrimitiveType.Sphere, position + new Vector3(3, 7.55f, 0), Vector3.one * 0.35f, neon);
        }

        private GameObject Part(Transform parent, string name, PrimitiveType shape, Vector3 position, Vector3 scale, Material material)
        {
            var part = Primitive(name, shape, Vector3.zero, scale, material);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            return part;
        }

        private GameObject Primitive(string name, PrimitiveType shape, Vector3 position, Vector3 scale, Material material)
        {
            var item = GameObject.CreatePrimitive(shape);
            item.name = name;
            item.transform.SetParent(root);
            item.transform.position = position;
            item.transform.localScale = scale;
            if (material != null) item.GetComponent<Renderer>().sharedMaterial = material;
            return item;
        }

        private Material MaterialFor(Color color, float glow = 0, bool flat = false)
            => CreateMaterial(flat ? unlit : lit, color, glow);

        private static Material CreateMaterial(Shader shader, Color color, float glow = 0)
        {
            if (shader == null) return null;
            var material = new Material(shader) { enableInstancing = true };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            else if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (glow > 0 && material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * glow);
            }
            return material;
        }

        private static Texture2D TextureFor(Color a, Color b)
        {
            var texture = new Texture2D(64, 64);
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                float grain = Mathf.PerlinNoise(x * 0.22f, y * 0.22f);
                texture.SetPixel(x, y, Color.Lerp(a, b, grain * 0.76f));
            }
            texture.Apply();
            return texture;
        }

        private static float Crater(Vector3 point, Vector3 center, float radius)
        {
            float d = Vector3.Distance(point, center) / radius;
            return -9 * (1 - Mathf.SmoothStep(0, 1, d)) + 4 * Mathf.Exp(-Mathf.Pow((d - 0.9f) / 0.14f, 2f));
        }

        private static float RouteDistance(Vector3 point)
        {
            float nearest = float.PositiveInfinity;
            for (int i = 1; i < Landmarks.Length; i++)
            {
                var start = Landmarks[i - 1];
                var segment = Landmarks[i] - start;
                float t = Mathf.Clamp01(Vector3.Dot(point - start, segment) / segment.sqrMagnitude);
                nearest = Mathf.Min(nearest, Vector3.Distance(point, start + segment * t));
            }
            return nearest;
        }

        private float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
    }
}
