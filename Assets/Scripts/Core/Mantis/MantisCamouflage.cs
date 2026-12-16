namespace DragonflyHunter.Core
{
    /// <summary>
    /// A mantis that vanishes when it holds still. Camouflage fills while the speed stays at or under the still speed and
    /// drains faster when it moves; attacking (a wind-up or a hold) breaks it at once. <see cref="IsFullyCamouflaged"/> is
    /// the ambush flag for <see cref="MantisGrab.TryBegin"/> and <see cref="BugCombatant.WithAmbushReady"/>.
    /// <see cref="Visibility"/> is the multiplier on how far others spot the mantis: the stillness bonus times the build's
    /// <see cref="Stat.Visibility"/> multiplier read in the situation the mantis is in (Lichen Shell while still, Leaf
    /// Green while still in reeds), floored at the same 20% as every other stat so camouflage never makes it invisible.
    ///
    /// The still speed is <see cref="MantisRules.StillSpeed"/> (0.25 m/s), not <see cref="PartConditions.StillSpeed"/>
    /// (0.35): the camouflage must agree with <see cref="MantisAmbushTracker"/>, which NPC mantises still use, and the
    /// same threshold decides the <see cref="PartCondition.Still"/> flag so a part's bonus never shows on a mantis that is
    /// not yet hiding. The tracker stays for NPCs and lineage milestones; this class is the player-mantis camouflage and
    /// does not replace it. The host owns it and replicates <see cref="Level"/>; clients only draw it.
    /// </summary>
    public sealed class MantisCamouflage
    {
        private readonly MantisCamouflageTuning tuning;
        private PartBuild build;
        private float camouflage;

        public MantisCamouflage(MantisCamouflageTuning tuning, PartBuild build)
        {
            this.tuning = tuning;
            this.build = build;
            Visibility = ComputeVisibility(false, false);
        }

        /// <summary>0 (seen) to 1 (fully hidden).</summary>
        public float Level => camouflage;
        public bool IsFullyCamouflaged => camouflage >= 1f;
        public bool IsStill { get; private set; }
        /// <summary>Multiplier on the range others spot this mantis from. Never below the 20% stat floor.</summary>
        public float Visibility { get; private set; }

        public void SetBuild(PartBuild newBuild)
        {
            build = newBuild;
            Visibility = ComputeVisibility(IsStill, false);
        }

        /// <param name="speed">The mantis's speed in m/s. NaN counts as moving.</param>
        /// <param name="inReeds">The caller says the mantis stands in reeds (Leaf Green).</param>
        /// <param name="attacking">True during a wind-up or a hold (<see cref="MantisGrab.IsBusy"/>).</param>
        public void Tick(float deltaTime, float speed, bool inReeds, bool attacking)
        {
            if (!MantisMath.IsValidDelta(deltaTime)) return;

            IsStill = !attacking && !float.IsNaN(speed) && speed <= tuning.StillSpeed;
            if (attacking)
            {
                camouflage = 0f;
            }
            else if (IsStill)
            {
                camouflage += deltaTime / tuning.SecondsToFill;
                if (camouflage > 1f) camouflage = 1f;
            }
            else
            {
                camouflage -= deltaTime / tuning.SecondsToBreak;
                if (camouflage < 0f) camouflage = 0f;
            }

            Visibility = ComputeVisibility(IsStill, inReeds);
        }

        /// <summary>Drops cover immediately: a bite, a hit taken, a lunge.</summary>
        public void BreakCover()
        {
            camouflage = 0f;
            Visibility = ComputeVisibility(false, false);
        }

        private float ComputeVisibility(bool still, bool inReeds)
        {
            PartCondition state = PartCondition.None;
            if (still) state |= PartCondition.Still | PartCondition.Slow;
            if (inReeds) state |= PartCondition.InReeds;

            float parts = build != null ? build.StatMultiplier(Stat.Visibility, state) : 1f;
            float stealth = 1f - tuning.VisibilityReduction * camouflage;
            float visibility = parts * stealth;
            float floor = AccountProgressionService.MinStatMultiplier;
            return visibility < floor ? floor : visibility;
        }
    }
}
