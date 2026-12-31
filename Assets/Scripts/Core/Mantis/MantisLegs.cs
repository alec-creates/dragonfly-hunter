using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Where the mantis's four walking legs join its body, in the model's space. The leg meshes are modelled in place, so
    /// their pieces' own positions say nothing about the hip.
    /// </summary>
    public static class MantisLegs
    {
        public const string MiddlePrefix = "LegMid";
        public const string HindPrefix = "LegHind";

        /// <param name="row">1 middle, 2 hind, as in <see cref="GaitCycle"/>.</param>
        public static Vector3 Hip(int row, bool left) => new Vector3(left ? -0.07f : 0.07f, -0.07f, row == 1 ? -0.06f : -0.28f);
    }
}
