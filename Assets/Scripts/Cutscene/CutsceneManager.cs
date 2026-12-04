using System.Collections;
using SecondEarth.Core;
using SecondEarth.UI;
using SecondEarth.Player;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SecondEarth.Cutscene
{
    // Plays the shot data and accepts keyboard skip during every shot.
    public sealed class CutsceneManager
    {
        private readonly UiKit ui;
        private readonly Camera camera;
        private readonly GameObject orbit, mars, ship, soldier;
        private readonly ParticleSystem thruster, dust;
        private readonly Vector3 landing;
        private readonly ICharacterVisuals visuals;
        private readonly TextMeshProUGUI subtitle, heading, hint;
        private readonly Image shade, portrait;
        private bool finished;
        private float skipTime;

        public CutsceneManager(UiKit ui, Camera camera, GameObject orbit, GameObject mars, GameObject ship,
            GameObject soldier, ParticleSystem thruster, ParticleSystem dust, Vector3 landing)
        {
            this.ui = ui;
            this.camera = camera;
            this.orbit = orbit;
            this.mars = mars;
            this.ship = ship;
            this.soldier = soldier;
            this.thruster = thruster;
            this.dust = dust;
            this.landing = landing;
            visuals = new CharacterVisuals(soldier.transform);
            ui.Panel(ui.Root, new Vector2(0.5f, 1), new Vector2(0, -45), new Vector2(4000, 90), Color.black, false);
            ui.Panel(ui.Root, new Vector2(0.5f, 0), new Vector2(0, 65), new Vector2(4000, 130), Color.black, false);
            subtitle = ui.Text(ui.Root, "", new Vector2(0.5f, 0), new Vector2(0, 83), new Vector2(960, 64), 25, UiKit.White, TextAlignmentOptions.Center);
            heading = ui.Text(ui.Root, "", new Vector2(0.5f, 0.5f), new Vector2(0, 116), new Vector2(830, 140), 62, UiKit.White, TextAlignmentOptions.Center);
            portrait = ui.Panel(ui.Root, new Vector2(0.5f, 0.5f), new Vector2(0, 9), new Vector2(290, 53), UiKit.Ink);
            ui.Text(portrait.transform, "VOSS  /  MISSION CONTROL", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(279, 50), 19,
                UiKit.Cyan, TextAlignmentOptions.Center);
            shade = ui.Panel(ui.Root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(5000, 5000), Color.black, false);
            hint = ui.Text(ui.Root, "Hold Space or press Esc to skip", new Vector2(0.5f, 0), new Vector2(0, 29),
                new Vector2(660, 44), 16, UiKit.Cyan, TextAlignmentOptions.Center);
        }

        public IEnumerator Run(CutsceneSequence sequence)
        {
            if (sequence != null)
            {
                foreach (var shot in sequence.shots)
                {
                    if (shot != null) yield return Play(shot);
                    if (finished) yield break;
                }
            }
            EnterLevel();
        }

        private IEnumerator Play(CutsceneShot shot)
        {
            bool space = shot.stage is ShotStage.Earth or ShotStage.Briefing;
            orbit.SetActive(space);
            mars.SetActive(!space);
            camera.backgroundColor = space ? new Color(0.008f, 0.014f, 0.03f) : new Color(0.25f, 0.11f, 0.15f);
            RenderSettings.fog = !space;
            soldier.SetActive(shot.stage == ShotStage.Arrival);
            portrait.gameObject.SetActive(shot.stage == ShotStage.Briefing);
            AudioManager.Instance.Play(shot.soundKey);
            subtitle.text = shot.subtitle ?? "";
            subtitle.ForceMeshUpdate();
            int glyphs = subtitle.textInfo.characterCount;
            int previous = 0;
            subtitle.maxVisibleCharacters = 0;
            heading.text = shot.stage == ShotStage.Earth ? "EARTH, 2150" : "";
            var hatch = ship.transform.Find("Hatch");
            if (shot.stage == ShotStage.Descent) thruster.Play();
            if (shot.stage == ShotStage.Arrival)
            {
                thruster.Stop();
                dust.Emit(85);
            }
            for (float time = 0; time < shot.duration; time += Time.unscaledDeltaTime)
            {
                if (CheckSkip()) yield break;
                float progress = Mathf.SmoothStep(0, 1, time / shot.duration);
                var position = Vector3.Lerp(shot.cameraStart, shot.cameraEnd, progress);
                if (shot.stage == ShotStage.Descent)
                {
                    ship.transform.position = landing + new Vector3(4 * (1 - progress), 32 * (1 - progress), 18 * (1 - progress));
                    thruster.transform.position = ship.transform.position;
                    position.x += Mathf.Sin(time * 43) * 0.095f;
                }
                if (shot.stage == ShotStage.Arrival)
                {
                    ship.transform.position = landing;
                    if (hatch != null) hatch.localRotation = Quaternion.Euler(-100 * Mathf.Clamp01(time * 1.3f), 0, 0);
                    float step = Mathf.InverseLerp(0.75f, shot.duration, time);
                    soldier.transform.position = landing + new Vector3(0, 0, -2.65f - step * 3.8f);
                    visuals.SetLocomotion(step > 0 ? 1f : 0f, time);
                }
                camera.transform.position = position;
                camera.transform.LookAt(shot.lookTarget);
                int visible = Mathf.Min(glyphs, Mathf.FloorToInt(Mathf.Max(0, time - 0.35f) * 33));
                subtitle.maxVisibleCharacters = visible;
                if (visible / 5 > previous / 5 && shot.stage == ShotStage.Briefing) AudioManager.Instance.Play("radio");
                previous = visible;
                portrait.color = Color.Lerp(UiKit.Ink, new Color(0.1f, 0.32f, 0.42f), 0.3f + 0.24f * Mathf.Sin(time * 8));
                shade.color = new Color(0, 0, 0, shot.fadeSeconds > 0
                    ? 1 - Mathf.Clamp01(Mathf.Min(time, shot.duration - time) / shot.fadeSeconds)
                    : 0);
                yield return null;
            }
        }

        private bool CheckSkip()
        {
            var keys = Keyboard.current;
            skipTime = keys?.spaceKey.isPressed == true ? skipTime + Time.unscaledDeltaTime : 0;
            hint.text = skipTime > 0 ? $"Skipping  {Mathf.Min(100, Mathf.FloorToInt(skipTime * 100))}%" : "Hold Space or press Esc to skip";
            if (keys?.escapeKey.wasPressedThisFrame != true && skipTime < 1f) return false;
            EnterLevel();
            return true;
        }

        private void EnterLevel()
        {
            finished = true;
            GameManager.Instance.Load("Mars_Level1");
        }
    }
}
