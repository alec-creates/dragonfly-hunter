using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class FeelPassLarvaMoltTests
    {
        private const float SceneGrowthToMolt = 100f;

        private bool quirksShipped;

        [SetUp]
        public void TurnQuirksOn()
        {
            quirksShipped = HatchQuirk.Enabled;
            HatchQuirk.Enabled = true;
        }

        [TearDown]
        public void RestoreQuirks() => HatchQuirk.Enabled = quirksShipped;

        // ---------- Juvenile pacing ----------

        [TestCase(SpeciesId.Dragonfly)]
        [TestCase(SpeciesId.Moth)]
        [TestCase(SpeciesId.PrayingMantis)]
        public void AnActiveJuvenileMoltsInThirtyFiveToFortyFiveSeconds(SpeciesId species)
        {
            Assert.AreEqual(35f, JuvenilePacing.TargetMinSeconds);
            Assert.AreEqual(45f, JuvenilePacing.TargetMaxSeconds);
            float seconds = JuvenilePacing.SecondsToMolt(species);
            Assert.That(seconds, Is.InRange(35f, 45f), species.ToString());
        }

        [TestCase(SpeciesId.Dragonfly)]
        [TestCase(SpeciesId.Moth)]
        [TestCase(SpeciesId.PrayingMantis)]
        public void EatingAtTheCatalogPaceFillsTheBarInsideTheWindow(SpeciesId species)
        {
            JuvenileDefinition row = JuvenileCatalog.Get(species);
            float perFood = JuvenilePacing.GrowthPerFood(species, SceneGrowthToMolt);
            float growth = 0f;
            float clock = 0f;
            while (growth < SceneGrowthToMolt - 0.001f && clock < 600f)
            {
                clock += row.SecondsPerFood;
                growth += JuvenilePacing.GrowthForCatch(perFood, JuvenilePacing.StandardFoodGrowth);
            }
            Assert.That(clock, Is.InRange(35f, 45f), species + " molts after " + clock + " s");
            Assert.AreEqual(row.FoodToMolt, JuvenilePacing.FoodEaten(growth, SceneGrowthToMolt, perFood));
        }

        [Test]
        public void TheFrenzyIsMuchShorterThanTheOldHundredSecondGrind()
        {
            foreach (JuvenileDefinition juvenile in JuvenileCatalog.All)
            {
                Assert.LessOrEqual(JuvenilePacing.SecondsToMolt(juvenile.Species), 45f, juvenile.Name);
                Assert.LessOrEqual(juvenile.FoodToMolt, 8, juvenile.Name + " needs few, quick bites");
            }
        }

        [Test]
        public void VoraciousGrowthShortensTheFrenzy()
        {
            float perFood = JuvenilePacing.GrowthPerFood(SpeciesId.Dragonfly, SceneGrowthToMolt);
            float boosted = JuvenilePacing.GrowthForCatch(perFood, JuvenilePacing.StandardFoodGrowth) *
                            (1f + HatchQuirk.StatBonus(HatchQuirk.Voracious, Stat.NymphGrowthPerCatch, PartCondition.None));
            int bites = Mathf.CeilToInt((SceneGrowthToMolt - 0.001f) / boosted);
            Assert.Less(bites, JuvenilePacing.FoodToMolt(SpeciesId.Dragonfly));
        }

        [Test]
        public void TheLiveMarshNeverPausesForTheInstarCard()
        {
            Assert.IsFalse(JuvenilePacing.PausesForInstar(true), "the frenzy runs straight through in MarshRun");
            Assert.IsTrue(JuvenilePacing.PausesForInstar(false), "the nymph sandbox keeps the card");
        }

        // ---------- Feeding frenzy placement ----------

        [Test]
        public void ClusterCentresSitOnTheRingRoundTheJuvenile()
        {
            var juvenile = new Vector2(3f, -4f);
            for (int i = 0; i < 50; i++)
            {
                Vector2 centre = FeedingFrenzyPlacement.ClusterCentre(juvenile, 5f, 8f, i / 50f, (i * 7 % 50) / 50f);
                float distance = Vector2.Distance(centre, juvenile);
                Assert.That(distance, Is.InRange(5f - 1e-4f, 8f + 1e-4f));
            }
        }

        [Test]
        public void ClusterMembersStayCloseAndInsideTheHabitat()
        {
            var centre = new Vector2(10f, 0f);
            for (int i = 0; i < 50; i++)
            {
                Vector2 member = FeedingFrenzyPlacement.Member(centre, 1.6f, i / 50f, (i * 13 % 50) / 50f);
                Assert.LessOrEqual(Vector2.Distance(member, centre), 1.6f + 1e-4f);
                Vector2 held = FeedingFrenzyPlacement.ClampToBox(member, Vector2.zero, new Vector2(10.5f, 10.5f));
                Assert.LessOrEqual(held.x, 10.5f);
            }
        }

        [Test]
        public void FarFoodIsStrandedAndNearFoodIsNot()
        {
            Assert.IsTrue(FeedingFrenzyPlacement.IsStranded(new Vector2(16f, 0f), Vector2.zero, 15f));
            Assert.IsFalse(FeedingFrenzyPlacement.IsStranded(new Vector2(6f, 6f), Vector2.zero, 15f));
            Assert.IsFalse(FeedingFrenzyPlacement.IsStranded(new Vector2(999f, 0f), Vector2.zero, 0f), "no leash, nothing moves");
        }

        // ---------- Hatch quirks ----------

        [Test]
        public void TheSameSeedRollsTheSameQuirks()
        {
            var a = new System.Random(1234);
            var b = new System.Random(1234);
            for (int i = 0; i < 40; i++) Assert.AreSame(HatchQuirk.Roll(a), HatchQuirk.Roll(b));
        }

        [Test]
        public void EveryQuirkCanBeRolledAndRollsAreFair()
        {
            var counts = new Dictionary<HatchQuirk, int>();
            var random = new System.Random(7);
            const int rolls = 5000;
            for (int i = 0; i < rolls; i++)
            {
                HatchQuirk quirk = HatchQuirk.Roll(random);
                counts[quirk] = counts.TryGetValue(quirk, out int n) ? n + 1 : 1;
            }
            Assert.AreEqual(5, HatchQuirk.All.Length);
            foreach (HatchQuirk quirk in HatchQuirk.All)
            {
                Assert.IsTrue(counts.ContainsKey(quirk), quirk.Name);
                Assert.That(counts[quirk], Is.InRange(rolls / 5 - 150, rolls / 5 + 150), quirk.Name);
            }
        }

        [Test]
        public void QuirkIdsIndicesAndBadgesRoundTrip()
        {
            for (int i = 0; i < HatchQuirk.All.Length; i++)
            {
                HatchQuirk quirk = HatchQuirk.All[i];
                Assert.AreSame(quirk, HatchQuirk.At(HatchQuirk.IndexOf(quirk)));
                Assert.AreSame(quirk, HatchQuirk.Get(quirk.Id));
                Assert.IsFalse(string.IsNullOrEmpty(quirk.Description), quirk.Name);
            }
            Assert.AreEqual("HATCH QUIRK \u00B7 Hyper-Metabolic", HatchQuirk.HyperMetabolic.BadgeTitle);
            Assert.IsNull(HatchQuirk.At(-1));
            Assert.IsNull(HatchQuirk.At(HatchQuirk.All.Length), "an unknown index from the wire is no quirk");
            Assert.AreEqual(-1, HatchQuirk.IndexOf(null));
        }

        [Test]
        public void QuirksShipTurnedOff()
        {
            Assert.IsFalse(quirksShipped);
        }

        [Test]
        public void WithQuirksOffNoHatchRollsOne()
        {
            HatchQuirk.Enabled = false;
            var random = new System.Random(1234);
            for (int i = 0; i < 40; i++)
            {
                HatchQuirk rolled = HatchQuirk.Roll(random);
                Assert.IsNull(rolled);
                Assert.AreEqual(-1, HatchQuirk.IndexOf(rolled), "the spawn request then names no quirk");
                Assert.AreEqual(0f, HatchQuirk.StatBonus(rolled, Stat.FlySpeed, PartCondition.None));
            }
        }

        [Test]
        public void WithQuirksOffTheHostIgnoresOneNamedOnTheWire()
        {
            HatchQuirk.Enabled = false;
            for (int i = 0; i < HatchQuirk.All.Length; i++) Assert.IsNull(HatchQuirk.At(i), HatchQuirk.All[i].Name);
        }

        [Test]
        public void HyperMetabolicTradesVitalityForSpeed()
        {
            HatchQuirk q = HatchQuirk.HyperMetabolic;
            Assert.AreEqual(0.12f, HatchQuirk.StatBonus(q, Stat.FlySpeed, PartCondition.None), 1e-5f);
            Assert.AreEqual(0.12f, HatchQuirk.StatBonus(q, Stat.NymphSwimSpeed, PartCondition.None), 1e-5f);
            Assert.AreEqual(0.90f, q.VitalityScale, 1e-5f);
            Assert.AreEqual(0f, HatchQuirk.StatBonus(q, Stat.TargetRange, PartCondition.None));
        }

        [Test]
        public void ChitinDenseTradesSpeedForVitality()
        {
            HatchQuirk q = HatchQuirk.ChitinDense;
            Assert.AreEqual(-0.08f, HatchQuirk.StatBonus(q, Stat.FlySpeed, PartCondition.None), 1e-5f);
            Assert.AreEqual(1.15f, q.VitalityScale, 1e-5f);
        }

        [Test]
        public void KeenScentWidensPreyAndPodDetection()
        {
            HatchQuirk q = HatchQuirk.KeenScent;
            Assert.AreEqual(0.30f, HatchQuirk.StatBonus(q, Stat.TargetRange, PartCondition.None), 1e-5f);
            Assert.AreEqual(1.30f, q.SenseScale, 1e-5f);
            Assert.AreEqual(1f, q.VitalityScale);
        }

        [Test]
        public void AmbushBornOnlyHidesABugThatHoldsStill()
        {
            HatchQuirk q = HatchQuirk.AmbushBorn;
            Assert.AreEqual(0f, HatchQuirk.StatBonus(q, Stat.Visibility, PartCondition.None));
            Assert.AreEqual(0f, HatchQuirk.StatBonus(q, Stat.Visibility, PartCondition.Darting));
            Assert.AreEqual(-0.20f, HatchQuirk.StatBonus(q, Stat.Visibility, PartCondition.Still), 1e-5f);
            Assert.AreEqual(-0.20f, HatchQuirk.StatBonus(q, Stat.Visibility, PartCondition.Still | PartCondition.InReeds), 1e-5f);
        }

        [Test]
        public void VoraciousBoostsGrowthAndHungerRecovery()
        {
            HatchQuirk q = HatchQuirk.Voracious;
            Assert.AreEqual(0.20f, HatchQuirk.StatBonus(q, Stat.NymphGrowthPerCatch, PartCondition.None), 1e-5f);
            Assert.AreEqual(0.20f, HatchQuirk.StatBonus(q, Stat.FoodPerFly, PartCondition.None), 1e-5f);
        }

        [Test]
        public void EveryQuirkIsATightFairSwing()
        {
            Stat[] stats = (Stat[])System.Enum.GetValues(typeof(Stat));
            foreach (HatchQuirk quirk in HatchQuirk.All)
            {
                foreach (Stat stat in stats)
                {
                    float bonus = HatchQuirk.StatBonus(quirk, stat, PartCondition.Still);
                    Assert.LessOrEqual(Mathf.Abs(bonus), 0.30f + 1e-5f, quirk.Name + " " + stat);
                }
                Assert.That(quirk.VitalityScale, Is.InRange(0.85f, 1.15f + 1e-5f), quirk.Name);
                Assert.That(quirk.SenseScale, Is.InRange(1f, 1.3f + 1e-5f), quirk.Name);
            }
            Assert.AreEqual(0f, HatchQuirk.StatBonus(null, Stat.FlySpeed, PartCondition.None), "no quirk, no bonus");
        }

        [Test]
        public void TraitsReadNoQuirkWithoutASession()
        {
            // No session in an EditMode test: Traits reads neutral, so a quirk can never leak into a missing session.
            Assert.AreEqual(1f, Traits.VitalityScale);
            Assert.AreEqual(1f, Traits.SenseScale);
        }

        // ---------- Molt transition ----------

        [Test]
        public void TheMoltBeatLastsOneAndAHalfSecondsAndBurstsOnce()
        {
            var beat = new MoltTransition();
            Assert.AreEqual(1.5f, MoltTransition.TotalSeconds);
            int bursts = 0;
            float burstAt = -1f;
            float clock = 0f;
            while (!beat.IsDone && clock < 5f)
            {
                clock += 1f / 60f;
                if (beat.Tick(1f / 60f))
                {
                    bursts++;
                    burstAt = clock;
                }
            }
            Assert.AreEqual(1, bursts);
            Assert.AreEqual(MoltTransition.ChargeSeconds, burstAt, 1f / 60f);
            Assert.AreEqual(1.5f, clock, 1f / 60f);
            Assert.IsFalse(beat.Tick(1f), "a finished beat stays finished");
        }

        [Test]
        public void ALagSpikeStillBurstsExactlyOnce()
        {
            var beat = new MoltTransition();
            Assert.IsTrue(beat.Tick(3f), "one huge step crosses the burst");
            Assert.IsTrue(beat.IsDone);
            Assert.AreEqual(MoltTransition.TotalSeconds, beat.Elapsed);
        }

        [Test]
        public void BadStepsChangeNothing()
        {
            var beat = new MoltTransition();
            Assert.IsFalse(beat.Tick(float.NaN));
            Assert.IsFalse(beat.Tick(-1f));
            Assert.IsFalse(beat.Tick(float.PositiveInfinity));
            Assert.AreEqual(0f, beat.Elapsed);
        }

        [Test]
        public void TheCameraZoomsInThroughTheChargeThenHandsOver()
        {
            var beat = new MoltTransition();
            Assert.AreEqual(1f, beat.CameraZoom, 1e-5f);
            Assert.AreEqual(0f, beat.Handoff);
            beat.Tick(MoltTransition.ChargeSeconds * 0.5f);
            Assert.That(beat.CameraZoom, Is.InRange(MoltTransition.ZoomInDistance, 1f));
            beat.Tick(MoltTransition.ChargeSeconds * 0.5f);
            Assert.AreEqual(MoltTransition.ZoomInDistance, beat.CameraZoom, 1e-5f);
            Assert.IsTrue(beat.HasBurst);
            Assert.AreEqual(0f, beat.Handoff, 1e-5f);
            beat.Tick(MoltTransition.HandoffSeconds * 0.5f);
            Assert.AreEqual(0.5f, beat.Handoff, 1e-4f);
            beat.Tick(10f);
            Assert.AreEqual(1f, beat.Handoff);
            Assert.AreEqual(0.9f, MoltTransition.HandoffSeconds, 1e-5f);
        }

        [Test]
        public void TheChrysalisGlowPeaksAtTheBurstThenFades()
        {
            var beat = new MoltTransition();
            float last = -1f;
            for (int i = 0; i < 6; i++)
            {
                beat.Tick(MoltTransition.ChargeSeconds / 6f);
                Assert.Greater(beat.Glow, last, "builds through the charge");
                last = beat.Glow;
            }
            Assert.AreEqual(1f, beat.Glow, 1e-4f);
            beat.Tick(MoltTransition.GlowFadeSeconds);
            Assert.AreEqual(0f, beat.Glow, 1e-4f);
        }

        [Test]
        public void TheAdultPopsUpWithAnOvershootAndSettlesOnFullSize()
        {
            Assert.AreEqual(MoltTransition.PopStartScale, MoltTransition.PopScale(0f));
            float peak = 0f;
            for (float t = 0f; t < MoltTransition.PopSeconds; t += 0.01f) peak = Mathf.Max(peak, MoltTransition.PopScale(t));
            Assert.That(peak, Is.InRange(1.02f, 1.15f), "a little past full size");
            Assert.AreEqual(1f, MoltTransition.PopScale(MoltTransition.PopSeconds));
            Assert.AreEqual(1f, MoltTransition.PopScale(5f));
            Assert.Less(MoltTransition.PopSeconds, MoltTransition.HandoffSeconds, "the pop finishes inside the beat");
        }

        // ---------- Adult hotspots ----------

        [TestCase(11)]
        [TestCase(2024)]
        [TestCase(98765)]
        public void HotspotsAreOnLandInsideTheGlassAndRepeatable(int seed)
        {
            MarshLayout layout = MarshGenerator.Generate(seed, new MarshGenTuning());
            var spots = new List<Vector2>();
            MarshHotspots.Collect(layout, spots);
            var again = new List<Vector2>();
            MarshHotspots.Collect(layout, again);
            CollectionAssert.AreEqual(spots, again);
            Assert.GreaterOrEqual(spots.Count, layout.Ponds.Count);
            Assert.LessOrEqual(spots.Count, layout.Ponds.Count + MarshHotspots.MaxObstacles);
            for (int i = 0; i < layout.Ponds.Count; i++)
            {
                Assert.IsTrue(layout.PlayableBounds.Contains(spots[i]), "pond bank " + i);
                Assert.IsFalse(MarshLayoutQueries.InWater(layout.Ponds[i], spots[i]), "a bank, not the water");
            }
        }

        [TestCase(11)]
        [TestCase(2024)]
        [TestCase(98765)]
        public void AnAdultMeetsTheNextHotspotWithinTwentySeconds(int seed)
        {
            MarshLayout layout = MarshGenerator.Generate(seed, new MarshGenTuning());
            var spots = new List<Vector2>();
            MarshHotspots.Collect(layout, spots);
            Rect playable = layout.PlayableBounds;
            // The slowest adult flyer is the moth, cruising at 5 m/s.
            float seconds = MarshHotspots.SecondsBetween(spots.Count, playable.width * playable.height, 5f);
            Assert.LessOrEqual(seconds, 20f, spots.Count + " hotspots");
        }

        [Test]
        public void MostSpawnsGoToAHotspotAndStayNearIt()
        {
            Assert.IsTrue(MarshHotspots.GoesToHotspot(0.1f, 4));
            Assert.IsFalse(MarshHotspots.GoesToHotspot(0.9f, 4));
            Assert.IsFalse(MarshHotspots.GoesToHotspot(0f, 0), "no hotspots, the usual spread");
            Assert.AreEqual(0, MarshHotspots.Pick(0f, 4));
            Assert.AreEqual(3, MarshHotspots.Pick(0.999f, 4));
            Assert.AreEqual(-1, MarshHotspots.Pick(0.5f, 0));
            var playable = new Rect(-50f, -50f, 100f, 100f);
            var spot = new Vector2(10f, 10f);
            for (int i = 0; i < 30; i++)
            {
                Vector2 p = MarshHotspots.PointNear(spot, i / 30f, (i * 11 % 30) / 30f, playable);
                Assert.LessOrEqual(Vector2.Distance(p, spot), MarshHotspots.SpawnRadius + 1e-4f);
            }
            Assert.IsTrue(playable.Contains(MarshHotspots.PointNear(new Vector2(49.9f, 0f), 1f, 0f, playable)), "kept inside the glass");
        }
    }
}
