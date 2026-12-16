using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The marsh's sky and horizon: a gradient sky with sun, moon, stars and drifting clouds that follows the
    /// <see cref="MarshDayCycle"/>, rings of distant hills and treeline that fade into the haze, and fog pulled toward
    /// the sky's horizon colour so the ground melts into the scenery. Added at runtime to any scene listed in
    /// <see cref="MarshSkySettings"/> that has a day cycle, so scenes need no edits. Everything is unlit and
    /// unshadowed: one skybox pass and three small meshes.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class MarshSky : MonoBehaviour
    {
        private static readonly int ZenithId = Shader.PropertyToID("_ZenithColor");
        private static readonly int HorizonId = Shader.PropertyToID("_HorizonColor");
        private static readonly int HazeId = Shader.PropertyToID("_HazeColor");
        private static readonly int HazeParamsId = Shader.PropertyToID("_HazeParams");
        private static readonly int SunDirId = Shader.PropertyToID("_SunDir");
        private static readonly int SunColorId = Shader.PropertyToID("_SunColor");
        private static readonly int SunParamsId = Shader.PropertyToID("_SunParams");
        private static readonly int MoonDirId = Shader.PropertyToID("_MoonDir");
        private static readonly int MoonColorId = Shader.PropertyToID("_MoonColor");
        private static readonly int MoonParamsId = Shader.PropertyToID("_MoonParams");
        private static readonly int StarParamsId = Shader.PropertyToID("_StarParams");
        private static readonly int CloudParamsId = Shader.PropertyToID("_CloudParams");
        private static readonly int CloudOffsetId = Shader.PropertyToID("_CloudOffset");
        private static readonly int CloudLitId = Shader.PropertyToID("_CloudLit");
        private static readonly int CloudShadeId = Shader.PropertyToID("_CloudShade");
        private static readonly int LayerHazeId = Shader.PropertyToID("_Haze");
        private static readonly int GlobalSilhouetteId = Shader.PropertyToID("_DH_SilhouetteColor");
        private static readonly int GlobalHazeId = Shader.PropertyToID("_DH_HazeColor");
        private static readonly int GlobalGlowDirId = Shader.PropertyToID("_DH_GlowDir");
        private static readonly int GlobalGlowColorId = Shader.PropertyToID("_DH_GlowColor");
        private static readonly int GlobalGroundId = Shader.PropertyToID("_DH_GroundColor");
        private static readonly int GroundModeId = Shader.PropertyToID("_GroundMode");
        private static readonly int CullId = Shader.PropertyToID("_Cull");

        // Below this height the camera is under the marsh (the nymph pond): no sky or horizon there.
        private const float UnderGround = -1f;

        private MarshSkySettings settings;
        private MarshDayCycle cycle;
        private Material sky;
        private Material previousSkybox;
        private Transform horizonRoot;
        private Layer[] layers = System.Array.Empty<Layer>();
        private int builtRevision = -1;
        private Vector2 cloudOffset;
        private Color sunColor = new Color(1f, 0.96f, 0.88f);
        private bool silhouetteShaderMissing;
        private Layer ground;
        private Camera skyCamera;
        private CameraClearFlags skyCameraFlags;

        /// <summary>Weather's sky darkness, 0 (clear) to 1; set by the weather driver, dimmed per <see cref="MarshSkySettings.Overcast"/>.</summary>
        public float WeatherDarkness { get; set; }

        private sealed class Layer
        {
            public Transform Transform;
            public Mesh Mesh;
            public Material Material;
        }

        // ---------- Finding the scenes that get a sky ----------

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            for (int i = 0; i < SceneManager.sceneCount; i++) Attach(SceneManager.GetSceneAt(i));
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Attach(scene);

        private static void Attach(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) return;
            MarshSkySettings settings = MarshSkySettings.Load();
            if (!settings.AppliesTo(scene.name)) return;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                var cycle = root.GetComponentInChildren<MarshDayCycle>(true);
                if (cycle == null) continue;
                if (cycle.GetComponent<MarshSky>() == null) cycle.gameObject.AddComponent<MarshSky>().Init(cycle, settings);
                return;
            }
        }

        private void Init(MarshDayCycle dayCycle, MarshSkySettings skySettings)
        {
            cycle = dayCycle;
            settings = skySettings;
            Shader skyShader = settings.skyShader != null ? settings.skyShader : Shader.Find("DragonflyHunter/MarshSky");
            if (skyShader == null || !skyShader.isSupported)
            {
                Debug.LogWarning("MarshSky: the DragonflyHunter/MarshSky shader is missing or unsupported; keeping the old sky.");
                enabled = false;
                return;
            }
            sky = new Material(skyShader) { name = "MarshSky (runtime)" };
            cloudOffset = new Vector2(Random.value, Random.value) * 50f;

            var rootObject = new GameObject("Horizon");
            SceneManager.MoveGameObjectToScene(rootObject, gameObject.scene);
            horizonRoot = rootObject.transform;
            OnEnable();
        }

        // ---------- Lifetime ----------

        private void OnEnable()
        {
            if (sky == null) return;
            if (RenderSettings.skybox != sky) previousSkybox = RenderSettings.skybox;
            RenderSettings.skybox = sky;
            if (horizonRoot != null) horizonRoot.gameObject.SetActive(true);
        }

        private void OnDisable()
        {
            if (sky != null && RenderSettings.skybox == sky) RenderSettings.skybox = previousSkybox;
            if (horizonRoot != null) horizonRoot.gameObject.SetActive(false);
            if (cycle != null) cycle.PhaseOverride = -1f;
            RestoreCamera();
        }

        private void OnDestroy()
        {
            ClearLayers();
            if (horizonRoot != null) Destroy(horizonRoot.gameObject);
            if (sky != null) Destroy(sky);
        }

        // ---------- Every frame ----------

        private void LateUpdate()
        {
            if (cycle == null || settings == null || sky == null) return;
#if UNITY_EDITOR
            cycle.PhaseOverride = settings.previewTimeOfDay >= 0f ? settings.previewTimeOfDay : -1f;
#endif
            float dusk = cycle.Dusk;
            MarshSkySettings.SkyColors colors = settings.Overcast(settings.ColorsAt(dusk), WeatherDarkness);

            // The cycle writes fresh fog every Update, so adjusting it here never compounds.
            Color fog = RenderSettings.fogColor;
            if (cycle.isActiveAndEnabled)
            {
                fog = Color.Lerp(fog, colors.horizon, settings.fogSkyMatch);
                RenderSettings.fogColor = fog;
                RenderSettings.fogDensity *= settings.fogDensityScale;
            }

            if (dusk <= 0.5f && cycle.KeyLight != null) sunColor = cycle.KeyLight.color;
            Camera cam = Camera.main;
            bool aboveGround = cam != null && cam.transform.position.y > UnderGround;
            UseSkyOn(aboveGround ? cam : null);
            UpdateSky(colors, fog, dusk);
            UpdateHorizon(colors, fog, aboveGround ? cam : null);
        }

        // The marsh camera clears to a flat colour (right for the nymph pond); above ground it shows the sky instead.
        private void UseSkyOn(Camera cam)
        {
            if (skyCamera == cam) return;
            RestoreCamera();
            skyCamera = cam;
            if (cam == null) return;
            skyCameraFlags = cam.clearFlags;
            cam.clearFlags = CameraClearFlags.Skybox;
        }

        private void RestoreCamera()
        {
            if (skyCamera != null) skyCamera.clearFlags = skyCameraFlags;
            skyCamera = null;
        }

        private void UpdateSky(MarshSkySettings.SkyColors colors, Color fog, float dusk)
        {
            float k = settings.skyIntensity;
            sky.SetColor(ZenithId, colors.zenith * k);
            sky.SetColor(HorizonId, colors.horizon * k);
            sky.SetColor(HazeId, fog);
            sky.SetVector(HazeParamsId, new Vector4(Mathf.Sin(settings.horizonHazeHeight * Mathf.Deg2Rad), 0f, 0f, 0f));

            sky.SetVector(SunDirId, cycle.SunDirection);
            sky.SetColor(SunColorId, sunColor);
            sky.SetVector(SunParamsId, new Vector4(
                AngularRadius(settings.sunSize), settings.sunBrightness * cycle.SunVisibility, settings.sunGlow * cycle.SunVisibility, 0f));
            sky.SetVector(MoonDirId, cycle.MoonDirection);
            sky.SetColor(MoonColorId, settings.moonColor);
            sky.SetVector(MoonParamsId, new Vector4(
                AngularRadius(settings.moonSize), settings.moonBrightness * cycle.MoonVisibility, settings.moonGlow * cycle.MoonVisibility, 0f));

            float night = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 0.95f, dusk));
            sky.SetVector(StarParamsId, new Vector4(settings.starIntensity * night, settings.starDensity, settings.starTwinkle, 0f));

            float wind = settings.cloudWindDirection * Mathf.Deg2Rad;
            cloudOffset += new Vector2(Mathf.Sin(wind), Mathf.Cos(wind)) * (settings.cloudSpeed * Time.deltaTime);
            // Keep the offset small so the shader's noise stays precise over a long session.
            cloudOffset.x = Mathf.Repeat(cloudOffset.x, 1000f);
            cloudOffset.y = Mathf.Repeat(cloudOffset.y, 1000f);
            sky.SetVector(CloudParamsId, new Vector4(settings.cloudCoverage, settings.cloudOpacity, settings.cloudScale, 0f));
            sky.SetVector(CloudOffsetId, cloudOffset);
            sky.SetColor(CloudLitId, colors.cloudLit * k);
            sky.SetColor(CloudShadeId, colors.cloudShade * k);
        }

        private static float AngularRadius(float diameterDegrees) => diameterDegrees * 0.5f * Mathf.Deg2Rad;

        private void UpdateHorizon(MarshSkySettings.SkyColors colors, Color fog, Camera cam)
        {
            bool show = cam != null && settings.horizonEnabled && !silhouetteShaderMissing && settings.layers != null && settings.layers.Length > 0;
            if (horizonRoot.gameObject.activeSelf != show) horizonRoot.gameObject.SetActive(show);
            if (!show) return;
            if (builtRevision != MarshSkySettings.Revision || layers.Length != settings.layers.Length) BuildLayers();

            // Unlike Material.SetColor, global colours are not converted to linear space for us.
            Shader.SetGlobalColor(GlobalSilhouetteId, ToShader(colors.silhouette));
            Shader.SetGlobalColor(GlobalHazeId, ToShader(fog));
            Shader.SetGlobalColor(GlobalGroundId, ToShader(colors.ground));
            // Silhouettes in front of the sun (or the moon at night) pick up a faint glow.
            bool moon = cycle.MoonVisibility > cycle.SunVisibility;
            Vector3 glowDir = moon ? cycle.MoonDirection : cycle.SunDirection;
            Color glow = moon ? settings.moonColor * (0.5f * cycle.MoonVisibility) : sunColor * cycle.SunVisibility;
            Shader.SetGlobalVector(GlobalGlowDirId, glowDir);
            Shader.SetGlobalColor(GlobalGlowColorId, ToShader(glow * settings.silhouetteBacklight));

            float far = cam.farClipPlane;
            Vector3 camPos = cam.transform.position;
            var camFlat = new Vector2(camPos.x, camPos.z);
            for (int i = 0; i < layers.Length; i++)
            {
                MarshSkySettings.HorizonLayer spec = settings.layers[i];
                float radius = spec.distance * far;
                // Travels with the camera, a little less for nearer layers, but never so little that it leaves the far plane.
                Vector2 lag = Vector2.ClampMagnitude(camFlat * (1f - spec.follow), Mathf.Max(0f, far * 0.98f - radius));
                Vector2 centre = camFlat - lag;
                Layer layer = layers[i];
                layer.Transform.SetPositionAndRotation(new Vector3(centre.x, 0f, centre.y), Quaternion.identity);
                layer.Transform.localScale = Vector3.one * radius;
                float haze = 1f - (1f - spec.haze) * settings.horizonIntensity;
                layer.Material.SetFloat(LayerHazeId, Mathf.Clamp(haze, -0.5f, 1f));
            }

            if (ground != null)
            {
                ground.Transform.gameObject.SetActive(settings.WantsFarGround(gameObject.scene.name));
                // Just under the scene's own ground, out past the horizon skirts.
                ground.Transform.SetPositionAndRotation(new Vector3(camFlat.x, -0.3f, camFlat.y), Quaternion.identity);
                ground.Transform.localScale = Vector3.one * (far * 0.97f);
            }
        }

        private static Color ToShader(Color c) => QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;

        private void BuildLayers()
        {
            ClearLayers();
            builtRevision = MarshSkySettings.Revision;
            Shader shader = settings.silhouetteShader != null ? settings.silhouetteShader : Shader.Find("DragonflyHunter/HorizonSilhouette");
            if (shader == null)
            {
                Debug.LogWarning("MarshSky: the DragonflyHunter/HorizonSilhouette shader is missing; no horizon.");
                silhouetteShaderMissing = true;
                return;
            }

            layers = new Layer[settings.layers.Length];
            for (int i = 0; i < layers.Length; i++)
            {
                MarshSkySettings.HorizonLayer spec = settings.layers[i];
                // Nearer layers (later in the list) draw first, so the farther ones are hidden behind them cheaply.
                layers[i] = MakeRenderer(string.IsNullOrEmpty(spec.name) ? "Layer" : spec.name, HorizonMeshes.Build(spec), shader,
                    (int)RenderQueue.Geometry + 50 + (layers.Length - 1 - i));
            }

            ground = MakeRenderer("Far ground", HorizonMeshes.GroundDisc(), shader, (int)RenderQueue.Geometry + 60);
            ground.Material.SetFloat(GroundModeId, 1f);
            // Seen from above only, so it never covers the view from under the marsh.
            ground.Material.SetFloat(CullId, (float)CullMode.Back);
        }

        private Layer MakeRenderer(string name, Mesh mesh, Shader shader, int queue)
        {
            var go = new GameObject(name);
            go.transform.SetParent(horizonRoot, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            var material = new Material(shader) { name = "Horizon " + name, renderQueue = queue };
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            renderer.allowOcclusionWhenDynamic = false;
            return new Layer { Transform = go.transform, Mesh = mesh, Material = material };
        }

        private void ClearLayers()
        {
            if (ground != null) Release(ground);
            ground = null;
            foreach (Layer layer in layers) Release(layer);
            layers = System.Array.Empty<Layer>();
        }

        private static void Release(Layer layer)
        {
            if (layer.Transform != null) Destroy(layer.Transform.gameObject);
            if (layer.Mesh != null) Destroy(layer.Mesh);
            if (layer.Material != null) Destroy(layer.Material);
        }
    }
}
