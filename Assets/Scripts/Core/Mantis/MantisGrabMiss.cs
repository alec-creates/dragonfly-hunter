namespace DragonflyHunter.Core
{
    /// <summary>Why a grab did not connect at the end of its wind-up.</summary>
    public enum MantisGrabMiss
    {
        None,
        NoTarget,
        /// <summary>A bad distance, identity or combat row.</summary>
        Invalid,
        AttackerUnable,
        TargetDead,
        /// <summary>Spawn protection on either bug.</summary>
        Protected,
        LineageImmune,
        /// <summary>Rejected by <see cref="PvpStrikeRules.IsLegalMatchup"/>.</summary>
        IllegalMatchup,
        /// <summary>The same mantis just lost this victim to an escape.</summary>
        RegrabImmune,
        /// <summary>Larger than the attacker's size allowance.</summary>
        TooLarge,
        OutOfRange,
        /// <summary>Dash i-frames.</summary>
        Evading,
        /// <summary>A predator shield on the victim ate the latch. The host spends its charge.</summary>
        Absorbed,
    }
}
