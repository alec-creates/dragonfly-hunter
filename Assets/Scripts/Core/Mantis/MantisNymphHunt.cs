using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The mantis nymph's ambush hunt on the ground, as plain rules: hold still (in the reeds, best) until the shared
    /// <see cref="StillnessTracker"/> is full, then snap the forelegs shut on small prey in front of the head. A grab
    /// from full camouflage is an ambush: it reaches further, recovers faster and pays bonus Evolution Points. Any grab
    /// gives away the cover. Prey notices the nymph at <see cref="NoticeRange"/>, the usual <see cref="BugVisibility"/>
    /// rule (rain, reeds, stillness), so a frozen nymph lets prey wander into reach. A grown nymph molts only in the reeds.
    /// The controller that moves the nymph owns one and feeds it the speed each frame.
    /// </summary>
    public sealed class MantisNymphHunt
    {
        private readonly MantisNymphTuning tuning;
        private readonly StillnessTracker stillness;
        private float windUpLeft;
        private float cooldownLeft;
        private float cooldownTotal;
        private float grabReach;

        public MantisNymphHunt() : this(MantisNymphTuning.Default)
        {
        }

        public MantisNymphHunt(MantisNymphTuning tuning)
        {
            this.tuning = tuning;
            MantisCamouflageTuning c = tuning.Camouflage;
            stillness = new StillnessTracker(new StillnessTuning(c.StillSpeed, c.SecondsToFill, c.SecondsToBreak));
            grabReach = tuning.Reach;
        }

        public MantisNymphTuning Tuning => tuning;
        /// <summary>The stillness clock behind the camouflage.</summary>
        public StillnessTracker Stillness => stillness;
        /// <summary>0 (seen) to 1 (fully hidden).</summary>
        public float Camouflage => stillness.Charge;
        /// <summary>Full camouflage: the next grab is an ambush.</summary>
        public bool IsHidden => stillness.IsReady;
        public bool InReeds { get; private set; }
        /// <summary>True from the press until the forelegs close.</summary>
        public bool IsGrabbing => windUpLeft > 0f;
        /// <summary>The grab in progress (or the last one) came from full camouflage.</summary>
        public bool GrabIsAmbush { get; private set; }
        /// <summary>Metres the grab in progress reaches.</summary>
        public float GrabReach => grabReach;
        /// <summary>0 just grabbed, 1 ready to grab again.</summary>
        public float GrabReadiness => cooldownTotal > 0f ? 1f - Mathf.Clamp01(cooldownLeft / cooldownTotal) : 1f;
        public bool CanGrab => !IsGrabbing && cooldownLeft <= 0f;

        /// <summary>Camouflage and stillness terms for <see cref="BugVisibility.Combine(float, in VisibilityFactors)"/>; no weather.</summary>
        public VisibilityFactors SightFactors =>
            new VisibilityFactors(InReeds ? tuning.ReedCamouflage : 1f, 1f, stillness.Charge, tuning.Camouflage.VisibilityReduction);

        /// <summary>Multiplier on how far the nymph is spotted, with the weather's rain multiplier (1 when dry).</summary>
        public float Visibility(float rainMultiplier) => BugVisibility.Combine(rainMultiplier, SightFactors);

        /// <summary>Metres at which small prey notices the nymph and scatters.</summary>
        public float NoticeRange(float rainMultiplier) => BugVisibility.SpotRange(tuning.PreyNoticeRange, Visibility(rainMultiplier));

        /// <summary>A new life: in the open, seen, grab ready.</summary>
        public void Reset()
        {
            stillness.Break();
            windUpLeft = 0f;
            cooldownLeft = 0f;
            cooldownTotal = 0f;
            grabReach = tuning.Reach;
            GrabIsAmbush = false;
            InReeds = false;
        }

        /// <summary>
        /// Starts a grab when ready. <paramref name="reachScale"/> and <paramref name="cooldownScale"/> are the species'
        /// strike-reach and strike-cooldown stats. Reads the camouflage before the strike breaks it.
        /// </summary>
        public bool TryStartGrab(float reachScale = 1f, float cooldownScale = 1f)
        {
            if (!CanGrab) return false;
            GrabIsAmbush = stillness.IsReady;
            float reach = tuning.Reach * MantisMath.AtLeast(reachScale, 0f);
            grabReach = GrabIsAmbush ? reach * tuning.AmbushReachScale : reach;
            cooldownTotal = tuning.CooldownSeconds * MantisMath.AtLeast(cooldownScale, 0f) * (GrabIsAmbush ? tuning.AmbushCooldownScale : 1f);
            cooldownLeft = cooldownTotal;
            windUpLeft = tuning.WindUpSeconds > 0f ? tuning.WindUpSeconds : float.Epsilon;
            stillness.Break();
            return true;
        }

        /// <summary>
        /// Advances the clocks. <paramref name="speed"/> is ground speed in m/s; a grab winding up counts as breaking
        /// cover. Returns true on the tick the forelegs close: the caller then looks for prey within <see cref="GrabReach"/>.
        /// </summary>
        public bool Tick(float deltaTime, float speed, bool inReeds)
        {
            if (!MantisMath.IsValidDelta(deltaTime)) return false;
            InReeds = inReeds;
            bool wasGrabbing = IsGrabbing;
            stillness.Tick(deltaTime, speed, wasGrabbing);
            if (cooldownLeft > 0f) cooldownLeft = Mathf.Max(0f, cooldownLeft - deltaTime);
            if (!wasGrabbing) return false;
            windUpLeft = Mathf.Max(0f, windUpLeft - deltaTime);
            return windUpLeft <= 0f;
        }

        /// <summary>
        /// True when prey at <paramref name="offset"/> from the head is inside the grab: in reach and roughly ahead, both
        /// measured flat (XZ), and within <see cref="MantisNymphTuning.VerticalReach"/> above or below.
        /// </summary>
        public bool InGrab(Vector3 forward, Vector3 offset)
        {
            float rise = offset.y;
            if (float.IsNaN(rise) || Mathf.Abs(rise) > tuning.VerticalReach) return false;
            offset.y = 0f;
            float distance = offset.magnitude;
            if (float.IsNaN(distance) || distance > grabReach) return false;
            if (distance < 0.05f) return true;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f) return true;
            return Vector3.Dot(forward.normalized, offset / distance) >= tuning.ConeDot;
        }

        /// <summary>
        /// Radius of the sphere to search for prey before <see cref="InGrab"/> filters it: it must hold every point the
        /// grab accepts (full flat reach at full height difference) plus the prey's own <paramref name="preyRadius"/>.
        /// </summary>
        public float SearchRadius(float preyRadius)
        {
            float vertical = tuning.VerticalReach;
            return Mathf.Sqrt(grabReach * grabReach + vertical * vertical) + MantisMath.AtLeast(preyRadius, 0f);
        }

        /// <summary>
        /// How hard prey that has noticed the nymph scatters (hop speed; the startle delay grows by its inverse): 1 in
        /// plain sight, easing down to <see cref="MantisNymphTuning.HiddenPreyScatter"/> as the camouflage fills.
        /// </summary>
        public float PreyScatter => Mathf.Lerp(1f, tuning.HiddenPreyScatter, stillness.Charge);

        /// <summary>Evolution Points on top of the prey's own for a catch from this grab.</summary>
        public int BonusEp => GrabIsAmbush ? tuning.AmbushBonusEp : 0;

        /// <summary>A grown nymph molts in the reeds, and not mid-grab.</summary>
        public bool CanMolt(bool grown) => grown && InReeds && !IsGrabbing;
    }
}
