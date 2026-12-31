using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The mantis's lying capsule as the ground sees it: a round end ahead of the feet and one behind. On a slope the
    /// uphill end touches first and holds the feet off the ground, so both ends count when asking if it stands.
    /// </summary>
    public readonly struct MantisFootprint
    {
        /// <summary>Slopes steeper than this count as this steep, so a near-vertical face never lifts the floor out of reach.</summary>
        private const float MinNormalY = 0.5f;

        public readonly float Radius;
        /// <summary>Height of the capsule's axis above the feet.</summary>
        public readonly float AxisHeight;
        /// <summary>Metres ahead of the feet to the centre of the front end.</summary>
        public readonly float Front;
        /// <summary>Metres ahead of the feet to the centre of the back end: negative, it is behind.</summary>
        public readonly float Back;

        public MantisFootprint(float radius, float axisHeight, float front, float back)
        {
            Radius = radius;
            AxisHeight = axisHeight;
            Front = front;
            Back = back;
        }

        /// <summary>The footprint of a capsule lying along its body's forward axis.</summary>
        public static MantisFootprint Of(CapsuleCollider capsule)
        {
            float half = Mathf.Max(0f, capsule.height * 0.5f - capsule.radius);
            return new MantisFootprint(capsule.radius, capsule.center.y, capsule.center.z + half, capsule.center.z - half);
        }

        /// <summary>How high above the ground straight below an end the feet are when that end rests on it.</summary>
        public float Clearance(float normalY) => Radius / Mathf.Max(normalY, MinNormalY) - AxisHeight;

        /// <summary>
        /// The same for a point between the ends, where the body is a straight tube: only the ground's tilt across the body
        /// (<paramref name="right"/> is its side) lifts it off what is straight below.
        /// </summary>
        public float MiddleClearance(Vector3 normal, Vector3 right)
        {
            float across = Vector3.Dot(normal, right);
            return Clearance(normal.y / Mathf.Sqrt(normal.y * normal.y + across * across));
        }
    }
}
