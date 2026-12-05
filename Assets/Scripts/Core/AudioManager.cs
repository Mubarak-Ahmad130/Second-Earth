using System.Collections.Generic;
using UnityEngine;

namespace SecondEarth.Core
{
    // Synthesizes replaceable clips and mixes music separately from sound effects.
    public sealed class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }
        private readonly Dictionary<string, AudioClip> clips = new();
        private AudioSource effects, music, wind;
        private const int Rate = 22050;

        private void Awake()
        {
            Instance = this;
            effects = gameObject.AddComponent<AudioSource>();
            music = gameObject.AddComponent<AudioSource>();
            wind = gameObject.AddComponent<AudioSource>();
            Register("hover", 0.08f, 720, 590, 0.10f);
            Register("click", 0.14f, 480, 240, 0.17f);
            Register("radio", 0.095f, 510, 330, 0.28f);
            Register("thruster", 1.45f, 70, 29, 0.48f);
            Register("hatch", 0.8f, 130, 48, 0.26f);
            Register("rifle", 0.22f, 115, 42, 0.8f);
            Register("reload", 0.23f, 390, 125, 0.5f);
            Register("pickup", 0.20f, 510, 1160, 0.05f);
            Register("footstep", 0.14f, 78, 50, 0.7f);
            Register("growl", 0.68f, 95, 37, 0.24f);
            Register("enemy-hit", 0.16f, 230, 68, 0.62f);
            Register("enemy-death", 0.62f, 175, 26, 0.56f);
            Register("melee-hit", 0.21f, 105, 38, 0.71f);
            Register("oxygen", 0.24f, 880, 840, 0.04f);
            Register("tower", 2f, 55, 55, 0f);
            clips["music"] = BuildLoop("music", true);
            clips["wind"] = BuildLoop("wind", false);
            StartLoop(music, "music");
            StartLoop(wind, "wind");
            ApplySettings();
        }

        public void ApplySettings()
        {
            effects.volume = Settings.Effects;
            music.volume = Settings.Music;
            wind.volume = Settings.Effects * 0.44f;
        }

        public void Replace(string key, AudioClip clip)
        {
            if (clip != null) clips[key] = clip;
        }

        public void Play(string key)
        {
            if (!string.IsNullOrEmpty(key) && clips.TryGetValue(key, out var clip))
                effects.PlayOneShot(clip);
        }

        private void Register(string key, float duration, float start, float end, float noise)
        {
            var random = new System.Random(1927);
            var samples = new float[Mathf.RoundToInt(duration * Rate)];
            float phase = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / (samples.Length - 1);
                phase += 2 * Mathf.PI * Mathf.Lerp(start, end, t) / Rate;
                float envelope = Mathf.Min(t * 35f, 1f) * (1f - t) * (1f - t);
                samples[i] = ((1 - noise) * Mathf.Sin(phase) + noise * (2 * (float)random.NextDouble() - 1)) * envelope * 0.6f;
            }
            clips[key] = Create(key, samples);
        }

        private static AudioClip BuildLoop(string key, bool tonal)
        {
            var random = new System.Random(541);
            var samples = new float[Rate * 12];
            float filtered = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / Rate;
                float seam = Mathf.SmoothStep(0, 1, Mathf.Min(t, 12f - t) * 2f);
                filtered = Mathf.Lerp(filtered, 2f * (float)random.NextDouble() - 1f, 0.035f);
                samples[i] = seam * (tonal
                    ? (Mathf.Sin(t * Mathf.PI * 110) * 0.12f + Mathf.Sin(t * Mathf.PI * 165) * 0.055f
                        + Mathf.Sin(t * Mathf.PI * 262) * (0.018f + 0.012f * Mathf.Cos(t * Mathf.PI / 3)))
                    : filtered * (0.55f + 0.25f * Mathf.Cos(t * Mathf.PI / 3)));
            }
            return Create(key, samples);
        }

        private static AudioClip Create(string key, float[] samples)
        {
            var clip = AudioClip.Create(key, samples.Length, 1, Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void StartLoop(AudioSource source, string key)
        {
            source.clip = clips[key];
            source.loop = true;
            source.Play();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
