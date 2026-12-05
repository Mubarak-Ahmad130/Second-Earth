using System.Collections.Generic;
using SecondEarth.AI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SecondEarth.UI
{
    // Projects visible enemy health bars and shows the direction of the latest melee hit.
    internal sealed class CombatHud
    {
        private const float HitDuration = 0.46f;
        private static readonly Color Red = new(1f, 0.15f, 0.12f);
        private readonly UiKit ui;
        private readonly Camera view;
        private readonly RectTransform root;
        private readonly TextMeshProUGUI direction;
        private readonly List<Image> edges = new();
        private readonly List<(EnemyAI enemy, Image track, Image fill)> bars = new();
        private Vector3 hitOrigin;
        private float hitTime;

        internal CombatHud(UiKit ui, Camera view)
        {
            this.ui = ui;
            this.view = view;
            root = UiKit.Box(ui.Root, "Combat HUD", new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            direction = ui.Text(root, "^", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44, 44),
                36f, Red, TextAlignmentOptions.Center);
            direction.fontStyle = FontStyles.Bold;

            // Layer the outer bands so the flash is strongest at the screen edge.
            for (int side = 0; side < 4; side++)
            {
                for (int band = 0; band < 5; band++)
                {
                    float depth = band * 6f;
                    var image = ui.Panel(root, Vector2.zero, Vector2.zero, Vector2.zero, Color.clear, false);
                    var rect = image.rectTransform;
                    rect.anchorMin = side switch { 1 => Vector2.right, 3 => Vector2.up, _ => Vector2.zero };
                    rect.anchorMax = side switch { 0 => Vector2.up, 2 => Vector2.right, _ => Vector2.one };
                    rect.offsetMin = side switch
                    {
                        0 => new Vector2(depth, 0f), 1 => new Vector2(-depth - 6f, 0f),
                        2 => new Vector2(0f, depth), _ => new Vector2(0f, -depth - 6f)
                    };
                    rect.offsetMax = side switch
                    {
                        0 => new Vector2(depth + 6f, 0f), 1 => new Vector2(-depth, 0f),
                        2 => new Vector2(0f, depth + 6f), _ => new Vector2(0f, -depth)
                    };
                    edges.Add(image);
                }
            }
            direction.gameObject.SetActive(false);
        }

        internal void Track(EnemyAI enemy)
        {
            var track = ui.Panel(root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(84f, 9f), UiKit.Ink, false);
            var fill = ui.Panel(track.transform, new Vector2(0f, 0.5f), Vector2.right * 2f, new Vector2(80f, 5f), Red, false);
            fill.rectTransform.pivot = new Vector2(0f, 0.5f);
            track.gameObject.SetActive(false);
            bars.Add((enemy, track, fill));
        }

        internal void PlayerHit(Vector3 source)
        {
            hitOrigin = source;
            hitTime = HitDuration;
        }

        internal void SetVisible(bool visible) => root.gameObject.SetActive(visible);

        internal void Tick(Vector3 playerPosition, float dt)
        {
            hitTime = Mathf.Max(0f, hitTime - dt);
            float alpha = hitTime / HitDuration;
            direction.gameObject.SetActive(alpha > 0f);
            if (alpha > 0f)
            {
                var flat = Vector3.ProjectOnPlane(hitOrigin - playerPosition, Vector3.up).normalized;
                var local = Quaternion.Euler(0f, -view.transform.eulerAngles.y, 0f) * flat;
                var bearing = new Vector2(local.x, local.z);
                direction.rectTransform.anchoredPosition = bearing * 105f;
                direction.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(bearing.x, bearing.y) * Mathf.Rad2Deg);
                direction.color = new Color(Red.r, Red.g, Red.b, alpha);
            }

            for (int i = 0; i < edges.Count; i++)
                edges[i].color = new Color(Red.r, Red.g, Red.b, alpha * (5 - i % 5) * 0.08f);

            for (int i = bars.Count - 1; i >= 0; i--)
            {
                var (enemy, track, fill) = bars[i];
                if (enemy == null || enemy.CurrentState == EnemyAI.State.Dead)
                {
                    track.gameObject.SetActive(false);
                    Object.Destroy(track.gameObject);
                    bars.RemoveAt(i);
                    continue;
                }

                var point = enemy.BarPosition;
                var viewport = view.WorldToViewportPoint(point);
                bool visible = viewport.z > 0f && viewport.z < 32f &&
                    viewport.x > 0.02f && viewport.x < 0.98f && viewport.y > 0.03f && viewport.y < 0.97f &&
                    !Physics.Linecast(view.transform.position, point, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                track.gameObject.SetActive(visible);
                if (!visible) continue;
                track.rectTransform.anchorMin = track.rectTransform.anchorMax = new Vector2(viewport.x, viewport.y);
                fill.rectTransform.sizeDelta = new Vector2(80f * enemy.HealthFraction, 5f);
            }
        }
    }
}
