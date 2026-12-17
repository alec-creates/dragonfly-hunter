using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Soft sunbeams slanting down along the sun: each shaft is a long additive card that turns about its own axis to
    /// face the camera, warms toward sunset, fades out at dusk, and fades when the camera gets close enough to see that
    /// it is flat. A beam only shows when its light has something to stream through (<see cref="SunRayRules"/>): broken
    /// cloud in <see cref="MarshSkySettings"/>, reeds, rocks or logs between its foot and the sun, or the far treeline
    /// when the sun is low. In a clear, open sky there are none. Pollen motes drift in each beam as strongly as it shows.
    /// Style B: where Resources/StyleB/LightShaftCone exists, each card becomes an additive faceted cone
    /// (<see cref="LowPolyMesh.ShaftCone"/>) that glows most when the camera looks toward the sun and fades as it turns
    /// away (<see cref="ViewFade"/>).
    /// </summary>
    public class LightShafts : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        /// <summary>Resources path of the cone material (DragonflyHunter/LightShaftCone).</summary>
        public const string ConeMaterialPath = "StyleB/LightShaftCone";
        // A cone's foot is this much wider than the card it replaces, so the beam keeps its look from the side.
        private const float ConeWidthScale = 1.1f;
        private static Mesh coneMesh;

        [SerializeField] private MarshDayCycle cycle;
        [SerializeField] private Renderer[] shafts = new Renderer[0];
        [SerializeField] private Color dayColor = new Color(1f, 0.97f, 0.85f, 0.10f);
        [SerializeField] private Color sunsetColor = new Color(1f, 0.70f, 0.40f, 0.14f);
        [Tooltip("Camera distances over which a shaft fades in as you back away from it.")]
        [SerializeField] private Vector2 nearFade = new Vector2(3f, 9f);
        [Tooltip("Beams never lie flatter than this many degrees, so a low sun still reads as a slanting beam.")]
        [SerializeField, Range(5f, 85f)] private float minBeamElevation = 28f;
        [Tooltip("Motes drift this far up each beam from its foot, in metres.")]
        [SerializeField] private float moteHeight = 2.5f;
        [Tooltip("How much of a beam still shows with the sun straight behind the camera (cones only).")]
        [SerializeField, Range(0f, 1f)] private float awayFromSun = 0.3f;
        [Tooltip("Style B: at night the beams become cool moon shafts (cones only), at least this strong where the moon shows.")]
        [SerializeField, Range(0f, 1f)] private float moonFloor = 0.7f;

        private MaterialPropertyBlock block;
        private Transform cameraTransform;
        private MarshSkySettings sky;
        private SunRayTuning rays = new SunRayTuning();
        private IReadOnlyList<MarshSunOccluder> occluders = Array.Empty<MarshSunOccluder>();
        private Vector3[] feet = new Vector3[0];
        private float[] halfLengths = new float[0];
        private int footCount;
        private ParticleSystem[] motes = new ParticleSystem[0];
        private float moteRate;
        private bool cones;
        private MarshPalette palette;

        public void Configure(MarshDayCycle dayCycle, Renderer[] shaftRenderers)
        {
            cycle = dayCycle;
            shafts = shaftRenderers;
        }

        /// <summary>
        /// Stands the beams on <paramref name="beamFeet"/> (world space; beams past the list stay dark), judges them
        /// against <paramref name="blockers"/>, and drifts <paramref name="sunMotes"/> (one per beam, may be shorter or
        /// empty) at up to <paramref name="motesPerSecond"/> in each.
        /// </summary>
        public void Place(IReadOnlyList<MarshAmbientSpot> beamFeet, IReadOnlyList<MarshSunOccluder> blockers, SunRayTuning tuning,
                          ParticleSystem[] sunMotes, float motesPerSecond)
        {
            CaptureShafts();
            footCount = Mathf.Min(beamFeet != null ? beamFeet.Count : 0, shafts.Length);
            for (int i = 0; i < footCount; i++) feet[i] = beamFeet[i].Position;
            occluders = blockers ?? (IReadOnlyList<MarshSunOccluder>)Array.Empty<MarshSunOccluder>();
            rays = (tuning ?? new SunRayTuning()).Sanitized();
            motes = sunMotes ?? new ParticleSystem[0];
            moteRate = Mathf.Max(0f, motesPerSecond);
        }

        /// <summary>
        /// How strongly a beam shows for a camera looking along <paramref name="viewForward"/>: full looking into the sun,
        /// down to <paramref name="away"/> with the sun behind (light scatters forward through haze).
        /// </summary>
        public static float ViewFade(Vector3 viewForward, Vector3 towardSun, float away)
        {
            float d = Vector3.Dot(viewForward.normalized, towardSun.normalized);
            return Mathf.Lerp(Mathf.Clamp01(away), 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.3f, 0.85f, d)));
        }

        /// <summary>Whether the moon's shafts replace the sun's: once the moon shows more than the sun's beams do.</summary>
        public static bool MoonTakesOver(float sunBeams, float moonVisibility) => moonVisibility > 0.01f && moonVisibility > sunBeams;

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            sky = MarshSkySettings.Load();
            palette = MarshPalette.Load();
            if (feet.Length != shafts.Length) CaptureShafts();
            UseCones();
            // Until a layout places them, the beams keep the feet they were built with.
            if (footCount == 0)
            {
                footCount = shafts.Length;
                for (int i = 0; i < shafts.Length; i++)
                {
                    if (shafts[i] == null) continue;
                    Transform t = shafts[i].transform;
                    feet[i] = t.position - t.up * halfLengths[i];
                }
            }
        }

        // Swaps each flat card for a faceted cone of the same length, a little wider at the foot.
        private void UseCones()
        {
            Material cone = Resources.Load<Material>(ConeMaterialPath);
            if (cone == null || cone.shader == null || !cone.shader.isSupported) return;
            if (coneMesh == null) coneMesh = LowPolyMesh.ShaftCone();
            for (int i = 0; i < shafts.Length; i++)
            {
                Renderer shaft = shafts[i];
                if (shaft == null || !shaft.TryGetComponent(out MeshFilter filter)) continue;
                filter.sharedMesh = coneMesh;
                shaft.sharedMaterial = cone;
                Vector3 s = shaft.transform.localScale;
                float width = s.x * ConeWidthScale;
                shaft.transform.localScale = new Vector3(width, s.y, width);
            }
            cones = true;
        }

        private void CaptureShafts()
        {
            if (feet.Length == shafts.Length) return;
            feet = new Vector3[shafts.Length];
            halfLengths = new float[shafts.Length];
            for (int i = 0; i < shafts.Length; i++)
                halfLengths[i] = shafts[i] != null ? shafts[i].transform.localScale.y * 0.5f : 0f;
        }

        private void LateUpdate()
        {
            if (cameraTransform == null)
            {
                Camera main = Camera.main;
                if (main == null) return;
                cameraTransform = main.transform;
            }

            float dusk = cycle != null ? cycle.Dusk : 0f;
            float beams = cycle != null ? cycle.SunBeams : 1f;
            Vector3 towardSun = cycle != null ? cycle.SunDirection : Vector3.up;
            Color tint = Color.Lerp(dayColor, sunsetColor, Mathf.Clamp01(dusk * 2f));
            // Style B: once the moon outshines the sun the same cones carry cool moonlight from the moon's side.
            float moon = cones && cycle != null && palette != null ? cycle.MoonVisibility : 0f;
            bool moonlit = MoonTakesOver(beams, moon);
            if (moonlit)
            {
                beams = moon;
                towardSun = cycle.MoonDirection;
                tint = palette.moonShaft;
            }
            Vector3 eye = cameraTransform.position;

            float coverage = sky != null ? sky.cloudCoverage : 0f;
            float opacity = sky != null ? sky.cloudOpacity : 0f;
            float elevation = Mathf.Asin(Mathf.Clamp(towardSun.y, -1f, 1f)) * Mathf.Rad2Deg;
            float treeline = SunRayRules.TreelineOcclusion(elevation, SunRayRules.TreelineTop(sky), rays.TreelineMargin);
            Vector3 axis = SunRayRules.BeamAxis(towardSun, minBeamElevation);
            float view = cones ? ViewFade(cameraTransform.forward, towardSun, awayFromSun) : 1f;

            for (int i = 0; i < shafts.Length; i++)
            {
                Renderer shaft = shafts[i];
                if (shaft == null) continue;
                float strength = 0f;
                if (i < footCount && beams > 0.01f)
                {
                    float canopy = SunRayRules.CanopyOcclusion(feet[i], towardSun, occluders);
                    float intensity = SunRayRules.Intensity(coverage, opacity, canopy, treeline, rays);
                    // Moonlight is soft enough to show through the reeds from any side.
                    if (moonlit) intensity = Mathf.Max(intensity, moonFloor);
                    strength = beams * intensity;
                }
                UpdateMotes(i, strength, axis);
                shaft.enabled = strength > 0.01f;
                if (!shaft.enabled) continue;

                Transform t = shaft.transform;
                t.position = feet[i] + axis * halfLengths[i];
                Vector3 toEye = Vector3.ProjectOnPlane(eye - t.position, axis);
                // A cone looks the same from every side, so it holds still (its facets would swim if it turned); a card
                // turns about its axis to face the camera.
                if (cones) t.rotation = Quaternion.FromToRotation(Vector3.up, axis);
                else if (toEye.sqrMagnitude > 0.0001f) t.rotation = Quaternion.LookRotation(-toEye, axis);

                // Distance from the shaft's long axis, not its middle: shafts are long and the camera flies along them.
                float near = Mathf.InverseLerp(nearFade.x, nearFade.y, toEye.magnitude);
                Color c = tint;
                c.a *= strength * near * view;
                shaft.GetPropertyBlock(block);
                block.SetColor(BaseColorId, c);
                shaft.SetPropertyBlock(block);
            }
        }

        private void UpdateMotes(int i, float strength, Vector3 axis)
        {
            if (i >= motes.Length || motes[i] == null) return;
            ParticleSystem system = motes[i];
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTimeMultiplier = moteRate * strength;
            if (strength <= 0.01f || i >= footCount) return;
            system.transform.SetPositionAndRotation(feet[i] + axis * moteHeight, Quaternion.FromToRotation(Vector3.up, axis));
        }
    }
}
