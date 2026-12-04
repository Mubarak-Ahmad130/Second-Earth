using System;
using System.IO;
using System.Linq;
using SecondEarth.Core;
using SecondEarth.Cutscene;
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
    // Generates the Phase 1 scenes and checks their assets from the menu or batch mode.
    public static class SecondEarthSetup
    {
        private const string Output = "Assets/SecondEarthGenerated";
        private const string Scenes = Output + "/Scenes";
        private const string ProfilePath = Output + "/MarsDusk.asset";
        private const string SequencePath = Output + "/IntroShots.asset";
        private const string NavMeshPath = Output + "/MarsNavigation.asset";
        private const string TerrainPath = Output + "/MarsHeights.asset";
        private const string Props = Output + "/Prefabs";
        private static readonly string[] Names = { "MainMenu", "Cutscene_Intro", "Mars_Level1", "Cutscene_Ending" };

        [MenuItem("SecondEarth/Auto Setup Everything")]
        public static void AutoSetupEverything()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EnsureFolder("Assets", "SecondEarthGenerated");
            EnsureFolder(Output, "Scenes");
            EnsureTagsAndLayers();
            var font = FindFont();
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var sky = Shader.Find("Second Earth/Mars Dusk");
            var terrainShader = Shader.Find("Universal Render Pipeline/Terrain/Lit");
            if (font == null || lit == null || unlit == null || sky == null || terrainShader == null)
                throw new InvalidOperationException("Setup needs TextMeshPro essential resources and the URP and Mars shaders.");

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
                entry.terrainShader = terrainShader;
                entry.intro = i == 1 ? intro : null;
                if (entry.kind == PhaseOneScene.SceneKind.Landing) BakeLandingNavigation(entry.gameObject);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene, path))
                    throw new IOException($"Could not write scene {path}.");
            }

            RegisterBuildScenes();
            AssetDatabase.SaveAssets();
            ValidateProject();
            EditorSceneManager.OpenScene(PathFor(Names[0]));
        }

        [MenuItem("SecondEarth/Rebuild Zone Layout")]
        public static void RebuildZoneLayout()
        {
            AutoSetupEverything();
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(PathFor("Mars_Level1")) != null
                && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(PathFor("Mars_Level1"));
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
            if (FindFont(false) == null) throw new InvalidOperationException("TextMeshPro essential font is missing.");
            foreach (string name in Names)
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(PathFor(name)) == null)
                    throw new FileNotFoundException("Generated scene is missing.", PathFor(name));
            Debug.Log("Second Earth Phase 1 validation passed. Scene order, intro shots, URP, Volume profile and TMP font are present.");
        }

        private static string PathFor(string name) => $"{Scenes}/{name}.unity";

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{name}")) AssetDatabase.CreateFolder(parent, name);
        }

        private static TMP_FontAsset FindFont(bool import = true)
        {
            var settings = Resources.Load<TMP_Settings>("TMP Settings");
            var font = settings != null ? TMP_Settings.defaultFontAsset : null;
            if (font != null || !import) return font;
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.unity.ugui/package.json");
            if (package == null) return null;
            var resources = Directory.GetFiles(package.resolvedPath, "*Essential Resources.unitypackage", SearchOption.AllDirectories);
            if (resources.Length == 0) return null;
            AssetDatabase.ImportPackage(resources[0], false);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            return Resources.Load<TMP_Settings>("TMP Settings") != null ? TMP_Settings.defaultFontAsset : null;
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
                    foreach (var material in renderers.Select(renderer => renderer.sharedMaterial).Distinct())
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
