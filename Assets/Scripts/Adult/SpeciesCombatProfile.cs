using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// One adult species' fighting numbers, tuned in the Inspector: its bite, its dash style, and its signature ability.
    /// The dragonfly's Double Dash is two quick charges and a strong bite with no area ability; the moth's dash is a single,
    /// shorter, floatier charge on a longer recharge, with a weak, short bite and Dust Burst. Data only: the assets live in
    /// Resources/Combat so every scene, build, owner and host reads the same numbers; without one, the defaults for that
    /// species below are used. Built by Dragonfly Hunter > Build Species Combat Profiles.
    /// </summary>
    [CreateAssetMenu(fileName = "DragonflyCombatProfile", menuName = "Dragonfly Hunter/Species Combat Profile")]
    public sealed class SpeciesCombatProfile : ScriptableObject
    {
        public const string ResourceFolder = "Combat";

        [SerializeField] private SpeciesId species = SpeciesId.Dragonfly;

        [Header("Adult bite (PvP and NPCs)")]
        [Tooltip("Vitality of a fresh adult.")]
        [SerializeField] private float adultVitality = SpeciesCombatTuning.DragonflyAdultVitality;
        [Tooltip("Bite damage before the size ratio (a big biter hits a small bug harder).")]
        [SerializeField] private float biteDamage = SpeciesCombatTuning.DragonflyAdultDamage;
        [Tooltip("Metres from the target at which the host still lands the bite. Dash past it and the bite whiffs.")]
        [SerializeField] private float biteRange = 3f;
        [Tooltip("Seconds between bites.")]
        [SerializeField] private float biteCooldown = SpeciesCombatTuning.DragonflyAdultCooldown;

        [Header("Dash (Shift)")]
        [Tooltip("Dashes stored. They come back one at a time.")]
        [Range(1, 3)] [SerializeField] private int dashCharges = 2;
        [Tooltip("Seconds for one dash charge to come back. Parts that change the dart cooldown scale it.")]
        [SerializeField] private float dashRechargeSeconds = 3f;
        [Tooltip("Metres one dash covers at base speed. Faster wings stretch it.")]
        [SerializeField] private float dashDistance = 7f;
        [Tooltip("Top speed of a dash, in m/s, before wing parts.")]
        [SerializeField] private float dashSpeed = 26f;
        [Tooltip("How quickly the dash reaches top speed, in m/s per second. Low is floaty.")]
        [SerializeField] private float dashAcceleration = 120f;
        [Tooltip("Share of the dash speed still carried when it ends. High drifts on, like a moth.")]
        [Range(0f, 1f)] [SerializeField] private float dashCarry = 0.35f;

        [Header("Dust Burst (Q)")]
        [Tooltip("This species can release Dust Burst.")]
        [SerializeField] private bool hasDustBurst;
        [SerializeField] private float dustCooldown = 8f;
        [Tooltip("Radius of the dust cloud, in metres.")]
        [SerializeField] private float dustRadius = 3.5f;
        [Tooltip("Seconds the cloud hangs where it was released.")]
        [SerializeField] private float dustLifetime = 2.5f;
        [Tooltip("Speed multiplier for an enemy inside the cloud.")]
        [Range(0.2f, 1f)] [SerializeField] private float dustSlow = 0.55f;
        [Tooltip("Seconds the slow and dim fade over after leaving the cloud.")]
        [SerializeField] private float dustLinger = 1.2f;
        [Tooltip("How far a dusted enemy's view dims, 0 to 1.")]
        [Range(0f, 1f)] [SerializeField] private float dustDim = 0.55f;
        [Tooltip("Soft dust particles in one burst.")]
        [SerializeField] private int dustParticles = 36;
        [SerializeField] private Color dustColor = new Color(0.86f, 0.80f, 0.66f, 0.55f);

        private static SpeciesCombatProfile dragonfly;
        private static SpeciesCombatProfile moth;

        public SpeciesId Species => species;
        public float AdultVitality => Mathf.Max(1f, adultVitality);
        public float BiteDamage => Mathf.Max(0f, biteDamage);
        public float BiteRange => Mathf.Max(0.1f, biteRange);
        public float BiteCooldown => Mathf.Max(0.05f, biteCooldown);
        public int DashCharges => Mathf.Clamp(dashCharges, 1, 3);
        public float DashRechargeSeconds => Mathf.Max(0.1f, dashRechargeSeconds);
        public float DashDistance => Mathf.Max(0.5f, dashDistance);
        public float DashSpeed => Mathf.Max(1f, dashSpeed);
        /// <summary>How long one dash lasts: distance over speed. Faster wings scale both, so the time stays the same.</summary>
        public float DashSeconds => DashDistance / DashSpeed;
        public float DashAcceleration => Mathf.Max(1f, dashAcceleration);
        public float DashCarry => Mathf.Clamp01(dashCarry);
        public bool HasDustBurst => hasDustBurst;
        public float DustCooldown => Mathf.Max(0.5f, dustCooldown);
        public float DustRadius => Mathf.Max(0.5f, dustRadius);
        public float DustLifetime => Mathf.Max(0.1f, dustLifetime);
        public float DustSlow => Mathf.Clamp(dustSlow, 0.2f, 1f);
        public float DustLinger => Mathf.Max(0.05f, dustLinger);
        public float DustDim => Mathf.Clamp01(dustDim);
        public int DustParticles => Mathf.Clamp(dustParticles, 4, 200);
        public Color DustColor => dustColor;

        /// <summary>The project's profile for <paramref name="forSpecies"/>, or that species' defaults if the asset is missing.</summary>
        public static SpeciesCombatProfile For(SpeciesId forSpecies)
        {
            if (forSpecies == SpeciesId.Moth) return moth != null ? moth : moth = Load(SpeciesId.Moth);
            return dragonfly != null ? dragonfly : dragonfly = Load(SpeciesId.Dragonfly);
        }

        public static string ResourceName(SpeciesId forSpecies) => forSpecies + "CombatProfile";

        private static SpeciesCombatProfile Load(SpeciesId forSpecies)
        {
            SpeciesCombatProfile profile = Resources.Load<SpeciesCombatProfile>(ResourceFolder + "/" + ResourceName(forSpecies));
            if (profile != null) return profile;
            profile = CreateInstance<SpeciesCombatProfile>();
            profile.hideFlags = HideFlags.DontSave;
            profile.UseDefaultsFor(forSpecies);
            return profile;
        }

        /// <summary>The starting numbers for a species. The asset builder calls this once on a new asset.</summary>
        public void UseDefaultsFor(SpeciesId forSpecies)
        {
            species = forSpecies;
            if (forSpecies != SpeciesId.Moth) return;

            // Weak, short bite: the moth wins by making the dragonfly miss, not by trading bites.
            adultVitality = SpeciesCombatTuning.MothAdultVitality;
            biteDamage = 20f;
            biteRange = 1.8f;
            biteCooldown = 0.55f;
            // One shorter, floatier dash on a long recharge.
            dashCharges = 1;
            dashRechargeSeconds = 6f;
            dashDistance = 5f;
            dashSpeed = 13f;
            dashAcceleration = 38f;
            dashCarry = 0.7f;
            hasDustBurst = true;
        }
    }
}
