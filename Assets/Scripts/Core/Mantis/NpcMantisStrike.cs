namespace DragonflyHunter.Core
{
    /// <summary>
    /// The clock of an NPC mantis's strike: it rears up, waits out a wind-up its prey can see and slip, and only then
    /// strikes. It runs on the player mantis's own <see cref="MantisGrab"/>, so the wind-up, the reach and what stops a grab
    /// are the same rules. An NPC never holds: prey caught in the open takes the ordinary bite, which the host resolves
    /// before calling <see cref="Finish"/>, and a dragonfly caught on its perch goes through <see cref="Snatch"/>
    /// (<see cref="Snatches"/> tells which).
    /// It always takes the plain wind-up, not the shorter ambush one, since an NPC only ever strikes from ambush.
    /// </summary>
    public sealed class NpcMantisStrike
    {
        /// <summary>
        /// Seconds a perched dragonfly sits in reach before the mantis rears up. The strike kills outright, so landing beside
        /// a mantis already in hiding must leave time for the perch alarm to be noticed before the wind-up starts.
        /// </summary>
        public const float PerchPauseSeconds = 0.6f;

        private readonly MantisGrab grab;
        private int watchedId;
        private float watched;
        private bool beganPerched;

        public NpcMantisStrike(MantisGrabTuning tuning, PartBuild build)
        {
            grab = new MantisGrab(tuning, build);
        }

        public MantisGrabPhase Phase => grab.Phase;
        public bool IsWindingUp => grab.Phase == MantisGrabPhase.WindUp || grab.Phase == MantisGrabPhase.Resolving;
        /// <summary>Seconds since the last wind-up began.</summary>
        public float WindUpElapsed { get; private set; }
        /// <summary>Seconds since the forelegs last snapped; infinity before the first strike.</summary>
        public float SinceStrike { get; private set; } = float.PositiveInfinity;

        /// <summary>
        /// Prey is in reach and the ambush is ready: call every tick it stays so. True on the tick the wind-up starts, which
        /// for <paramref name="perched"/> prey is only after <see cref="PerchPauseSeconds"/>.
        /// </summary>
        public bool TryBegin(int preyId, bool perched, float deltaTime)
        {
            if (!grab.CanStart) return false;
            if (perched)
            {
                if (watchedId != preyId) watched = 0f;
                watchedId = preyId;
                if (MantisMath.IsValidDelta(deltaTime)) watched += deltaTime;
                if (watched < PerchPauseSeconds) return false;
            }
            LoseSight();
            WindUpElapsed = 0f;
            beganPerched = perched;
            return grab.TryBegin(false);
        }

        /// <summary>Nothing is in reach to strike this tick: the next perched prey is watched from the start again.</summary>
        public void LoseSight() => watched = 0f;

        /// <summary>
        /// Advances the wind-up or the recovery. True when the strike is due; the caller then settles it with
        /// <see cref="Snatch"/> or <see cref="Finish"/>. Never due before <see cref="MantisGrabTuning.MinTelegraphSeconds"/>,
        /// whatever the tuning says.
        /// </summary>
        public bool Tick(float deltaTime)
        {
            if (!MantisMath.IsValidDelta(deltaTime)) return false;
            WindUpElapsed += deltaTime;
            SinceStrike += deltaTime;
            return grab.Tick(deltaTime).ResolveDue && WindUpElapsed >= MantisGrabTuning.MinTelegraphSeconds;
        }

        /// <summary>
        /// Whether a due strike is settled with <see cref="Snatch"/> or is an ordinary bite: only prey that was perched when the
        /// wind-up began and still is. One that landed during it never had its <see cref="PerchPauseSeconds"/>.
        /// </summary>
        public bool Snatches(bool perchedNow) => beganPerched && perchedNow;

        /// <summary>
        /// Settles a due strike on a perched dragonfly: a latch that kills (<see cref="PerchAmbushRule"/>), unless a dodge, a
        /// shield, spawn protection or distance stops it like any grab.
        /// </summary>
        public MantisGrabResult Snatch(in BugCombatant mantis, in BugCombatant prey, float distance, PvpCombatConfig config)
        {
            SinceStrike = 0f;
            return grab.Resolve(mantis, prey, distance, config, true);
        }

        /// <summary>Ends a due strike that was a bite, or that found its prey gone.</summary>
        public void Finish()
        {
            SinceStrike = 0f;
            grab.ResolveNoTarget();
        }
    }
}
