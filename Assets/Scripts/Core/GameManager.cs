using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SecondEarth.Core
{
    public enum GameState { MainMenu, Cutscene, Playing, Paused, GameOver, Victory, MissionComplete }

    // Keeps the game state and scene fade alive across scene changes.
    public sealed class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }
        public GameState State { get; private set; }
        public event Action<GameState> StateChanged;
        public string CheckpointId { get; private set; }

        public static GameManager Ensure()
        {
            if (Instance == null)
                new GameObject("Second Earth Systems").AddComponent<GameManager>();
            return Instance;
        }

        private void Awake()
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            Settings.Apply();
            gameObject.AddComponent<AudioManager>();
            gameObject.AddComponent<SceneLoader>();
        }

        public void SetState(GameState state)
        {
            Time.timeScale = state is GameState.Paused or GameState.GameOver or GameState.MissionComplete ? 0f : 1f;
            if (State == state) return;
            State = state;
            StateChanged?.Invoke(state);
        }

        public void Load(string scene, string checkpointId = null) => TryLoad(scene, checkpointId);

        public bool TryLoad(string scene, string checkpointId = null)
        {
            if (!GetComponent<SceneLoader>().Begin(scene)) return false;
            CheckpointId = checkpointId;
            return true;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }

    // Draws a persistent black overlay and uses unscaled time so pause cannot block exits.
    internal sealed class SceneLoader : MonoBehaviour
    {
        private Image overlay;
        private bool loading;

        private void Awake()
        {
            var root = new GameObject("Scene Fade", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;
            var screen = new GameObject("Black", typeof(RectTransform), typeof(Image));
            screen.transform.SetParent(root.transform, false);
            overlay = screen.GetComponent<Image>();
            overlay.rectTransform.anchorMax = Vector2.one;
            overlay.rectTransform.offsetMin = overlay.rectTransform.offsetMax = Vector2.zero;
            SetOpacity(0f);
        }

        public bool Begin(string scene)
        {
            if (loading) return false;
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                Debug.LogError($"Scene {scene} is missing from the build profile.");
                return false;
            }
            StartCoroutine(Load(scene));
            return true;
        }

        private IEnumerator Load(string scene)
        {
            loading = true;
            yield return Fade(0f, 1f);
            yield return SceneManager.LoadSceneAsync(scene);
            yield return Fade(1f, 0f);
            loading = false;
        }

        private IEnumerator Fade(float from, float to)
        {
            const float duration = 0.45f;
            for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                SetOpacity(Mathf.SmoothStep(from, to, elapsed / duration));
                yield return null;
            }
            SetOpacity(to);
        }

        private void SetOpacity(float opacity)
        {
            overlay.color = new Color(0, 0, 0, opacity);
            overlay.raycastTarget = opacity > 0f;
        }
    }

    // Stores local options independently of mission checkpoints.
    public static class Settings
    {
        public static float Master { get => PlayerPrefs.GetFloat("SE.Master", 0.8f); set => Store("SE.Master", value); }
        public static float Music { get => PlayerPrefs.GetFloat("SE.Music", 0.45f); set => Store("SE.Music", value); }
        public static float Effects { get => PlayerPrefs.GetFloat("SE.Effects", 0.75f); set => Store("SE.Effects", value); }
        public static float Sensitivity { get => PlayerPrefs.GetFloat("SE.Sensitivity", 1f); set => Store("SE.Sensitivity", value, 0.25f, 3f); }
        public static int Quality
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt("SE.Quality", QualitySettings.GetQualityLevel()), 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            set { PlayerPrefs.SetInt("SE.Quality", value); Apply(); }
        }
        public static bool Fullscreen
        {
            get => PlayerPrefs.GetInt("SE.Fullscreen", Screen.fullScreen ? 1 : 0) == 1;
            set { PlayerPrefs.SetInt("SE.Fullscreen", value ? 1 : 0); Apply(); }
        }

        public static void Apply()
        {
            AudioListener.volume = Master;
            if (QualitySettings.names.Length > 0 && Quality != QualitySettings.GetQualityLevel())
                QualitySettings.SetQualityLevel(Quality, true);
            if (Screen.fullScreen != Fullscreen) Screen.fullScreen = Fullscreen;
            if (AudioManager.Instance != null) AudioManager.Instance.ApplySettings();
        }

        private static void Store(string key, float value, float min = 0f, float max = 1f)
        {
            PlayerPrefs.SetFloat(key, Mathf.Clamp(value, min, max));
            Apply();
        }
    }
}
