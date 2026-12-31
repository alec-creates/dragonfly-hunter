namespace DragonflyHunter.Core
{
    /// <summary>
    /// Numbers for the mantis grab. How long a hold lasts is not here: that comes from the worn forelegs
    /// (<see cref="PartBuild.AbilitySeconds"/>). The damage figures are fractions of the attacker's stage bite, tuned so a
    /// full 0.5 s hold on an adult dragonfly (100 hp) lands about 40 and a full 1 s raptorial hold about 60: the
    /// dragonfly never dies to one grab, and a 64 hp moth survives a full raptorial hold with a few points left.
    /// Every value without a design-doc figure is a tuning guess.
    /// </summary>
    public readonly struct MantisGrabTuning
    {
        public static readonly MantisGrabTuning Default = new MantisGrabTuning(
            grabRange: MantisRules.LungeRange, sizeTolerance: 0.1f, windUpSeconds: 0.35f, ambushWindUpScale: 0.5f,
            latchDamageFraction: 0.45f, holdDamageFractionPerSecond: 0.87f, missRecoverySeconds: 0.6f,
            slowMissRecoveryScale: 2f, releaseRecoverySeconds: 0.75f, mashProgressPerPress: 0.125f,
            mashMinIntervalSeconds: 0.1f, dashEscapeProgress: 1f, regrabImmunitySeconds: 1.5f);

        /// <summary>
        /// The shortest wind-up an ambush may have: about a quick person's reaction time, measured on the host. Online the
        /// victim sees the rear-up late and its dash arrives late, so a round trip of latency comes out of this and the
        /// margin can vanish; the lurking alarm while perched is the earlier warning. A latch on a perched dragonfly kills
        /// outright, so an ambush should never be shorter.
        /// </summary>
        public const float MinTelegraphSeconds = 0.25f;

        /// <summary>Metres, before the forelegs' reach scale.</summary>
        public readonly float GrabRange;
        /// <summary>A target may be this much larger than the attacker (0.1 is 10%) and still be grabbed.</summary>
        public readonly float SizeTolerance;
        public readonly float WindUpSeconds;
        /// <summary>Wind-up multiplier when the mantis started fully camouflaged: the ambush payoff.</summary>
        public readonly float AmbushWindUpScale;
        /// <summary>The ambush wind-up in seconds: scaled, but never under <see cref="MinTelegraphSeconds"/> (or a shorter plain wind-up).</summary>
        public float AmbushWindUpSeconds =>
            System.Math.Max(WindUpSeconds * AmbushWindUpScale, System.Math.Min(WindUpSeconds, MinTelegraphSeconds));
        /// <summary>Share of the stage bite damage dealt the moment the grab connects.</summary>
        public readonly float LatchDamageFraction;
        /// <summary>Share of the stage bite damage dealt for each second of hold.</summary>
        public readonly float HoldDamageFractionPerSecond;
        public readonly float MissRecoverySeconds;
        /// <summary>Miss recovery multiplier for <see cref="PartDrawback.SlowMissRecovery"/>.</summary>
        public readonly float SlowMissRecoveryScale;
        /// <summary>Cooldown after any release.</summary>
        public readonly float ReleaseRecoverySeconds;
        /// <summary>Escape progress (0 to 1) a counted mash press adds. 0.125 means eight clean presses.</summary>
        public readonly float MashProgressPerPress;
        /// <summary>Presses closer together than this are not counted, so a macro or packet spam cannot escape instantly.</summary>
        public readonly float MashMinIntervalSeconds;
        /// <summary>Escape progress a dash adds. 1 or more means a dash always frees the victim.</summary>
        public readonly float DashEscapeProgress;
        /// <summary>Seconds the victim of a broken grab cannot be grabbed again by the same mantis.</summary>
        public readonly float RegrabImmunitySeconds;

        public MantisGrabTuning(
            float grabRange, float sizeTolerance, float windUpSeconds, float ambushWindUpScale, float latchDamageFraction,
            float holdDamageFractionPerSecond, float missRecoverySeconds, float slowMissRecoveryScale,
            float releaseRecoverySeconds, float mashProgressPerPress, float mashMinIntervalSeconds,
            float dashEscapeProgress, float regrabImmunitySeconds)
        {
            GrabRange = MantisMath.AtLeast(grabRange, 0.1f);
            SizeTolerance = MantisMath.AtLeast(sizeTolerance, 0f);
            WindUpSeconds = MantisMath.AtLeast(windUpSeconds, 0.01f);
            float ambushScale = MantisMath.Clamp01(ambushWindUpScale);
            AmbushWindUpScale = ambushScale < 0.05f ? 0.05f : ambushScale;
            LatchDamageFraction = MantisMath.AtLeast(latchDamageFraction, 0f);
            HoldDamageFractionPerSecond = MantisMath.AtLeast(holdDamageFractionPerSecond, 0f);
            MissRecoverySeconds = MantisMath.AtLeast(missRecoverySeconds, 0f);
            SlowMissRecoveryScale = MantisMath.AtLeast(slowMissRecoveryScale, 1f);
            ReleaseRecoverySeconds = MantisMath.AtLeast(releaseRecoverySeconds, 0f);
            MashProgressPerPress = MantisMath.AtLeast(mashProgressPerPress, 0.001f);
            // Never zero: a modified client spamming presses in one tick must not escape instantly.
            MashMinIntervalSeconds = MantisMath.AtLeast(mashMinIntervalSeconds, 0.02f);
            DashEscapeProgress = MantisMath.AtLeast(dashEscapeProgress, 0f);
            RegrabImmunitySeconds = MantisMath.AtLeast(regrabImmunitySeconds, 0f);
        }

        /// <summary>The least time a full mash escape takes: the first press is free, each later one waits out the minimum interval.</summary>
        public float FastestMashSeconds =>
            ((float)System.Math.Ceiling(1f / MashProgressPerPress) - 1f) * MashMinIntervalSeconds;

        /// <summary>True when a hold of <paramref name="holdSeconds"/> lasts long enough for mashing alone to break it.</summary>
        public bool CanMashOut(float holdSeconds) => FastestMashSeconds < holdSeconds;
    }
}
