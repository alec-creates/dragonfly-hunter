using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Every mantis number: movement, grab, camouflage, the arena row and the player's camera. Data only: the asset lives at
    /// Resources/MantisSettings so the host, every client and every scene read the same numbers; without it the defaults
    /// below are used. Per-life state (cooldowns, holds, camouflage) lives in the plain C# rule objects built from
    /// <see cref="Tuning"/>, never here. The host owns those objects; clients only send intents (mash, dash, dust)
    /// and draw the replicated result.
    /// </summary>
    [CreateAssetMenu(fileName = "MantisSettings", menuName = "Dragonfly Hunter/Mantis Settings")]
    public sealed class MantisSettings : ScriptableObject
    {
        public const string ResourcePath = "MantisSettings";

        [System.Serializable]
        private sealed class MoveBlock
        {
            [SerializeField] private float walkSpeed = MantisMoveTuning.Default.WalkSpeed;
            [Tooltip("Ground speed while sprint (Shift) is held.")]
            [SerializeField] private float sprintSpeed = MantisMoveTuning.Default.SprintSpeed;
            [Tooltip("Ground speed while stalk (Ctrl or C) is held. Keep it at or under the camouflage's stalk speed.")]
            [SerializeField] private float stalkSpeed = MantisMoveTuning.Default.StalkSpeed;
            [SerializeField] private float turnRateDegrees = MantisMoveTuning.Default.TurnRateDegrees;
            [Tooltip("Pounce: upward speed at take-off, in m/s.")]
            [SerializeField] private float hopImpulse = MantisMoveTuning.Default.HopImpulse;
            [Tooltip("Pounce: horizontal burst speed through the leap, in m/s.")]
            [SerializeField] private float hopForwardSpeed = MantisMoveTuning.Default.HopForwardSpeed;
            [Tooltip("Pounce: seconds between pounces.")]
            [SerializeField] private float hopCooldown = MantisMoveTuning.Default.HopCooldown;
            [Tooltip("Seconds airborne after which any upward speed is cut, so a hop cannot become a climb.")]
            [SerializeField] private float hopAirTimeCap = MantisMoveTuning.Default.HopAirTimeCap;
            [SerializeField] private float gravity = MantisMoveTuning.Default.Gravity;
            [SerializeField] private float hopLiftOffSeconds = MantisMoveTuning.Default.HopLiftOffSeconds;
            [Tooltip("Glide speed before wing parts. Only used with a part that grants Glide.")]
            [SerializeField] private float glideForwardSpeed = MantisMoveTuning.Default.GlideForwardSpeed;
            [SerializeField] private float glideSinkRate = MantisMoveTuning.Default.GlideSinkRate;

            public MantisMoveTuning Tuning => new MantisMoveTuning(
                walkSpeed, turnRateDegrees, hopImpulse, hopForwardSpeed, hopCooldown,
                hopAirTimeCap, gravity, hopLiftOffSeconds, glideForwardSpeed, glideSinkRate, sprintSpeed, stalkSpeed);
        }

        [System.Serializable]
        private sealed class GrabBlock
        {
            [SerializeField] private float grabRange = MantisGrabTuning.Default.GrabRange;
            [Tooltip("0.1 lets the mantis grab a bug up to 10% larger than itself.")]
            [SerializeField] private float sizeTolerance = MantisGrabTuning.Default.SizeTolerance;
            [SerializeField] private float windUpSeconds = MantisGrabTuning.Default.WindUpSeconds;
            [Tooltip("Wind-up multiplier when the mantis started fully camouflaged.")]
            [SerializeField] private float ambushWindUpScale = MantisGrabTuning.Default.AmbushWindUpScale;
            [Tooltip("Share of the stage bite dealt when the grab connects.")]
            [SerializeField] private float latchDamageFraction = MantisGrabTuning.Default.LatchDamageFraction;
            [Tooltip("Share of the stage bite dealt for each second held.")]
            [SerializeField] private float holdDamageFractionPerSecond = MantisGrabTuning.Default.HoldDamageFractionPerSecond;
            [SerializeField] private float missRecoverySeconds = MantisGrabTuning.Default.MissRecoverySeconds;
            [Tooltip("Miss recovery multiplier for forelegs with Slow Miss Recovery.")]
            [SerializeField] private float slowMissRecoveryScale = MantisGrabTuning.Default.SlowMissRecoveryScale;
            [SerializeField] private float releaseRecoverySeconds = MantisGrabTuning.Default.ReleaseRecoverySeconds;
            [Tooltip("Escape progress, 0 to 1, per counted mash press.")]
            [SerializeField] private float mashProgressPerPress = MantisGrabTuning.Default.MashProgressPerPress;
            [Tooltip("Presses closer together than this do not count.")]
            [SerializeField] private float mashMinIntervalSeconds = MantisGrabTuning.Default.MashMinIntervalSeconds;
            [Tooltip("Escape progress a dash adds. 1 always frees the victim.")]
            [SerializeField] private float dashEscapeProgress = MantisGrabTuning.Default.DashEscapeProgress;
            [SerializeField] private float regrabImmunitySeconds = MantisGrabTuning.Default.RegrabImmunitySeconds;

            public MantisGrabTuning Tuning => new MantisGrabTuning(
                grabRange, sizeTolerance, windUpSeconds, ambushWindUpScale, latchDamageFraction,
                holdDamageFractionPerSecond, missRecoverySeconds, slowMissRecoveryScale, releaseRecoverySeconds,
                mashProgressPerPress, mashMinIntervalSeconds, dashEscapeProgress, regrabImmunitySeconds);
        }

        [System.Serializable]
        private sealed class CamouflageBlock
        {
            [SerializeField] private float secondsToFill = MantisCamouflageTuning.Default.SecondsToFill;
            [SerializeField] private float secondsToBreak = MantisCamouflageTuning.Default.SecondsToBreak;
            [SerializeField] private float stillSpeed = MantisCamouflageTuning.Default.StillSpeed;
            [Range(0f, 1f)] [SerializeField] private float visibilityReduction = MantisCamouflageTuning.Default.VisibilityReduction;
            [Tooltip("Up to this speed, in m/s, a moving mantis is stalking and loses cover slowly.")]
            [SerializeField] private float stalkSpeed = MantisCamouflageTuning.Default.StalkSpeed;
            [Tooltip("Share of the normal cover drain a stalk costs.")]
            [Range(0f, 1f)] [SerializeField] private float stalkDrainScale = MantisCamouflageTuning.Default.StalkDrainScale;
            [Tooltip("Seconds of rest after moving or attacking before cover builds again.")]
            [SerializeField] private float refillDelay = MantisCamouflageTuning.Default.RefillDelay;

            public MantisCamouflageTuning Tuning =>
                new MantisCamouflageTuning(secondsToFill, secondsToBreak, stillSpeed, visibilityReduction, stalkSpeed, stalkDrainScale,
                    refillDelay);
        }

        [System.Serializable]
        private sealed class ArenaBlock
        {
            [SerializeField] private float adultVitality = MantisArenaTuning.Default.AdultVitality;
            [SerializeField] private float adultSize = MantisArenaTuning.Default.AdultSize;
            [SerializeField] private float biteDamage = MantisArenaTuning.Default.BiteDamage;
            [SerializeField] private float biteCooldown = MantisArenaTuning.Default.BiteCooldown;
            [SerializeField] private float biteRange = MantisArenaTuning.Default.BiteRange;

            public MantisArenaTuning Tuning =>
                new MantisArenaTuning(adultVitality, adultSize, biteDamage, biteCooldown, biteRange);
        }

        [System.Serializable]
        private sealed class CameraBlock
        {
            [Tooltip("Body lengths from the mantis (1.5 to 3).")]
            [SerializeField] private float distanceBodyLengths = MantisCameraTuning.Default.DistanceBodyLengths;
            [Tooltip("Body lengths above the mantis's root.")]
            [SerializeField] private float heightBodyLengths = MantisCameraTuning.Default.HeightBodyLengths;
            [Tooltip("Body lengths ahead the camera looks, past the head and forelegs.")]
            [SerializeField] private float lookAheadBodyLengths = MantisCameraTuning.Default.LookAheadBodyLengths;
            [Tooltip("The camera looks over this height above the root (about the head), in body lengths.")]
            [SerializeField] private float aimLiftBodyLengths = MantisCameraTuning.Default.AimLiftBodyLengths;
            [Tooltip("Seconds to catch up. The dragonfly's chase camera takes 0.06.")]
            [SerializeField] private float positionSmoothTime = MantisCameraTuning.Default.PositionSmoothTime;
            [Tooltip("How fast the view turns to follow; higher is snappier.")]
            [SerializeField] private float turnSharpness = MantisCameraTuning.Default.TurnSharpness;
            [SerializeField] private float fieldOfView = MantisCameraTuning.Default.FieldOfView;
            [Tooltip("Clearance kept from anything solid between the camera and the mantis.")]
            [SerializeField] private float collisionRadius = MantisCameraTuning.Default.CollisionRadius;
            [SerializeField] private float minDistance = MantisCameraTuning.Default.MinDistance;
            [SerializeField] private float groundClearance = MantisCameraTuning.Default.GroundClearance;
            [Tooltip("Used when the mantis's body length cannot be measured from its model.")]
            [SerializeField] private float fallbackBodyLength = MantisCameraTuning.Default.FallbackBodyLength;
            [Tooltip("Degrees swung round from straight behind, for a three-quarter rear view (positive: to the mantis's right).")]
            [SerializeField] private float orbitDegrees = MantisCameraTuning.Default.OrbitDegrees;

            public MantisCameraTuning Tuning => new MantisCameraTuning(distanceBodyLengths, heightBodyLengths, lookAheadBodyLengths,
                aimLiftBodyLengths, positionSmoothTime, turnSharpness, fieldOfView, collisionRadius, minDistance, groundClearance,
                fallbackBodyLength, orbitDegrees);
        }

        [SerializeField] private MoveBlock move = new MoveBlock();
        [SerializeField] private GrabBlock grab = new GrabBlock();
        [SerializeField] private CamouflageBlock camouflage = new CamouflageBlock();
        [SerializeField] private ArenaBlock arena = new ArenaBlock();
        [SerializeField] private CameraBlock playerCamera = new CameraBlock();

        /// <summary>The playable mantis's camera numbers.</summary>
        public MantisCameraTuning Camera => playerCamera != null ? playerCamera.Tuning : MantisCameraTuning.Default;

        /// <summary>A fresh immutable copy of the numbers. Cheap, but build the rule objects from it once, not per frame.</summary>
        public MantisTuning Tuning => new MantisTuning(move.Tuning, grab.Tuning, camouflage.Tuning, arena.Tuning);

        private static MantisSettings cached;

        /// <summary>The project's settings asset, or the defaults when there is none.</summary>
        public static MantisSettings Load()
        {
            if (cached != null) return cached;
            cached = Resources.Load<MantisSettings>(ResourcePath);
            if (cached != null) return cached;
            cached = CreateInstance<MantisSettings>();
            cached.hideFlags = HideFlags.DontSave;
            return cached;
        }

        // Domain reload is off in this project: forget the cached asset between play sessions so edits are picked up.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => cached = null;
    }
}
