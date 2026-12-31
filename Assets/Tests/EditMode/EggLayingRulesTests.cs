using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class EggLayingRulesTests
    {
        [Test]
        public void OnlyAFedApexElderLaysEggs()
        {
            Assert.IsFalse(EggLayingRules.CanLay(GrowthStage.YoungAdult, false, 50, 3));
            Assert.IsFalse(EggLayingRules.CanLay(GrowthStage.Prime, false, 50, 3));
            Assert.IsFalse(EggLayingRules.CanLay(GrowthStage.ApexElder, false, 2, 3), "Still hungry.");
            Assert.IsTrue(EggLayingRules.CanLay(GrowthStage.ApexElder, false, 3, 3));
        }

        [Test]
        public void QuickTestLetsAnyAdultLayEggs()
        {
            Assert.IsFalse(EggLayingRules.CanLay(GrowthStage.Nymph, true, 1, 1));
            Assert.IsTrue(EggLayingRules.CanLay(GrowthStage.YoungAdult, true, 1, 1));
        }

        [Test]
        public void OnlyACrownedApexElderMantisLaysAnEggCase()
        {
            Assert.IsFalse(EggLayingRules.CanLayOotheca(GrowthStage.Prime, false, true));
            Assert.IsFalse(EggLayingRules.CanLayOotheca(GrowthStage.ApexElder, false, false), "The territory is not held.");
            Assert.IsTrue(EggLayingRules.CanLayOotheca(GrowthStage.ApexElder, false, true));
            Assert.IsFalse(EggLayingRules.CanLayOotheca(GrowthStage.Nymph, true, true), "Quick Test still needs an adult.");
            Assert.IsTrue(EggLayingRules.CanLayOotheca(GrowthStage.YoungAdult, true, false));
        }

        [Test]
        public void AnEggCaseNeedsOneUnbrokenHoldOnTheReed()
        {
            const float Half = OothecaHold.LaySeconds * 0.5f;
            var hold = new OothecaHold();
            Assert.IsFalse(hold.Tick(Half, true, true, false));
            Assert.IsFalse(hold.Tick(Half, false, true, false), "Stepped away or lost the crown.");
            Assert.AreEqual(0f, hold.Progress);
            Assert.IsFalse(hold.Tick(Half * 4f, true, true, false), "The key has to come up first.");

            hold.Tick(Half, true, false, false);
            Assert.IsFalse(hold.Tick(Half, true, true, false));
            Assert.IsFalse(hold.Tick(Half * 2f, true, true, true), "Hit.");
            Assert.AreEqual(0f, hold.Progress);

            hold.Tick(Half, true, false, false);
            Assert.IsFalse(hold.Tick(Half, true, true, false));
            Assert.IsTrue(hold.Tick(Half, true, true, false));
            Assert.IsFalse(hold.Tick(Half * 4f, true, true, false), "Laid once.");
        }

        [Test]
        public void EveryMarshHasAReedInsideTheTerritory()
        {
            for (int seed = 1; seed <= 200; seed++)
            {
                MarshLayout layout = MarshGenerator.Generate(seed, new MarshGenTuning());
                Vector2 reed = OothecaReedSpot.Find(layout);
                Assert.AreEqual(reed, OothecaReedSpot.Find(MarshGenerator.Generate(seed, new MarshGenTuning())), "seed " + seed);
                Assert.IsTrue(ApexTerritory.Contains(layout.PlayableBounds, new Vector3(reed.x, 0f, reed.y)), "seed " + seed);
                Assert.IsFalse(MarshHotspots.InsideObstacle(layout, reed), "seed " + seed);
            }
        }
    }
}
