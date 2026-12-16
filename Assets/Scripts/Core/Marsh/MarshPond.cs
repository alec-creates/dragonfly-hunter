using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// One pond in a generated marsh. Positions are on the ground plane: <c>x</c> is world X and <c>y</c> is world Z.
    /// The outline wobbles around <see cref="Radius"/> but never leaves <see cref="OuterRadius"/>, which is what the
    /// generator uses for overlap and clearance checks.
    /// </summary>
    public sealed class MarshPond
    {
        private readonly Vector2[] outline;

        public MarshPond(Vector2 center, float radius, float outerRadius, Vector2[] outline)
        {
            Center = center;
            Radius = radius;
            OuterRadius = outerRadius;
            this.outline = outline ?? new Vector2[0];
        }

        public Vector2 Center { get; }

        /// <summary>Nominal size of the pond, in metres.</summary>
        public float Radius { get; }

        /// <summary>No outline point is farther than this from <see cref="Center"/>.</summary>
        public float OuterRadius { get; }

        /// <summary>Irregular shoreline, counter-clockwise, in world X/Z.</summary>
        public IReadOnlyList<Vector2> Outline => outline;
    }
}
