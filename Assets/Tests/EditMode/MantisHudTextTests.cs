using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class MantisHudTextTests
    {
        [Test]
        public void TheEscapePromptOnlyNamesWhatTheVictimHas()
        {
            string moth = MantisHudText.EscapePrompt(true, true, true);
            StringAssert.Contains("Mash Space", moth);
            StringAssert.Contains("dash", moth);
            StringAssert.Contains("Dust Burst", moth);

            string spent = MantisHudText.EscapePrompt(true, false, false);
            StringAssert.Contains("Mash Space", spent);
            StringAssert.DoesNotContain("dash", spent);
            StringAssert.DoesNotContain("Dust", spent);
        }

        [Test]
        public void MashingIsOnlyOfferedForAHoldItCanBreak()
        {
            string dash = MantisHudText.EscapePrompt(false, true, false);
            StringAssert.StartsWith("Shift", dash);
            StringAssert.DoesNotContain("Mash", dash);
            StringAssert.StartsWith("Shift", MantisHudText.EscapePrompt(true, true, true), "The surest way out leads.");

            string none = MantisHudText.EscapePrompt(false, false, false);
            Assert.IsNotEmpty(none);
            StringAssert.DoesNotContain("Mash", none);

            MantisGrabTuning grab = MantisGrabTuning.Default;
            Assert.IsFalse(grab.CanMashOut(0.5f), "The default forelegs.");
            Assert.IsTrue(grab.CanMashOut(1f), "Raptorial forelegs.");
        }

        [Test]
        public void GrabStatusFollowsThePhase()
        {
            Assert.AreEqual("Grab ready", MantisHudText.GrabStatus(MantisGrabPhase.Ready, true));
            Assert.AreEqual("Striking", MantisHudText.GrabStatus(MantisGrabPhase.WindUp, true));
            Assert.AreEqual("Striking", MantisHudText.GrabStatus(MantisGrabPhase.Resolving, true));
            Assert.AreEqual("Holding", MantisHudText.GrabStatus(MantisGrabPhase.Holding, true));
            Assert.AreEqual("Recovering", MantisHudText.GrabStatus(MantisGrabPhase.Recovering, true));
            Assert.AreEqual("No grasping forelegs", MantisHudText.GrabStatus(MantisGrabPhase.Ready, false));
        }

        [Test]
        public void CamouflageStatusSaysWhenTheAmbushIsReady()
        {
            StringAssert.Contains("ambush ready", MantisHudText.CamouflageStatus(1f, true));
            Assert.AreEqual("Hiding...", MantisHudText.CamouflageStatus(0.4f, true));
            Assert.AreEqual("Hold still to hide", MantisHudText.CamouflageStatus(0.4f, false));
        }

        [Test]
        public void EveryMissAndReleaseHasALineOrIsDeliberatelySilent()
        {
            foreach (MantisGrabMiss miss in System.Enum.GetValues(typeof(MantisGrabMiss)))
            {
                string line = MantisHudText.MissLine(miss, "moth");
                bool silent = miss == MantisGrabMiss.None || miss == MantisGrabMiss.Absorbed || miss == MantisGrabMiss.TargetDead;
                Assert.AreEqual(silent, line.Length == 0, miss.ToString());
            }
            StringAssert.Contains("moth", MantisHudText.MissLine(MantisGrabMiss.Evading, "moth"));
            StringAssert.Contains("bug", MantisHudText.MissLine(MantisGrabMiss.TooLarge, null));

            Assert.AreEqual("You broke free!", MantisHudText.FreedLine(MantisGrabRelease.MashEscape));
            Assert.AreEqual("You broke free!", MantisHudText.FreedLine(MantisGrabRelease.DashEscape));
            Assert.AreEqual("", MantisHudText.FreedLine(MantisGrabRelease.VictimKilled));
            Assert.AreEqual("", MantisHudText.FreedLine(MantisGrabRelease.Cancelled));
            StringAssert.Contains("dragonfly", MantisHudText.LostGripLine(MantisGrabRelease.DashEscape, "dragonfly"));
            Assert.AreEqual("", MantisHudText.LostGripLine(MantisGrabRelease.Expired, "dragonfly"));
        }
    }
}
