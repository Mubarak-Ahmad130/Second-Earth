using SecondEarth.AI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SecondEarth.Core
{
    // Owns reusable landing dust emitters and applies the current URP quality tier.
    internal sealed class MarsAtmosphere : MonoBehaviour
    {
        private Camera view;
        private UniversalAdditionalCameraData cameraData;
        private Terrain terrain;
        private Transform player;
        private ParticleSystem motes, streaks, devil;
        private float nextDevil;
        private int tier = -1;
        private UniversalRenderPipelineAsset activePipeline;
        private float previousShadowDistance;
        private readonly float[] cullDistances = new float[32];
        internal const string DecorationLayer = "Mars Decoration";

        internal void Initialize(MarsWorld world, Camera camera, Terrain ground, Transform target)
        {
            view = camera;
            cameraData = view.GetUniversalAdditionalCameraData();
            terrain = ground;
            player = target;
            var tint = new Color32(217, 160, 102, 100);
            motes = world.ParticleCloud("Visor Dust", target.position, new Vector3(16, 6, 16), 0, tint);
            streaks = world.ParticleCloud("Ground Wind", target.position, new Vector3(20, 0.2f, 17), 0, tint);
            devil = world.ParticleCloud("Dust Devil", target.position, new Vector3(2, 3, 2), 0, tint);
            Wind(motes, 1.9f, 0.18f, 0f);
            Wind(streaks, 7f, 0.07f, 0f);
            Wind(devil, 0.7f, 2.8f, 3.7f);
            streaks.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.Stretch;
            nextDevil = Time.time + 12f;
            ApplyQuality();
        }

        private static void Wind(ParticleSystem system, float speed, float lift, float turn)
        {
            var main = system.main;
            main.startSpeed = 0f;
            var velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = speed;
            velocity.y = lift;
            velocity.orbitalY = turn;
        }

        private void LateUpdate()
        {
            int quality = QualitySettings.GetQualityLevel();
            if (quality != tier || GraphicsSettings.currentRenderPipeline != activePipeline) ApplyQuality();
            var position = player.position;
            motes.transform.position = position + Vector3.up * 1.4f;
            streaks.transform.position = ZoneManager.GroundPoint(terrain, position + player.forward * 5f) + Vector3.up * 0.22f;
            if (tier == 0 || Time.timeScale == 0f || Time.time < nextDevil) return;
            nextDevil = Time.time + 21f;
            devil.transform.position = ZoneManager.GroundPoint(terrain, position + player.forward * 20f + player.right * 8f);
            devil.Emit(78);
        }

        private void ApplyQuality()
        {
            tier = QualitySettings.GetQualityLevel();
            RestoreShadows();
            activePipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (activePipeline != null)
            {
                previousShadowDistance = activePipeline.shadowDistance;
                activePipeline.shadowDistance = Mathf.Min(previousShadowDistance, tier == 0 ? 35f : 95f);
            }
            cameraData.renderPostProcessing = tier > 0;
            Rate(motes, tier == 0 ? 14 : 58);
            Rate(streaks, tier == 0 ? 0 : 34);
            int layer = LayerMask.NameToLayer(DecorationLayer);
            if (layer < 0) return;
            cullDistances[layer] = tier == 0 ? 65 : 135;
            view.layerCullDistances = cullDistances;
            view.layerCullSpherical = true;
        }

        private void OnDestroy() => RestoreShadows();

        private void RestoreShadows()
        {
            if (activePipeline != null) activePipeline.shadowDistance = previousShadowDistance;
        }

        private static void Rate(ParticleSystem system, float rate)
        {
            var emission = system.emission;
            emission.rateOverTime = rate;
        }
    }
}
