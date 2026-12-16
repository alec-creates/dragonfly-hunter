using System;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Tuning for the marsh sky and horizon (Resources/MarshSkySettings): sky colours over the day, sun, moon, stars,
    /// clouds, the layered horizon silhouettes and how the fog blends into them. Read every frame, so changes made in
    /// Play mode show at once.
    /// </summary>
    [CreateAssetMenu(menuName = "Dragonfly Hunter/Marsh Sky Settings", fileName = "MarshSkySettings")]
    public sealed class MarshSkySettings : ScriptableObject
    {
        public const string ResourcePath = "MarshSkySettings";

        /// <summary>The sky's colours at one time of day.</summary>
        [Serializable]
        public struct SkyColors
        {
            [Tooltip("Straight overhead.")]
            public Color zenith;
            [Tooltip("Just above the horizon.")]
            public Color horizon;
            [Tooltip("The sunlit side of the clouds.")]
            public Color cloudLit;
            [Tooltip("The shaded underside of the clouds.")]
            public Color cloudShade;
            [Tooltip("The nearest horizon silhouettes (treeline). Farther layers fade toward the haze.")]
            public Color silhouette;
            [Tooltip("The far plain between the play area and the horizon, before fog.")]
            public Color ground;
        }

        /// <summary>One ring of distant scenery around the marsh.</summary>
        [Serializable]
        public struct HorizonLayer
        {
            public string name;
            public HorizonStyle style;
            [Tooltip("Distance as a share of the camera's far clip plane, so it always draws.")]
            [Range(0.4f, 0.97f)] public float distance;
            [Tooltip("Lowest height of the skyline, in degrees above the horizon.")]
            [Range(0f, 15f)] public float minHeight;
            [Tooltip("Highest height of the skyline, in degrees above the horizon.")]
            [Range(0f, 20f)] public float maxHeight;
            [Tooltip("Treeline only: trees per 10 degrees of horizon.")]
            [Range(0f, 12f)] public float treeDensity;
            [Tooltip("Treeline only: share of pointed conifers; the rest are rounded broadleaf crowns.")]
            [Range(0f, 1f)] public float coniferShare;
            [Tooltip("Treeline only: how many big lone trees stand out of this layer.")]
            [Range(0, 4)] public int bigTrees;
            [Tooltip("How far this layer fades into the haze: 0 is a crisp silhouette, 1 is lost in the haze.")]
            [Range(0f, 1f)] public float haze;
            [Tooltip("How much the layer travels with the camera: 1 is fixed to the view, lower gives a little parallax.")]
            [Range(0.7f, 1f)] public float follow;
            public int seed;
        }

        public enum HorizonStyle
        {
            Hills,
            Treeline,
        }

        [Header("Where")]
        [Tooltip("Turns the whole sky and horizon on or off.")]
        public bool skyEnabled = true;
        [Tooltip("Scenes that get the sky (they need a MarshDayCycle).")]
        public string[] scenes = { "MarshRun", "Arena" };

        [Header("Sky")]
        [Tooltip("Overall sky brightness.")]
        [Range(0f, 2f)] public float skyIntensity = 1f;
        public SkyColors day = new SkyColors
        {
            zenith = new Color(0.30f, 0.50f, 0.78f),
            horizon = new Color(0.68f, 0.79f, 0.86f),
            cloudLit = new Color(1.00f, 0.99f, 0.96f),
            cloudShade = new Color(0.66f, 0.72f, 0.80f),
            silhouette = new Color(0.17f, 0.24f, 0.19f),
            ground = new Color(0.36f, 0.40f, 0.26f),
        };
        public SkyColors sunset = new SkyColors
        {
            zenith = new Color(0.30f, 0.35f, 0.58f),
            horizon = new Color(0.98f, 0.68f, 0.40f),
            cloudLit = new Color(1.00f, 0.72f, 0.46f),
            cloudShade = new Color(0.52f, 0.40f, 0.48f),
            silhouette = new Color(0.17f, 0.12f, 0.15f),
            ground = new Color(0.30f, 0.25f, 0.20f),
        };
        public SkyColors night = new SkyColors
        {
            zenith = new Color(0.025f, 0.045f, 0.13f),
            horizon = new Color(0.12f, 0.16f, 0.30f),
            cloudLit = new Color(0.24f, 0.28f, 0.42f),
            cloudShade = new Color(0.06f, 0.08f, 0.15f),
            silhouette = new Color(0.03f, 0.04f, 0.07f),
            ground = new Color(0.05f, 0.06f, 0.07f),
        };
        [Tooltip("Height of the hazy band above the horizon, in degrees.")]
        [Range(0f, 30f)] public float horizonHazeHeight = 9f;

        [Header("Sun")]
        [Tooltip("Sun disc diameter in degrees.")]
        [Range(0.2f, 6f)] public float sunSize = 2.2f;
        [Range(0f, 8f)] public float sunBrightness = 3f;
        [Tooltip("The soft glow around the sun.")]
        [Range(0f, 2f)] public float sunGlow = 0.8f;

        [Header("Moon")]
        [Tooltip("Moon disc diameter in degrees.")]
        [Range(0.2f, 8f)] public float moonSize = 3f;
        [Range(0f, 4f)] public float moonBrightness = 1.1f;
        [Range(0f, 2f)] public float moonGlow = 0.35f;
        public Color moonColor = new Color(0.86f, 0.90f, 1f);

        [Header("Stars")]
        [Range(0f, 3f)] public float starIntensity = 1f;
        [Tooltip("More means more, smaller stars.")]
        [Range(40f, 400f)] public float starDensity = 160f;
        [Range(0f, 1f)] public float starTwinkle = 0.35f;

        [Header("Clouds")]
        [Range(0f, 1f)] public float cloudCoverage = 0.42f;
        [Range(0f, 1f)] public float cloudOpacity = 0.75f;
        [Tooltip("Bigger means smaller, busier clouds.")]
        [Range(0.05f, 3f)] public float cloudScale = 0.55f;
        [Tooltip("How fast the clouds drift.")]
        [Range(0f, 0.2f)] public float cloudSpeed = 0.012f;
        [Tooltip("Compass direction the wind blows the clouds toward, in degrees.")]
        [Range(0f, 360f)] public float cloudWindDirection = 35f;

        [Header("Horizon")]
        [Tooltip("Turns the distant hills and treeline on or off.")]
        public bool horizonEnabled = true;
        [Tooltip("How dark and crisp the silhouettes are against the haze: 0 hides them in the haze, 1 is full.")]
        [Range(0f, 1.5f)] public float horizonIntensity = 1f;
        [Tooltip("Faint warm rim on silhouettes in front of the sun or moon.")]
        [Range(0f, 1f)] public float silhouetteBacklight = 0.35f;
        public HorizonLayer[] layers =
        {
            new HorizonLayer
            {
                name = "Far ridge", style = HorizonStyle.Hills, distance = 0.95f, minHeight = 3.5f, maxHeight = 9f,
                haze = 0.55f, follow = 1f, seed = 11,
            },
            new HorizonLayer
            {
                name = "Hills", style = HorizonStyle.Hills, distance = 0.86f, minHeight = 2f, maxHeight = 6f,
                haze = 0.32f, follow = 0.95f, seed = 23,
            },
            new HorizonLayer
            {
                name = "Treeline", style = HorizonStyle.Treeline, distance = 0.74f, minHeight = 1.6f, maxHeight = 4.5f,
                treeDensity = 5f, coniferShare = 0.3f, bigTrees = 2, haze = 0.12f, follow = 0.88f, seed = 37,
            },
        };

        [Tooltip("Scenes whose ground stops short (the Arena) get a far plain under the fog out to the horizon. " +
                 "Not the marsh: it has its own far ground, and a plain there would show through the ponds.")]
        public string[] farGroundScenes = { "Arena" };

        [Header("Fog and haze")]
        [Tooltip("Scales the day cycle's fog density: higher hides the ground edge sooner.")]
        [Range(0f, 3f)] public float fogDensityScale = 1f;
        [Tooltip("How far the fog colour is pulled toward the sky's horizon colour, so ground and sky meet without a seam.")]
        [Range(0f, 1f)] public float fogSkyMatch = 0.65f;

        [Header("Weather")]
        [Tooltip("How far the weather's sky darkness may dim the sky, 0 (never) to 1 (fully overcast in the darkest weather).")]
        [Range(0f, 1f)] public float overcastStrength = 0.8f;
        [Tooltip("The tint a fully overcast sky is multiplied by. Pale keeps rain moody rather than dark.")]
        public Color overcastTint = new Color(0.62f, 0.66f, 0.72f);

        [Header("Shaders (keep set so builds include them)")]
        public Shader skyShader;
        public Shader silhouetteShader;

#if UNITY_EDITOR
        [Header("Editor preview")]
        [Tooltip("Play mode in the Editor only: 0 to 1 holds the day cycle at that time (0 midday, 0.25 sunset, " +
                 "0.5 night). Below 0 lets the clock run.")]
        [Range(-0.01f, 1f)] public float previewTimeOfDay = -0.01f;
#endif

        /// <summary>Bumped whenever the asset is edited, so the horizon rebuilds its meshes.</summary>
        public static int Revision { get; private set; }

        private void OnValidate() => Revision++;

        /// <summary>The project's settings asset, or defaults if it is missing.</summary>
        public static MarshSkySettings Load()
        {
            var settings = Resources.Load<MarshSkySettings>(ResourcePath);
            return settings != null ? settings : CreateInstance<MarshSkySettings>();
        }

        /// <summary>Whether a scene with this name gets the sky.</summary>
        public bool AppliesTo(string sceneName) => skyEnabled && Lists(scenes, sceneName);

        /// <summary>Whether a scene with this name gets the far plain under the fog.</summary>
        public bool WantsFarGround(string sceneName) => Lists(farGroundScenes, sceneName);

        private static bool Lists(string[] names, string sceneName)
        {
            if (names == null) return false;
            foreach (string name in names)
            {
                if (string.Equals(name, sceneName, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        /// <summary>Sky colours for a point in the day cycle: 0 day, 0.5 sunset, 1 night.</summary>
        public SkyColors ColorsAt(float dusk)
        {
            SkyColors a = dusk < 0.5f ? day : sunset;
            SkyColors b = dusk < 0.5f ? sunset : night;
            float t = dusk < 0.5f ? dusk * 2f : (dusk - 0.5f) * 2f;
            return new SkyColors
            {
                zenith = Color.Lerp(a.zenith, b.zenith, t),
                horizon = Color.Lerp(a.horizon, b.horizon, t),
                cloudLit = Color.Lerp(a.cloudLit, b.cloudLit, t),
                cloudShade = Color.Lerp(a.cloudShade, b.cloudShade, t),
                silhouette = Color.Lerp(a.silhouette, b.silhouette, t),
                ground = Color.Lerp(a.ground, b.ground, t),
            };
        }

        /// <summary>The weather's hook: <paramref name="colors"/> dimmed toward overcast by darkness 0 to 1.</summary>
        public SkyColors Overcast(SkyColors colors, float darkness)
        {
            if (darkness <= 0f || overcastStrength <= 0f) return colors;
            colors.zenith = WeatherSkyTint.Darken(colors.zenith, overcastTint, darkness, overcastStrength);
            colors.horizon = WeatherSkyTint.Darken(colors.horizon, overcastTint, darkness, overcastStrength);
            colors.cloudLit = WeatherSkyTint.Darken(colors.cloudLit, overcastTint, darkness, overcastStrength);
            colors.cloudShade = WeatherSkyTint.Darken(colors.cloudShade, overcastTint, darkness, overcastStrength);
            colors.silhouette = WeatherSkyTint.Darken(colors.silhouette, overcastTint, darkness, overcastStrength);
            colors.ground = WeatherSkyTint.Darken(colors.ground, overcastTint, darkness, overcastStrength);
            return colors;
        }
    }
}
