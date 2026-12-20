using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Numbers for the mantis nymph's ambush hunt (<see cref="MantisNymphHunt"/>). Stillness uses the adult's clock
    /// (<see cref="MantisCamouflageTuning.Default"/>), so a nymph and an adult vanish at the same pace. The rest are tuning
    /// guesses: a short reach that grows when the strike comes from full cover, a quick snap, and reeds that hide it better.
    /// </summary>
    public readonly struct MantisNymphTuning
    {
        public static readonly MantisNymphTuning Default = new MantisNymphTuning(
            windUpSeconds: 0.12f, cooldownSeconds: 0.9f, reach: 0.8f, coneDot: 0.3f,
            ambushReachScale: 1.35f, ambushCooldownScale: 0.5f, ambushBonusEp: 3,
            reedCamouflage: 0.6f, preyNoticeRange: 2.5f, camouflage: MantisCamouflageTuning.Default,
            verticalReach: 0.6f, hiddenPreyScatter: 0.5f);

        /// <summary>Seconds from the press to the forelegs snapping shut.</summary>
        public readonly float WindUpSeconds;
        /// <summary>Seconds after a grab before the next one.</summary>
        public readonly float CooldownSeconds;
        /// <summary>Metres in front of the head a grab reaches, before the species' strike-reach stat.</summary>
        public readonly float Reach;
        /// <summary>How far off the facing prey may be and still be grabbed (dot product, -1 to 1).</summary>
        public readonly float ConeDot;
        /// <summary>A grab from full camouflage reaches this much further: the nymph strikes before the prey reacts.</summary>
        public readonly float AmbushReachScale;
        /// <summary>A grab from full camouflage recovers this much faster.</summary>
        public readonly float AmbushCooldownScale;
        /// <summary>Extra Evolution Points for a catch made from full camouflage.</summary>
        public readonly int AmbushBonusEp;
        /// <summary>Camouflage multiplier while inside the reeds (1 in the open), before stillness. 0 to 1.</summary>
        public readonly float ReedCamouflage;
        /// <summary>Metres at which small prey notices a nymph in plain sight and scatters.</summary>
        public readonly float PreyNoticeRange;
        /// <summary>The still speed, fill and break times, and how much a full charge hides.</summary>
        public readonly MantisCamouflageTuning Camouflage;
        /// <summary>
        /// Metres above or below the head prey may sit and still be grabbed. Reach and facing are measured flat, so uneven
        /// reed ground (or a springtail mid-hop) never turns a grab into a miss.
        /// </summary>
        public readonly float VerticalReach;
        /// <summary>How hard prey that has noticed a fully camouflaged nymph scatters, against 1 for one in plain sight (0 to 1).</summary>
        public readonly float HiddenPreyScatter;

        public MantisNymphTuning(float windUpSeconds, float cooldownSeconds, float reach, float coneDot,
            float ambushReachScale, float ambushCooldownScale, int ambushBonusEp, float reedCamouflage,
            float preyNoticeRange, MantisCamouflageTuning camouflage, float verticalReach = 0.6f, float hiddenPreyScatter = 0.5f)
        {
            WindUpSeconds = MantisMath.AtLeast(windUpSeconds, 0f);
            CooldownSeconds = MantisMath.AtLeast(cooldownSeconds, 0f);
            Reach = MantisMath.AtLeast(reach, 0.05f);
            ConeDot = float.IsNaN(coneDot) ? 0f : Mathf.Clamp(coneDot, -1f, 1f);
            AmbushReachScale = MantisMath.AtLeast(ambushReachScale, 1f);
            AmbushCooldownScale = MantisMath.Clamp01(ambushCooldownScale);
            AmbushBonusEp = ambushBonusEp < 0 ? 0 : ambushBonusEp;
            ReedCamouflage = MantisMath.Clamp01(reedCamouflage);
            PreyNoticeRange = MantisMath.AtLeast(preyNoticeRange, 0f);
            Camouflage = camouflage;
            VerticalReach = MantisMath.AtLeast(verticalReach, 0f);
            HiddenPreyScatter = float.IsNaN(hiddenPreyScatter) ? 1f : MantisMath.Clamp01(hiddenPreyScatter);
        }
    }
}
