using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class ExtractionZoneTests
    {
        private static MarshLayout Generate(int seed) => MarshGenerator.Generate(seed, new MarshGenTuning());

        [Test]
        public void FlyersUseTheCanopyAndCrawlersTheBurrow()
        {
            Assert.IsTrue(ExtractionZoneRules.Allows(ExtractionZoneKind.Canopy, SpeciesId.Dragonfly, LifeStageId.Adult));
            Assert.IsTrue(ExtractionZoneRules.Allows(ExtractionZoneKind.Canopy, SpeciesId.Moth, LifeStageId.Adult));
            Assert.IsFalse(ExtractionZoneRules.Allows(ExtractionZoneKind.Burrow, SpeciesId.Dragonfly, LifeStageId.Adult));
            Assert.IsTrue(ExtractionZoneRules.Allows(ExtractionZoneKind.Burrow, SpeciesId.PrayingMantis, LifeStageId.Adult));
            Assert.IsFalse(ExtractionZoneRules.Allows(ExtractionZoneKind.Canopy, SpeciesId.PrayingMantis, LifeStageId.Adult));
            Assert.IsFalse(ExtractionZoneRules.Allows(ExtractionZoneKind.Canopy, SpeciesId.Dragonfly, LifeStageId.Nymph), "juveniles can't extract");
        }

        [Test]
        public void SitesContainWhatIsInsideThem()
        {
            var burrow = new ExtractionSite(ExtractionZoneKind.Burrow, new Vector3(0f, 1f, 0f), 4f);
            Assert.IsTrue(burrow.Contains(new Vector3(2f, 2f, 1f)));
            Assert.IsFalse(burrow.Contains(new Vector3(5f, 1f, 0f)));
            Assert.IsFalse(burrow.Contains(new Vector3(0f, 10f, 0f)), "flying high over a burrow isn't being in it");

            var perch = new ExtractionSite(ExtractionZoneKind.Canopy, new Vector3(0f, 9f, 0f), 3.5f);
            Assert.IsTrue(perch.Contains(new Vector3(1f, 10f, 1f)));
            Assert.IsFalse(perch.Contains(new Vector3(0f, 1f, 0f)));
        }

        [Test]
        public void TheSameSeedPlacesTheSameZones()
        {
            List<ExtractionSite> a = ExtractionSitePlanner.Plan(Generate(1234));
            List<ExtractionSite> b = ExtractionSitePlanner.Plan(Generate(1234));
            Assert.AreEqual(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++)
            {
                Assert.AreEqual(a[i].Kind, b[i].Kind);
                Assert.AreEqual(a[i].Position, b[i].Position);
            }
        }

        [Test]
        public void EachMarshHasABurrowAndCanopyPerches()
        {
            foreach (int seed in new[] { 1, 77, 2024, 99999 })
            {
                MarshLayout layout = Generate(seed);
                List<ExtractionSite> sites = ExtractionSitePlanner.Plan(layout);
                Assert.AreEqual(1 + ExtractionSitePlanner.CanopyCount, sites.Count);
                Assert.AreEqual(ExtractionZoneKind.Burrow, sites[0].Kind);
                for (int i = 1; i < sites.Count; i++)
                {
                    Assert.AreEqual(ExtractionZoneKind.Canopy, sites[i].Kind);
                    Vector3 p = sites[i].Position;
                    float ground = MarshLayoutQueries.GroundAt(layout, new Vector2(p.x, p.z));
                    Assert.GreaterOrEqual(p.y - ground, ExtractionSitePlanner.MinCanopyHeight - 1e-3f, $"seed {seed}: perch sits high");
                }
            }
        }

        [Test]
        public void ZonesSitOnDryLandAwayFromPlayerStarts()
        {
            MarshLayout layout = Generate(4242);
            foreach (ExtractionSite site in ExtractionSitePlanner.Plan(layout))
            {
                var flat = new Vector2(site.Position.x, site.Position.z);
                Assert.IsTrue(layout.PlayableBounds.Contains(flat));
                foreach (MarshPond pond in layout.Ponds)
                    Assert.IsFalse(MarshLayoutQueries.InWater(pond, flat), "zones are not in a pond");
                foreach (MarshPlayerSpawn spawn in layout.PlayerSpawns)
                    Assert.Greater(Vector2.Distance(flat, spawn.Position), 10f, "getting out is a trip, not a spawn camp");
            }
        }
    }
}
