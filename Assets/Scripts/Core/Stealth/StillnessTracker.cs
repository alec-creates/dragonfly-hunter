namespace DragonflyHunter.Core
{
    /// <summary>
    /// How long a bug has held still, as a 0..1 charge: it fills while the speed stays at or under
    /// <see cref="StillnessTuning.StillSpeed"/> and drains while the bug moves. A full charge is "ambush ready".
    /// Every ambush and stillness source shares this one class (<see cref="MantisCamouflage"/>,
    /// <see cref="MantisAmbushTracker"/> for NPC mantises, and the local player's part conditions), and
    /// <see cref="BugVisibility"/> reads <see cref="Charge"/> as the stillness term. Plain C#, owned by whoever moves the bug.
    /// </summary>
    public sealed class StillnessTracker
    {
        private float charge;

        public StillnessTracker() : this(StillnessTuning.Default)
        {
        }

        public StillnessTracker(StillnessTuning tuning)
        {
            Tuning = tuning;
        }

        public StillnessTuning Tuning { get; }
        /// <summary>0 (just moved) to 1 (settled).</summary>
        public float Charge => charge;
        /// <summary>The last tick's speed was at or under the still speed and nothing broke cover.</summary>
        public bool IsStill { get; private set; }
        /// <summary>Full charge: the bug has held still long enough to ambush.</summary>
        public bool IsReady => charge >= 1f;

        /// <param name="speed">The bug's speed in m/s. NaN counts as moving.</param>
        /// <param name="breakCover">True during an attack: the charge drops to 0 and the bug does not count as still.</param>
        public void Tick(float deltaTime, float speed, bool breakCover = false)
        {
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime <= 0f) return;

            IsStill = !breakCover && Tuning.IsStillSpeed(speed);
            if (breakCover)
            {
                charge = 0f;
                return;
            }

            if (IsStill)
            {
                charge += deltaTime / Tuning.SecondsToFill;
                if (charge > 1f) charge = 1f;
            }
            else
            {
                charge -= deltaTime / Tuning.SecondsToBreak;
                if (charge < 0f) charge = 0f;
            }
        }

        /// <summary>Drops the charge at once: a lunge, a bite, a hit taken.</summary>
        public void Break()
        {
            charge = 0f;
            IsStill = false;
        }
    }
}
