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
using UnityEditor.Build.Reporting;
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

        [MenuItem("SecondEarth/Build Windows Player")]
        public static void BuildWindowsPlayer()
        {
            try
            {
                if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
                {
                    Debug.LogError("Second Earth Windows build requires the Windows Build Support module for this Unity Editor.");
                    return;
                }

                ValidateProject();
                string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "Windows"));
                Directory.CreateDirectory(directory);
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = Names.Select(PathFor).ToArray(),
                    locationPathName = Path.Combine(directory, "SecondEarth.exe"),
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.StrictMode
                });
                var summary = report.summary;
                if (summary.result == BuildResult.Succeeded)
                    Debug.Log($"Second Earth Windows build succeeded at {summary.outputPath} ({summary.totalWarnings} warnings).");
                else
                    Debug.LogError($"Second Earth Windows build {summary.result} with {summary.totalErrors} errors.");
            }
            catch (Exception error)
            {
                Debug.LogError($"Second Earth Windows build failed: {error}");
            }
        }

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
                    BakeLandingNavigation(entry.gameObject, scout, warrior, creatureMaterial);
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
            {
                string path = PathFor(name);
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
                    throw new FileNotFoundException("Generated scene is missing.", path);
                ValidateSceneReferences(path);
            }
            if (LayerMask.NameToLayer("Mars Decoration") < 0)
                throw new InvalidOperationException("Mars Decoration layer is missing. Run Auto Setup Everything.");
            if (!HasPolishVolume(AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath)))
                throw new InvalidOperationException("Mars Dusk volume is missing Phase 5 effects. Run Auto Setup Everything.");
            ValidateLanding();
            Debug.Log("Second Earth validation passed. Scene order, intro, URP, TMP landing gameplay, Zone 1 encounter wiring, and Phase 4 placements are present.");
        }

        private static bool HasPolishVolume(VolumeProfile profile) =>
            profile != null && profile.Has<Bloom>() && profile.Has<Vignette>() && profile.Has<ColorAdjustments>() &&
            profile.Has<FilmGrain>() && profile.Has<ChromaticAberration>() && profile.Has<Tonemapping>() &&
            profile.Has<ShadowsMidtonesHighlights>();

        private static void ValidateSceneReferences(string path)
        {
            var scene = EditorSceneManager.OpenPreviewScene(path);
            try
            {
                var roots = scene.GetRootGameObjects();
                var entries = roots.SelectMany(root => root.GetComponentsInChildren<PhaseOneScene>(true)).ToArray();
                if (entries.Length != 1)
                    throw new InvalidOperationException($"{path} requires exactly one PhaseOneScene entry. Found {entries.Length}.");
                var entry = entries[0];
                if (!IsUrpShader(entry.lit) || !IsUrpShader(entry.unlit) || !IsUrpShader(entry.particleShader) ||
                    !IsUrpShader(entry.terrainShader) || entry.sky == null || ShaderUtil.ShaderHasError(entry.sky) ||
                    entry.uiShader == null || ShaderUtil.ShaderHasError(entry.uiShader) || entry.font == null ||
                    !HasPolishVolume(entry.profile) || (entry.kind == PhaseOneScene.SceneKind.Intro && entry.intro == null))
                    throw new InvalidOperationException($"{path} has missing or invalid shaders, font, volume, or intro data on '{entry.name}'.");

                foreach (var root in roots)
                foreach (var component in root.GetComponentsInChildren<Component>(true))
                {
                    if (component == null)
                        throw new InvalidOperationException($"{path} has a missing script under '{root.name}'.");
                    using var serialized = new SerializedObject(component);
                    var property = serialized.GetIterator();
                    while (property.Next(true))
                    {
                        if (property.propertyType == SerializedPropertyType.ObjectReference &&
                            property.objectReferenceValue == null && property.objectReferenceEntityIdValue != EntityId.None)
                            throw new InvalidOperationException($"{path}: '{component.name}' has a broken '{property.propertyPath}' reference.");
                    }
                    if (component is Renderer renderer)
                    {
                        var materials = renderer.sharedMaterials;
                        if (materials.Length == 0)
                            throw new InvalidOperationException($"{path}: '{renderer.name}' has no renderer material.");
                        foreach (var material in materials) ValidateMaterial(material, $"{path}: '{renderer.name}'");
                    }
                }
                foreach (string assetPath in AssetDatabase.GetDependencies(path))
                {
                    if (!assetPath.StartsWith(Output + "/", StringComparison.Ordinal) ||
                        !assetPath.EndsWith(".mat", StringComparison.OrdinalIgnoreCase)) continue;
                    ValidateMaterial(AssetDatabase.LoadAssetAtPath<Material>(assetPath), assetPath);
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static void ValidateMaterial(Material material, string context)
        {
            if (material == null || material.shader == null || material.shader.name == "Hidden/InternalErrorShader" ||
                ShaderUtil.ShaderHasError(material.shader))
                throw new InvalidOperationException($"{context} has a missing material or invalid shader.");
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
                if (!zones[0].HasCaptureLayout())
                    throw new InvalidOperationException("Mars_Level1 needs distinct tower, Outpost A and Zone 2 gate placements in route order. Run Auto Setup Everything.");
                ValidateCapturePlacement(zones[0], surfaces[0]);
                if (entry.font == null || entry.profile == null ||
                    !IsUrpShader(entry.lit) || !IsUrpShader(entry.unlit) || !IsUrpShader(entry.particleShader))
                    throw new InvalidOperationException("Mars_Level1 is missing its TMP font, volume profile or valid URP gameplay shaders.");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static void ValidateCapturePlacement(ZoneManager zone, NavMeshSurface surface)
        {
            // Validate the saved data explicitly because preview scenes may not register a surface.
            var data = NavMesh.AddNavMeshData(surface.navMeshData, surface.transform.position, surface.transform.rotation);
            try
            {
                var filter = new NavMeshQueryFilter { agentTypeID = surface.agentTypeID, areaMask = NavMesh.AllAreas };
                var path = new NavMeshPath();
                if (!NavMesh.SamplePosition(zone.capturePoint.position, out var tower, 1.5f, filter) ||
                    !NavMesh.SamplePosition(zone.outpost.position, out var outpost, 1.5f, filter) ||
                    !NavMesh.CalculatePath(tower.position, outpost.position, filter, path) ||
                    path.status != NavMeshPathStatus.PathComplete)
                {
                    throw new InvalidOperationException($"Zone 1 tower at {zone.capturePoint.position:F2} and Outpost A at " +
                        $"{zone.outpost.position:F2} must be on connected ground NavMesh. Run Auto Setup Everything to repair them.");
                }
            }
            finally
            {
                if (data.valid) data.Remove();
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
            foreach (string name in new[] { "SecondEarthEnemy", "SecondEarthInteractable", "Mars Decoration" })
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
            if (config != null && config.IsValid && config.body == body) return config;
            var defaults = ScriptableObject.CreateInstance<EnemyConfig>();
            defaults.body = body;
            if (body == EnemyConfig.Body.Warrior)
            {
                defaults.health = 100f;
                defaults.damage = 18f;
                defaults.speed = 3f;
                defaults.acceleration = 7f;
                defaults.sightRange = 12f;
                defaults.attackRange = 2.05f;
                defaults.windup = 0.82f;
                defaults.cooldown = 1.75f;
            }
            if (config == null)
            {
                AssetDatabase.CreateAsset(defaults, path);
                return defaults;
            }

            Debug.LogError($"Zone 1 config '{path}' had invalid {body} settings. Restored its defaults.", config);
            EditorUtility.CopySerialized(defaults, config);
            EditorUtility.SetDirty(config);
            UnityEngine.Object.DestroyImmediate(defaults);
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

        private static void BuildZone(Transform landing, Terrain terrain, int agentType,
            EnemyConfig scout, EnemyConfig warrior, Material material)
        {
            var zone = landing.GetComponent<ZoneManager>();
            if (zone == null) zone = landing.gameObject.AddComponent<ZoneManager>();
            zone.enabled = true;
            if (zone.scout == null || !zone.scout.IsValid || zone.scout.body != EnemyConfig.Body.Scout) zone.scout = scout;
            if (zone.warrior == null || !zone.warrior.IsValid || zone.warrior.body != EnemyConfig.Body.Warrior) zone.warrior = warrior;
            zone.creatureMaterial = material;

            var layout = FindOrCreate(landing, "Zone 1");
            var landingSite = MarsWorld.Landmarks[0];
            var center = MarsWorld.Landmarks[1];
            var first = BuildRoute(layout, "Scout 1", landingSite,
                new Vector2(-12, 15), new Vector2(-16, 15), new Vector2(-14, 18));
            var second = BuildRoute(layout, "Scout 2", center,
                new Vector2(4, -9), new Vector2(2, -7), new Vector2(6, -6));
            var third = BuildRoute(layout, "Scout 3", center,
                new Vector2(-1, 3), new Vector2(1, 6), new Vector2(4, 4));
            var previousWarrior = zone.warriorRoute;
            zone.warriorRoute = BuildRoute(layout, "Warrior", center,
                new Vector2(7, 15), new Vector2(5, 18), new Vector2(10, 19));

            // Rebuild the required references even if a previous setup left a partial array.
            var required = new[] { first, second, third, zone.warriorRoute };
            var optional = zone.scoutRoutes?.FirstOrDefault(route => route != null && route.IsChildOf(landing) &&
                route.childCount >= 2 && route != previousWarrior && route != zone.capturePoint &&
                !required.Any(group => group == route || group.IsChildOf(route) || route.IsChildOf(group)));
            zone.scoutRoutes = optional == null ? new[] { first, second, third } : new[] { first, second, third, optional };

            var filter = new NavMeshQueryFilter { agentTypeID = agentType, areaMask = NavMesh.AllAreas };
            foreach (var route in zone.Routes()) SnapRoute(route, terrain, center, filter);

            var legacy = layout.Find("Future Capture Point");
            if (legacy != null && layout.Find(ZoneOneLayout.TowerMarker) == null) legacy.name = ZoneOneLayout.TowerMarker;
            zone.capturePoint = Place(ZoneOneLayout.TowerMarker, ZoneOneLayout.Tower, true);
            zone.outpost = Place(ZoneOneLayout.OutpostMarker, ZoneOneLayout.Outpost, true);
            zone.laterGate = Place(ZoneOneLayout.GateMarker, ZoneOneLayout.Gate, false);

            Transform Place(string name, Vector3 desired, bool walkable)
            {
                var marker = FindOrCreate(layout, name, desired);
                marker.position = ZoneOneLayout.Resolve(name, terrain, desired, filter, walkable, marker);
                return marker;
            }
        }

        private static Transform BuildRoute(Transform parent, string name, Vector3 anchor, params Vector2[] offsets)
        {
            var group = FindOrCreate(parent, name);
            for (int i = 0; i < offsets.Length; i++)
            {
                var offset = offsets[i];
                var marker = FindOrCreate(group, $"Waypoint {i + 1}");
                marker.SetSiblingIndex(i);
                marker.position = anchor + new Vector3(offset.x, 0f, offset.y);
            }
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

        private static void BakeLandingNavigation(GameObject landing, EnemyConfig scout, EnemyConfig warrior, Material material)
        {
            var terrain = AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainPath);
            if (terrain == null)
            {
                terrain = MarsWorld.CreateTerrainData();
                AssetDatabase.CreateAsset(terrain, TerrainPath);
            }
            var surface = landing.GetComponent<NavMeshSurface>();
            if (surface == null) surface = landing.AddComponent<NavMeshSurface>();
            surface.enabled = true;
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
                BuildZone(landing.transform, terrainSurface, surface.agentTypeID, scout, warrior, material);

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

        private static void SnapRoute(Transform route, Terrain terrain, Vector3 center, NavMeshQueryFilter filter)
        {
            var path = new NavMeshPath();
            var placed = new System.Collections.Generic.List<Vector3>();
            foreach (Transform marker in route)
            {
                var desired = ZoneManager.GroundPoint(terrain, marker.position);
                if (TryPlace(desired, 4f, out var point) || TryPlace(desired, 12f, out point))
                {
                    marker.position = point;
                    placed.Add(point);
                    continue;
                }

                // Approach the center in steps, keeping the route on one connected part of the mesh.
                bool repaired = false;
                for (int step = 1; step <= 6; step++)
                {
                    var candidate = Vector3.Lerp(desired, center, step / 6f);
                    if (!TryPlace(candidate, 4f, out point) && !TryPlace(candidate, 12f, out point)) continue;
                    placed.Add(point);
                    repaired = true;
                    break;
                }
                marker.position = repaired ? point : desired;
                string location = $"Zone 1 route '{route.name}', waypoint '{marker.name}' at {desired:F2}";
                if (repaired) Debug.Log($"{location}: repaired to connected NavMesh at {point:F2}.", marker);
                else Debug.LogError($"{location}: kept the terrain position. Check the bake near this route.", marker);
            }

            bool TryPlace(Vector3 candidate, float radius, out Vector3 point)
            {
                if (!ZoneManager.TrySampleGround(terrain, candidate, filter, radius, out point)) return false;
                var sampled = point;
                if (placed.Any(other => (other - sampled).sqrMagnitude < 1f)) return false;
                return placed.Count == 0 ||
                    (NavMesh.CalculatePath(placed[0], point, filter, path) && path.status == NavMeshPathStatus.PathComplete);
            }
        }

        [MenuItem("SecondEarth/Spawn Test Enemy", true)]
        private static bool CanSpawnTestEnemy() => EditorApplication.isPlaying && !EditorApplication.isPaused &&
            SceneManager.GetActiveScene().name == "Mars_Level1" && GameManager.Instance != null &&
            GameManager.Instance.State == GameState.Playing && FindActiveZone()?.CanSpawnTestEnemy == true;

        private static ZoneManager FindActiveZone() => SceneManager.GetActiveScene().GetRootGameObjects()
            .Select(root => root.GetComponentInChildren<ZoneManager>()).FirstOrDefault(candidate => candidate != null);

        [MenuItem("SecondEarth/Spawn Test Enemy")]
        private static void SpawnTestEnemy()
        {
            var zone = FindActiveZone();
            if (zone == null || !zone.SpawnTestEnemy())
                Debug.Log("Test Scout needs a live player and an open NavMesh position nearby.");
        }

        private static VolumeProfile BuildVolume()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }
            var bloom = GetOrAdd<Bloom>(profile);
            bloom.intensity.Override(0.36f);
            bloom.threshold.Override(1.05f);
            GetOrAdd<Vignette>(profile).intensity.Override(0.23f);
            GetOrAdd<FilmGrain>(profile).intensity.Override(0.15f);
            GetOrAdd<ChromaticAberration>(profile).intensity.Override(0.03f);
            var color = GetOrAdd<ColorAdjustments>(profile);
            color.contrast.Override(10f);
            color.saturation.Override(-4f);
            color.colorFilter.Override(new Color(1f, 0.92f, 0.83f));
            var grade = GetOrAdd<ShadowsMidtonesHighlights>(profile);
            grade.shadows.Override(new Vector4(0.85f, 0.93f, 1f, 0f));
            grade.highlights.Override(new Vector4(1f, 0.92f, 0.81f, 0f));
            GetOrAdd<Tonemapping>(profile).mode.Override(TonemappingMode.ACES);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static T GetOrAdd<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (!profile.TryGet<T>(out var item))
            {
                item = profile.Add<T>();
                AssetDatabase.AddObjectToAsset(item, profile);
            }
            EditorUtility.SetDirty(item);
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
