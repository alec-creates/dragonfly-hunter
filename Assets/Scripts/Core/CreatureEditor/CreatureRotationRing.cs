using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>The three rotation rings drawn round a selected part, one per local axis.</summary>
    public enum CreatureRotationAxis
    {
        /// <summary>Round the part's local X (red ring).</summary>
        Pitch = 0,
        /// <summary>Round the part's local Y, its surface normal (green ring).</summary>
        Yaw = 1,
        /// <summary>Round the part's local Z, toward the head (blue ring).</summary>
        Roll = 2,
    }

    /// <summary>
    /// The maths behind the creature editor's rotation rings: turning a mouse drag on a ring into an angle round that
    /// ring's axis, and applying that angle to a part's local Euler rotation, including through the reflected copy of a
    /// mirrored pair. Pure functions, so the editor scene only feeds it rays and screen points.
    /// </summary>
    public static class CreatureRotationRing
    {
        /// <summary>Below this |cos| between the view ray and a ring's axis the ring is seen edge-on and the screen fallback is used.</summary>
        public const float EdgeOnCos = 0.2f;

        /// <summary>The unit local axis a ring turns round.</summary>
        public static Vector3 LocalAxis(CreatureRotationAxis axis)
        {
            switch (axis)
            {
                case CreatureRotationAxis.Pitch: return Vector3.right;
                case CreatureRotationAxis.Yaw: return Vector3.up;
                default: return Vector3.forward;
            }
        }

        /// <summary>
        /// The signed angle (degrees, right-handed round <paramref name="axis"/> as Unity measures it) from
        /// <paramref name="from"/> to <paramref name="to"/>, both projected onto the ring's plane through
        /// <paramref name="center"/>. 0 when either point sits on the axis.
        /// </summary>
        public static float PlaneDragAngle(Vector3 center, Vector3 axis, Vector3 from, Vector3 to)
        {
            if (axis.sqrMagnitude < 1e-12f) return 0f;
            Vector3 n = axis.normalized;
            Vector3 a = Vector3.ProjectOnPlane(from - center, n);
            Vector3 b = Vector3.ProjectOnPlane(to - center, n);
            if (a.sqrMagnitude < 1e-12f || b.sqrMagnitude < 1e-12f) return 0f;
            return Vector3.SignedAngle(a, b, n);
        }

        /// <summary>
        /// Fallback for a ring seen edge-on: the angle from dragging the mouse by <paramref name="mouseDelta"/> pixels
        /// along the ring's on-screen tangent <paramref name="screenTangent"/> (pixels per radian of turn, i.e. the
        /// projected tangent scaled by the ring's on-screen radius). 0 when the tangent has no length on screen.
        /// </summary>
        public static float ScreenDragAngle(Vector2 screenTangent, Vector2 mouseDelta)
        {
            float lengthSq = screenTangent.sqrMagnitude;
            if (lengthSq < 1e-6f) return 0f;
            return Vector2.Dot(mouseDelta, screenTangent) / lengthSq * Mathf.Rad2Deg;
        }

        /// <summary>
        /// A part's new local Euler after turning it <paramref name="degrees"/> round its own <paramref name="axis"/>
        /// (Euler(e) * AngleAxis), each component in (-180, 180].
        /// </summary>
        public static Vector3 Rotate(Vector3 localEuler, CreatureRotationAxis axis, float degrees)
        {
            Quaternion turned = Quaternion.Euler(localEuler) * Quaternion.AngleAxis(degrees, LocalAxis(axis));
            return Wrap(turned.eulerAngles);
        }

        /// <summary>
        /// The same turn made on the reflected copy of a mirrored pair, written back as the original's Euler: the copy's
        /// Euler is (x, -y, -z) of the original, and the reflection is its own inverse.
        /// </summary>
        public static Vector3 RotateThroughMirror(Vector3 originalEuler, CreatureRotationAxis axis, float degrees)
        {
            Vector3 copy = Mirror(originalEuler);
            return Mirror(Rotate(copy, axis, degrees));
        }

        /// <summary>The Euler of a part's reflection across the body's left/right plane.</summary>
        public static Vector3 Mirror(Vector3 e) => new Vector3(Mathf.DeltaAngle(0f, e.x), Mathf.DeltaAngle(0f, -e.y), Mathf.DeltaAngle(0f, -e.z));

        private static Vector3 Wrap(Vector3 e) => new Vector3(Mathf.DeltaAngle(0f, e.x), Mathf.DeltaAngle(0f, e.y), Mathf.DeltaAngle(0f, e.z));
    }
}
