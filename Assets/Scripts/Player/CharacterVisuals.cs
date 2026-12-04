using UnityEngine;

namespace SecondEarth.Player
{
    // Lets a character swap procedural parts for an Animator-driven model later.
    public interface ICharacterVisuals
    {
        void SetLocomotion(float speed, float elapsed);
    }

    // Swings opposite limb pairs and bobs the assembled suit while it walks.
    public sealed class CharacterVisuals : ICharacterVisuals
    {
        private readonly Transform[] arms, legs;
        private readonly Transform[] body;
        private readonly Vector3[] rests;

        public CharacterVisuals(Transform avatar)
        {
            arms = new[] { avatar.Find("Arm Left"), avatar.Find("Arm Right") };
            legs = new[] { avatar.Find("Leg Left"), avatar.Find("Leg Right") };
            body = new[] { avatar.Find("Suit"), avatar.Find("Helmet"), avatar.Find("Visor"), avatar.Find("Oxygen Tank") };
            rests = System.Array.ConvertAll(body, part => part.localPosition);
        }

        public void SetLocomotion(float speed, float elapsed)
        {
            float stride = Mathf.Sin(elapsed * 7.5f) * Mathf.Clamp01(speed);
            for (int i = 0; i < 2; i++)
            {
                float swing = i == 0 ? stride : -stride;
                arms[i].localRotation = Quaternion.Euler(-20 * swing, 0, 0);
                legs[i].localRotation = Quaternion.Euler(27 * swing, 0, 0);
            }
            for (int i = 0; i < body.Length; i++)
                body[i].localPosition = rests[i] + Vector3.up * (0.038f * Mathf.Abs(stride));
        }
    }
}
