using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// A leg of two pieces as it was modelled: where its hip, knee and foot are in the model's space. Turns a wanted foot
    /// position into the turn of both pieces, whose origins are their upper joints. The modelled pose comes back exactly.
    /// </summary>
    public readonly struct LegJoints
    {
        private readonly float upper;
        private readonly float lower;
        private readonly Quaternion unturnUpper;
        private readonly Quaternion unturnLower;

        public Vector3 Hip { get; }
        public Vector3 Knee { get; }
        public Vector3 Foot { get; }

        public LegJoints(Vector3 hip, Vector3 knee, Vector3 foot)
        {
            Hip = hip;
            Knee = knee;
            Foot = foot;
            upper = (knee - hip).magnitude;
            lower = (foot - knee).magnitude;
            Vector3 axis = (foot - hip).normalized;
            Vector3 hinge = Vector3.Cross(axis, Vector3.ProjectOnPlane(knee - hip, axis).normalized);
            unturnUpper = Quaternion.Inverse(Quaternion.LookRotation(knee - hip, hinge));
            unturnLower = Quaternion.Inverse(Quaternion.LookRotation(foot - knee, hinge));
        }

        /// <param name="hip">Where the hip is now.</param>
        /// <param name="bend">The way the knee should point.</param>
        public void Reach(Vector3 hip, Vector3 target, Vector3 bend, out Vector3 knee, out Quaternion upperTurn, out Quaternion lowerTurn)
        {
            TwoBoneIk.Solve(hip, target, upper, lower, bend, out knee, out Vector3 foot, out Vector3 hinge);
            upperTurn = Quaternion.LookRotation(knee - hip, hinge) * unturnUpper;
            lowerTurn = Quaternion.LookRotation(foot - knee, hinge) * unturnLower;
        }
    }
}
