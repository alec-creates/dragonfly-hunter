using DragonflyHunter.Adult;
using UnityEngine;
using UnityEngine.Rendering;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// What a Dust Burst looks like on every machine: a small, soft cloud of pale scale dust that swells a little,
    /// drifts, and fades over the cloud's lifetime. One shared particle system for the whole game (a burst is an Emit),
    /// using the hit flecks' soft-dot material, so nothing is spawned per burst. Purely visual: who is dusted is decided
    /// by <see cref="DustField"/> where the world is decided.
    /// </summary>
    public sealed class DustCloudFx : MonoBehaviour
    {
        private const int MaxParticles = 400;
        private static DustCloudFx instance;
        private ParticleSystem system;

        /// <summary>Shows a Dust Burst at <paramref name="centre"/> with the moth profile's size, look and lifetime.</summary>
        public static void Play(Vector3 centre, SpeciesCombatProfile profile)
        {
            if (instance == null)
            {
                var go = new GameObject("DustCloudFx");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<DustCloudFx>();
                instance.Build();
            }
            instance.Emit(centre, profile);
        }

        private void Emit(Vector3 centre, SpeciesCombatProfile profile)
        {
            if (system == null) return;
            int count = profile.DustParticles;
            float radius = profile.DustRadius;
            var emit = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < count; i++)
            {
                // Denser toward the middle, so the edge reads soft rather than as a ball.
                Vector3 offset = Random.insideUnitSphere * radius * Mathf.Lerp(0.35f, 0.85f, Random.value);
                offset.y *= 0.7f;
                emit.position = centre + offset;
                emit.velocity = offset.normalized * Random.Range(0.15f, 0.45f) + Vector3.up * Random.Range(0.02f, 0.12f);
                emit.startLifetime = profile.DustLifetime * Random.Range(0.8f, 1.1f);
                emit.startSize = radius * Random.Range(0.28f, 0.48f);
                emit.rotation = Random.Range(0f, 360f);
                Color color = profile.DustColor;
                color.a *= Random.Range(0.6f, 1f);
                emit.startColor = color;
                system.Emit(emit, 1);
            }
        }

        private void Build()
        {
            system = gameObject.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.loop = false;
            main.playOnAwake = false;
            main.maxParticles = MaxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;

            // Fades in quickly, holds, and thins out: the dust settles rather than pops.
            ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            ParticleSystem.SizeOverLifetimeModule grow = system.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 1.25f));
            ParticleSystem.VelocityOverLifetimeModule drag = system.velocityOverLifetime;
            drag.enabled = false;
            ParticleSystem.LimitVelocityOverLifetimeModule slow = system.limitVelocityOverLifetime;
            slow.enabled = true;
            slow.dampen = 0.08f;
            slow.limit = 0.05f;

            var renderer = GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sharedMaterial = DustMaterial();
            system.Play();
        }

        private static Material DustMaterial()
        {
            Material fleck = HitFeedbackSettings.Load().FleckMaterial;
            if (fleck != null) return fleck;
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) return null;
            var made = new Material(shader) { name = "DustRuntime" };
            made.SetFloat("_Surface", 1f);
            made.SetFloat("_Blend", 0f);
            made.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            made.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            made.SetFloat("_ZWrite", 0f);
            made.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            made.renderQueue = (int)RenderQueue.Transparent;
            return made;
        }
    }
}
