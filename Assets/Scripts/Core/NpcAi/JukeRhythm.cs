using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The beat erratic prey jukes on: it swings to one side of its course, holds that line, then swings to the other,
    /// always <see cref="HoldSeconds"/> apart. The hold outlasts the longest intercept dash plus the time the body needs
    /// to settle on its new line, so a dash released just after a juke meets prey that is still flying straight.
    /// Works from a clock alone: same clock, same course on every run.
    /// </summary>
    public static class JukeRhythm
    {
        /// <summary>Seconds between jukes.</summary>
        public const float HoldSeconds = 1.5f;
        /// <summary>How far off its course the prey flies between jukes. Under 90, so it still gets where it is going.</summary>
        public const float TurnDegrees = 50f;

        /// <summary>1 or -1: the side of its course the prey is on at <paramref name="clock"/> seconds (0 or later).</summary>
        public static int SideAt(float clock) => ((int)(clock / HoldSeconds) & 1) == 0 ? 1 : -1;

        /// <summary><paramref name="course"/> swung to the side the beat is on.</summary>
        public static NpcDirection Turn(NpcDirection course, float clock)
        {
            float radians = TurnDegrees * (MathF.PI / 180f) * SideAt(clock);
            float cos = MathF.Cos(radians);
            float sin = MathF.Sin(radians);
            return new NpcDirection(course.X * cos - course.Z * sin, course.Y, course.X * sin + course.Z * cos);
        }
    }
}
