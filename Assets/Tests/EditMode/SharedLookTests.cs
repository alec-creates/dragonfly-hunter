using System;
using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class SharedLookTests
    {
        [Test]
        public void EveryMorphHasItsOwnLastingCodeAndComesBack()
        {
            // Sent over the network: add to these, never change one.
            Assert.AreEqual(1, SharedLook.EncodeMorph(MorphCatalog.Get(MorphCatalog.CrimsonDarner)));
            Assert.AreEqual(2, SharedLook.EncodeMorph(MorphCatalog.Get(MorphCatalog.EmperorBlue)));
            Assert.AreEqual(3, SharedLook.EncodeMorph(MorphCatalog.Get(MorphCatalog.ObsidianShadowwing)));
            Assert.AreEqual(4, SharedLook.EncodeMorph(MorphCatalog.Get(MorphCatalog.OrchidMantis)));

            var used = new HashSet<byte> { SharedLook.DefaultMorph };
            foreach (SpeciesId species in Enum.GetValues(typeof(SpeciesId)))
                foreach (MorphDefinition morph in MorphCatalog.For(species))
                {
                    byte code = SharedLook.EncodeMorph(morph);
                    Assert.IsTrue(used.Add(code), morph.Id + " has no code of its own");
                    Assert.AreSame(morph, SharedLook.DecodeMorph(code, species));
                }
        }

        [Test]
        public void CodesNobodyShouldSendFallBackToAPlainYoungAdult()
        {
            Assert.AreEqual(GrowthStage.YoungAdult, SharedLook.DecodeStage(SharedLook.NotSent));
            Assert.AreEqual(GrowthStage.YoungAdult, SharedLook.DecodeStage(byte.MaxValue));
            Assert.IsNull(SharedLook.DecodeMorph(byte.MaxValue, SpeciesId.Dragonfly));
            byte orchid = SharedLook.EncodeMorph(MorphCatalog.Get(MorphCatalog.OrchidMantis));
            Assert.IsNull(SharedLook.DecodeMorph(orchid, SpeciesId.Dragonfly), "another species' morph");
        }
    }
}
