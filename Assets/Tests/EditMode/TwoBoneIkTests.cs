using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class TwoBoneIkTests
    {
        private const float Upper = 0.2f;
        private const float Lower = 0.4f;
        private static readonly Vector3 Root = new Vector3(0.1f, 0.5f, -0.2f);

        [TestCase(0.2f, -0.3f, 0.1f, true)]
        [TestCase(-0.3f, 0.1f, 0.3f, true)]
        [TestCase(0f, 0.35f, 0f, true)] // straight along the way the knee should bend
        [TestCase(0f, -5f, 1f, false)] // too far
        [TestCase(0.05f, 0f, 0f, false)] // nearer than the bones can fold
        [TestCase(0f, 0f, 0f, false)]
        [TestCase(float.NaN, 0f, 0f, false)]
        [TestCase(float.PositiveInfinity, 0f, 0f, false)]
        public void BonesKeepTheirLengthAndTheFootReachesWhatItCan(float x, float y, float z, bool inReach)
        {
            Vector3 target = Root + new Vector3(x, y, z);
            TwoBoneIk.Solve(Root, target, Upper, Lower, Vector3.up, out Vector3 knee, out Vector3 foot, out Vector3 hinge);
            Assert.AreEqual(Upper, (knee - Root).magnitude, 1e-4f, "upper bone");
            Assert.AreEqual(Lower, (foot - knee).magnitude, 1e-4f, "lower bone");
            Assert.AreEqual(1f, hinge.magnitude, 1e-3f, "a usable hinge");
            if (inReach) Assert.Less((foot - target).magnitude, 1e-4f, "on the target");
        }

        [Test]
        public void ALegAskedForItsModelledFootStandsAsModelled()
        {
            foreach (CreatureKind kind in new[] { CreatureKind.Dragonfly, CreatureKind.Mantis })
                for (int i = 0; i < CreatureJoints.LegCount; i++)
                {
                    LegJoints leg = CreatureJoints.Leg(kind, i);
                    leg.Reach(leg.Hip, leg.Foot, leg.Knee - leg.Hip, out Vector3 knee, out Quaternion upper, out Quaternion lower);
                    Assert.Less((knee - leg.Knee).magnitude, 1e-4f, $"{kind} {i} knee");
                    Assert.Less(Quaternion.Angle(upper, Quaternion.identity), 0.1f, $"{kind} {i} upper");
                    Assert.Less(Quaternion.Angle(lower, Quaternion.identity), 0.1f, $"{kind} {i} lower");
                }
        }
    }
}
