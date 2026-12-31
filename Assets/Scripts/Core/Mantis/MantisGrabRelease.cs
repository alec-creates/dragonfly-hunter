namespace DragonflyHunter.Core
{
    /// <summary>Why a hold ended. Every release has exactly one reason.</summary>
    public enum MantisGrabRelease
    {
        None,
        /// <summary>The mantis let go: the hold ran its full time, or its player chose to end it sooner.</summary>
        Expired,
        MashEscape,
        DashEscape,
        /// <summary>A moth Dust Burst broke it.</summary>
        DustBurst,
        /// <summary>The mantis was hit while wearing <see cref="PartDrawback.GrabBreaksOnHit"/> forelegs.</summary>
        MantisHit,
        /// <summary>The hold damage used up the victim's vitality.</summary>
        VictimKilled,
        /// <summary>The host ended it (victim left, round ended).</summary>
        Cancelled,
    }
}
