using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Bends a limb of two stiff bones so its end meets a target. The bones never stretch: a target too far or too near is
    /// only pointed at. Every input gives a usable pose, since a bug can land its foot anywhere.
    /// </summary>
    public static class TwoBoneIk
    {
        private const float Tiny = 1e-4f;

        /// <param name="bend">The way the joint should poke out. Only its part across the line to the target counts.</param>
        /// <param name="hinge">The axis the limb folds about, square to both bones.</param>
        public static void Solve(Vector3 root, Vector3 target, float upper, float lower, Vector3 bend,
            out Vector3 joint, out Vector3 end, out Vector3 hinge)
        {
            Vector3 toTarget = target - root;
            float distance = toTarget.magnitude;
            Vector3 axis;
            if (distance > Tiny && distance < float.MaxValue) axis = toTarget / distance;
            else
            {
                // On top of the root, or not a place at all: no direction to go by.
                axis = Vector3.down;
                distance = 0f;
            }

            Vector3 side = Vector3.ProjectOnPlane(bend, axis);
            if (!(side.sqrMagnitude > Tiny * Tiny))
                side = Vector3.ProjectOnPlane(Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right, axis);
            side.Normalize();

            float reach = Mathf.Max(Tiny, Mathf.Clamp(distance, Mathf.Abs(upper - lower), upper + lower));
            float along = Mathf.Clamp((upper * upper - lower * lower + reach * reach) / (2f * reach), -upper, upper);
            joint = root + axis * along + side * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
            end = root + axis * reach;
            hinge = Vector3.Cross(axis, side);
        }
    }
}
