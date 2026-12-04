using System;
using UnityEngine;

namespace SecondEarth.Save
{
    // Stores the last completed checkpoint and rejects incompatible save data.
    public static class SaveManager
    {
        private const string Key = "SecondEarth.Checkpoint";
        [Serializable]
        public sealed class Checkpoint
        {
            public int version = 1;
            public string id;
            public float health = 100;
            public float oxygen = 100;
            public int[] capturedZones = Array.Empty<int>();
            public float missionSeconds;
            public int enemiesDefeated;
        }

        public static bool TryRead(out Checkpoint checkpoint)
        {
            checkpoint = null;
            if (!PlayerPrefs.HasKey(Key)) return false;
            try
            {
                checkpoint = JsonUtility.FromJson<Checkpoint>(PlayerPrefs.GetString(Key));
                return checkpoint != null && checkpoint.version == 1 && !string.IsNullOrWhiteSpace(checkpoint.id);
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        public static void Write(Checkpoint checkpoint)
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(checkpoint));
            PlayerPrefs.Save();
        }

        public static void Clear()
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
        }
    }
}
