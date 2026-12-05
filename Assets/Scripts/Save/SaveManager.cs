using System;
using UnityEngine;

namespace SecondEarth.Save
{
    // Stores the last completed checkpoint and rejects incompatible save data.
    public static class SaveManager
    {
        public const string Arrival = "arrival";
        public const string OutpostA = "outpost-a";
        public const int ZoneOne = 1;
        private const string Key = "SecondEarth.Checkpoint";
        [Serializable]
        public sealed class Checkpoint
        {
            public int version = 2;
            public string id;
            public float health = 100;
            public float oxygen = 100;
            public int[] capturedZones = Array.Empty<int>();
            public float missionSeconds;
            public int enemiesDefeated;
            public int magazine = 30;
            public int reserve = 90;
            public int medkits;
            public int tanks;
            public int[] collectedSupplies = Array.Empty<int>();

            public bool HasCaptured(int zone) => Array.IndexOf(capturedZones ?? Array.Empty<int>(), zone) >= 0;
        }

        public static bool TryRead(out Checkpoint checkpoint)
        {
            checkpoint = null;
            if (!PlayerPrefs.HasKey(Key)) return false;
            try
            {
                checkpoint = JsonUtility.FromJson<Checkpoint>(PlayerPrefs.GetString(Key));
                if (checkpoint == null) return false;
                // The Phase 1–3 arrival checkpoint predates inventory and capture.
                if (checkpoint.version == 1 && checkpoint.id == Arrival)
                {
                    checkpoint = new Checkpoint { id = Arrival };
                    return true;
                }
                return checkpoint.version == 2 &&
                    (checkpoint.id == OutpostA ? checkpoint.HasCaptured(ZoneOne) :
                        checkpoint.id == Arrival && !checkpoint.HasCaptured(ZoneOne)) &&
                    IsFinite(checkpoint.health) && checkpoint.health > 0f && checkpoint.health <= 100f &&
                    IsFinite(checkpoint.oxygen) && checkpoint.oxygen >= 0f && checkpoint.oxygen <= 100f &&
                    IsFinite(checkpoint.missionSeconds) && checkpoint.missionSeconds >= 0f &&
                    checkpoint.enemiesDefeated >= 0 && checkpoint.magazine is >= 0 and <= 30 &&
                    checkpoint.reserve is >= 0 and <= 1000000 && checkpoint.medkits is >= 0 and <= 1000000 &&
                    checkpoint.tanks is >= 0 and <= 1000000;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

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
