using System;
using UnityEngine;

namespace SecondEarth.Cutscene
{
    public enum ShotStage { Earth, Briefing, Descent, Arrival }

    // Stores the sequence as editable Inspector data instead of requiring Timeline.
    [CreateAssetMenu(menuName = "SecondEarth/Cutscene Sequence")]
    public sealed class CutsceneSequence : ScriptableObject
    {
        [Header("Cinematic shots")]
        [Tooltip("Shots are played in order. Camera position and look target are in world space.")]
        public CutsceneShot[] shots = Array.Empty<CutsceneShot>();
    }

    [Serializable]
    public sealed class CutsceneShot
    {
        public ShotStage stage;
        public Vector3 cameraStart;
        public Vector3 cameraEnd;
        public Vector3 lookTarget;
        [Min(0.2f)] public float duration = 5;
        [TextArea] public string subtitle;
        public string soundKey;
        [Range(0, 2)] public float fadeSeconds = 0.4f;
    }
}
