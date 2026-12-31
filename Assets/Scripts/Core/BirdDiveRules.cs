using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// How low a diving bird goes before it gives up. It follows prey resting on a log or a lily pad, whose pond lies below
    /// the banks, right down to it, but never into the ground or the water.
    /// </summary>
    public static class BirdDiveRules
    {
        /// <summary>The bird pulls up here from prey flying higher than this.</summary>
        public const float UsualFloor = 0.8f;
        /// <summary>A bird this close above its prey's own height has already had its chance.</summary>
        public const float AbovePrey = 0.2f;
        public const float AboveSurface = 0.1f;

        /// <summary>The height to break off at, over ground or water at <paramref name="surfaceY"/>.</summary>
        public static float Floor(float preyY, float surfaceY) =>
            Mathf.Max(Mathf.Min(UsualFloor, preyY + AbovePrey), surfaceY + AboveSurface);
    }
}
