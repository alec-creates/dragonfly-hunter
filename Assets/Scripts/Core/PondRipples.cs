using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Now and then a ring spreads on one of the ponds, as if a bug touched down or something rose beneath: one
    /// pooled particle system emits each ripple where it falls, bigger ponds getting more of them. Purely cosmetic, so
    /// every machine rolls its own. Added and configured by the marsh spawner.
    /// </summary>
    public sealed class PondRipples : MonoBehaviour
    {
        [SerializeField] private ParticleSystem rings;
        [Tooltip("Average seconds between ripples, across all the ponds together.")]
        [SerializeField] private float meanInterval = 1.6f;
        [Tooltip("Widest a ripple spreads, in metres.")]
        [SerializeField] private float ringSize = 1.4f;

        private Vector3[] centres = new Vector3[0];
        private float[] reaches = new float[0];
        private float[] cumulativeArea = new float[0];
        private float timer;

        /// <param name="waterCentres">Each pond's centre, at its water level.</param>
        /// <param name="openReach">How far from each centre a ring may start and stay on the water.</param>
        public void Configure(ParticleSystem system, IReadOnlyList<Vector3> waterCentres, IReadOnlyList<float> openReach,
                              float interval, float size)
        {
            rings = system;
            meanInterval = Mathf.Max(0.05f, interval);
            ringSize = Mathf.Max(0.05f, size);
            int count = Mathf.Min(waterCentres.Count, openReach.Count);
            centres = new Vector3[count];
            reaches = new float[count];
            cumulativeArea = new float[count];
            float total = 0f;
            for (int i = 0; i < count; i++)
            {
                centres[i] = waterCentres[i];
                reaches[i] = Mathf.Max(0f, openReach[i] - ringSize * 0.5f);
                total += reaches[i] * reaches[i];
                cumulativeArea[i] = total;
            }
            timer = meanInterval * Random.value;
        }

        private void Update()
        {
            if (rings == null || centres.Length == 0 || cumulativeArea[centres.Length - 1] <= 0f) return;
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = meanInterval * Mathf.Lerp(0.35f, 1.65f, Random.value);

            float pick = Random.value * cumulativeArea[centres.Length - 1];
            int pond = 0;
            while (pond < centres.Length - 1 && cumulativeArea[pond] < pick) pond++;
            Vector2 offset = Random.insideUnitCircle * reaches[pond];

            var ripple = new ParticleSystem.EmitParams
            {
                position = centres[pond] + new Vector3(offset.x, 0.02f, offset.y),
                startSize = ringSize * Mathf.Lerp(0.7f, 1.1f, Random.value),
                startLifetime = Mathf.Lerp(1.8f, 2.6f, Random.value),
                applyShapeToPosition = false,
            };
            rings.Emit(ripple, 1);
            // Often a smaller ring follows inside the first.
            if (Random.value < 0.5f)
            {
                ripple.startSize *= 0.55f;
                ripple.startLifetime *= 0.8f;
                ripple.position += new Vector3(0f, 0.002f, 0f);
                rings.Emit(ripple, 1);
            }
        }
    }
}
