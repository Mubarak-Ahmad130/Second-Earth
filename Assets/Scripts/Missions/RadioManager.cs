using SecondEarth.Core;
using SecondEarth.UI;
using UnityEngine;

namespace SecondEarth.Missions
{
    // Reveals Voss subtitles and plays short radio blips on the gameplay clock.
    internal sealed class RadioManager
    {
        private readonly SurvivalHud hud;
        private string line;
        private float elapsed;
        private int previous;

        public RadioManager(SurvivalHud hud) => this.hud = hud;

        public void Speak(string message)
        {
            line = message;
            elapsed = 0;
            previous = 0;
            hud.SetRadio(line, 0);
            AudioManager.Instance.Play("radio-static");
            AudioManager.Instance.Play("radio");
        }

        public void Tick(float dt)
        {
            if (line == null) return;
            elapsed += dt;
            int count = Mathf.Min(line.Length, Mathf.FloorToInt(elapsed * 29f));
            if (count / 9 > previous / 9) AudioManager.Instance.Play("radio");
            if (count != previous) hud.SetRadio(line, count);
            previous = count;
            if (elapsed < line.Length / 29f + 3f) return;
            line = null;
            hud.SetRadio(null, 0);
        }
    }
}
