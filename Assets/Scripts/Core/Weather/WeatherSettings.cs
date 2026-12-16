using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Every number for the weather: how long spells last, what each kind looks like, how often each is chosen, and what
    /// weather does to moths, dragonflies, mantises and nectar. Data only: the asset lives at Resources/WeatherSettings so
    /// the host, every client and every scene read the same numbers; without it the defaults below are used.
    /// </summary>
    [CreateAssetMenu(fileName = "WeatherSettings", menuName = "Dragonfly Hunter/Weather Settings")]
    public sealed class WeatherSettings : ScriptableObject
    {
        public const string ResourcePath = "WeatherSettings";

        [System.Serializable]
        private sealed class LookData
        {
            [Tooltip("Steady wind speed in metres per second.")]
            public float windSpeed;
            [Tooltip("How much gusts add on top of the wind, 0 to 1. A gust multiplies wind speed by 1 plus its strength.")]
            public float gustStrength;
            [Tooltip("Rain strength, 0 (dry) to 1 (heaviest). Drives rain particles, moth slowing, shelter and nectar refill.")]
            public float rain;
            [Tooltip("How far the sky darkens, 0 to 1.")]
            public float skyDarkness;

            public LookData(WeatherLook look)
            {
                windSpeed = look.WindSpeed;
                gustStrength = look.GustStrength;
                rain = look.Rain;
                skyDarkness = look.SkyDarkness;
            }

            public WeatherLook Look => new WeatherLook(windSpeed, gustStrength, rain, skyDarkness);
        }

        [Header("Schedule")]
        [Tooltip("Fewest seconds a spell of weather lasts.")]
        [SerializeField] private float minHoldSeconds = WeatherTuning.Default.MinHoldSeconds;
        [Tooltip("Most seconds a spell lasts. Each spell rolls between the two.")]
        [SerializeField] private float maxHoldSeconds = WeatherTuning.Default.MaxHoldSeconds;
        [Tooltip("Seconds to blend from one spell into the next. Never longer than the minimum hold.")]
        [SerializeField] private float transitionSeconds = WeatherTuning.Default.TransitionSeconds;
        [Tooltip("The first spell of every run. Calm opens the run gently.")]
        [SerializeField] private WeatherKind startKind = WeatherKind.Calm;
        [Tooltip("Most seconds a rain-and-gusts spell lasts, so stormy weather passes quickly.")]
        [SerializeField] private float rainGustsMaxHoldSeconds = WeatherTuning.Default.RainGustsMaxHoldSeconds;
        [Tooltip("Rough seconds between gusts.")]
        [SerializeField] private float gustPeriodSeconds = WeatherTuning.Default.GustPeriodSeconds;

        [Header("Looks")]
        [SerializeField] private LookData calm = new LookData(WeatherTuning.Default.LookFor(WeatherKind.Calm));
        [SerializeField] private LookData breezy = new LookData(WeatherTuning.Default.LookFor(WeatherKind.Breezy));
        [SerializeField] private LookData lightRain = new LookData(WeatherTuning.Default.LookFor(WeatherKind.LightRain));
        [SerializeField] private LookData rainGusts = new LookData(WeatherTuning.Default.LookFor(WeatherKind.RainGusts));

        [Header("Next-step weights")]
        [Tooltip("How likely Calm is chosen when stepping down from Breezy.")]
        [SerializeField] private float calmWeight = WeatherTuning.Default.WeightFor(WeatherKind.Calm);
        [Tooltip("How likely Breezy is chosen when stepping down from Light Rain.")]
        [SerializeField] private float breezyWeight = WeatherTuning.Default.WeightFor(WeatherKind.Breezy);
        [Tooltip("How likely Light Rain is chosen when stepping up from Breezy.")]
        [SerializeField] private float lightRainWeight = WeatherTuning.Default.WeightFor(WeatherKind.LightRain);
        [Tooltip("How likely Rain And Gusts is chosen when stepping up from Light Rain.")]
        [SerializeField] private float rainGustsWeight = WeatherTuning.Default.WeightFor(WeatherKind.RainGusts);

        [Header("Wind push")]
        [Tooltip("Acceleration a moth gets per metre per second of wind.")]
        [SerializeField] private float mothWindPush = WeatherEffectTuning.Default.MothWindPush;
        [Tooltip("Acceleration a dragonfly gets per metre per second of wind. Lowest, so dragonflies hold their line.")]
        [SerializeField] private float dragonflyWindPush = WeatherEffectTuning.Default.DragonflyWindPush;
        [Tooltip("Acceleration a praying mantis gets per metre per second of wind.")]
        [SerializeField] private float mantisWindPush = WeatherEffectTuning.Default.MantisWindPush;
        [Tooltip("Most acceleration the wind may ever add, so a player can always out-fly it.")]
        [SerializeField] private float maxWindPush = WeatherEffectTuning.Default.MaxWindPush;

        [Header("Rain")]
        [Tooltip("Fraction of speed a moth loses in full rain. Capped at 0.35 so rain is never punishing.")]
        [SerializeField] private float mothRainSlow = WeatherEffectTuning.Default.MothRainSlow;
        [Tooltip("How much of the normal view range is left in full rain. At least 0.5.")]
        [SerializeField] private float minVisibility = WeatherEffectTuning.Default.MinVisibility;
        [Tooltip("Rain strength at which insects head for cover under ferns and leaves.")]
        [SerializeField] private float shelterStartRain = WeatherEffectTuning.Default.ShelterStartRain;
        [Tooltip("Rain strength below which sheltering insects come back out. Never above the start level.")]
        [SerializeField] private float shelterStopRain = WeatherEffectTuning.Default.ShelterStopRain;
        [Tooltip("How many times faster nectar refills in full rain. At least 1.")]
        [SerializeField] private float nectarRefillBoost = WeatherEffectTuning.Default.NectarRefillBoost;

        public WeatherTuning Tuning => new WeatherTuning(minHoldSeconds, maxHoldSeconds, transitionSeconds, startKind,
            calm.Look, breezy.Look, lightRain.Look, rainGusts.Look,
            calmWeight, breezyWeight, lightRainWeight, rainGustsWeight,
            rainGustsMaxHoldSeconds, gustPeriodSeconds);

        public WeatherEffectTuning EffectTuning => new WeatherEffectTuning(mothWindPush, dragonflyWindPush, mantisWindPush,
            maxWindPush, mothRainSlow, minVisibility, shelterStartRain, shelterStopRain, nectarRefillBoost);

        private static WeatherSettings cached;

        /// <summary>The project's settings asset, or the defaults when there is none.</summary>
        public static WeatherSettings Load()
        {
            if (cached != null) return cached;
            cached = Resources.Load<WeatherSettings>(ResourcePath);
            if (cached != null) return cached;
            cached = CreateInstance<WeatherSettings>();
            cached.hideFlags = HideFlags.DontSave;
            return cached;
        }

        // Domain reload is off in this project: forget the cached asset between play sessions so edits are picked up.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => cached = null;
    }
}
