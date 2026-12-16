using UnityEngine;
using UnityEngine.Rendering;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Rain streaks built in code, so no prefab or material asset is needed: one world-space particle system in a box
    /// above the local camera, following it, falling with the wind. <see cref="Apply"/> sets how hard it rains; at zero
    /// nothing is emitted and drops already falling finish. Below the marsh (the nymph pond) it stops. One draw call,
    /// no collisions, and nothing is allocated per frame.
    /// </summary>
    public sealed class WeatherRainFx : MonoBehaviour
    {
        // Below this height the camera is under the marsh, where it does not rain.
        private const float UnderGround = -1f;
        private const float MinEmitRain = 0.01f;

        [Tooltip("Drops per second in the heaviest rain.")]
        [SerializeField] private float maxDropsPerSecond = 900f;
        [SerializeField] private int maxDrops = 1800;
        [Tooltip("Width and depth of the box around the camera that drops start in, in metres.")]
        [SerializeField] private float areaSize = 28f;
        [Tooltip("How far above the camera drops start, in metres.")]
        [SerializeField] private float startHeight = 9f;
        [SerializeField] private float fallSpeed = 11f;
        [Tooltip("How much of the wind's speed tilts the drops.")]
        [SerializeField] private float windTilt = 0.8f;
        [SerializeField] private Color dropColor = new Color(0.78f, 0.84f, 0.92f, 0.28f);

        private ParticleSystem drops;
        private Material material;
        private Vector3 lastWind = new Vector3(float.NaN, 0f, 0f);
        private float rain;
        private Vector3 wind;

        private void Awake() => Build();

        private void OnDestroy()
        {
            if (material != null) Destroy(material);
        }

        /// <summary>Rain strength 0 to 1 and the wind in metres per second; applied next frame.</summary>
        public void Apply(float rainStrength, Vector3 windVelocity)
        {
            rain = Mathf.Clamp01(rainStrength);
            wind = windVelocity;
        }

        private void LateUpdate()
        {
            if (drops == null) return;
            Camera cam = Camera.main;
            bool emit = cam != null && rain > MinEmitRain && cam.transform.position.y > UnderGround;
            if (cam != null) transform.position = cam.transform.position + Vector3.up * startHeight;

            ParticleSystem.EmissionModule emission = drops.emission;
            emission.rateOverTime = emit ? rain * maxDropsPerSecond : 0f;
            if (emit && !drops.isPlaying) drops.Play();
            else if (!emit && drops.isPlaying && drops.particleCount == 0) drops.Stop();

            if ((wind - lastWind).sqrMagnitude > 0.01f || float.IsNaN(lastWind.x))
            {
                lastWind = wind;
                ParticleSystem.VelocityOverLifetimeModule velocity = drops.velocityOverLifetime;
                velocity.x = new ParticleSystem.MinMaxCurve(wind.x * windTilt);
                velocity.y = new ParticleSystem.MinMaxCurve(-fallSpeed);
                velocity.z = new ParticleSystem.MinMaxCurve(wind.z * windTilt);
            }
        }

        private void Build()
        {
            drops = gameObject.AddComponent<ParticleSystem>();
            drops.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = drops.main;
            main.loop = true;
            main.playOnAwake = false;
            main.duration = 1f;
            // Long enough to fall from the start height to below the camera.
            main.startLifetime = (startHeight + 4f) / Mathf.Max(1f, fallSpeed);
            main.startSpeed = 0f;
            main.startSize = 0.035f;
            main.startColor = dropColor;
            main.gravityModifier = 0f;
            main.maxParticles = maxDrops;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;

            ParticleSystem.EmissionModule emission = drops.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            ParticleSystem.ShapeModule shape = drops.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(areaSize, 0.5f, areaSize);

            ParticleSystem.VelocityOverLifetimeModule velocity = drops.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;

            var renderer = GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.05f;
            renderer.lengthScale = 1f;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

            // Sprites/Default is alpha blended, uses the particle colour and ships with every build.
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                Debug.LogWarning("WeatherRainFx: the Sprites/Default shader is missing; no rain particles.");
                enabled = false;
                return;
            }
            material = new Material(shader) { name = "Rain (runtime)" };
            renderer.sharedMaterial = material;
        }
    }
}
