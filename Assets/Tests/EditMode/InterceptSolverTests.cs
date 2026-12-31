using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class InterceptSolverTests
    {
        [Test]
        public void AStationaryTargetIsMetWhereItSits()
        {
            var target = new Vector3(10f, 0f, 0f);
            InterceptSolution solution = InterceptSolver.Solve(Vector3.zero, 5f, target, Vector3.zero);
            Assert.IsTrue(solution.Exists);
            Assert.AreEqual(2f, solution.Time, 1e-4f);
            Assert.AreEqual(0f, Vector3.Distance(target, solution.Point), 1e-4f);
        }

        [Test, Category("Smoke")]
        public void ACrossingTargetIsMetAheadOfIt()
        {
            var target = new Vector3(10f, 0f, 0f);
            var velocity = new Vector3(0f, 0f, 3f);
            InterceptSolution solution = InterceptSolver.Solve(Vector3.zero, 5f, target, velocity);
            Assert.IsTrue(solution.Exists);
            Assert.AreEqual(5f * solution.Time, solution.Point.magnitude, 1e-3f);
            Assert.AreEqual(0f, Vector3.Distance(target + velocity * solution.Time, solution.Point), 1e-4f);
        }

        [Test, Category("Smoke")]
        public void AFasterFleeingTargetCannotBeMet()
        {
            var target = new Vector3(10f, 0f, 0f);
            InterceptSolution solution = InterceptSolver.Solve(Vector3.zero, 5f, target, new Vector3(20f, 0f, 0f));
            Assert.IsFalse(solution.Exists);
            Assert.AreEqual(0f, solution.Time);
            Assert.AreEqual(target, solution.Point);
        }

        [Test]
        public void AnEqualSpeedTargetIsMetOnlyWhenApproaching()
        {
            var target = new Vector3(10f, 0f, 0f);
            InterceptSolution approaching = InterceptSolver.Solve(Vector3.zero, 5f, target, new Vector3(-5f, 0f, 0f));
            Assert.IsTrue(approaching.Exists);
            Assert.AreEqual(1f, approaching.Time, 1e-4f);
            Assert.AreEqual(5f, approaching.Point.x, 1e-4f);

            InterceptSolution fleeing = InterceptSolver.Solve(Vector3.zero, 5f, target, new Vector3(5f, 0f, 0f));
            Assert.IsFalse(fleeing.Exists);
            Assert.AreEqual(target, fleeing.Point);
        }

        [Test]
        public void ATargetAlreadyHereTakesNoTime()
        {
            InterceptSolution solution = InterceptSolver.Solve(Vector3.one, 5f, Vector3.one, Vector3.right);
            Assert.IsTrue(solution.Exists);
            Assert.AreEqual(0f, solution.Time);
        }

        [Test]
        public void TheAimDecidesAndDistanceBreaksTies()
        {
            float aimedFar = InterceptSolver.FocusScore(5f, 20f, 40f, 25f);
            float offAimNear = InterceptSolver.FocusScore(10f, 2f, 40f, 25f);
            Assert.Less(aimedFar, offAimNear);
            Assert.Less(InterceptSolver.FocusScore(5f, 3f, 40f, 25f), aimedFar);
        }

        [Test]
        public void OutsideTheConeOrRangeNeverScores()
        {
            Assert.IsTrue(float.IsPositiveInfinity(InterceptSolver.FocusScore(41f, 5f, 40f, 25f)));
            Assert.IsTrue(float.IsPositiveInfinity(InterceptSolver.FocusScore(5f, 26f, 40f, 25f)));
        }
    }
}
