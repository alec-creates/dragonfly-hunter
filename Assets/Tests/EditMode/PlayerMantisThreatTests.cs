using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    /// <summary>NPC brains read a player's mantis in the marsh as the predator it is, through the same food web and sight rules as an NPC mantis.</summary>
    public class PlayerMantisThreatTests
    {
        private static NpcAiContact PlayerMantis(float x, float visibility = 1f) =>
            new NpcAiContact(7, 3, NpcFoodWeb.KindOf(SpeciesId.PrayingMantis), new NpcPlanePoint(x, 0f), true, true, visibility, 0f, NpcAiCombat.Unknown);

        [TestCase(NpcBugKind.Dragonfly)]
        [TestCase(NpcBugKind.Moth)]
        public void SmallerNpcsFleeAPlayerMantis(NpcBugKind kind)
        {
            NpcAiDecision decision = NpcAiFixtures.Tick(NpcAiFixtures.Brain(NpcAiFixtures.Tuning(kind)), NpcAiFixtures.Self(kind), 0.1f, PlayerMantis(4f));
            Assert.AreEqual(NpcAiState.Flee, decision.State);
        }

        [Test]
        public void APlayerMantisIsAMantisToTheFoodWeb()
        {
            Assert.AreEqual(NpcBugKind.PrayingMantis, NpcFoodWeb.KindOf(SpeciesId.PrayingMantis));
            Assert.IsTrue(NpcFoodWeb.IsThreat(NpcBugKind.Dragonfly, NpcBugKind.PrayingMantis));
            Assert.IsTrue(NpcFoodWeb.IsThreat(NpcBugKind.Moth, NpcBugKind.PrayingMantis));
            Assert.IsFalse(NpcFoodWeb.IsThreat(NpcBugKind.PrayingMantis, NpcBugKind.PrayingMantis));
        }

        [Test]
        public void AFrozenPlayerMantisIsNoticedLater()
        {
            // Its camouflage (stillness through the shared tracker) is what the driver reports as visibility.
            var camouflage = new MantisCamouflage(MantisCamouflageTuning.Default, null);
            for (int i = 0; i < 40; i++) camouflage.Tick(0.1f, 0f, false, false);
            Assert.IsTrue(camouflage.IsFullyCamouflaged);
            float hidden = BugVisibility.Combine(1f, camouflage.SightFactors);

            NpcAiDecision seen = NpcAiFixtures.Tick(NpcAiFixtures.Brain(NpcAiFixtures.Tuning()), NpcAiFixtures.Self(), 0.1f, PlayerMantis(4f));
            NpcAiDecision frozen = NpcAiFixtures.Tick(NpcAiFixtures.Brain(NpcAiFixtures.Tuning()), NpcAiFixtures.Self(), 0.1f, PlayerMantis(4f, hidden));
            Assert.AreEqual(NpcAiState.Flee, seen.State);
            Assert.AreNotEqual(NpcAiState.Flee, frozen.State);
        }
    }
}
