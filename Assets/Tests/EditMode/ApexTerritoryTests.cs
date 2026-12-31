using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class ApexTerritoryTests
    {
        private const float Step = 0.5f;

        private static void Hold(ApexTerritory territory, float seconds, GrowthStage stage = GrowthStage.ApexElder,
                                 bool inside = true, bool rival = false)
        {
            for (float t = 0f; t < seconds; t += Step) territory.Tick(Step, stage, inside, rival);
        }

        private static ApexTerritory Crowned()
        {
            var territory = new ApexTerritory();
            Hold(territory, ApexTerritory.ClaimSeconds);
            Assert.IsTrue(territory.IsCrowned);
            return territory;
        }

        [Test, Category("Smoke")]
        public void Claim_NeedsTheFullTimeInside()
        {
            var territory = new ApexTerritory();
            Hold(territory, ApexTerritory.ClaimSeconds - Step);
            Assert.IsFalse(territory.IsCrowned);
            Assert.Greater(territory.Claim, 0.5f);
            Hold(territory, Step);
            Assert.IsTrue(territory.IsCrowned);
        }

        [TestCase(GrowthStage.Nymph)]
        [TestCase(GrowthStage.YoungAdult)]
        [TestCase(GrowthStage.Prime)]
        public void Claim_NeedsAnApexElder(GrowthStage stage)
        {
            var territory = new ApexTerritory();
            Hold(territory, ApexTerritory.ClaimSeconds * 3f, stage);
            Assert.IsFalse(territory.IsCrowned);
            Assert.AreEqual(0f, territory.Claim);
        }

        [Test]
        public void Leaving_EndsTheClaimAtOnce_AndTheHoldAfterOneHunt()
        {
            var claiming = new ApexTerritory();
            Hold(claiming, ApexTerritory.ClaimSeconds - Step);
            Hold(claiming, Step, inside: false);
            Hold(claiming, ApexTerritory.ClaimSeconds - Step);
            Assert.IsFalse(claiming.IsCrowned, "the claim starts from nothing");

            ApexTerritory crowned = Crowned();
            Hold(crowned, 10f);
            Hold(crowned, ApexTerritory.AwaySeconds, inside: false);
            Assert.IsTrue(crowned.IsCrowned);
            Assert.IsTrue(crowned.IsAway);
            Assert.AreEqual(0f, crowned.AwayLeft, 0.01f);
            Hold(crowned, Step, inside: false);
            Assert.IsFalse(crowned.IsCrowned);
            Assert.IsFalse(crowned.IsAway);
            Assert.AreEqual(0f, crowned.DefenseSeconds);
        }

        [Test]
        public void AHuntOutside_PausesTheDefense_AndComingBackAllowsAnother()
        {
            ApexTerritory territory = Crowned();
            Hold(territory, 20f);
            for (int trip = 0; trip < 3; trip++)
            {
                Hold(territory, ApexTerritory.AwaySeconds - Step, inside: false);
                Assert.AreEqual(20f + trip * Step, territory.DefenseSeconds, 0.01f, "time outside is not defense");
                Hold(territory, Step);
                Assert.IsFalse(territory.IsAway);
                Assert.AreEqual(ApexTerritory.AwaySeconds, territory.AwayLeft, 0.01f);
            }
            Assert.IsTrue(territory.IsCrowned);
        }

        [Test]
        public void ARival_TakesTheCrownFromOneWhoIsAwayToo()
        {
            ApexTerritory territory = Crowned();
            Hold(territory, Step, inside: false);
            Hold(territory, Step, inside: false, rival: true);
            Assert.IsFalse(territory.IsCrowned);
        }

        [Test]
        public void Defense_CountsOneHoldToTheGoal()
        {
            ApexTerritory territory = Crowned();
            Hold(territory, ApexTerritory.DefenseGoalSeconds - Step);
            Assert.AreEqual(ApexTerritory.DefenseGoalSeconds - Step, territory.DefenseSeconds, 0.01f);
            Assert.IsFalse(territory.IsDefended);
            Hold(territory, Step);
            Assert.IsTrue(territory.IsDefended);

            Hold(territory, Step, inside: false);
            Assert.IsTrue(territory.IsDefended, "what was defended stays on the life's record");
        }

        [Test, Category("Smoke")]
        public void OnlyOneCrown_AtATime()
        {
            // Two machines, each judging its own player, as online.
            var first = Crowned();
            var second = new ApexTerritory();
            for (float t = 0f; t < 30f; t += Step)
            {
                bool secondWasCrowned = second.IsCrowned;
                second.Tick(Step, GrowthStage.ApexElder, true, first.IsCrowned && ApexTerritory.Yields(second.IsCrowned, 2, 1));
                first.Tick(Step, GrowthStage.ApexElder, true, secondWasCrowned && ApexTerritory.Yields(first.IsCrowned, 1, 2));
            }
            Assert.IsTrue(first.IsCrowned);
            Assert.IsFalse(second.IsCrowned);

            first.Release();
            Hold(second, ApexTerritory.ClaimSeconds);
            Assert.IsTrue(second.IsCrowned, "the crown is free once its holder leaves or dies");
        }

        [Test]
        public void TwoCrownedInTheSameMoment_ExactlyOneYields()
        {
            Assert.IsTrue(ApexTerritory.Yields(true, 5, 3));
            Assert.IsFalse(ApexTerritory.Yields(true, 3, 5));
            Assert.IsTrue(ApexTerritory.Yields(false, 3, 5), "an uncrowned player always gives way");
        }

        [Test, Category("Smoke")]
        public void NewLife_ForgetsTheTerritory_AndTheRecapKeepsIt()
        {
            var life = new LifeProgress();
            Hold(life.Territory, ApexTerritory.ClaimSeconds + ApexTerritory.DefenseGoalSeconds);
            var recap = new LifeRecap();
            life.WriteTo(recap, SpeciesId.Dragonfly);
            Assert.IsTrue(recap.TerritoryHeld);

            life.Reset();
            Assert.IsFalse(life.Territory.IsCrowned);
            Assert.IsFalse(life.Territory.IsDefended);
            Assert.AreEqual(0f, life.Territory.Claim);
        }

        [Test]
        public void EveryMarsh_HasAHotspotInTheCircle_WhoseStockArrivesUnseen()
        {
            // The MarshRun scene's fly spawners keep new flies 8 m from a player, and its NPC spawner 12 m.
            const float NpcGap = 12f;
            var spots = new List<Vector2>();
            for (int seed = 1; seed <= 200; seed++)
            {
                MarshLayout layout = MarshGenerator.Generate(seed, new MarshGenTuning());
                MarshHotspots.Collect(layout, spots);
                Assert.IsTrue(spots.Exists(s => ApexTerritory.Contains(layout.PlayableBounds, new Vector3(s.x, 0f, s.y))
                    && MarshHotspots.LivesInTerritory(s, ApexTerritory.CenterOf(layout.PlayableBounds))), "seed " + seed);
            }

            // A player standing in the middle must not block it.
            int unseen = 0;
            for (int i = 0; i < 100; i++)
            {
                Vector2 p = MarshHotspots.ArrivalPoint(Vector2.zero, (i + 0.5f) / 100f, i * 0.618f % 1f);
                if (SpawnSight.IsHidden(new Vector3(p.x, 0f, p.y), Vector3.zero, Vector3.forward, NpcGap)) unseen++;
            }
            Assert.Greater(unseen, 15);
        }

        [Test]
        public void Circle_SitsInTheMiddleOfThePlayableMarsh_AtAnyHeight()
        {
            var playable = new Rect(-40f, -50f, 80f, 100f);
            float radius = ApexTerritory.RadiusOf(playable);
            Assert.AreEqual(80f * ApexTerritory.RadiusShare, radius, 0.001f);
            Assert.IsTrue(ApexTerritory.Contains(playable, new Vector3(radius - 0.1f, 20f, 0f)));
            Assert.IsFalse(ApexTerritory.Contains(playable, new Vector3(radius + 0.1f, 0f, 0f)));
        }
    }
}
