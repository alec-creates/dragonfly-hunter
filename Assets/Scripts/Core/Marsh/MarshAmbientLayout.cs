using System.Collections.Generic;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Where the marsh's ambient life goes for one <see cref="MarshLayout"/>, from <see cref="MarshAmbientPlanner"/>:
    /// plain data, no GameObjects. Every list is in a fixed, seeded order, so the same seed and tuning give the same
    /// marsh on every machine. Spawners take as many entries from the front of a list as they have things to place.
    /// </summary>
    public sealed class MarshAmbientLayout
    {
        public MarshAmbientLayout(
            List<MarshLilyPad> lilyPads,
            List<MarshAmbientSpot> fireflies,
            List<MarshAmbientSpot> flySwarms,
            List<MarshGlowSpot> glow,
            List<MarshAmbientSpot> sunbeams,
            List<MarshSunOccluder> sunOccluders)
        {
            LilyPads = lilyPads;
            Fireflies = fireflies;
            FlySwarms = flySwarms;
            Glow = glow;
            Sunbeams = sunbeams;
            SunOccluders = sunOccluders;
        }

        /// <summary>Lily pads on every pond, kept off the shoreline and off each other.</summary>
        public IReadOnlyList<MarshLilyPad> LilyPads { get; }

        /// <summary>Firefly swarm centres over pond margins and reed beds, shuffled.</summary>
        public IReadOnlyList<MarshAmbientSpot> Fireflies { get; }

        /// <summary>Gnat clouds over the shallows first, then by reed beds.</summary>
        public IReadOnlyList<MarshAmbientSpot> FlySwarms { get; }

        /// <summary>Glow clusters: on logs first (the best spots for a small light), then in the lee of rocks, then by ponds.</summary>
        public IReadOnlyList<MarshGlowSpot> Glow { get; }

        /// <summary>Sunbeam feet, just past the biggest reed beds (then rocks) on the side away from the midday sun.</summary>
        public IReadOnlyList<MarshAmbientSpot> Sunbeams { get; }

        /// <summary>Everything a sunbeam can stream through: reed beds, rocks and logs.</summary>
        public IReadOnlyList<MarshSunOccluder> SunOccluders { get; }
    }
}
