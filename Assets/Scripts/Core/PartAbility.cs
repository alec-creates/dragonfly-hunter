using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Behaviour a part turns on that a percentage cannot express. Gameplay asks <see cref="PartBuild.HasAbility"/> and,
    /// for timed abilities, <see cref="PartBuild.AbilitySeconds"/>. Flags live on catalog rows only and are never saved.
    /// </summary>
    [Flags]
    public enum PartAbility
    {
        None = 0,
        /// <summary>Lifts darkness and fog at dusk and at night.</summary>
        NightVision = 1 << 0,
        /// <summary>Indicators point to nearby rarer prey.</summary>
        RarePreyIndicator = 1 << 1,
        /// <summary>Dashing through a bug deals damage.</summary>
        DashDamage = 1 << 2,
        Hover = 1 << 3,
        /// <summary>Glide without flapping.</summary>
        Glide = 1 << 4,
        /// <summary>Can feed on nectar from blooms.</summary>
        NectarFeeding = 1 << 5,
        /// <summary>Feed from blooms while hovering out of reach.</summary>
        HoverFeeding = 1 << 6,
        /// <summary>Perch on plants and blooms without slipping.</summary>
        Perch = 1 << 7,
        /// <summary>A catch holds longer before prey escapes. Timed.</summary>
        CatchHold = 1 << 8,
        /// <summary>Birds hesitate before diving. Timed.</summary>
        BirdHesitation = 1 << 9,
        /// <summary>When hit, drop dust that slows the attacker's lock. Timed, with <see cref="PartsEvolutionRules.ScaleDustCooldownSeconds"/>.</summary>
        ScaleDust = 1 << 10,
        /// <summary>Hold a smaller or equal bug. Timed.</summary>
        Grab = 1 << 11,
        /// <summary>Survive the first predator hit each stage.</summary>
        PredatorShield = 1 << 12,
    }
}
