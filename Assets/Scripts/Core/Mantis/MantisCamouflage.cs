namespace DragonflyHunter.Core
{
    /// <summary>
    /// A mantis that vanishes when it holds still. Its camouflage is the shared <see cref="StillnessTracker"/> charge:
    /// it fills while the speed stays at or under the still speed and drains faster when it moves, except at a stalk, which
    /// loses it slowly (<see cref="MantisCamouflageTuning.CoverStep"/>), and only after a short rest
    /// (<see cref="MantisCamouflageTuning.RefillDelay"/>); attacking (a pounce, a wind-up or a hold) breaks it at once. <see cref="IsFullyCamouflaged"/> is the ambush flag for <see cref="MantisGrab.TryBegin"/>
    /// and <see cref="BugCombatant.WithAmbushReady"/>. <see cref="Visibility"/> is the multiplier on how far others spot
    /// the mantis, from <see cref="BugVisibility"/> with no weather: the stillness term times the build's
    /// <see cref="Stat.Visibility"/> multiplier read in the situation the mantis is in (Lichen Shell while still, Leaf
    /// Green while still in reeds), floored so camouflage never makes it invisible. <see cref="SightFactors"/> hands the
    /// same terms to anything that adds weather and cover on top (<c>MarshSight</c>).
    ///
    /// The still speed and clocks come from <see cref="MantisCamouflageTuning"/>, whose defaults are
    /// <see cref="StillnessTuning.Default"/>. NPC mantises (<see cref="MantisAmbushTracker"/>) use the same tracker and
    /// stalk drain, without the rest. The <see cref="PartCondition.Still"/> flag here waits for the rest too, so a part's
    /// bonus starts when cover starts to build, not the moment the body stops. The host owns it and replicates
    /// <see cref="Level"/>; clients only draw it.
    /// </summary>
    public sealed class MantisCamouflage
    {
        private readonly MantisCamouflageTuning tuning;
        private readonly StillnessTracker stillness;
        private PartBuild build;
        private float refillWait;

        public MantisCamouflage(MantisCamouflageTuning tuning, PartBuild build)
        {
            this.tuning = tuning;
            this.build = build;
            stillness = new StillnessTracker(new StillnessTuning(tuning.StillSpeed, tuning.SecondsToFill, tuning.SecondsToBreak));
            Refresh(false, false);
        }

        /// <summary>0 (seen) to 1 (fully hidden).</summary>
        public float Level => stillness.Charge;
        public bool IsFullyCamouflaged => stillness.IsReady;
        /// <summary>Holding still, past the short rest that has to follow any movement.</summary>
        public bool IsStill => stillness.IsStill;
        /// <summary>The stillness clock behind <see cref="Level"/>.</summary>
        public StillnessTracker Stillness => stillness;
        /// <summary>Multiplier on the range others spot this mantis from. Never below <see cref="BugVisibility.Floor"/>.</summary>
        public float Visibility { get; private set; }
        /// <summary>Parts and stillness terms for <see cref="BugVisibility.Combine(float, in VisibilityFactors)"/>, cover and weather not included.</summary>
        public VisibilityFactors SightFactors { get; private set; }

        public void SetBuild(PartBuild newBuild)
        {
            build = newBuild;
            Refresh(IsStill, false);
        }

        /// <param name="speed">The mantis's speed in m/s. NaN counts as moving.</param>
        /// <param name="inReeds">The caller says the mantis stands in reeds (Leaf Green).</param>
        /// <param name="attacking">True during a wind-up or a hold (<see cref="MantisGrab.IsBusy"/>), or a pounce.</param>
        public void Tick(float deltaTime, float speed, bool inReeds, bool attacking)
        {
            if (!MantisMath.IsValidDelta(deltaTime)) return;
            float step = tuning.CoverStep(deltaTime, speed);
            if (attacking || !stillness.Tuning.IsStillSpeed(speed))
            {
                refillWait = tuning.RefillDelay;
            }
            else if (refillWait > 0f)
            {
                float waited = refillWait < step ? refillWait : step;
                refillWait -= waited;
                step -= waited;
            }
            // The stillness clock ignores an empty step, so the charge just holds through the wait.
            stillness.Tick(step, speed, attacking);
            Refresh(IsStill, inReeds);
        }

        /// <summary>Drops cover immediately: a bite, a hit taken, a lunge.</summary>
        public void BreakCover()
        {
            stillness.Break();
            refillWait = tuning.RefillDelay;
            Refresh(false, false);
        }

        private void Refresh(bool still, bool inReeds)
        {
            PartCondition state = PartCondition.None;
            if (still) state |= PartCondition.Still | PartCondition.Slow;
            if (inReeds) state |= PartCondition.InReeds;

            float parts = build != null ? build.StatMultiplier(Stat.Visibility, state) : 1f;
            SightFactors = new VisibilityFactors(1f, parts, stillness.Charge, tuning.VisibilityReduction);
            Visibility = BugVisibility.Combine(1f, SightFactors);
        }
    }
}
