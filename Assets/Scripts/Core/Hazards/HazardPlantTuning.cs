namespace DragonflyHunter.Core
{
    /// <summary>
    /// One hazard plant type's rules as plain values: its reach, what it does to which bugs, and its timing. Read from a
    /// <see cref="HazardPlant"/> asset in play (<see cref="HazardPlant.Tuning"/>) and set by hand in tests. Copy it, never
    /// keep per-plant state in it: <see cref="HazardHitClock"/>, <see cref="SnapTrapCycle"/> and <see cref="HazardStatus"/>
    /// hold that.
    /// </summary>
    public sealed class HazardPlantTuning
    {
        public string Name { get; set; } = "Hazard";
        public HazardLook Look { get; set; } = HazardLook.Thornbush;
        public HazardTrigger Trigger { get; set; } = HazardTrigger.Contact;

        /// <summary>Reach on the ground plane from the plant's centre, in metres.</summary>
        public float Radius { get; set; } = 1.2f;
        /// <summary>Reach above the plant's base, in metres.</summary>
        public float Height { get; set; } = 1.6f;

        /// <summary>Vitality one hit takes. A hazard never kills: a hit leaves at least 1.</summary>
        public float Damage { get; set; }
        public HazardTargets DamageTargets { get; set; }
        /// <summary>Seconds before the same plant can hurt the same bug again.</summary>
        public float HitCooldown { get; set; } = 1f;

        /// <summary>Seconds a held bug cannot move.</summary>
        public float HoldSeconds { get; set; }
        public HazardTargets HoldTargets { get; set; }
        /// <summary>Seconds after a hold starts before the same bug can be held again, so it can always pull free.</summary>
        public float RegrabSeconds { get; set; } = 2.5f;

        /// <summary>Speed multiplier while slowed (after any hold ends).</summary>
        public float SlowScale { get; set; } = 1f;
        public float SlowSeconds { get; set; }
        public HazardTargets SlowTargets { get; set; }

        /// <summary>Snap: seconds from being set off to snapping shut, the bug's chance to get out.</summary>
        public float TelegraphSeconds { get; set; } = 0.9f;
        /// <summary>Snap: seconds shut before it is open and ready again.</summary>
        public float RearmSeconds { get; set; } = 6f;

        /// <summary>Bugs this plant hides from predators' eyes while they are inside it.</summary>
        public HazardTargets ConcealTargets { get; set; }
        /// <summary>How bright a hidden bug looks to other players, 0 to 1.</summary>
        public float ConcealBrightness { get; set; } = 0.35f;

        public HazardPlantTuning Copy() => (HazardPlantTuning)MemberwiseClone();
    }
}
