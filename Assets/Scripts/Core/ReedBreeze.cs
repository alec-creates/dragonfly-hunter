using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Gentle reed sway: holds the reed materials' wind (the WindFoliage shader) at a calm sway and lets a slow breeze
    /// swell through it every so often, never the same twice in a row. One float per material per frame.
    /// </summary>
    public sealed class ReedBreeze : MonoBehaviour
    {
        private static readonly int WindStrengthId = Shader.PropertyToID("_WindStrength");
        private static readonly int WindSpeedId = Shader.PropertyToID("_WindSpeed");

        [SerializeField] private Material[] reeds = new Material[0];
        [Tooltip("Calm sway at the reed tips, in metres.")]
        [SerializeField] private float calm = 0.18f;
        [Tooltip("Extra sway at a breeze's peak, in metres.")]
        [SerializeField] private float gust = 0.12f;
        [Tooltip("Seconds from one breeze to the next.")]
        [SerializeField] private float gustPeriod = 11f;
        [SerializeField] private float speed = 0.8f;

        public void Configure(Material[] reedMaterials, float calmSway, float swaySpeed, float gustSway, float period)
        {
            reeds = reedMaterials ?? new Material[0];
            calm = Mathf.Max(0f, calmSway);
            speed = Mathf.Max(0f, swaySpeed);
            gust = Mathf.Max(0f, gustSway);
            gustPeriod = Mathf.Max(0.5f, period);
            for (int i = 0; i < reeds.Length; i++)
                if (reeds[i] != null) reeds[i].SetFloat(WindSpeedId, speed);
        }

        private void Update()
        {
            float sway = Sway(Time.time, calm, gust, gustPeriod);
            for (int i = 0; i < reeds.Length; i++)
                if (reeds[i] != null) reeds[i].SetFloat(WindStrengthId, sway);
        }

        /// <summary>
        /// The sway at <paramref name="time"/>: <paramref name="calm"/> plus a breeze that swells and settles once a
        /// <paramref name="period"/>, its peaks varied by a slower beat.
        /// </summary>
        public static float Sway(float time, float calm, float gust, float period)
        {
            float phase = time / Mathf.Max(0.5f, period) * Mathf.PI * 2f;
            float swell = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(phase), 2f);
            float beat = 0.6f + 0.4f * Mathf.Sin(phase * 0.37f + 1.3f);
            return calm + gust * swell * beat;
        }
    }
}
