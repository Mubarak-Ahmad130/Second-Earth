using System;
using SecondEarth.Combat;
using SecondEarth.Player;
using UnityEngine;

namespace SecondEarth.AI
{
    // Animates reusable primitive rigs and clips the URP surface away after a death.
    internal sealed class CreatureVisuals : ICharacterVisuals, IDisposable
    {
        internal const float DeathDuration = 1.45f;
        private readonly Transform rig;
        private readonly Transform[] arms = new Transform[2], legs = new Transform[2];
        private readonly Renderer[] surfaces;
        private readonly Material armor, joints, eyes;
        private readonly MaterialPropertyBlock properties = new();
        private readonly ParticleSystem burst;
        private float flash, stridePhase, lastElapsed;

        public CreatureVisuals(Transform parent, bool warrior, Material template, Material particles, Texture2D dissolve)
        {
            var shellColor = warrior ? new Color(0.32f, 0.14f, 0.28f) : new Color(0.13f, 0.33f, 0.25f);
            var eyeColor = warrior ? new Color(1f, 0.3f, 0.08f) : new Color(0.22f, 1f, 0.52f);
            armor = MakeMaterial(template, shellColor, dissolve);
            joints = MakeMaterial(template, new Color(0.1f, 0.085f, 0.13f), dissolve);
            eyes = MakeMaterial(template, eyeColor, dissolve);
            foreach (var material in new[] { armor, joints, eyes })
                material.EnableKeyword("_EMISSION");
            eyes.SetColor("_EmissionColor", eyeColor * 4f);

            rig = new GameObject("Creature Rig").transform;
            rig.SetParent(parent, false);
            float height = warrior ? 1.27f : 1f;
            float width = warrior ? 1.34f : 0.83f;
            rig.localScale = new Vector3(width, height, warrior ? 1.23f : 0.9f);
            Part(rig, "Thorax", PrimitiveType.Sphere, new Vector3(0, 1.06f, 0),
                new Vector3(0.74f, 0.82f, 0.53f), armor);
            Part(rig, "Crest", PrimitiveType.Sphere, new Vector3(0, 1.52f, 0.17f),
                new Vector3(0.53f, 0.35f, 0.46f), armor);
            Part(rig, "Jaw", PrimitiveType.Sphere, new Vector3(0, 1.37f, 0.28f),
                new Vector3(0.36f, 0.18f, 0.33f), joints);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Part(rig, "Eye", PrimitiveType.Sphere, new Vector3(side * 0.15f, 1.54f, 0.356f),
                    new Vector3(0.105f, 0.066f, 0.065f), eyes);
                arms[i] = Pivot("Arms", new Vector3(side * 0.37f, 1.22f, 0));
                legs[i] = Pivot("Legs", new Vector3(side * 0.21f, 0.83f, 0));
                Part(arms[i], "Arm", PrimitiveType.Capsule, new Vector3(0, -0.25f, 0.06f),
                    new Vector3(warrior ? 0.27f : 0.16f, 0.34f, 0.21f), armor);
                Part(arms[i], "Claw", PrimitiveType.Sphere, new Vector3(0, -0.56f, 0.12f),
                    new Vector3(0.18f, 0.22f, 0.23f), joints);
                Part(legs[i], "Shin", PrimitiveType.Capsule, new Vector3(0, -0.36f, 0),
                    new Vector3(0.22f, 0.38f, 0.24f), joints);
                Part(legs[i], "Foot", PrimitiveType.Sphere, new Vector3(0, -0.74f, 0.09f),
                    new Vector3(0.24f, 0.17f, 0.38f), armor);
            }
            surfaces = rig.GetComponentsInChildren<Renderer>();
            burst = WeaponController.MakeParticles(parent, "Death Burst", particles, eyeColor, 0.8f, 0.11f, 4f);
            burst.transform.localPosition = Vector3.up * height;
            var shape = burst.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.32f;
        }

        public void SetLocomotion(float speed, float elapsed)
        {
            stridePhase += (elapsed - lastElapsed) * speed * 19f;
            lastElapsed = elapsed;
            float stride = Mathf.Sin(stridePhase) * Mathf.Clamp01(speed * 2f);
            for (int i = 0; i < 2; i++)
            {
                float swing = i == 0 ? stride : -stride;
                arms[i].localRotation = Quaternion.Euler(-28f * swing, 0f, 0f);
                legs[i].localRotation = Quaternion.Euler(30f * swing, 0f, 0f);
            }
            rig.localPosition = Vector3.up * (0.075f * Mathf.Abs(stride));
            rig.localRotation = Quaternion.identity;
        }

        public void SetAttack(float windupProgress, float recovery, float cooldown)
        {
            if (windupProgress <= 0f && recovery < cooldown - 0.23f) return;
            float lunge = Mathf.Clamp01((recovery - cooldown + 0.23f) / 0.23f);
            if (lunge <= 0f && windupProgress <= 0f) return;
            rig.localRotation = Quaternion.Euler(28f * lunge - 16f * windupProgress, 0f, 0f);
            rig.localPosition += Vector3.forward * (0.28f * lunge);
            foreach (var arm in arms)
                arm.localRotation = Quaternion.Euler(-92f * lunge - 48f * windupProgress, 0f, 0f);
        }

        public void Flash() => flash = 0.14f;

        public void TickFlash(float dt)
        {
            if (flash <= 0f) return;
            flash = Mathf.Max(0f, flash - dt);
            ApplySurface(0f);
        }

        public void Burst() => burst.Emit(42);

        public void SetDeath(float elapsed)
        {
            flash = Mathf.Max(0f, 0.14f - elapsed);
            float collapse = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / 0.42f));
            rig.localPosition = Vector3.down * (0.16f * collapse);
            rig.localRotation = Quaternion.Euler(12f * collapse, 0f, -84f * collapse);
            ApplySurface(Mathf.Clamp01((elapsed - 0.32f) / (DeathDuration - 0.32f)));
        }

        private void ApplySurface(float cutoff)
        {
            foreach (var surface in surfaces)
            {
                Color emission = surface.sharedMaterial.GetColor("_EmissionColor");
                properties.SetColor("_EmissionColor", Color.Lerp(emission, Color.white * 3f, flash / 0.14f));
                properties.SetFloat("_Cutoff", cutoff);
                surface.SetPropertyBlock(properties);
            }
        }

        internal static Texture2D MakeDissolveTexture()
        {
            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false, true)
            {
                name = "Creature Dissolve Mask",
                filterMode = FilterMode.Point
            };
            var random = new System.Random(2150);
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new Color32(255, 255, 255, (byte)random.Next(24, 255));
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static Material MakeMaterial(Material template, Color color, Texture2D dissolve)
        {
            var material = new Material(template);
            material.SetColor("_BaseColor", color);
            material.SetTexture("_BaseMap", dissolve);
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_Cutoff", 0f);
            material.EnableKeyword("_ALPHATEST_ON");
            return material;
        }

        private Transform Pivot(string name, Vector3 position)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(rig, false);
            pivot.localPosition = position;
            return pivot;
        }

        private static void Part(Transform parent, string name, PrimitiveType shape, Vector3 position, Vector3 size, Material material)
        {
            var part = GameObject.CreatePrimitive(shape);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = size;
            part.GetComponent<Renderer>().sharedMaterial = material;
            var collider = part.GetComponent<Collider>();
            collider.enabled = false;
            UnityEngine.Object.Destroy(collider);
        }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(armor);
            UnityEngine.Object.Destroy(joints);
            UnityEngine.Object.Destroy(eyes);
        }
    }
}
