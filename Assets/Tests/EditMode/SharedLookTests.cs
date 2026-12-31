using System;
using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class SharedLookTests
    {
        [TestCase(GrowthStage.YoungAdult, 0)]
        [TestCase(GrowthStage.Prime, 1)]
        [TestCase(GrowthStage.ApexElder, 2)]
        public void EveryAdultStageKeepsItsNumberAndComesBack(GrowthStage stage, int code)
        {
            Assert.AreEqual(code, SharedLook.EncodeStage(stage));
            Assert.AreEqual(stage, SharedLook.DecodeStage((byte)code));
        }

        [Test]
        public void ANymphGoesOutAsAYoungAdult()
        {
            Assert.AreEqual(SharedLook.YoungAdult, SharedLook.EncodeStage(GrowthStage.Nymph));
        }

        [Test]
        public void NoByteMakesABodySmallerOrBiggerThanAnAdultCanBe()
        {
            float smallest = GrowthLifecycle.ModelScale(GrowthStage.YoungAdult);
            float biggest = GrowthLifecycle.ModelScale(GrowthStage.ApexElder);
            for (int code = 0; code <= byte.MaxValue; code++)
            {
                float scale = GrowthLifecycle.ModelScale(SharedLook.DecodeStage((byte)code));
                Assert.That(scale, Is.InRange(smallest, biggest), "code " + code);
                if (code > SharedLook.ApexElder) Assert.AreEqual(smallest, scale, "unknown code " + code);
            }
        }

        // Players on other builds of the same protocol read these numbers: add lines, never change one.
        [TestCase(MorphCatalog.CrimsonDarner, 1)]
        [TestCase(MorphCatalog.EmperorBlue, 2)]
        [TestCase(MorphCatalog.ObsidianShadowwing, 3)]
        [TestCase(MorphCatalog.OrchidMantis, 4)]
        public void AMorphKeepsItsNumberForGood(string id, int code)
        {
            Assert.AreEqual(code, SharedLook.EncodeMorph(MorphCatalog.Get(id)));
        }

        [Test]
        public void EveryMorphInTheCatalogHasItsOwnNumberAndComesBack()
        {
            var used = new HashSet<byte>();
            foreach (SpeciesId species in Enum.GetValues(typeof(SpeciesId)))
                foreach (MorphDefinition morph in MorphCatalog.For(species))
                {
                    byte code = SharedLook.EncodeMorph(morph);
                    Assert.AreNotEqual(SharedLook.DefaultMorph, code, morph.Id + " has no number yet");
                    Assert.IsTrue(used.Add(code), morph.Id + " shares its number");
                    Assert.AreSame(morph, SharedLook.DecodeMorph(code, species));
                }
        }

        [Test]
        public void TheDefaultLookIsZero()
        {
            Assert.AreEqual(0, SharedLook.EncodeMorph(null));
            foreach (SpeciesId species in Enum.GetValues(typeof(SpeciesId)))
                Assert.IsNull(SharedLook.DecodeMorph(SharedLook.DefaultMorph, species));
        }

        [Test]
        public void UnknownNumbersAndOtherSpeciesMorphsGiveTheDefaultLook()
        {
            Assert.IsNull(SharedLook.DecodeMorph(byte.MaxValue, SpeciesId.Dragonfly));
            Assert.IsNull(SharedLook.DecodeMorph(byte.MaxValue, SpeciesId.PrayingMantis));
            byte orchid = SharedLook.EncodeMorph(MorphCatalog.Get(MorphCatalog.OrchidMantis));
            byte crimson = SharedLook.EncodeMorph(MorphCatalog.Get(MorphCatalog.CrimsonDarner));
            Assert.IsNull(SharedLook.DecodeMorph(orchid, SpeciesId.Dragonfly));
            Assert.IsNull(SharedLook.DecodeMorph(crimson, SpeciesId.PrayingMantis));
            Assert.IsNull(SharedLook.DecodeMorph(crimson, SpeciesId.Moth));
        }
    }
}
