using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// One hazard plant type: how far it reaches, what it does to which bugs, its timing, and how it looks. Data only, one
    /// asset per type in Resources/Hazards (Thornbush, Sundew, SnapTrap, BroadFern). The marsh generator decides where
    /// each <see cref="HazardLook"/> grows; the asset with that look supplies its numbers. Per-plant state (cooldowns,
    /// the snap cycle) lives in runtime objects, never here. Built by Dragonfly Hunter > Build Hazard Plants and Food Settings.
    /// </summary>
    [CreateAssetMenu(fileName = "HazardPlant", menuName = "Dragonfly Hunter/Hazard Plant")]
    public sealed class HazardPlant : ScriptableObject
    {
        public const string ResourceFolder = "Hazards";

        [SerializeField] private string displayName = "Thornbush";
        [SerializeField] private HazardLook look = HazardLook.Thornbush;
        [SerializeField] private HazardTrigger trigger = HazardTrigger.Contact;

        [Header("Reach")]
        [Tooltip("Metres from the plant's centre, on the ground, that count as inside it.")]
        [SerializeField] private float radius = 1.2f;
        [Tooltip("Metres above the plant's base that count as inside it.")]
        [SerializeField] private float height = 1.6f;

        [Header("Damage")]
        [Tooltip("Vitality one hit takes. Hazards never kill: a hit always leaves at least 1.")]
        [SerializeField] private float damage;
        [SerializeField] private HazardTargets damageTargets;
        [Tooltip("Seconds before this plant can hurt the same bug again.")]
        [SerializeField] private float hitCooldown = 1f;

        [Header("Hold")]
        [Tooltip("Seconds a held bug cannot move.")]
        [SerializeField] private float holdSeconds;
        [SerializeField] private HazardTargets holdTargets;
        [Tooltip("Seconds from a hold starting before the same bug can be held again, so it can pull free.")]
        [SerializeField] private float regrabSeconds = 2.5f;

        [Header("Slow (held bugs are slowed after they pull free)")]
        [Range(0.1f, 1f)] [SerializeField] private float slowScale = 1f;
        [SerializeField] private float slowSeconds;
        [SerializeField] private HazardTargets slowTargets;

        [Header("Snap (Trigger = Snap)")]
        [Tooltip("Seconds of opening and twitching between being set off and snapping shut.")]
        [SerializeField] private float telegraphSeconds = 0.9f;
        [Tooltip("Seconds shut before it is open and ready again.")]
        [SerializeField] private float rearmSeconds = 6f;

        [Header("Cover")]
        [Tooltip("Bugs hidden from birds and NPC hunters while inside, and dimmed for other players.")]
        [SerializeField] private HazardTargets concealTargets;
        [Range(0f, 1f)] [SerializeField] private float concealBrightness = 0.35f;

        [Header("Look")]
        [Tooltip("Overall size of the drawn plant. The reach above does not change with it.")]
        [SerializeField] private float visualScale = 1f;
        [SerializeField] private Color mainColor = new Color(0.22f, 0.30f, 0.14f);
        [Tooltip("The tell: thorn tips, sticky droplets, the trap's mouth.")]
        [SerializeField] private Color accentColor = new Color(0.55f, 0.18f, 0.12f);

        public string DisplayName => displayName;
        public HazardLook Look => look;
        public float VisualScale => visualScale;
        public Color MainColor => mainColor;
        public Color AccentColor => accentColor;

        /// <summary>The rules as plain values (a fresh copy each call).</summary>
        public HazardPlantTuning Tuning => new HazardPlantTuning
        {
            Name = displayName,
            Look = look,
            Trigger = trigger,
            Radius = radius,
            Height = height,
            Damage = damage,
            DamageTargets = damageTargets,
            HitCooldown = hitCooldown,
            HoldSeconds = holdSeconds,
            HoldTargets = holdTargets,
            RegrabSeconds = regrabSeconds,
            SlowScale = slowScale,
            SlowSeconds = slowSeconds,
            SlowTargets = slowTargets,
            TelegraphSeconds = telegraphSeconds,
            RearmSeconds = rearmSeconds,
            ConcealTargets = concealTargets,
            ConcealBrightness = concealBrightness,
        };

        /// <summary>The starting numbers for each of the four marsh plants. The asset builder calls this once on a new asset.</summary>
        public void UseDefaultsFor(HazardLook forLook)
        {
            look = forLook;
            trigger = HazardTrigger.Contact;
            damage = 0f;
            damageTargets = HazardTargets.None;
            hitCooldown = 1f;
            holdSeconds = 0f;
            holdTargets = HazardTargets.None;
            regrabSeconds = 2.5f;
            slowScale = 1f;
            slowSeconds = 0f;
            slowTargets = HazardTargets.None;
            concealTargets = HazardTargets.None;
            visualScale = 1f;
            switch (forLook)
            {
                case HazardLook.Thornbush:
                    displayName = "Thornbush";
                    radius = 1.3f;
                    height = 1.7f;
                    // Small: a brush costs about a twentieth of a dragonfly.
                    damage = 5f;
                    damageTargets = HazardTargets.Bugs;
                    hitCooldown = 1.2f;
                    mainColor = new Color(0.20f, 0.26f, 0.13f);
                    accentColor = new Color(0.58f, 0.22f, 0.14f);
                    break;
                case HazardLook.Sundew:
                    displayName = "Sundew";
                    radius = 1.2f;
                    height = 1.4f;
                    holdSeconds = 1.2f;
                    holdTargets = HazardTargets.Moth | HazardTargets.Fly;
                    regrabSeconds = 2.5f;
                    slowScale = 0.6f;
                    slowSeconds = 1.5f;
                    slowTargets = HazardTargets.Bugs | HazardTargets.Fly;
                    mainColor = new Color(0.45f, 0.36f, 0.16f);
                    accentColor = new Color(0.95f, 0.30f, 0.42f);
                    break;
                case HazardLook.SnapTrap:
                    displayName = "Snap Trap";
                    trigger = HazardTrigger.Snap;
                    radius = 1.1f;
                    height = 1.5f;
                    damage = 18f;
                    // Moths are too light to set it off.
                    damageTargets = HazardTargets.Dragonfly | HazardTargets.Fly;
                    hitCooldown = 0f;
                    telegraphSeconds = 0.9f;
                    rearmSeconds = 6f;
                    mainColor = new Color(0.30f, 0.50f, 0.18f);
                    accentColor = new Color(0.78f, 0.16f, 0.14f);
                    break;
                case HazardLook.BroadFern:
                    displayName = "Broad Fern";
                    radius = 1.7f;
                    height = 1.5f;
                    concealTargets = HazardTargets.Moth;
                    concealBrightness = 0.35f;
                    mainColor = new Color(0.20f, 0.42f, 0.17f);
                    accentColor = new Color(0.30f, 0.52f, 0.22f);
                    break;
            }
        }

        public static HazardPlant Load(string resourceName) => Resources.Load<HazardPlant>(ResourceFolder + "/" + resourceName);
    }
}
