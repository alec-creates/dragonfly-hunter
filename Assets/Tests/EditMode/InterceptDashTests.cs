using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    /// <summary>The strike as the game flies it: solved once at release, then stepped blind along that line.</summary>
    public class InterceptDashTests
    {
        private const float Speed = 34f;
        private const float Settle = 2f;
        private const float Step = 0.02f;
        private const float BasketRadius = 0.9f;
        // The basket's radius plus a fly's own.
        private const float CatchReach = BasketRadius + 0.3f;
        private const float BasketOffset = 0.7f;

        [Test, Category("Smoke")]
        public void ThePointIsReachedExactlyWhenTheSolverSaidSo()
        {
            var dash = new InterceptDash(17f, Speed, Settle);
            float flown = 0f;
            for (int i = 0; i < 25; i++) flown += dash.Step(Step); // 17 m at 34 m/s is 0.5 s
            Assert.AreEqual(17f, flown, 0.01f);
            Assert.IsTrue(dash.IsActive, "it still sweeps through the point");
        }

        [Test]
        public void ItLeapsOffFastAndHasBrakedByTheEnd()
        {
            var dash = new InterceptDash(17f, Speed, Settle);
            float first = dash.Step(Step) / Step;
            float second = dash.Step(Step) / Step;
            Assert.Greater(first, Speed * 1.25f);
            Assert.Less(second, first);
            float last = 0f;
            for (int i = 0; i < 100 && dash.IsActive; i++) last = dash.Step(Step) / Step;
            Assert.IsFalse(dash.IsActive);
            Assert.Less(last, Speed * 0.5f);
            Assert.GreaterOrEqual(last, Speed * InterceptDash.EndSpeed - 0.01f);
            Assert.AreEqual(0f, dash.Step(Step), "a spent dash moves nothing");
        }

        [TestCase(0.013f)]
        [TestCase(0.02f)]
        [TestCase(0.05f)]
        public void TheLengthDoesNotDependOnTheStep(float step)
        {
            var dash = new InterceptDash(17f, Speed, Settle);
            float flown = 0f;
            for (int i = 0; i < 200 && dash.IsActive; i++) flown += dash.Step(step);
            // Only the finishing step's coast, at the end speed, can add to the line.
            Assert.GreaterOrEqual(flown, 19f - 0.01f);
            Assert.LessOrEqual(flown, 19f + step * Speed * InterceptDash.EndSpeed + 0.01f);
        }

        [Test]
        public void NoDashAndBadStepsMoveNothing()
        {
            InterceptDash none = default;
            Assert.IsFalse(none.IsActive);
            Assert.AreEqual(0f, none.Step(Step));
            var dash = new InterceptDash(5f, Speed, Settle);
            Assert.AreEqual(0f, dash.Step(0f));
            Assert.AreEqual(0f, dash.Step(float.NaN));
        }

        [Test]
        public void PreyAtArmsLengthIsStillSweptThrough()
        {
            var dash = new InterceptDash(0f, Speed, Settle);
            float flown = 0f;
            for (int i = 0; i < 50 && dash.IsActive; i++) flown += dash.Step(Step);
            Assert.GreaterOrEqual(flown, Settle - 0.01f);
        }

        [Test]
        public void StationaryPreyIsCaught() =>
            Assert.Less(ClosestPass(new Vector3(0f, 2f, 20f), Vector3.zero, Vector3.zero, 0f), 0.2f);

        [TestCase(0f, 15f, 5.5f)]
        [TestCase(10f, 18f, 5.5f)]
        [TestCase(0f, 24f, -5.5f)]
        [TestCase(0f, 3f, 5.5f)]
        [TestCase(0f, 15f, 13f)]
        public void PreyThatHoldsItsLineIsCaughtWithRoomToSpare(float x, float z, float across)
        {
            var velocity = new Vector3(across, 0f, 0f);
            Assert.Less(ClosestPass(new Vector3(x, 0f, z), velocity, velocity, 0f), 0.2f);
        }

        [Test, Category("Smoke")]
        public void PreyThatTurnsRightAfterReleaseGetsAway()
        {
            // The dash flies 0.45 s; turning back 0.4 s before the meeting leaves it 4 m off.
            var velocity = new Vector3(5.5f, 0f, 0f);
            Assert.Greater(ClosestPass(new Vector3(0f, 0f, 15f), velocity, -velocity, 0.4f), CatchReach * 2f);
        }

        [Test, Category("Smoke")]
        public void PreyThatTurnsTooLateIsStillCaught()
        {
            var velocity = new Vector3(5.5f, 0f, 0f);
            Assert.Less(ClosestPass(new Vector3(0f, 0f, 15f), velocity, -velocity, 0.08f), CatchReach);
        }

        [Test]
        public void AShorterStrikeForgivesTheSameTurn()
        {
            var velocity = new Vector3(5.5f, 0f, 0f);
            var up = new Vector3(0f, 5.5f, 0f);
            // Both turn just after release.
            Assert.Greater(ClosestPass(new Vector3(0f, 0f, 22f), velocity, up, 0.6f), CatchReach);
            Assert.Less(ClosestPass(new Vector3(0f, 0f, 6f), velocity, up, 0.15f), CatchReach);
        }

        /// <summary>
        /// Flies a strike from the origin at prey that changes velocity <paramref name="turnBeforeMeeting"/> seconds before
        /// the predicted meeting, and returns how near the swept basket came to it.
        /// </summary>
        private static float ClosestPass(Vector3 prey, Vector3 velocity, Vector3 turned, float turnBeforeMeeting)
        {
            InterceptSolution solution = InterceptSolver.Solve(Vector3.zero, Speed, prey, velocity);
            Assert.IsTrue(solution.Exists);
            Vector3 line = solution.Point.normalized;
            var dash = new InterceptDash(solution.Point.magnitude, Speed, Settle);
            float turnAt = solution.Time - turnBeforeMeeting;
            float time = 0f;
            float closest = float.PositiveInfinity;
            Vector3 body = Vector3.zero;
            for (int i = 0; i < 200 && dash.IsActive; i++)
            {
                Vector3 previous = body;
                body += line * dash.Step(Step);
                float straight = Mathf.Clamp(turnAt - time, 0f, Step);
                prey += velocity * straight + turned * (Step - straight);
                time += Step;
                Vector3 basket = body + line * BasketOffset;
                closest = Mathf.Min(closest, DistanceToSegment(prey, CatchSweep.From(previous, body, basket, BasketRadius), basket));
            }
            return closest;
        }

        private static float DistanceToSegment(Vector3 point, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            // In slow flight the sweep is the basket itself, with no length to divide by.
            float along = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector3.Dot(point - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector3.Distance(point, a + ab * along);
        }
    }
}
