using System;
using SecondEarth.AI;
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
        private readonly TextMeshProUGUI distance, notice, captureText, radioText, victoryStats;
        private readonly RectTransform radioPanel, victory;
        private readonly TextMeshProUGUI marker;
        private float noticeTime;
        private readonly RectTransform inventoryPanel, overlay, pause, settings, gameOver;
        private readonly Inventory inventory;
        private readonly WeaponController weapon;
        private float hitTime, shotKick, healthWidth, oxygenWidth;
        private int lastMeters = -1, lastCapture = -1, lastHeading = -1, lastHealth = -1, lastOxygen = -1;
        private readonly Image[] reticle = new Image[4];
        private readonly Image[] frost = new Image[4];
        private readonly Image captureRing;
        private readonly TextMeshProUGUI compass;
        private static readonly string[] Bearings = { "N ", "NE", "E ", "SE", "S ", "SW", "W ", "NW" };
        private readonly char[] compassCharacters = "NN   |   NN 000°   |   NN".ToCharArray();
        public bool SettingsOpen => settings.gameObject.activeSelf;

        public SurvivalHud(UiKit ui, Health health, OxygenSystem oxygen, Inventory inventory, WeaponController weapon,
            Action resume, Action exit, Action retry, Action explore)
        {
            this.inventory = inventory;
            this.weapon = weapon;

            for (int i = 0; i < frost.Length; i++)
            {
                bool horizontal = i < 2;
                float edge = i % 2;
                frost[i] = ui.Panel(ui.Root, horizontal ? new Vector2(0.5f, edge) : new Vector2(edge, 0.5f),
                    Vector2.zero, horizontal ? new Vector2(3000, 68) : new Vector2(68, 2000), Color.clear);
            }
            compass = ui.Text(ui.Root, "", new Vector2(0.5f, 1), new Vector2(0, -32), new Vector2(460, 42),
                19, Cyan, TextAlignmentOptions.Center);
            var top = ui.Panel(ui.Root, new Vector2(0, 1), new Vector2(236, -84), new Vector2(440, 144), UiKit.Ink);
            AddText(ui, top.transform, "OBJECTIVE", 50, 16, Cyan);
            objective = AddText(ui, top.transform, "", 23, 22, UiKit.White);
            distance = AddText(ui, top.transform, "", -7, 17, Cyan);
            notice = AddText(ui, top.transform, "", -41, 17, UiKit.White);
            marker = ui.Text(ui.Root, "", Center, Vector2.zero, new Vector2(130, 36), 18, Cyan, TextAlignmentOptions.Center);
            captureText = ui.Text(ui.Root, "", new Vector2(0.5f, 0), new Vector2(0, 179), new Vector2(460, 38),
                26, Cyan, TextAlignmentOptions.Center);
            captureRing = MakeCaptureRing(ui.Root);
            radioPanel = ui.Panel(ui.Root, new Vector2(0.5f, 0), new Vector2(0, 73), new Vector2(482, 87), UiKit.Ink).rectTransform;
            AddText(ui, radioPanel, "[ RADIO ]  COMMANDER VOSS", 23, 15, Cyan);
            radioText = AddText(ui, radioPanel, "", -11, 18, UiKit.White);
            radioText.maxVisibleCharacters = 0;
            radioPanel.gameObject.SetActive(false);
            var stats = ui.Panel(ui.Root, Vector2.zero, new Vector2(196, 70), new Vector2(356, 108), UiKit.Ink);
            hpText = AddText(ui, stats.transform, "", 33, 18, UiKit.White);
            oxygenText = AddText(ui, stats.transform, "", -13, 18, UiKit.White);
            hpBar = BuildBar(ui, stats.transform, 11, Orange);
            oxygenBar = BuildBar(ui, stats.transform, -35, Cyan);
            var rounds = ui.Panel(ui.Root, new Vector2(1, 0), new Vector2(-143, 55), new Vector2(250, 78), UiKit.Ink);
            ammo = ui.Text(rounds.transform, "", Center, Vector2.zero, new Vector2(224, 55), 24, UiKit.White, TextAlignmentOptions.Center);
            // The rifle silhouette uses the same geometric style as the procedural world.
            ui.Panel(rounds.transform, Center, new Vector2(-91, 7), new Vector2(26, 5), Cyan, false);
            ui.Panel(rounds.transform, Center, new Vector2(-91, 2), new Vector2(5, 8), Cyan, false);
            ui.Panel(rounds.transform, Center, new Vector2(-75, 8), new Vector2(8, 2), Cyan, false);
            crosshair = ui.Text(ui.Root, "", Center, Vector2.zero, new Vector2(44, 44), 28, Cyan, TextAlignmentOptions.Center);
            for (int i = 0; i < reticle.Length; i++)
                reticle[i] = ui.Panel(crosshair.transform, Center, Vector2.zero,
                    i < 2 ? new Vector2(7, 2) : new Vector2(2, 7), Cyan, false);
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

            pause = Dialog(ui, "Paused", 394f);
            ui.Button(pause, "Resume", Center, new Vector2(0, 68), 290, resume);
            ui.Button(pause, "Settings", Center, new Vector2(0, 4), 290, OpenSettings);
            ui.Button(pause, "Restart Checkpoint", Center, new Vector2(0, -60), 290, retry);
            ui.Button(pause, "Main Menu", Center, new Vector2(0, -124), 290, exit);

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
            ui.Button(gameOver, "Retry from Checkpoint", Center, new Vector2(0, 2), 290, retry);
            ui.Button(gameOver, "Main Menu", Center, new Vector2(0, -62), 290, exit);
            victory = Dialog(ui, "Mission Complete", 345f);
            victoryStats = AddText(ui, victory, "", 50f, 23f, UiKit.White);
            AddText(ui, victory, "Voss: Zone 1 is secure. Outpost A is online.", 13f, 18f, Cyan);
            ui.Button(victory, "Continue exploring", Center, new Vector2(0, -45), 310, explore);
            ui.Button(victory, "Main Menu", Center, new Vector2(0, -109), 310, exit);
            SetState(GameState.Playing);

            health.Changed += SetHealth;
            oxygen.Changed += SetOxygen;
            inventory.Changed += SetInventory;
            weapon.Changed += SetInventory;
            weapon.Hit += () => hitTime = 0.15f;
            weapon.Fired += () => shotKick = 10f;
            SetHealth(health.Current);
            SetOxygen(oxygen.Current);
            SetInventory();
            hpBar.rectTransform.sizeDelta = new Vector2(healthWidth, 8f);
            oxygenBar.rectTransform.sizeDelta = new Vector2(oxygenWidth, 8f);
        }

        public void SetState(GameState state)
        {
            overlay.gameObject.SetActive(state is GameState.Paused or GameState.GameOver or GameState.MissionComplete);
            victory.gameObject.SetActive(state == GameState.MissionComplete);
            marker.gameObject.SetActive(state == GameState.Playing);
            captureText.gameObject.SetActive(state == GameState.Playing);
            captureRing.gameObject.SetActive(state == GameState.Playing);
            compass.gameObject.SetActive(state == GameState.Playing);
            pause.gameObject.SetActive(state == GameState.Paused);
            settings.gameObject.SetActive(false);
            gameOver.gameObject.SetActive(state == GameState.GameOver);
            crosshair.gameObject.SetActive(state == GameState.Playing);
            hint.gameObject.SetActive(state == GameState.Playing);
        }

        public void ToggleInventory() => inventoryPanel.gameObject.SetActive(!inventoryPanel.gameObject.activeSelf);
        public void SetObjective(string text, string completed)
        {
            objective.text = text;
            Notify(completed);
        }

        public void Notify(string message)
        {
            notice.text = message;
            noticeTime = 4f;
        }

        public void SetMarker(Camera view, Vector3 player, Vector3? target)
        {
            int heading = Mathf.RoundToInt(view.transform.eulerAngles.y) % 360;
            if (heading != lastHeading)
            {
                lastHeading = heading;
                int bearing = ((heading + 22) / 45) % Bearings.Length;
                Bearings[(bearing + 7) % 8].CopyTo(0, compassCharacters, 0, 2);
                Bearings[bearing].CopyTo(0, compassCharacters, 9, 2);
                Bearings[(bearing + 1) % 8].CopyTo(0, compassCharacters, 23, 2);
                compassCharacters[12] = (char)('0' + heading / 100);
                compassCharacters[13] = (char)('0' + heading / 10 % 10);
                compassCharacters[14] = (char)('0' + heading % 10);
                compass.SetCharArray(compassCharacters, 0, compassCharacters.Length);
            }
            marker.enabled = target.HasValue;
            if (!target.HasValue)
            {
                distance.text = "";
                lastMeters = -1;
                return;
            }

            int meters = Mathf.RoundToInt(Vector3.Distance(player, target.Value));
            if (meters != lastMeters)
            {
                lastMeters = meters;
                distance.SetText("{0} m to objective", meters);
                marker.SetText("> {0} m", meters);
            }
            var point = view.WorldToViewportPoint(target.Value + Vector3.up * 1.5f);
            if (point.z <= 0f) { point.x = 1f - point.x; point.y = 0.13f; }
            var anchor = new Vector2(Mathf.Clamp(point.x, 0.08f, 0.92f), Mathf.Clamp(point.y, 0.28f, 0.77f));
            marker.rectTransform.anchorMin = marker.rectTransform.anchorMax = anchor;
        }

        public void SetCapture(CaptureState state, float progress)
        {
            bool capturing = state == CaptureState.Capturing;
            captureRing.enabled = capturing;
            captureRing.fillAmount = progress;
            int percentage = capturing ? Mathf.FloorToInt(progress * 100f) : -1;
            if (percentage == lastCapture) return;
            lastCapture = percentage;
            if (capturing) captureText.SetText("Securing Zone 1   {0}%", percentage);
            else captureText.text = "";
        }

        public void SetRadio(string line, int characters)
        {
            radioPanel.gameObject.SetActive(line != null);
            radioText.text = line ?? "";
            radioText.maxVisibleCharacters = characters;
        }

        public void SetVictory(float seconds, int defeated)
        {
            int total = Mathf.FloorToInt(seconds);
            victoryStats.text = $"Time   {total / 60:00}:{total % 60:00}     Enemies defeated   {defeated}";
        }
        public void SetHint(string text) => hint.text = text;

        public void Tick(float elapsed, float dt, bool warning, float speed, bool aiming)
        {
            noticeTime -= dt;
            if (noticeTime <= 0f && notice.text.Length > 0) notice.text = "";
            hitTime = Mathf.Max(0f, hitTime - dt);
            shotKick = Mathf.MoveTowards(shotKick, 0f, dt * 52f);
            float gap = (aiming ? 4f : 7f) + Mathf.Min(speed, 7f) + shotKick;
            reticle[0].rectTransform.anchoredPosition = new Vector2(-gap, 0);
            reticle[1].rectTransform.anchoredPosition = new Vector2(gap, 0);
            reticle[2].rectTransform.anchoredPosition = new Vector2(0, -gap);
            reticle[3].rectTransform.anchoredPosition = new Vector2(0, gap);
            for (int i = 0; i < reticle.Length; i++) reticle[i].color = hitTime > 0 ? Orange : Cyan;
            crosshair.text = hitTime > 0 ? "X" : "";
            crosshair.color = Orange;
            float interpolation = 1f - Mathf.Exp(-12f * dt);
            AnimateBar(hpBar, healthWidth, interpolation);
            AnimateBar(oxygenBar, oxygenWidth, interpolation);
            float frostOpacity = warning ? 0.055f + 0.16f * (1f - oxygenWidth / 80f) : 0f;
            foreach (var edge in frost)
                edge.color = new Color(0.59f, 0.82f, 0.97f, frostOpacity);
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
            ui.Panel(panel, new Vector2(0, 0.5f), new Vector2(4, 0), new Vector2(2, height - 32), Cyan, false);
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
            var track = ui.Panel(parent, Center, new Vector2(0, y), new Vector2(320, 8), new Color(0.20f, 0.26f, 0.33f));
            var fill = ui.Panel(track.transform, new Vector2(0, 0.5f), Vector2.zero, new Vector2(320, 8), color);
            fill.rectTransform.pivot = new Vector2(0f, 0.5f);
            return fill;
        }

        private static void AnimateBar(Image bar, float width, float interpolation)
        {
            bar.rectTransform.sizeDelta = new Vector2(Mathf.Lerp(bar.rectTransform.sizeDelta.x, width, interpolation), 8f);
        }

        private static Image MakeCaptureRing(Transform owner)
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), Vector2.one * (size * 0.5f));
                byte alpha = (byte)(255f * Mathf.Clamp01(2f - Mathf.Abs(distance - 26f)));
                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f);
            var rect = UiKit.Box(owner, "Capture progress", new Vector2(0.5f, 0f), new Vector2(-153, 179), new Vector2(31, 31));
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Radial360;
            image.fillOrigin = (int)Image.Origin360.Top;
            image.color = Cyan;
            image.raycastTarget = false;
            image.enabled = false;
            rect.gameObject.AddComponent<RuntimeCaptureRing>().Initialize(sprite, texture);
            return image;
        }

        private void SetHealth(float value)
        {
            healthWidth = value * 3.2f;
            int display = Mathf.CeilToInt(value);
            if (display == lastHealth) return;
            lastHealth = display;
            hpText.SetText("Health   {0} / 100", display);
        }

        private void SetOxygen(float value)
        {
            oxygenWidth = value * 3.2f;
            int display = Mathf.RoundToInt(value * 10f);
            bool low = value < OxygenSystem.WarningThreshold;
            int displayKey = display * 2 + (low ? 1 : 0);
            if (displayKey == lastOxygen) return;
            lastOxygen = displayKey;
            oxygenText.SetText(low ? "LOW OXYGEN   {0:1}%" : "Oxygen   {0:1}%", display * 0.1f);
        }

        private void SetInventory()
        {
            ammo.text = weapon.Reloading ? $"Reloading   {weapon.Magazine} / {inventory.Reserve}" : $"Ammo   {weapon.Magazine} / {inventory.Reserve}";
            supplies.text = $"Medkits [Q]   {inventory.Medkits}\nOxygen tanks [F]   {inventory.Tanks}\nReserve ammo   {inventory.Reserve}";
        }
    }
    // Releases the capture meter art along with its scene canvas.
    internal sealed class RuntimeCaptureRing : MonoBehaviour
    {
        private Sprite sprite;
        private Texture2D texture;

        internal void Initialize(Sprite ring, Texture2D pixels)
        {
            sprite = ring;
            texture = pixels;
        }

        private void OnDestroy()
        {
            Destroy(sprite);
            Destroy(texture);
        }
    }
}
