using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using SecondEarth.Core;

namespace SecondEarth.UI
{
    // Creates consistent TextMeshPro and uGUI controls without external sprites.
    public sealed class UiKit
    {
        public static readonly Color Ink = new(0.035f, 0.062f, 0.10f, 0.94f);
        public static readonly Color Cyan = new(0.21f, 0.88f, 1f);
        public static readonly Color White = new(0.86f, 0.93f, 0.97f);
        public RectTransform Root { get; }
        private readonly TMP_FontAsset font;
        private readonly Sprite rounded;
        private readonly Material panelFallback;

        public UiKit(Transform owner, TMP_FontAsset font, Shader uiShader = null)
        {
            this.font = font;
            var host = new GameObject("Screen UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            host.transform.SetParent(owner, false);
            host.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = host.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = 0.55f;
            Root = (RectTransform)host.transform;
            rounded = RoundedSprite();
            if (uiShader != null && uiShader.name != "UI/Default")
            {
                panelFallback = new Material(uiShader);
                host.AddComponent<UiMaterialLifetime>().Material = panelFallback;
            }
            if (EventSystem.current == null)
            {
                var input = new GameObject("UI Event System", typeof(EventSystem));
                input.transform.SetParent(owner, false);
                input.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
        }

        public static RectTransform Box(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var box = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            box.SetParent(parent, false);
            box.anchorMin = box.anchorMax = anchor;
            box.anchoredPosition = position;
            box.sizeDelta = size;
            return box;
        }

        public Image Panel(Transform parent, Vector2 anchor, Vector2 position, Vector2 size, Color color, bool round = true)
        {
            var image = Box(parent, "Panel", anchor, position, size).gameObject.AddComponent<Image>();
            image.color = color;
            if (panelFallback != null) image.material = panelFallback;
            image.raycastTarget = false;
            if (round)
            {
                image.sprite = rounded;
                image.type = Image.Type.Sliced;
            }
            return image;
        }

        public TextMeshProUGUI Text(Transform parent, string value, Vector2 anchor, Vector2 position, Vector2 size,
            float points, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.Left)
        {
            var text = Box(parent, "Text", anchor, position, size).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.text = value;
            text.fontSize = points;
            text.color = color;
            text.alignment = alignment;
            text.raycastTarget = false;
            return text;
        }

        public Button Button(Transform parent, string label, Vector2 anchor, Vector2 position, float width, Action action)
        {
            var border = Panel(parent, anchor, position, new Vector2(width, 51), new Color(0.20f, 0.53f, 0.63f, 0.85f));
            var rect = border.rectTransform;
            var face = Panel(rect, new Vector2(0.5f, 0.5f), Vector2.zero, rect.sizeDelta - Vector2.one * 3, Ink);
            face.raycastTarget = true;
            Text(face.transform, label, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width - 32, 48), 20, White);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.58f, 1, 1);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = Cyan;
            colors.disabledColor = new Color(0.36f, 0.40f, 0.45f);
            button.colors = colors;
            var effect = rect.gameObject.AddComponent<MenuButtonMotion>();
            effect.Button = button;
            button.onClick.AddListener(() => { AudioManager.Instance.Play("click"); action(); });
            return button;
        }

        public void Slider(Transform parent, string label, float y, float min, float max, float value, Action<float> change)
        {
            var center = new Vector2(0.5f, 0.5f);
            Text(parent, label, center, new Vector2(-155, y), new Vector2(168, 32), 18, White);
            var row = Box(parent, label + " slider", center, new Vector2(67, y), new Vector2(220, 30));
            Panel(row, center, Vector2.zero, new Vector2(220, 7), new Color(0.18f, 0.27f, 0.35f));
            var travel = Box(row, "Travel", center, Vector2.zero, new Vector2(204, 26));
            var knob = Panel(travel, center, Vector2.zero, new Vector2(17, 24), Cyan);
            knob.raycastTarget = true;
            var hit = row.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var slider = row.gameObject.AddComponent<Slider>();
            slider.targetGraphic = knob;
            slider.handleRect = knob.rectTransform;
            slider.minValue = min;
            slider.maxValue = max;
            slider.SetValueWithoutNotify(value);
            var counter = Text(parent, value.ToString("0.00"), center, new Vector2(217, y), new Vector2(52, 34), 15, Cyan,
                TextAlignmentOptions.Center);
            slider.onValueChanged.AddListener(next => { counter.text = next.ToString("0.00"); change(next); });
        }

        public void QualityDropdown(Transform parent, float y)
        {
            var center = new Vector2(0.5f, 0.5f);
            Text(parent, "Graphics quality", center, new Vector2(-155, y), new Vector2(168, 32), 18, White);
            var background = Panel(parent, center, new Vector2(82, y), new Vector2(254, 37), new Color(0.12f, 0.24f, 0.31f));
            background.raycastTarget = true;
            var dropdown = background.gameObject.AddComponent<TMP_Dropdown>();
            dropdown.targetGraphic = background;
            dropdown.captionText = Text(background.transform, "", center, new Vector2(-7, 0), new Vector2(213, 35), 17, White);
            Text(background.transform, "V", center, new Vector2(108, 0), new Vector2(20, 32), 14, Cyan);
            var template = Panel(background.transform, new Vector2(0.5f, 0), new Vector2(0, -67), new Vector2(254, 132), Ink);
            template.raycastTarget = true;
            template.gameObject.AddComponent<RectMask2D>();
            var scroll = template.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.viewport = template.rectTransform;
            var content = Box(template.transform, "Options", new Vector2(0.5f, 1), Vector2.zero, new Vector2(254, 34));
            content.pivot = new Vector2(0.5f, 1);
            scroll.content = content;
            var option = Panel(content, center, Vector2.zero, new Vector2(254, 34), new Color(0.1f, 0.20f, 0.24f));
            option.raycastTarget = true;
            var toggle = option.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = option;
            var mark = Panel(option.transform, center, new Vector2(-110, 0), new Vector2(7, 14), Cyan);
            toggle.graphic = mark;
            dropdown.template = template.rectTransform;
            dropdown.itemText = Text(option.transform, "", center, new Vector2(8, 0), new Vector2(205, 34), 17, White);
            dropdown.AddOptions(new System.Collections.Generic.List<string>(QualitySettings.names));
            dropdown.SetValueWithoutNotify(Settings.Quality);
            dropdown.onValueChanged.AddListener(value => Settings.Quality = value);
            template.gameObject.SetActive(false);
        }

        private static Sprite RoundedSprite()
        {
            const int size = 40;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                const float radius = 8f;
                float dx = x - Mathf.Clamp(x, radius, size - radius - 1);
                float dy = y - Mathf.Clamp(y, radius, size - radius - 1);
                texture.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy))));
            }
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0,
                SpriteMeshType.FullRect, new Vector4(10, 10, 10, 10));
        }
    }

    // Releases the shared panel fallback when the generated canvas is destroyed.
    internal sealed class UiMaterialLifetime : MonoBehaviour
    {
        public Material Material { private get; set; }

        private void OnDestroy() => Destroy(Material);
    }

    // Gives enabled buttons subtle hover motion and audio feedback.
    internal sealed class MenuButtonMotion : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Button Button { private get; set; }
        private bool hovered;

        public void OnPointerEnter(PointerEventData eventData)
        {
            hovered = true;
            if (Button.interactable) AudioManager.Instance.Play("hover");
        }

        public void OnPointerExit(PointerEventData eventData) => hovered = false;

        private void Update()
        {
            var target = Vector3.one * (hovered && Button.interactable ? 1.026f : 1);
            transform.localScale = Vector3.Lerp(transform.localScale, target, Time.unscaledDeltaTime * 14);
        }
    }
}
