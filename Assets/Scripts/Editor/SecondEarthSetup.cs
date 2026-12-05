using System;
using System.IO;
using System.Linq;
using SecondEarth.Core;
using SecondEarth.Cutscene;
using SecondEarth.Player;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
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
                    BakeLandingNavigation(entry.gameObject);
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
            Debug.Log("Second Earth validation passed. Scene order, intro, URP, TMP and landing gameplay wiring are present.");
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

        private static void BakeLandingNavigation(GameObject landing)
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
            var geometry = Terrain.CreateTerrainGameObject(terrain);
            geometry.transform.SetParent(landing.transform);
            geometry.transform.position = MarsWorld.TerrainCorner;
            try
            {
                surface.BuildNavMesh();
                var data = surface.navMeshData;
                if (data == null) throw new InvalidOperationException("NavMesh bake produced no data.");
                var previous = AssetDatabase.LoadAssetAtPath<UnityEngine.AI.NavMeshData>(NavMeshPath);
                if (previous == null)
                    AssetDatabase.CreateAsset(data, NavMeshPath);
                else
                {
                    surface.RemoveData();
                    EditorUtility.CopySerialized(data, previous);
                    surface.navMeshData = previous;
                    UnityEngine.Object.DestroyImmediate(data);
                    surface.AddData();
                }
                EditorUtility.SetDirty(surface.navMeshData);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(geometry);
            }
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
