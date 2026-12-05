using System;
using SecondEarth.Combat;
using SecondEarth.Core;
using SecondEarth.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SecondEarth.UI
{
    // Displays survival events and owns the pause, settings and game-over panels.
    internal sealed class SurvivalHud
    {
        private static readonly Vector2 Center = new(0.5f, 0.5f);
        private static readonly Color Orange = new Color32(232, 86, 42, 255);
        private static readonly Color Cyan = new Color32(53, 224, 255, 255);
        private readonly TextMeshProUGUI hpText, oxygenText, ammo, supplies, objective, hint, crosshair;
        private readonly Image hpBar, oxygenBar;
        private readonly RectTransform inventoryPanel, overlay, pause, settings, gameOver;
        private readonly Inventory inventory;
        private readonly WeaponController weapon;
        private float hitTime;
        public bool SettingsOpen => settings.gameObject.activeSelf;

        public SurvivalHud(UiKit ui, Health health, OxygenSystem oxygen, Inventory inventory, WeaponController weapon,
            Action resume, Action exit, Action retry)
        {
            this.inventory = inventory;
            this.weapon = weapon;

            var top = ui.Panel(ui.Root, new Vector2(0, 1), new Vector2(196, -56), new Vector2(356, 76), UiKit.Ink);
            AddText(ui, top.transform, "OBJECTIVE", 18, 16, Cyan);
            objective = AddText(ui, top.transform, "Collect your gear", -12, 26, UiKit.White);
            var stats = ui.Panel(ui.Root, Vector2.zero, new Vector2(196, 70), new Vector2(356, 108), UiKit.Ink);
            hpText = AddText(ui, stats.transform, "", 33, 18, UiKit.White);
            oxygenText = AddText(ui, stats.transform, "", -13, 18, UiKit.White);
            hpBar = BuildBar(ui, stats.transform, 11, Orange);
            oxygenBar = BuildBar(ui, stats.transform, -35, Cyan);
            var rounds = ui.Panel(ui.Root, new Vector2(1, 0), new Vector2(-143, 55), new Vector2(250, 78), UiKit.Ink);
            ammo = ui.Text(rounds.transform, "", Center, Vector2.zero, new Vector2(224, 55), 24, UiKit.White, TextAlignmentOptions.Center);
            crosshair = ui.Text(ui.Root, "+", Center, Vector2.zero, new Vector2(44, 44), 28, Cyan, TextAlignmentOptions.Center);
            hint = ui.Text(ui.Root, "", new Vector2(0.5f, 0), new Vector2(0, 135), new Vector2(460, 38), 23, UiKit.White, TextAlignmentOptions.Center);

            inventoryPanel = ui.Panel(ui.Root, new Vector2(1, 1), new Vector2(-166, -94), new Vector2(298, 152), UiKit.Ink).rectTransform;
            ui.Text(inventoryPanel, "INVENTORY", Center, new Vector2(0, 51), new Vector2(252, 25), 17, Cyan);
            supplies = ui.Text(inventoryPanel, "", Center, new Vector2(0, -12), new Vector2(252, 98), 21, UiKit.White);
            inventoryPanel.gameObject.SetActive(false);

            var shade = ui.Panel(ui.Root, Center, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.70f), false);
            overlay = shade.rectTransform;
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            shade.raycastTarget = true;

            pause = Dialog(ui, "Paused", 320f);
            ui.Button(pause, "Resume", Center, new Vector2(0, 30), 250, resume);
            ui.Button(pause, "Settings", Center, new Vector2(0, -34), 250, OpenSettings);
            ui.Button(pause, "Main Menu", Center, new Vector2(0, -98), 250, exit);

            settings = Dialog(ui, "Settings", 545f);
            ui.Slider(settings, "Master volume", 125, 0, 1, Settings.Master, v => Settings.Master = v);
            ui.Slider(settings, "Music volume", 76, 0, 1, Settings.Music, v => Settings.Music = v);
            ui.Slider(settings, "Effects volume", 27, 0, 1, Settings.Effects, v => Settings.Effects = v);
            ui.Slider(settings, "Mouse sensitivity", -22, 0.25f, 3, Settings.Sensitivity, v => Settings.Sensitivity = v);
            ui.QualityDropdown(settings, -73);
            var fullscreen = ui.Button(settings, FullscreenLabel(), Center, new Vector2(82, -128), 254,
                () => Settings.Fullscreen = !Settings.Fullscreen);
            var fullscreenText = fullscreen.GetComponentInChildren<TextMeshProUGUI>();
            fullscreen.onClick.AddListener(() => fullscreenText.text = FullscreenLabel());
            ui.Button(settings, "Back", Center, new Vector2(0, -211), 210, CloseSettings);

            gameOver = Dialog(ui, "Game Over", 280f);
            ui.Button(gameOver, "Restart Checkpoint", Center, new Vector2(0, 2), 290, retry);
            ui.Button(gameOver, "Main Menu", Center, new Vector2(0, -62), 290, exit);
            SetState(GameState.Playing);

            health.Changed += SetHealth;
            oxygen.Changed += SetOxygen;
            inventory.Changed += SetInventory;
            weapon.Changed += SetInventory;
            weapon.Hit += () => hitTime = 0.15f;
            SetHealth(health.Current);
            SetOxygen(oxygen.Current);
            SetInventory();
        }

        public void SetState(GameState state)
        {
            overlay.gameObject.SetActive(state == GameState.Paused || state == GameState.GameOver);
            pause.gameObject.SetActive(state == GameState.Paused);
            settings.gameObject.SetActive(false);
            gameOver.gameObject.SetActive(state == GameState.GameOver);
            crosshair.gameObject.SetActive(state == GameState.Playing);
            hint.gameObject.SetActive(state == GameState.Playing);
        }

        public void ToggleInventory() => inventoryPanel.gameObject.SetActive(!inventoryPanel.gameObject.activeSelf);
        public void SetObjective(string text) => objective.text = text;
        public void SetHint(string text) => hint.text = text;

        public void Tick(float elapsed, float dt, bool warning)
        {
            hitTime = Mathf.Max(0f, hitTime - dt);
            crosshair.text = hitTime > 0 ? "X" : "+";
            crosshair.color = hitTime > 0 ? Orange : Cyan;
            oxygenBar.color = warning
                ? Color.Lerp(new Color32(157, 25, 31, 255), new Color32(255, 69, 74, 255), 0.5f + 0.5f * Mathf.Sin(elapsed * 8f))
                : Cyan;
            oxygenText.color = warning ? oxygenBar.color : UiKit.White;
        }

        public void CloseSettings()
        {
            PlayerPrefs.Save();
            settings.gameObject.SetActive(false);
            pause.gameObject.SetActive(true);
        }

        private void OpenSettings()
        {
            pause.gameObject.SetActive(false);
            settings.gameObject.SetActive(true);
        }

        private static string FullscreenLabel() => Settings.Fullscreen ? "Fullscreen: On" : "Fullscreen: Off";

        private RectTransform Dialog(UiKit ui, string title, float height)
        {
            var panel = ui.Panel(overlay, Center, Vector2.zero, new Vector2(570, height), UiKit.Ink).rectTransform;
            AddText(ui, panel, title, height * 0.5f - 53f, 42, Cyan);
            return panel;
        }

        private static TextMeshProUGUI AddText(UiKit ui, Transform parent, string text, float y, float size, Color color)
        {
            float width = ((RectTransform)parent).sizeDelta.x - 36f;
            return ui.Text(parent, text, Center, new Vector2(0, y), new Vector2(width, 45), size, color);
        }

        private static Image BuildBar(UiKit ui, Transform parent, float y, Color color)
        {
            var track = ui.Panel(parent, Center, new Vector2(0, y), new Vector2(320, 8), new Color(0.20f, 0.26f, 0.33f), false);
            var fill = ui.Panel(track.transform, new Vector2(0, 0.5f), Vector2.zero, new Vector2(320, 8), color, false);
            fill.rectTransform.pivot = new Vector2(0f, 0.5f);
            return fill;
        }

        private void SetHealth(float value)
        {
            hpText.text = $"Health   {Mathf.CeilToInt(value)} / 100";
            hpBar.rectTransform.sizeDelta = new Vector2(value * 3.2f, 8);
        }

        private void SetOxygen(float value)
        {
            oxygenText.text = value < OxygenSystem.WarningThreshold ? $"LOW OXYGEN   {value:0.0}%" : $"Oxygen   {value:0.0}%";
            oxygenBar.rectTransform.sizeDelta = new Vector2(value * 3.2f, 8);
        }

        private void SetInventory()
        {
            ammo.text = weapon.Reloading ? $"Reloading   {weapon.Magazine} / {inventory.Reserve}" : $"Ammo   {weapon.Magazine} / {inventory.Reserve}";
            supplies.text = $"Medkits [Q]   {inventory.Medkits}\nOxygen tanks [F]   {inventory.Tanks}\nReserve ammo   {inventory.Reserve}";
        }
    }
}
