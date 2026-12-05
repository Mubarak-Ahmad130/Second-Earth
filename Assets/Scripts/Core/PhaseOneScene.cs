using SecondEarth.Cutscene;
using SecondEarth.Save;
using SecondEarth.UI;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace SecondEarth.Core
{
    // Starts one of the generated scenes and wires its procedural presentation.
    public sealed class PhaseOneScene : MonoBehaviour
    {
        public enum SceneKind { MainMenu, Intro, Landing, Ending }

        [Header("Generated scene references")]
        [Tooltip("Selects which scene flow this entry point runs.")]
        public SceneKind kind;
        [Tooltip("URP shaders referenced explicitly so player builds retain them.")]
        public Shader lit, unlit, sky, terrainShader, particleShader, uiShader;
        [Tooltip("TextMeshPro font shared by menus and cinematic subtitles.")]
        public TMP_FontAsset font;
        [Tooltip("Cinematic post-processing profile.")]
        public VolumeProfile profile;
        [Tooltip("Intro camera and dialogue data.")]
        public CutsceneSequence intro;

        private Camera view;
        private MainMenu menu;
        private float sceneStart;

        private void Start()
        {
            sceneStart = Time.unscaledTime;
            var game = GameManager.Ensure();
            var world = new MarsWorld(transform, lit, unlit, terrainShader, particleShader);
            var ui = new UiKit(transform, font, uiShader);
            view = world.MakeCamera(profile);
            switch (kind)
            {
                case SceneKind.MainMenu:
                    game.SetState(GameState.MainMenu);
                    world.Build();
                    world.Sky(false, sky);
                    menu = new MainMenu(ui, this);
                    menu.Build();
                    MoveMenuCamera(0);
                    break;
                case SceneKind.Intro:
                    game.SetState(GameState.Cutscene);
                    StartIntro(ui);
                    break;
                case SceneKind.Landing:
                    game.SetState(GameState.Playing);
                    world.Build();
                    world.Sky(false, sky);
                    world.Ship(MarsWorld.Landmarks[0]);
                    world.Soldier(MarsWorld.Landmarks[0] + new Vector3(0, 0, -6));
                    PointCamera(new Vector3(5, 5, -44), new Vector3(-2, 1, -31));
                    if (game.CheckpointId == null)
                        SaveManager.Write(new SaveManager.Checkpoint { id = "arrival" });
                    ShowLanding(ui);
                    break;
                case SceneKind.Ending:
                    game.SetState(GameState.Victory);
                    world.Build();
                    world.Sky(false, sky);
                    PointCamera(new Vector3(-12, 12, -37), new Vector3(15, 9, 23));
                    ShowEnding(ui);
                    break;
            }
        }

        private void Update()
        {
            if (menu == null) return;
            float time = Time.unscaledTime - sceneStart;
            MoveMenuCamera(time);
            menu.Update(time);
        }

        private void MoveMenuCamera(float time)
        {
            float angle = Mathf.Sin(time * 0.16f) * 0.27f;
            PointCamera(new Vector3(-17 + Mathf.Sin(angle) * 24, 17 + Mathf.Sin(time * 0.31f) * 0.4f, -45),
                new Vector3(4, 16, 30));
        }

        private void PointCamera(Vector3 position, Vector3 target)
        {
            view.transform.position = position;
            view.transform.LookAt(target);
        }

        private void StartIntro(UiKit ui)
        {
            var space = new GameObject("Earth Orbit");
            space.transform.SetParent(transform, false);
            var mars = new GameObject("Mars Landing");
            mars.transform.SetParent(transform, false);
            new MarsWorld(space.transform, lit, unlit).Sky(true);
            var world = new MarsWorld(mars.transform, lit, unlit, terrainShader, particleShader);
            world.Build();
            world.Sky(false, sky);
            var landing = MarsWorld.Landmarks[0];
            var ship = world.Ship(landing);
            var soldier = world.Soldier(landing);
            var thruster = world.ParticleCloud("Thruster Exhaust", landing, new Vector3(6, 1, 2), 160, new Color(1, 0.49f, 0.14f));
            var down = thruster.velocityOverLifetime;
            down.enabled = true;
            down.y = -5f;
            var dust = world.ParticleCloud("Landing Dust", landing, new Vector3(7, 0.3f, 7), 0, new Color(0.73f, 0.31f, 0.13f));
            thruster.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            StartCoroutine(new CutsceneManager(ui, view, space, mars, ship, soldier, thruster, dust, landing).Run(intro));
        }

        private static void ShowLanding(UiKit ui)
        {
            var panel = ui.Panel(ui.Root, new Vector2(0, 1), new Vector2(236, -83), new Vector2(400, 106), UiKit.Ink);
            ui.Text(panel.transform, "ARRIVAL", new Vector2(0.5f, 0.5f), new Vector2(0, 21), new Vector2(350, 28), 17, UiKit.Cyan);
            ui.Text(panel.transform, "Collect your gear.", new Vector2(0.5f, 0.5f), new Vector2(0, -15), new Vector2(350, 41), 28, UiKit.White);
            ui.Button(ui.Root, "Main Menu", new Vector2(0, 0), new Vector2(134, 49), 205,
                () => GameManager.Instance.Load("MainMenu"));
        }

        private static void ShowEnding(UiKit ui)
        {
            var center = new Vector2(0.5f, 0.5f);
            var panel = ui.Panel(ui.Root, center, Vector2.zero, new Vector2(740, 430), UiKit.Ink);
            ui.Text(panel.transform, "MISSION COMPLETE", center, new Vector2(0, 134), new Vector2(660, 70),
                52, UiKit.Cyan, TextAlignmentOptions.Center);
            ui.Text(panel.transform, "VOSS: You secured a foothold. Humanity has a second home.", center,
                new Vector2(0, 53), new Vector2(640, 60), 26, UiKit.White, TextAlignmentOptions.Center);
            bool hasSave = SaveManager.TryRead(out var result);
            var time = System.TimeSpan.FromSeconds(hasSave ? Mathf.Clamp(result.missionSeconds, 0, 359999) : 0);
            string elapsed = $"{(int)time.TotalMinutes:00}:{time.Seconds:00}";
            ui.Text(panel.transform, $"Territories secured: 3/3   |   Mission time: {elapsed}\nEnemies defeated: {(hasSave ? result.enemiesDefeated : 0)}", center,
                new Vector2(0, -35), new Vector2(640, 80), 22, UiKit.White, TextAlignmentOptions.Center);
            ui.Button(panel.transform, "Main Menu", center, new Vector2(-131, -138), 235, () => GameManager.Instance.Load("MainMenu"));
            ui.Button(panel.transform, "Restart", center, new Vector2(131, -138), 235, () => GameManager.Instance.Load("Cutscene_Intro"));
            AudioManager.Instance.Play("radio");
        }
    }
}
