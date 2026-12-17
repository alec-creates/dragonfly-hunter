using System;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Style B's colours in one place (Resources/MarshPalette): muted greens and browns for the ground and plants, murky
    /// water, a warm gold key light with a cool fill, the haze, the night glow and the creatures. The marsh builder,
    /// the day cycle, the haze and the creature models read it, so no marsh colour is written in code anywhere else.
    /// Data only; materials are recoloured copies, never the assets themselves.
    /// </summary>
    [CreateAssetMenu(fileName = "MarshPalette", menuName = "Dragonfly Hunter/Marsh Palette")]
    public sealed class MarshPalette : ScriptableObject
    {
        public const string ResourcePath = "MarshPalette";

        /// <summary>A swaying plant's colour from its base to its tip (WindFoliage _BaseColor and _TipColor).</summary>
        [Serializable]
        public struct Foliage
        {
            public Color baseColor;
            public Color tipColor;

            public Foliage(Color baseColor, Color tipColor)
            {
                this.baseColor = baseColor;
                this.tipColor = tipColor;
            }
        }

        /// <summary>One time of day's light and air.</summary>
        [Serializable]
        public struct Sky
        {
            public Color key;
            [Min(0f)] public float keyIntensity;
            [Tooltip("The cool fill from above (ambient sky).")]
            public Color ambientSky;
            public Color ambientEquator;
            public Color ambientGround;
            public Color fog;
            [Min(0f)] public float fogDensity;
            [Tooltip("The haze's colour where it faces the key light.")]
            public Color hazeGlow;
            [Tooltip("The colour grade (post-processing) at this time of day.")]
            public Grade grade;
        }

        /// <summary>
        /// One time of day's colour grade, the URP post-processing that sells the light: white balance, split toning
        /// (gold highlights, teal shadows), lift, gamma and gain, a gentle bloom and the exposure. URP has no true
        /// volumetrics, so most of the "golden hour" comes from here. Lift, gamma and gain are URP's trackball values:
        /// rgb the tint (1 is neutral), w the offset (0 is neutral).
        /// </summary>
        [Serializable]
        public struct Grade
        {
            [Range(-100f, 100f)] public float temperature;
            [Range(-100f, 100f)] public float tint;
            [Tooltip("Split toning: the shadows' tint (grey is neutral).")]
            public Color splitShadows;
            [Tooltip("Split toning: the highlights' tint (grey is neutral).")]
            public Color splitHighlights;
            [Range(-100f, 100f)] public float splitBalance;
            public Vector4 lift;
            public Vector4 gamma;
            public Vector4 gain;
            [Tooltip("Stops of exposure, applied as gain so the threat effects' own exposure stays theirs.")]
            [Range(-2f, 2f)] public float exposure;
            [Range(-100f, 100f)] public float contrast;
            [Range(0f, 3f)] public float bloom;
            [Tooltip("Saturation (URP colour adjustments), added under the threat effects' own hunger desaturation.")]
            [Range(-100f, 100f)] public float saturation;

            /// <summary>A grade that changes nothing.</summary>
            public static Grade Neutral => new Grade
            {
                splitShadows = new Color(0.5f, 0.5f, 0.5f), splitHighlights = new Color(0.5f, 0.5f, 0.5f),
                lift = new Vector4(1f, 1f, 1f, 0f), gamma = new Vector4(1f, 1f, 1f, 0f), gain = new Vector4(1f, 1f, 1f, 0f),
            };

            /// <summary>Every number of the grade blended from <paramref name="a"/> to <paramref name="b"/>.</summary>
            public static Grade Lerp(Grade a, Grade b, float t)
            {
                t = Mathf.Clamp01(t);
                return new Grade
                {
                    temperature = Mathf.Lerp(a.temperature, b.temperature, t),
                    tint = Mathf.Lerp(a.tint, b.tint, t),
                    splitShadows = Color.Lerp(a.splitShadows, b.splitShadows, t),
                    splitHighlights = Color.Lerp(a.splitHighlights, b.splitHighlights, t),
                    splitBalance = Mathf.Lerp(a.splitBalance, b.splitBalance, t),
                    lift = Vector4.Lerp(a.lift, b.lift, t),
                    gamma = Vector4.Lerp(a.gamma, b.gamma, t),
                    gain = Vector4.Lerp(a.gain, b.gain, t),
                    exposure = Mathf.Lerp(a.exposure, b.exposure, t),
                    contrast = Mathf.Lerp(a.contrast, b.contrast, t),
                    bloom = Mathf.Lerp(a.bloom, b.bloom, t),
                    saturation = Mathf.Lerp(a.saturation, b.saturation, t),
                };
            }

            /// <summary>
            /// The gain with the exposure folded in, for URP's Lift Gamma Gain: 2^stops on the offset (w + 1 is the
            /// multiplier). URP takes the luminance out of the rgb trackball and keeps only its tint, so scaling rgb would
            /// change nothing.
            /// </summary>
            public Vector4 GainWithExposure()
            {
                float k = Mathf.Pow(2f, exposure);
                return new Vector4(gain.x, gain.y, gain.z, (gain.w + 1f) * k - 1f);
            }
        }

        [Header("Ground")]
        public Color grassDark = new Color(0.20f, 0.23f, 0.11f);
        public Color grassLight = new Color(0.29f, 0.30f, 0.14f);
        public Color moss = new Color(0.15f, 0.21f, 0.09f);
        public Color dryGrass = new Color(0.40f, 0.33f, 0.17f);
        public Color wetMud = new Color(0.13f, 0.10f, 0.06f);
        public Color dampGround = new Color(0.19f, 0.18f, 0.10f);
        public Color outerBank = new Color(0.16f, 0.16f, 0.09f);

        [Header("Plants")]
        [Tooltip("Reed beds; each bed picks one.")]
        public Foliage[] reeds =
        {
            new Foliage(new Color(0.08f, 0.10f, 0.05f), new Color(0.34f, 0.36f, 0.16f)),
            new Foliage(new Color(0.10f, 0.09f, 0.05f), new Color(0.42f, 0.35f, 0.17f)),
            new Foliage(new Color(0.07f, 0.10f, 0.06f), new Color(0.26f, 0.32f, 0.15f)),
        };
        public Foliage skunkCabbage = new Foliage(new Color(0.12f, 0.18f, 0.08f), new Color(0.30f, 0.38f, 0.16f));
        public Foliage arrowhead = new Foliage(new Color(0.11f, 0.16f, 0.07f), new Color(0.27f, 0.35f, 0.14f));
        public Foliage fernFrond = new Foliage(new Color(0.10f, 0.15f, 0.07f), new Color(0.31f, 0.36f, 0.15f));
        [Tooltip("The hand-placed grass tufts round the habitats (MarshGrass).")]
        public Foliage marshGrass = new Foliage(new Color(0.11f, 0.14f, 0.06f), new Color(0.30f, 0.33f, 0.15f));
        [Tooltip("The moth meadow's grass (MeadowGrass): a little drier and lighter.")]
        public Foliage meadowGrass = new Foliage(new Color(0.14f, 0.16f, 0.07f), new Color(0.38f, 0.36f, 0.17f));
        [Tooltip("The mantis reed patch (MantisReeds).")]
        public Foliage mantisReeds = new Foliage(new Color(0.08f, 0.11f, 0.05f), new Color(0.27f, 0.33f, 0.14f));
        [Tooltip("Bulrush stems.")]
        public Foliage bulrush = new Foliage(new Color(0.08f, 0.10f, 0.05f), new Color(0.24f, 0.28f, 0.13f));
        [Tooltip("Cattail heads: dark brown.")]
        public Foliage cattailHead = new Foliage(new Color(0.16f, 0.10f, 0.06f), new Color(0.24f, 0.15f, 0.08f));
        public Color bark = new Color(0.25f, 0.17f, 0.10f);
        public Color rock = new Color(0.27f, 0.25f, 0.21f);
        public Color lilyPad = new Color(0.21f, 0.28f, 0.12f);
        public Color lilyPadDark = new Color(0.15f, 0.21f, 0.09f);
        public Color lilyFlower = new Color(0.80f, 0.74f, 0.60f);
        public Color lilyHeart = new Color(0.80f, 0.58f, 0.20f);
        public Color nectarPetal = new Color(0.74f, 0.52f, 0.30f);
        public Color rareBloomPetal = new Color(0.58f, 0.36f, 0.52f);
        public Color flowerStem = new Color(0.20f, 0.25f, 0.11f);
        public Color leaf = new Color(0.28f, 0.33f, 0.13f);

        [Header("Set dressing")]
        [Tooltip("The tall dark reeds that frame every view (near black at the base).")]
        public Foliage foregroundReed = new Foliage(new Color(0.08f, 0.09f, 0.05f), new Color(0.21f, 0.21f, 0.11f));
        [Tooltip("Pebbles: lighter and darker.")]
        public Color pebble = new Color(0.22f, 0.20f, 0.16f);
        public Color pebbleDark = new Color(0.13f, 0.12f, 0.10f);
        [Tooltip("Leaf litter: dry and damp.")]
        public Color leafLitter = new Color(0.34f, 0.24f, 0.12f);
        public Color leafLitterDark = new Color(0.19f, 0.14f, 0.08f);

        [Header("Goal beacon")]
        [Tooltip("The goal pond's column of light by day (alpha is how strongly it shows): a soft shaft of sun.")]
        public Color goalBeaconDay = new Color(1.00f, 0.84f, 0.52f, 0.06f);
        [Tooltip("The same column at night: a faint pale moonbeam, a hint over the reeds rather than a searchlight.")]
        public Color goalBeaconNight = new Color(0.50f, 0.60f, 0.85f, 0.035f);
        [Tooltip("Moon light shafts at night (alpha is how strongly they show).")]
        public Color moonShaft = new Color(0.48f, 0.62f, 1.00f, 0.10f);
        [Tooltip("Hazard plants keep their own tell colours, muted by these so they sit in the marsh (saturation and brightness).")]
        [Range(0f, 1f)] public float hazardSaturation = 0.7f;
        [Range(0f, 1f)] public float hazardValue = 0.68f;

        [Header("Water")]
        [Tooltip("Pond surfaces: dark and murky. Alpha is how much of the pond floor shows through.")]
        public Color water = new Color(0.08f, 0.11f, 0.07f, 0.9f);
        public Color goalWater = new Color(0.07f, 0.13f, 0.11f, 0.9f);
        public Color pondFloor = new Color(0.14f, 0.13f, 0.08f);
        public Color pondEdge = new Color(0.19f, 0.16f, 0.09f);
        public Color underwaterReeds = new Color(0.20f, 0.24f, 0.11f);
        [Tooltip("The murk the nymph sees through.")]
        public Color underwaterFog = new Color(0.07f, 0.075f, 0.05f);
        [Min(0f)] public float underwaterFogDensity = 0.05f;
        [Tooltip("The nymph pond's floor and its stones.")]
        public Color underwaterFloor = new Color(0.10f, 0.09f, 0.05f);
        public Color underwaterRock = new Color(0.14f, 0.13f, 0.09f);
        [Tooltip("The nursery patches on the pond floor: mossy, a little lighter than the floor.")]
        public Color underwaterNursery = new Color(0.13f, 0.16f, 0.07f);
        [Tooltip("Lily pads seen from below: dark silhouettes against the light.")]
        public Color underwaterPad = new Color(0.07f, 0.09f, 0.04f);
        [Tooltip("Light coming down through the water (alpha is how strongly it shows).")]
        public Color underwaterShaft = new Color(0.80f, 0.86f, 0.50f, 0.14f);
        [Tooltip("The colour grade under water: green murk with the light filtering down.")]
        public Grade underwaterGrade = new Grade
        {
            temperature = 8f, tint = -6f,
            splitShadows = new Color(0.36f, 0.52f, 0.44f), splitHighlights = new Color(0.66f, 0.64f, 0.40f), splitBalance = 10f,
            lift = new Vector4(1.00f, 1.02f, 0.97f, -0.012f), gamma = new Vector4(1f, 1f, 0.97f, -0.23f), gain = new Vector4(1f, 1f, 0.92f, 0f),
            exposure = -0.3f, contrast = 40f, bloom = 0.35f, saturation = -50f,
        };

        [Header("Light and air")]
        public Sky day = new Sky
        {
            key = new Color(1.00f, 0.80f, 0.50f), keyIntensity = 1.75f,
            ambientSky = new Color(0.17f, 0.20f, 0.23f), ambientEquator = new Color(0.17f, 0.17f, 0.11f),
            ambientGround = new Color(0.08f, 0.075f, 0.045f),
            fog = new Color(0.66f, 0.64f, 0.48f), fogDensity = 0.0045f,
            hazeGlow = new Color(1.00f, 0.82f, 0.52f),
            grade = new Grade
            {
                temperature = 3.00f, tint = -4.00f,
                splitShadows = new Color(0.44f, 0.50f, 0.48f), splitHighlights = new Color(0.62f, 0.56f, 0.46f), splitBalance = 20.00f,
                lift = new Vector4(1.00f, 1.02f, 0.96f, -0.007f), gamma = new Vector4(1.00f, 1.00f, 0.97f, -0.355f), gain = new Vector4(1.02f, 1.00f, 0.96f, 0.00f),
                exposure = -0.10f, contrast = 30.00f, bloom = 0.40f, saturation = -38f,
            },
        };
        public Sky sunset = new Sky
        {
            key = new Color(1.00f, 0.74f, 0.38f), keyIntensity = 1.9f,
            ambientSky = new Color(0.24f, 0.24f, 0.18f), ambientEquator = new Color(0.24f, 0.24f, 0.12f),
            ambientGround = new Color(0.09f, 0.09f, 0.04f),
            fog = new Color(0.85f, 0.66f, 0.34f), fogDensity = 0.0045f,
            hazeGlow = new Color(1.00f, 0.78f, 0.36f),
            grade = new Grade
            {
                temperature = 9.00f, tint = -20.00f,
                splitShadows = new Color(0.46f, 0.48f, 0.42f), splitHighlights = new Color(0.70f, 0.55f, 0.30f), splitBalance = 8.00f,
                lift = new Vector4(1.00f, 1.02f, 0.96f, -0.008f), gamma = new Vector4(0.99f, 1.02f, 0.95f, -0.286f), gain = new Vector4(1.02f, 1.00f, 0.92f, 0.00f),
                exposure = -0.50f, contrast = 34.00f, bloom = 0.60f, saturation = -40f,
            },
        };
        public Sky night = new Sky
        {
            key = new Color(0.62f, 0.70f, 0.90f), keyIntensity = 0.5f,
            ambientSky = new Color(0.10f, 0.12f, 0.15f), ambientEquator = new Color(0.07f, 0.085f, 0.075f),
            ambientGround = new Color(0.03f, 0.035f, 0.03f),
            fog = new Color(0.045f, 0.055f, 0.07f), fogDensity = 0.011f,
            hazeGlow = new Color(0.34f, 0.40f, 0.52f),
            grade = new Grade
            {
                temperature = -4.00f, tint = -2.00f,
                splitShadows = new Color(0.44f, 0.47f, 0.50f), splitHighlights = new Color(0.52f, 0.54f, 0.58f), splitBalance = -10.00f,
                lift = new Vector4(0.99f, 1.02f, 0.98f, 0.001f), gamma = new Vector4(1.00f, 1.00f, 1.00f, -0.167f), gain = new Vector4(0.97f, 0.98f, 1.03f, 0.00f),
                exposure = 0.20f, contrast = 18.00f, bloom = 1.10f, saturation = -40f,
            },
        };

        [Header("Shadows")]
        [Tooltip("How dark the key light's shadows are (0 none, 1 full). Under 1 so shade keeps the ambient's dark olive.")]
        [Range(0f, 1f)] public float keyShadowStrength = 0.7f;

        [Header("Haze")]
        [Tooltip("How thick the low haze is at the ground; it thins with height.")]
        [Range(0f, 0.2f)] public float hazeDensity = 0.008f;
        [Tooltip("How fast the haze thins with height, per metre.")]
        [Range(0.01f, 1f)] public float hazeFalloff = 0.25f;
        [Tooltip("How strongly the haze glows when looking toward the key light.")]
        [Range(0f, 2f)] public float hazeScatter = 0.7f;
        [Tooltip("The haze never covers more than this, so far reeds stay as silhouettes.")]
        [Range(0f, 1f)] public float hazeMax = 0.45f;

        [Header("Night glow")]
        public Color fungusCap = new Color(0.85f, 0.48f, 0.18f);
        [Tooltip("HDR: the fungus caps' glow at full dusk.")]
        public Color fungusGlow = new Color(2.4f, 0.75f, 0.08f);
        public Color fungusStem = new Color(0.62f, 0.52f, 0.38f);
        [Tooltip("HDR: the nectar flowers' warm glow at full dusk, so they read as orange caps at night, not grey.")]
        public Color nectarGlow = new Color(0.55f, 0.20f, 0.03f);
        public Color bulb = new Color(0.85f, 0.70f, 0.45f);
        public Color bulbGlow = new Color(2.2f, 1.5f, 0.55f);
        public Color glowLight = new Color(1.0f, 0.62f, 0.30f);
        public Color firefly = new Color(2.4f, 2.0f, 0.6f);

        [Header("Creatures")]
        [Tooltip("How much of its own colour the mantis's body gives off, a fill so it never reads as a black blob.")]
        [Range(0f, 1f)] public float mantisFill = 0.22f;
        public Color dragonflyBody = new Color(0.17f, 0.31f, 0.33f);
        public Color dragonflyEyes = new Color(0.10f, 0.17f, 0.19f);
        [Tooltip("Alpha is the wing's see-through.")]
        public Color dragonflyWing = new Color(0.70f, 0.74f, 0.72f, 0.30f);
        [Tooltip("The sheen the wings take on at a glancing angle.")]
        public Color wingIridescence = new Color(0.35f, 0.80f, 0.72f);
        public Color mantisBody = new Color(0.30f, 0.36f, 0.17f);
        public Color mantisWing = new Color(0.36f, 0.42f, 0.20f);
        [Tooltip("The mantis's eyes: dark olive, so they read as eyes, not lamps.")]
        public Color mantisEyes = new Color(0.16f, 0.20f, 0.08f);
        [Tooltip("HDR: the eyes' glint by day (a subtle catch-light only).")]
        public Color mantisEyeGlintDay = new Color(0.015f, 0.02f, 0.008f);
        [Tooltip("HDR: the eyes' glint at night, a little brighter.")]
        public Color mantisEyeGlintNight = new Color(0.035f, 0.045f, 0.02f);
        [Tooltip("Wing veins and edges: dark, so the clear wing still has an outline.")]
        public Color wingVein = new Color(0.07f, 0.08f, 0.07f, 0.85f);

        private static MarshPalette fallback;

        /// <summary>The palette asset, or one with the default colours when the asset is missing.</summary>
        public static MarshPalette Load()
        {
            MarshPalette asset = Resources.Load<MarshPalette>(ResourcePath);
            if (asset != null) return asset;
            if (fallback == null)
            {
                fallback = CreateInstance<MarshPalette>();
                fallback.hideFlags = HideFlags.DontSave;
            }
            return fallback;
        }

        /// <summary>Reed colours for bed <paramref name="index"/>, wrapping round the list.</summary>
        public Foliage Reed(int index) =>
            reeds == null || reeds.Length == 0 ? new Foliage(grassDark, grassLight) : reeds[Mathf.Abs(index) % reeds.Length];

        /// <summary>The day cycle's look for one time of day, taking the sky dome's own numbers from <paramref name="sky"/>.</summary>
        public MarshDayCycle.Look ToLook(Sky sky, MarshDayCycle.Look keepSky)
        {
            MarshDayCycle.Look look = keepSky;
            look.keyColor = sky.key;
            look.keyIntensity = sky.keyIntensity;
            look.ambientSky = sky.ambientSky;
            look.ambientEquator = sky.ambientEquator;
            look.ambientGround = sky.ambientGround;
            look.fogColor = sky.fog;
            look.fogDensity = sky.fogDensity;
            return look;
        }

        /// <summary>The haze glow between the three times of day, by the day cycle's <paramref name="dusk"/> (0 day, 1 night).</summary>
        public Color HazeGlowAt(float dusk) =>
            dusk < 0.5f ? Color.Lerp(day.hazeGlow, sunset.hazeGlow, dusk * 2f) : Color.Lerp(sunset.hazeGlow, night.hazeGlow, (dusk - 0.5f) * 2f);

        /// <summary>The colour grade between the three times of day, by the day cycle's <paramref name="dusk"/> (0 day, 1 night).</summary>
        public Grade GradeAt(float dusk) =>
            dusk < 0.5f ? Grade.Lerp(day.grade, sunset.grade, dusk * 2f) : Grade.Lerp(sunset.grade, night.grade, (dusk - 0.5f) * 2f);

        /// <summary>
        /// The grade for time of day <paramref name="dusk"/> with the camera <paramref name="underwater"/> (0 above, 1
        /// under the water), where the murk's own grade takes over.
        /// </summary>
        public Grade GradeAt(float dusk, float underwater) => Grade.Lerp(GradeAt(dusk), underwaterGrade, underwater);

        /// <summary>A hazard plant's colour muted into the marsh's range, keeping its hue (its tell) and alpha.</summary>
        public Color MuteToMarsh(Color c)
        {
            Color.RGBToHSV(c, out float h, out float sat, out float v);
            Color muted = Color.HSVToRGB(h, sat * hazardSaturation, v * hazardValue);
            muted.a = c.a;
            return muted;
        }

        /// <summary>The goal beacon's colour and strength between day and night, by the day cycle's <paramref name="dusk"/>.</summary>
        public Color GoalBeaconAt(float dusk) =>
            Color.Lerp(goalBeaconDay, goalBeaconNight, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.85f, dusk)));

        /// <summary>The mantis's eye glint: subtle by day, a little brighter as night falls.</summary>
        public Color MantisEyeGlintAt(float dusk) =>
            Color.Lerp(mantisEyeGlintDay, mantisEyeGlintNight, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 0.9f, dusk)));

        /// <summary>The haze's own colour between the three times of day: each one's fog, warm by day, blue by night.</summary>
        public Color HazeColorAt(float dusk) =>
            dusk < 0.5f ? Color.Lerp(day.fog, sunset.fog, dusk * 2f) : Color.Lerp(sunset.fog, night.fog, (dusk - 0.5f) * 2f);
    }
}
