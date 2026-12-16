using System;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Ground height samples on a regular grid over the whole map, in metres above the marsh's base level. Sample
    /// (0, 0) sits at <see cref="Origin"/> (the map's minimum X/Z corner) and samples are <see cref="Spacing"/> apart.
    /// Pond basins are already carved in, so a terrain mesh built from this lines up with the pond outlines.
    /// </summary>
    public sealed class MarshHeightField
    {
        private readonly float[] heights;

        public MarshHeightField(Vector2 origin, float spacing, int countX, int countZ, float[] heights)
        {
            if (countX < 2 || countZ < 2) throw new ArgumentOutOfRangeException(nameof(countX), "Need at least 2x2 samples.");
            if (heights == null || heights.Length != countX * countZ)
                throw new ArgumentException("Height count does not match the grid.", nameof(heights));
            Origin = origin;
            Spacing = spacing;
            CountX = countX;
            CountZ = countZ;
            this.heights = heights;
        }

        public Vector2 Origin { get; }
        public float Spacing { get; }
        public int CountX { get; }
        public int CountZ { get; }

        public float this[int x, int z] => heights[z * CountX + x];

        /// <summary>Bilinear height at world X/Z, clamped to the grid edge outside it.</summary>
        public float SampleHeight(float worldX, float worldZ)
        {
            float gx = Mathf.Clamp((worldX - Origin.x) / Spacing, 0f, CountX - 1);
            float gz = Mathf.Clamp((worldZ - Origin.y) / Spacing, 0f, CountZ - 1);
            int x0 = Math.Min((int)gx, CountX - 2);
            int z0 = Math.Min((int)gz, CountZ - 2);
            float tx = gx - x0;
            float tz = gz - z0;
            float a = Mathf.Lerp(this[x0, z0], this[x0 + 1, z0], tx);
            float b = Mathf.Lerp(this[x0, z0 + 1], this[x0 + 1, z0 + 1], tx);
            return Mathf.Lerp(a, b, tz);
        }
    }
}
