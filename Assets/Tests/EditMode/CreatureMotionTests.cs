using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    /// <summary>The maths that drives code-made animation: how a body leans, how its wings work and how its legs step.</summary>
    public class CreatureMotionTests
    {
        [Test]
        public void ATripodStepsWhileTheOtherHoldsTheBodyUp()
        {
            var gait = new GaitCycle();
            for (int step = 0; step < 40; step++)
            {
                gait.Advance(0.025f, 1f);
                Assert.AreEqual(gait.LegPhase(0, true), gait.LegPhase(1, false), 1e-5f, "Front left steps with middle right.");
                Assert.AreEqual(gait.LegPhase(0, true), gait.LegPhase(2, true), 1e-5f, "Front left steps with hind left.");
                Assert.IsTrue(GaitCycle.IsPlanted(gait.LegPhase(1, true)) || GaitCycle.IsPlanted(gait.LegPhase(1, false)),
                    "One tripod is always down.");
            }
        }

        [Test]
        public void TheBodyBanksIntoATurnAndNeverPastItsLimit()
        {
            Assert.AreEqual(0f, BodyLean.Bank(0f, 40f), 1e-5f);
            Assert.Less(BodyLean.Bank(90f, 40f), 0f, "A right turn drops the right wing.");
            Assert.Greater(BodyLean.Bank(-90f, 40f), 0f);
            Assert.AreEqual(-40f, BodyLean.Bank(5000f, 40f), 1e-4f);
        }

        [Test]
        public void WingsBeatFasterWithSpeedAndHarderInAClimbThanADive()
        {
            Assert.Greater(WingBeat.FrequencyScale(15f, 0f), WingBeat.FrequencyScale(2f, 0f));
            Assert.Greater(WingBeat.AmplitudeScale(6f, 4f), WingBeat.AmplitudeScale(6f, -4f));
            Assert.AreEqual(WingBeat.MaxFrequencyScale, WingBeat.FrequencyScale(Mathf.Infinity, 0f), 1e-4f);
        }
    }
}
