namespace DragonflyHunter.Core
{
    /// <summary>
    /// Turns what the local player's bug is doing into the <see cref="PartCondition"/> flags situational part effects read
    /// (<see cref="GameSession.BuildConditions"/>): the light from the day cycle's dusk, and the motion from the flyer's
    /// speed. Plain rules, so the thresholds are tested and tuned in one place. The speeds are tuning guesses against the
    /// moth's 5 m/s and the dragonfly's 9 m/s cruise.
    /// </summary>
    public static class PartConditions
    {
        /// <summary>Below this speed, in metres per second, a bug counts as still (and slow).</summary>
        public const float StillSpeed = 0.35f;
        /// <summary>Below this speed a bug counts as moving slowly: hovering, drifting, creeping.</summary>
        public const float SlowSpeed = 2.5f;
        /// <summary>At or above this speed a bug counts as flying fast: a dragonfly's cruise or a moth's flutter.</summary>
        public const float FastSpeed = 7f;

        /// <summary>Dusk at or above this is <see cref="PartCondition.Dusk"/>; below <see cref="SunDusk"/> the sun is out.</summary>
        public const float DuskFrom = 0.5f;
        public const float SunDusk = 0.25f;

        /// <summary>Daylight with open sunlight early, plain daylight later, and dusk once the day cycle passes half way.</summary>
        public static PartCondition FromLight(float dusk)
        {
            if (float.IsNaN(dusk)) return PartCondition.Daylight | PartCondition.Sunlight;
            if (dusk >= DuskFrom) return PartCondition.Dusk;
            return dusk < SunDusk ? PartCondition.Daylight | PartCondition.Sunlight : PartCondition.Daylight;
        }

        /// <summary>
        /// Motion flags for a bug moving at <paramref name="speed"/>. Still also counts as slow, as <see cref="PartCondition.Slow"/>
        /// promises. A dart is fast whatever the reading says.
        /// </summary>
        public static PartCondition FromMotion(float speed, bool darting, bool inReeds)
        {
            PartCondition flags = PartCondition.None;
            if (inReeds) flags |= PartCondition.InReeds;
            if (darting) return flags | PartCondition.Darting | PartCondition.FlyingFast;
            if (float.IsNaN(speed) || speed < 0f) return flags;
            if (speed < StillSpeed) flags |= PartCondition.Still;
            if (speed < SlowSpeed) flags |= PartCondition.Slow;
            if (speed >= FastSpeed) flags |= PartCondition.FlyingFast;
            return flags;
        }
    }
}
