using System.Collections.Generic;
using UnityEngine;

namespace SecondEarth.Core
{
    // Synthesizes replaceable clips and mixes music separately from sound effects.
    public sealed class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }
        private readonly Dictionary<string, AudioClip> clips = new();
        private AudioSource effects, music, combatMusic, wind, tower;
        private float tension, desiredTension, towerPresence;
        private bool nearOutpost;
        private readonly Dictionary<string, AudioClip[]> variations = new();
        private const int Rate = 22050;

        private void Awake()
        {
            Instance = this;
            effects = gameObject.AddComponent<AudioSource>();
            music = gameObject.AddComponent<AudioSource>();
            wind = gameObject.AddComponent<AudioSource>();
            combatMusic = gameObject.AddComponent<AudioSource>();
            tower = gameObject.AddComponent<AudioSource>();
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
            Register("step-sand", 0.17f, 107, 42, 0.88f);
            Register("step-rock", 0.12f, 295, 80, 0.48f);
            Register("step-metal", 0.26f, 620, 360, 0.22f);
            Register("rifle-alt", 0.25f, 142, 36, 0.76f);
            Register("reload-alt", 0.23f, 530, 146, 0.42f);
            Register("growl-alt", 0.78f, 128, 31, 0.23f);
            Register("radio-static", 0.08f, 920, 350, 0.84f);
            foreach (string key in new[] { "rifle", "reload", "growl" })
                variations[key] = new[] { clips[key], clips[key + "-alt"] };

            clips["music"] = BuildLoop("music", true);
            clips["combat-music"] = BuildLoop("combat-music", true);
            clips["tower-hum"] = BuildLoop("tower-hum", true);
            clips["wind"] = BuildLoop("wind", false);
            StartLoop(music, "music");
            StartLoop(wind, "wind");
            StartLoop(combatMusic, "combat-music");
            StartLoop(tower, "tower-hum");
            ApplySettings();
        }

        public void ApplySettings()
        {
            effects.volume = Settings.Effects;
            Mix(Settings.Music, Settings.Effects);
        }

        internal void SetEnvironment(bool combat, bool safe, float towerProximity)
        {
            nearOutpost = safe;
            desiredTension = combat && !safe ? 1f : 0f;
            towerPresence = Mathf.Clamp01(towerProximity);
        }

        private void Update()
        {
            tension = Mathf.MoveTowards(tension, desiredTension, Time.unscaledDeltaTime * 0.65f);
            Mix(Settings.Music, Settings.Effects);
        }

        private void Mix(float musicLevel, float effectsLevel)
        {
            music.volume = musicLevel * (1f - 0.8f * tension);
            combatMusic.volume = musicLevel * tension * 0.82f;
            float gust = 0.31f + 0.16f * Mathf.PerlinNoise(Time.unscaledTime * 0.19f, 0.6f);
            wind.volume = effectsLevel * gust * (nearOutpost ? 0.35f : 1f);
            tower.volume = effectsLevel * towerPresence * 0.3f;
        }

        public void Replace(string key, AudioClip clip)
        {
            if (clip != null) clips[key] = clip;
        }

        public void Play(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (variations.TryGetValue(key, out var choices))
                effects.PlayOneShot(choices[Random.Range(0, choices.Length)]);
            else if (clips.TryGetValue(key, out var clip))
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
                if (key == "combat-music")
                {
                    float pulse = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(t * Mathf.PI * 4f), 4f);
                    samples[i] = seam * (Mathf.Sin(t * Mathf.PI * 110f) * (0.12f + pulse * 0.15f)
                        + Mathf.Sin(t * Mathf.PI * 156f) * 0.07f + filtered * pulse * 0.12f);
                    continue;
                }
                if (key == "tower-hum")
                {
                    samples[i] = Mathf.Sin(t * Mathf.PI * 110f) * (0.16f + 0.07f * Mathf.Cos(t * Mathf.PI))
                        + Mathf.Sin(t * Mathf.PI * 220f) * 0.04f;
                    continue;
                }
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
