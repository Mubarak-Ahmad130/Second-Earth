using System.Collections;
using System.Collections.Generic;
using SecondEarth.Core;
using SecondEarth.Save;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SecondEarth.UI
{
    // Connects the title menu, options, and credits to the game and save state.
    public sealed class MainMenu
    {
        private readonly UiKit ui;
        private readonly MonoBehaviour owner;
        private readonly List<RectTransform> entries = new();
        private RectTransform dialog;
        private Button newGame;
        private TextMeshProUGUI title;

        public MainMenu(UiKit ui, MonoBehaviour owner)
        {
            this.ui = ui;
            this.owner = owner;
        }

        public void Build()
        {
            var left = new Vector2(0, 0.5f);
            ui.Panel(ui.Root, left, new Vector2(340, 0), new Vector2(690, 2000), new Color(0.025f, 0.04f, 0.066f, 0.74f), false);
            ui.Panel(ui.Root, left, new Vector2(683, 0), new Vector2(2, 2000), new Color(0.26f, 0.68f, 0.73f, 0.3f), false);
            ui.Text(ui.Root, "M A R S   C O L O N I Z A T I O N   M I S S I O N", left, new Vector2(329, 293),
                new Vector2(525, 31), 17, UiKit.Cyan);
            ui.Text(ui.Root, "SECOND\nEARTH", left, new Vector2(329, 163), new Vector2(528, 230), 107,
                new Color(0.07f, 0.68f, 0.78f, 0.32f)).fontStyle = FontStyles.Bold;
            title = ui.Text(ui.Root, "SECOND\nEARTH", left, new Vector2(326, 167), new Vector2(528, 230), 107,
                UiKit.White);
            title.fontStyle = FontStyles.Bold;
            title.lineSpacing = -16;
            ui.Text(ui.Root, "Humanity's last home.", left, new Vector2(330, 34), new Vector2(525, 48), 25, UiKit.White);
            ui.Panel(ui.Root, left, new Vector2(145, -13), new Vector2(157, 2), UiKit.Cyan, false);

            newGame = Add("New Game", -58, () => GameManager.Instance.Load("Cutscene_Intro"));
            var continueButton = Add("Continue", -119, () => {
                if (SaveManager.TryRead(out var save)) GameManager.Instance.Load("Mars_Level1", save.id);
            });
            continueButton.interactable = SaveManager.TryRead(out _);
            Add("Settings", -180, OpenSettings);
            Add("Credits", -241, OpenCredits);
            Add("Quit", -302, Application.Quit);
            EventSystem.current.SetSelectedGameObject(newGame.gameObject);
            owner.StartCoroutine(Animate());
        }

        public void Update(float clock)
        {
            title.alpha = 0.94f + 0.06f * Mathf.Sin(clock * 3.1f);
            if (dialog != null && Keyboard.current?.escapeKey.wasPressedThisFrame == true) Close();
        }

        private Button Add(string label, float y, System.Action action)
        {
            var button = ui.Button(ui.Root, label, new Vector2(0, 0.5f), new Vector2(233, y), 330, action);
            entries.Add((RectTransform)button.transform);
            return button;
        }

        private void OpenSettings()
        {
            OpenDialog("Settings");
            ui.Slider(dialog, "Master volume", 110, 0, 1, Settings.Master, v => Settings.Master = v);
            ui.Slider(dialog, "Music volume", 62, 0, 1, Settings.Music, v => Settings.Music = v);
            ui.Slider(dialog, "Effects volume", 14, 0, 1, Settings.Effects, v => Settings.Effects = v);
            ui.Slider(dialog, "Mouse sensitivity", -34, 0.25f, 3, Settings.Sensitivity, v => Settings.Sensitivity = v);
            var button = ui.Button(dialog, Settings.Fullscreen ? "Fullscreen: On" : "Fullscreen: Off", new Vector2(0.5f, 0.5f),
                new Vector2(82, -85), 254, () => Settings.Fullscreen = !Settings.Fullscreen);
            var text = button.GetComponentInChildren<TextMeshProUGUI>();
            button.onClick.AddListener(() => text.text = Settings.Fullscreen ? "Fullscreen: On" : "Fullscreen: Off");
            ui.QualityDropdown(dialog, -132);
        }

        private void OpenCredits()
        {
            OpenDialog("Credits");
            ui.Text(dialog, "Game by Muhammad Amjad and Mubarak Ahmad\n\nCourse: Game Development\nInstructor: Dr. Muhammad Ibtisam Gul\n\nAssets and licenses\nProcedural art and audio. Third-party credits reserved for future additions.",
                new Vector2(0.5f, 0.5f), new Vector2(0, -12), new Vector2(475, 294), 24, UiKit.White, TextAlignmentOptions.TopLeft);
        }

        private void OpenDialog(string heading)
        {
            var block = ui.Panel(ui.Root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4000, 4000), new Color(0, 0, 0, 0.63f), false);
            block.raycastTarget = true;
            dialog = block.rectTransform;
            ui.Panel(dialog, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(571, 545), UiKit.Cyan);
            ui.Panel(dialog, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(567, 541), UiKit.Ink);
            ui.Text(dialog, heading, new Vector2(0.5f, 0.5f), new Vector2(0, 201), new Vector2(470, 54), 42, UiKit.White);
            var close = ui.Button(dialog, "Back", new Vector2(0.5f, 0.5f), new Vector2(0, -216), 175, Close);
            foreach (var entry in entries) entry.gameObject.SetActive(false);
            EventSystem.current.SetSelectedGameObject(close.gameObject);
        }

        private void Close()
        {
            PlayerPrefs.Save();
            dialog.gameObject.SetActive(false);
            Object.Destroy(dialog.gameObject);
            dialog = null;
            foreach (var entry in entries) entry.gameObject.SetActive(true);
            EventSystem.current.SetSelectedGameObject(newGame.gameObject);
        }

        private IEnumerator Animate()
        {
            var start = entries.ConvertAll(entry => entry.anchoredPosition);
            var groups = entries.ConvertAll(entry => entry.gameObject.AddComponent<CanvasGroup>());
            const float duration = 0.7f;
            for (float time = 0; time <= duration; time += Time.unscaledDeltaTime)
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    float progress = Mathf.SmoothStep(0, 1, Mathf.Clamp01((time - i * 0.07f) / 0.33f));
                    entries[i].anchoredPosition = start[i] - Vector2.right * (1 - progress) * 55;
                    groups[i].alpha = progress;
                    groups[i].blocksRaycasts = progress > 0.8f;
                }
                yield return null;
            }
            for (int i = 0; i < entries.Count; i++)
            {
                entries[i].anchoredPosition = start[i];
                groups[i].alpha = 1;
                groups[i].blocksRaycasts = true;
            }
        }
    }
}
