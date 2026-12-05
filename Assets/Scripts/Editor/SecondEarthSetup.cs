using System;
using System.IO;
using System.Linq;
using SecondEarth.AI;
using SecondEarth.Core;
using SecondEarth.Cutscene;
using SecondEarth.Player;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace SecondEarth.Editor
{
    // Generates the campaign scenes and checks their assets from the menu or batch mode.
    public static class SecondEarthSetup
    {
        private const string Output = "Assets/SecondEarthGenerated";
        private const string Scenes = Output + "/Scenes";
        private const string ProfilePath = Output + "/MarsDusk.asset";
        private const string SequencePath = Output + "/IntroShots.asset";
        private const string NavMeshPath = Output + "/MarsNavigation.asset";
        private const string TerrainPath = Output + "/MarsHeights.asset";
        private const string Enemies = Output + "/Enemies";
        private const string Props = Output + "/Prefabs";
        private const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
        private const string TmpFontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        private const string TmpPackageName = "TMP Essential Resources";
        private const string TmpArchive = "Package Resources/" + TmpPackageName + ".unitypackage";
        private const string UrpShaders = "Packages/com.unity.render-pipelines.universal/Shaders/";
        private const string MarsSkyPath = "Assets/Shaders/MarsDusk.shader";
        private static bool importingTmp;
        private static readonly string[] Names = { "MainMenu", "Cutscene_Intro", "Mars_Level1", "Cutscene_Ending" };

        [MenuItem("SecondEarth/Auto Setup Everything")]
        public static void AutoSetupEverything() => RequestSetup(Names[0]);

        [MenuItem("SecondEarth/Rebuild Zone Layout")]
        public static void RebuildZoneLayout() => RequestSetup("Mars_Level1");

        // The batch process stays alive for the deferred TMP import and exits after setup.
        public static void AutoSetupBatch() => RequestSetup(Names[0], exitWhenDone: true);

        private static void RequestSetup(string finalScene, bool exitWhenDone = false)
        {
            if (importingTmp) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            try
            {
                var font = FindFont(reportMissing: true);
                if (font != null)
                    FinishSetup(font, finalScene, exitWhenDone);
                else
                    ImportTmp(result => FinishSetup(result, finalScene, exitWhenDone));
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                if (exitWhenDone) EditorApplication.Exit(1);
            }
        }

        private static void FinishSetup(TMP_FontAsset font, string finalScene, bool exitWhenDone)
        {
            try
            {
                if (font != null) Generate(font, finalScene);
                if (exitWhenDone) EditorApplication.Exit(font != null ? 0 : 1);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                if (exitWhenDone) EditorApplication.Exit(1);
            }
        }

        private static void Generate(TMP_FontAsset font, string finalScene)
        {
            EnsureFolder("Assets", "SecondEarthGenerated");
            EnsureFolder(Output, "Scenes");
            EnsureTagsAndLayers();

            var urpLit = FindShader("Universal Render Pipeline/Lit", UrpShaders + "Lit.shader");
            var urpUnlit = FindShader("Universal Render Pipeline/Unlit", UrpShaders + "Unlit.shader");
            var urpParticles = FindShader("Universal Render Pipeline/Particles/Unlit", UrpShaders + "Particles/ParticlesUnlit.shader");
            var pipelineDefault = GraphicsSettings.currentRenderPipeline?.defaultMaterial?.shader;
            if (pipelineDefault != null && ShaderUtil.ShaderHasError(pipelineDefault))
                pipelineDefault = null;
            var lit = urpLit ?? pipelineDefault ?? urpUnlit ?? urpParticles;
            if (lit != null && urpLit == null)
                Debug.Log($"Second Earth setup: using '{lit.name}' in place of URP/Lit.");
            var unlit = urpUnlit ?? lit;
            var particles = urpParticles ?? lit;
            var sky = FindShader("Second Earth/Mars Dusk", MarsSkyPath);
            var terrain = FindShader("Universal Render Pipeline/Terrain/Lit", UrpShaders + "Terrain/TerrainLit.shader") ?? lit;
            var ui = FindShader("UI/Default") ?? FindShader("Sprites/Default") ?? lit;

            EnsureFolder(Output, "Prefabs");
            BuildPrefabs(lit, unlit);
            EnsureFolder(Output, "Enemies");
            var scout = LoadEnemyConfig("Scout", EnemyConfig.Body.Scout);
            var warrior = LoadEnemyConfig("Warrior", EnemyConfig.Body.Warrior);
            var creatureMaterial = BuildCreatureMaterial(urpLit);
            var volume = BuildVolume();
            var intro = BuildSequence();
            for (int i = 0; i < Names.Length; i++)
            {
                string path = PathFor(Names[i]);
                bool existing = AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null;
                var scene = existing
                    ? EditorSceneManager.OpenScene(path)
                    : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var entry = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PhaseOneScene>(true)).FirstOrDefault();
                if (entry == null) entry = new GameObject("Second Earth Scene").AddComponent<PhaseOneScene>();
                entry.kind = (PhaseOneScene.SceneKind)i;
                entry.font = font;
                entry.lit = lit;
                entry.unlit = unlit;
                entry.profile = volume;
                entry.sky = sky;
                entry.terrainShader = terrain;
                entry.particleShader = particles;
                entry.uiShader = ui;
                entry.intro = i == 1 ? intro : null;
                if (entry.kind == PhaseOneScene.SceneKind.Landing)
                {
                    if (entry.GetComponent<LandingGameplay>() == null) entry.gameObject.AddComponent<LandingGameplay>();
                    var zone = BuildZone(entry.transform, scout, warrior, creatureMaterial);
                    BakeLandingNavigation(entry.gameObject, zone);
                }
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene, path))
                    throw new IOException($"Could not write scene {path}.");
            }

            RegisterBuildScenes();
            AssetDatabase.SaveAssets();
            ValidateProject();
            EditorSceneManager.OpenScene(PathFor(finalScene));
        }

        [MenuItem("SecondEarth/Validate Project")]
        public static void ValidateProject()
        {
            var enabled = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            if (!enabled.Take(Names.Length).SequenceEqual(Names.Select(PathFor)))
                throw new InvalidOperationException("The four generated scenes must lead the enabled build scenes in menu, intro, landing, ending order.");
            var intro = AssetDatabase.LoadAssetAtPath<CutsceneSequence>(SequencePath);
            if (intro == null || intro.shots == null || intro.shots.Length < 4 ||
                intro.shots.Any(shot => shot == null || shot.duration <= 0 || string.IsNullOrWhiteSpace(shot.subtitle)))
                throw new InvalidOperationException("The intro requires four or more complete shots.");
            if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset)
                throw new InvalidOperationException("An active Universal Render Pipeline asset is required.");
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath) == null)
                throw new InvalidOperationException("The Mars volume profile is missing.");
            if (AssetDatabase.LoadAssetAtPath<UnityEngine.AI.NavMeshData>(NavMeshPath) == null ||
                AssetDatabase.LoadAssetAtPath<GameObject>(Props + "/Ares Lander.prefab") == null ||
                AssetDatabase.LoadAssetAtPath<GameObject>(Props + "/Colonist.prefab") == null)
                throw new InvalidOperationException("Navigation and cinematic prefabs must be generated.");
            if (FindFont(reportMissing: true) == null) throw new InvalidOperationException("TextMeshPro Essential Resources could not be validated.");
            foreach (string name in Names)
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(PathFor(name)) == null)
                    throw new FileNotFoundException("Generated scene is missing.", PathFor(name));
            ValidateLanding();
            Debug.Log("Second Earth validation passed. Scene order, intro, URP, TMP landing gameplay, and Zone 1 encounter wiring are present.");
        }

        private static void ValidateLanding()
        {
            var playerSettings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset").FirstOrDefault();
            if (playerSettings == null ||
                new SerializedObject(playerSettings).FindProperty("activeInputHandler")?.intValue != 1)
                throw new InvalidOperationException("Active Input Handling must be set to Input System Package (New).");

            var preview = EditorSceneManager.OpenPreviewScene(PathFor("Mars_Level1"));
            try
            {
                var entries = preview.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<PhaseOneScene>(true)).ToArray();
                var layouts = preview.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<LandingGameplay>(true)).ToArray();
                if (entries.Length != 1 || entries[0].kind != PhaseOneScene.SceneKind.Landing ||
                    layouts.Length != 1 || layouts[0].gameObject != entries[0].gameObject ||
                    !layouts[0].enabled || !layouts[0].gameObject.activeInHierarchy || !layouts[0].HasCompleteLayout())
                    throw new InvalidOperationException("Mars_Level1 requires one active landing entry with a spawn, station and all three pickup types in both areas.");

                var entry = entries[0];
                var zones = preview.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ZoneManager>(true)).ToArray();
                var surfaces = preview.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<NavMeshSurface>(true)).ToArray();
                if (zones.Length != 1 || zones[0].gameObject != entry.gameObject || !zones[0].enabled ||
                    !zones[0].HasCompleteLayout() || !IsUrpShader(zones[0].creatureMaterial.shader) ||
                    !zones[0].creatureMaterial.IsKeywordEnabled("_ALPHATEST_ON") ||
                    !zones[0].creatureMaterial.IsKeywordEnabled("_EMISSION") ||
                    surfaces.Length != 1 || surfaces[0].gameObject != entry.gameObject || !surfaces[0].enabled ||
                    surfaces[0].collectObjects != CollectObjects.Children ||
                    surfaces[0].useGeometry != NavMeshCollectGeometry.PhysicsColliders ||
                    surfaces[0].navMeshData == null || AssetDatabase.GetAssetPath(surfaces[0].navMeshData) != NavMeshPath)
                    throw new InvalidOperationException("Mars_Level1 needs one active Zone 1 layout, creature material and collider-baked NavMeshSurface. Run Auto Setup Everything.");
                if (entry.font == null || entry.profile == null ||
                    !IsUrpShader(entry.lit) || !IsUrpShader(entry.unlit) || !IsUrpShader(entry.particleShader))
                    throw new InvalidOperationException("Mars_Level1 is missing its TMP font, volume profile or valid URP gameplay shaders.");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static bool IsUrpShader(Shader shader) =>
            shader != null && shader.name.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal)
                && !ShaderUtil.ShaderHasError(shader);

        private static string PathFor(string name) => $"{Scenes}/{name}.unity";

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{name}")) AssetDatabase.CreateFolder(parent, name);
        }

        private static Shader FindShader(string name, string assetPath = null)
        {
            var shader = assetPath != null ? AssetDatabase.LoadAssetAtPath<Shader>(assetPath) : null;
            if (shader == null) shader = Shader.Find(name);
            string location = assetPath == null ? $"'{name}'" : $"'{name}' at '{assetPath}'";
            if (shader == null)
                Debug.LogError($"Second Earth setup: shader {location} was not found. Setup will use the available fallback.");
            else if (ShaderUtil.ShaderHasError(shader))
            {
                Debug.LogError($"Second Earth setup: shader {location} has compilation errors. Setup will use the available fallback.");
                shader = null;
            }
            return shader;
        }

        private static TMP_FontAsset FindFont(bool reportMissing)
        {
            var settings = TMP_Settings.LoadDefaultSettings();
            if (settings == null)
            {
                if (reportMissing)
                    Debug.LogError($"Second Earth setup: TMP Settings could not be loaded from Resources ('{TmpSettingsPath}').");
                return null;
            }

            var font = TMP_Settings.defaultFontAsset;
            if (font != null) return font;
            if (reportMissing)
                Debug.LogError($"Second Earth setup: '{AssetDatabase.GetAssetPath(settings)}' has no default TMP font. Checking '{TmpFontPath}'.");
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TmpFontPath);
            if (font == null && reportMissing)
                Debug.LogError($"Second Earth setup: TMP font asset '{TmpFontPath}' was not found.");
            return font;
        }

        private static void ImportTmp(Action<TMP_FontAsset> onFinished)
        {
            const string manifest = "Packages/com.unity.ugui/package.json";
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(manifest);
            string archive = Path.GetFullPath(Path.Combine(package?.resolvedPath ?? "Packages/com.unity.ugui", TmpArchive));
            if (!File.Exists(archive))
            {
                Debug.LogError($"Second Earth setup: TMP import archive '{archive}' was not found. Check that '{manifest}' is installed.");
                onFinished(null);
                return;
            }

            void Detach()
            {
                AssetDatabase.importPackageCompleted -= Imported;
                AssetDatabase.importPackageFailed -= Failed;
                AssetDatabase.importPackageCancelled -= Cancelled;
                importingTmp = false;
            }

            void Imported(string name)
            {
                if (name != TmpPackageName) return;
                Detach();
                EditorApplication.delayCall += () => onFinished(FindFont(reportMissing: true));
            }

            void Failed(string name, string message)
            {
                if (name != TmpPackageName) return;
                Detach();
                Debug.LogError($"Second Earth setup: could not import '{archive}': {message}");
                onFinished(null);
            }

            void Cancelled(string name) => Failed(name, "import cancelled");

            importingTmp = true;
            AssetDatabase.importPackageCompleted += Imported;
            AssetDatabase.importPackageFailed += Failed;
            AssetDatabase.importPackageCancelled += Cancelled;
            try
            {
                UnityEditor.AssetPackage.Package.Import(archive, interactive: false);
            }
            catch
            {
                Detach();
                throw;
            }
        }

        private static void RegisterBuildScenes()
        {
            var generated = Names.Select(PathFor).ToArray();
            var prior = EditorBuildSettings.scenes.Where(scene => !generated.Contains(scene.path))
                .Select(scene => scene.path == "Assets/Scenes/SampleScene.unity" ? new EditorBuildSettingsScene(scene.path, false) : scene);
            EditorBuildSettings.scenes = generated.Select(path => new EditorBuildSettingsScene(path, true)).Concat(prior).ToArray();
        }

        private static void EnsureTagsAndLayers()
        {
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var tags = settings.FindProperty("tags");
            foreach (string name in new[] { "Enemy", "CapturePoint", "RefillStation" })
            {
                if (Enumerable.Range(0, tags.arraySize).Any(i => tags.GetArrayElementAtIndex(i).stringValue == name)) continue;
                tags.InsertArrayElementAtIndex(tags.arraySize);
                tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = name;
            }
            var layers = settings.FindProperty("layers");
            foreach (string name in new[] { "SecondEarthEnemy", "SecondEarthInteractable" })
            {
                var slots = Enumerable.Range(8, layers.arraySize - 8);
                if (slots.Any(i => layers.GetArrayElementAtIndex(i).stringValue == name)) continue;
                int slot = slots.FirstOrDefault(i => string.IsNullOrEmpty(layers.GetArrayElementAtIndex(i).stringValue));
                if (slot < 8) throw new InvalidOperationException($"No user layer slot is free for {name}.");
                layers.GetArrayElementAtIndex(slot).stringValue = name;
            }
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildPrefabs(Shader lit, Shader unlit)
        {
            var owner = new GameObject("Temporary Prefab Source");
            try
            {
                var world = new MarsWorld(owner.transform, lit, unlit);
                foreach (var prefab in new[] { world.Ship(Vector3.zero), world.Soldier(Vector3.zero) })
                {
                    string path = $"{Props}/{prefab.name}.prefab";
                    if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) continue;
                    var renderers = prefab.GetComponentsInChildren<Renderer>();
                    foreach (var material in renderers.Select(renderer => renderer.sharedMaterial)
                        .Where(material => material != null && !EditorUtility.IsPersistent(material)).Distinct())
                    {
                        string materialPath = AssetDatabase.GenerateUniqueAssetPath($"{Props}/{prefab.name} Material.mat");
                        AssetDatabase.CreateAsset(material, materialPath);
                    }
                    if (PrefabUtility.SaveAsPrefabAsset(prefab, path) == null) throw new IOException($"Could not write {path}.");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(owner);
            }
        }

        private static EnemyConfig LoadEnemyConfig(string name, EnemyConfig.Body body)
        {
            string path = $"{Enemies}/{name}.asset";
            var config = AssetDatabase.LoadAssetAtPath<EnemyConfig>(path);
            if (config != null) return config;
            config = ScriptableObject.CreateInstance<EnemyConfig>();
            config.body = body;
            if (body == EnemyConfig.Body.Warrior)
            {
                config.health = 100f;
                config.damage = 18f;
                config.speed = 3f;
                config.acceleration = 7f;
                config.sightRange = 12f;
                config.attackRange = 2.05f;
                config.windup = 0.82f;
                config.cooldown = 1.75f;
            }
            AssetDatabase.CreateAsset(config, path);
            return config;
        }

        private static Material BuildCreatureMaterial(Shader lit)
        {
            if (!IsUrpShader(lit))
                throw new InvalidOperationException("Zone 1 requires Universal Render Pipeline/Lit for creature effects.");
            string path = $"{Enemies}/Creature Effects.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(lit);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = lit;
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_Cutoff", 0f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.EnableKeyword("_EMISSION");
            EditorUtility.SetDirty(material);
            return material;
        }

        private static ZoneManager BuildZone(Transform landing, EnemyConfig scout, EnemyConfig warrior, Material material)
        {
            var zone = landing.GetComponent<ZoneManager>();
            if (zone == null) zone = landing.gameObject.AddComponent<ZoneManager>();
            if (zone.scout == null) zone.scout = scout;
            if (zone.warrior == null) zone.warrior = warrior;
            zone.creatureMaterial = material;
            var layout = FindOrCreate(landing, "Zone 1");
            if (zone.scoutRoutes == null || zone.scoutRoutes.Length == 0)
                zone.scoutRoutes = new[]
                {
                    BuildRoute(layout, "Scout 1", new Vector3(-12, 0, -19), new Vector3(-16, 0, -19), new Vector3(-14, 0, -16)),
                    BuildRoute(layout, "Scout 2", new Vector3(-23, 0, -9), new Vector3(-25, 0, -7), new Vector3(-21, 0, -6)),
                    BuildRoute(layout, "Scout 3", new Vector3(-28, 0, 3), new Vector3(-26, 0, 6), new Vector3(-23, 0, 4))
                };
            if (zone.warriorRoute == null)
                zone.warriorRoute = BuildRoute(layout, "Warrior", new Vector3(-20, 0, 15), new Vector3(-22, 0, 18), new Vector3(-17, 0, 19));
            if (zone.capturePoint == null)
                zone.capturePoint = FindOrCreate(layout, "Future Capture Point", new Vector3(-19, 0, 18));
            if (!zone.HasCompleteLayout())
                throw new InvalidOperationException("Zone 1 requires three or four distinct Scout routes and one Warrior route, each with at least two waypoints.");
            return zone;
        }

        private static Transform BuildRoute(Transform parent, string name, params Vector3[] points)
        {
            var group = FindOrCreate(parent, name);
            if (group.childCount == 0)
                for (int i = 0; i < points.Length; i++) FindOrCreate(group, $"Waypoint {i + 1}", points[i]);
            return group;
        }

        private static Transform FindOrCreate(Transform parent, string name, Vector3 position = default)
        {
            var child = parent.Find(name);
            if (child != null) return child;
            child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.position = position;
            return child;
        }

        private static void BakeLandingNavigation(GameObject landing, ZoneManager zone)
        {
            var terrain = AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainPath);
            if (terrain == null)
            {
                terrain = MarsWorld.CreateTerrainData();
                AssetDatabase.CreateAsset(terrain, TerrainPath);
            }
            var surface = landing.GetComponent<NavMeshSurface>();
            if (surface == null) surface = landing.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;

            // Instantiate the same colliders as runtime, then discard the temporary bake geometry.
            var geometry = new GameObject("Temporary Mars Bake Geometry");
            geometry.transform.SetParent(landing.transform, false);
            NavMeshData data = null;
            var previous = surface.navMeshData;
            try
            {
                var world = new MarsWorld(geometry.transform, null, null);
                var terrainSurface = world.BuildTerrainAndCover(terrain, decorate: false);
                world.Ship(MarsWorld.Landmarks[0]);
                foreach (var collider in geometry.GetComponentsInChildren<Collider>())
                {
                    if (collider is TerrainCollider) continue;
                    var modifier = collider.gameObject.AddComponent<NavMeshModifier>();
                    modifier.overrideArea = true;
                    modifier.area = NavMesh.GetAreaFromName("Not Walkable");
                }

                Physics.SyncTransforms();
                surface.BuildNavMesh();
                data = surface.navMeshData;
                if (data == null || data == previous) throw new InvalidOperationException("NavMesh bake produced no new data.");
                SnapAndValidateRoutes(zone, terrainSurface, surface.agentTypeID);

                var saved = AssetDatabase.LoadAssetAtPath<NavMeshData>(NavMeshPath);
                if (saved == null)
                    AssetDatabase.CreateAsset(data, NavMeshPath);
                else
                {
                    surface.RemoveData();
                    EditorUtility.CopySerialized(data, saved);
                    surface.navMeshData = saved;
                    surface.AddData();
                }
                EditorUtility.SetDirty(surface.navMeshData);
            }
            catch
            {
                surface.RemoveData();
                surface.navMeshData = previous;
                if (previous != null) surface.AddData();
                throw;
            }
            finally
            {
                if (data != null && !AssetDatabase.Contains(data)) UnityEngine.Object.DestroyImmediate(data);
                UnityEngine.Object.DestroyImmediate(geometry);
            }
        }

        private static void SnapAndValidateRoutes(ZoneManager zone, Terrain terrain, int agentType)
        {
            var filter = new NavMeshQueryFilter { agentTypeID = agentType, areaMask = NavMesh.AllAreas };
            var path = new NavMeshPath();
            var positions = new System.Collections.Generic.Dictionary<Transform, Vector3>();
            foreach (var route in zone.Routes())
            {
                foreach (Transform marker in route)
                {
                    var floor = ZoneManager.GroundPoint(terrain, marker.position);
                    if (!ZoneManager.TrySampleGround(floor, filter, out var point))
                        throw new InvalidOperationException($"Zone 1 {route.name}/{marker.name} is outside the ground NavMesh.");
                    positions.Add(marker, point);
                }
                for (int i = 0; i < route.childCount; i++)
                {
                    var start = positions[route.GetChild(i)];
                    var end = positions[route.GetChild((i + 1) % route.childCount)];
                    if (!NavMesh.CalculatePath(start, end, filter, path) || path.status != NavMeshPathStatus.PathComplete)
                        throw new InvalidOperationException($"Zone 1 {route.name} has a disconnected patrol segment at waypoint {i + 1}.");
                }
            }

            foreach (var marker in positions) marker.Key.position = marker.Value;
            zone.capturePoint.position = ZoneManager.GroundPoint(terrain, zone.capturePoint.position);
        }

        [MenuItem("SecondEarth/Spawn Test Enemy", true)]
        private static bool CanSpawnTestEnemy() => EditorApplication.isPlaying && !EditorApplication.isPaused &&
            SceneManager.GetActiveScene().name == "Mars_Level1" && GameManager.Instance != null &&
            GameManager.Instance.State == GameState.Playing;

        [MenuItem("SecondEarth/Spawn Test Enemy")]
        private static void SpawnTestEnemy()
        {
            var zone = UnityEngine.Object.FindFirstObjectByType<ZoneManager>();
            if (zone == null || !zone.SpawnTestEnemy())
                Debug.Log("Test Scout needs a live player and an open NavMesh position nearby.");
        }

        private static VolumeProfile BuildVolume()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile != null) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);
            var bloom = Add<Bloom>(profile);
            bloom.intensity.Override(0.31f);
            bloom.threshold.Override(1.05f);
            Add<Vignette>(profile).intensity.Override(0.24f);
            Add<FilmGrain>(profile).intensity.Override(0.18f);
            Add<ChromaticAberration>(profile).intensity.Override(0.035f);
            var color = Add<ColorAdjustments>(profile);
            color.contrast.Override(12f);
            color.saturation.Override(-4f);
            Add<Tonemapping>(profile).mode.Override(TonemappingMode.ACES);
            return profile;
        }

        private static T Add<T>(VolumeProfile profile) where T : VolumeComponent
        {
            var item = profile.Add<T>();
            AssetDatabase.AddObjectToAsset(item, profile);
            return item;
        }

        private static CutsceneSequence BuildSequence()
        {
            var sequence = AssetDatabase.LoadAssetAtPath<CutsceneSequence>(SequencePath);
            if (sequence != null) return sequence;
            sequence = ScriptableObject.CreateInstance<CutsceneSequence>();
            sequence.shots = new[] {
                Shot(ShotStage.Earth, new Vector3(-6, 3, -17), new Vector3(-3, 2, -15), Vector3.zero, 6,
                    "Earth's reserves are running out. For the first time, survival depends on a home beyond our own."),
                Shot(ShotStage.Briefing, new Vector3(1, 2, -18), new Vector3(2, 2, -17), Vector3.zero, 6,
                    "Soldier, Earth is running out of time. Mars is our second chance.", "radio"),
                Shot(ShotStage.Briefing, new Vector3(2, 2, -17), new Vector3(4, 2, -18), Vector3.zero, 6,
                    "Native aliens defend this territory. Watch your oxygen. Capture the zones.", "radio"),
                Shot(ShotStage.Descent, new Vector3(24, 39, -62), new Vector3(10, 11, -46), new Vector3(0, 5, -32), 6,
                    "ARES LANDER: Final approach. Brace for touchdown.", "thruster"),
                Shot(ShotStage.Arrival, new Vector3(5, 2.7f, -42), new Vector3(2.1f, 2.4f, -37.7f), new Vector3(0, 1.4f, -41), 5,
                    "VOSS: You're on the surface. Collect your gear.", "hatch")
            };
            AssetDatabase.CreateAsset(sequence, SequencePath);
            return sequence;
        }

        private static CutsceneShot Shot(ShotStage stage, Vector3 from, Vector3 to, Vector3 target, float seconds,
            string text, string sound = "") => new()
        {
            stage = stage, cameraStart = from, cameraEnd = to, lookTarget = target, duration = seconds,
            subtitle = text, soundKey = sound, fadeSeconds = 0.55f
        };
    }
}
