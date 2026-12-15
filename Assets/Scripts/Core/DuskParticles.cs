using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Particle effects that belong to one time of day, such as fireflies at dusk: scales each system's emission
    /// rate between <see cref="dayScale"/> by day and its authored rate at deepest dusk.
    /// </summary>
    public class DuskParticles : MonoBehaviour
    {
        [SerializeField] private MarshDayCycle cycle;
        [SerializeField] private ParticleSystem[] systems = new ParticleSystem[0];
        [Tooltip("Share of the authored emission rate in broad daylight.")]
        [SerializeField, Range(0f, 1f)] private float dayScale = 0.05f;

        private float[] baseRates;

        public void Configure(MarshDayCycle dayCycle, ParticleSystem[] particleSystems, float daylightScale)
        {
            cycle = dayCycle;
            systems = particleSystems;
            dayScale = daylightScale;
        }

        private void Awake()
        {
            baseRates = new float[systems.Length];
            for (int i = 0; i < systems.Length; i++)
            {
                if (systems[i] != null) baseRates[i] = systems[i].emission.rateOverTimeMultiplier;
            }
        }

        private void Update()
        {
            float dusk = cycle != null ? cycle.Dusk : 1f;
            float scale = Mathf.Lerp(dayScale, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 0.9f, dusk)));
            for (int i = 0; i < systems.Length; i++)
            {
                if (systems[i] == null) continue;
                ParticleSystem.EmissionModule emission = systems[i].emission;
                emission.rateOverTimeMultiplier = baseRates[i] * scale;
            }
        }
    }
}
