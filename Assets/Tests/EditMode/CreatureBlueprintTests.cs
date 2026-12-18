using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class CreatureBlueprintTests
    {
        private static BodySpine Straight(int pegs)
        {
            var list = new List<BodyPeg>();
            for (int i = 0; i < pegs; i++) list.Add(new BodyPeg(new Vector3(0f, 0f, i * 0.2f), 0.1f, 0.1f));
            return new BodySpine(list);
        }

        [Test]
        public void AddPegInsertsBetweenNeighboursAndStopsAtTheMaximum()
        {
            BodySpine spine = Straight(3);
            Assert.IsTrue(spine.AddPeg(1));
            Assert.AreEqual(4, spine.PegCount);
            Assert.AreEqual(0.1f, spine.GetPeg(1).Position.z, 1e-3f, "a middle peg lands halfway along the gap");
            Assert.AreEqual(0.1f, spine.GetPeg(1).RadiusX, 1e-3f);

            Assert.IsTrue(spine.AddPeg(0), "adding at 0 grows the tail");
            Assert.Less(spine.GetPeg(0).Position.z, 0f);
            Assert.IsTrue(spine.AddPeg(spine.PegCount), "adding at the end grows the head");
            Assert.Greater(spine.GetPeg(spine.PegCount - 1).Position.z, 0.4f);

            while (spine.PegCount < BodySpine.MaxPegs) Assert.IsTrue(spine.AddPeg(1));
            Assert.IsFalse(spine.AddPeg(1));
            Assert.IsFalse(spine.AddPeg(0, new BodyPeg(Vector3.zero, 0.1f, 0.1f)));
            Assert.AreEqual(BodySpine.MaxPegs, spine.PegCount);
        }

        [Test]
        public void RemovePegStopsAtTheMinimum()
        {
            BodySpine spine = Straight(5);
            Assert.IsTrue(spine.RemovePeg(2));
            Assert.IsTrue(spine.RemovePeg(0));
            Assert.AreEqual(BodySpine.MinPegs, spine.PegCount);
            Assert.IsFalse(spine.RemovePeg(0));
            Assert.AreEqual(BodySpine.MinPegs, spine.PegCount);
        }

        [Test]
        public void ResizeAndTwistAreClampedToFairLimits()
        {
            BodySpine spine = Straight(4);
            spine.ResizePeg(1, 0.3f, 0.2f);
            Assert.AreEqual(0.3f, spine.GetPeg(1).RadiusX, 1e-6f);
            Assert.AreEqual(0.2f, spine.GetPeg(1).RadiusY, 1e-6f);

            spine.ResizePeg(1, 50f, -2f);
            Assert.AreEqual(BodySpine.MaxRadius, spine.GetPeg(1).RadiusX);
            Assert.AreEqual(BodySpine.MinRadius, spine.GetPeg(1).RadiusY);

            spine.ResizePeg(2, float.NaN, float.PositiveInfinity);
            Assert.AreEqual(BodySpine.DefaultRadius, spine.GetPeg(2).RadiusX);
            Assert.AreEqual(BodySpine.DefaultRadius, spine.GetPeg(2).RadiusY);

            spine.SetTwist(0, 720f);
            Assert.AreEqual(BodySpine.MaxTwistDeg, spine.GetPeg(0).TwistDeg);
        }

        [Test]
        public void MovePegClampsExtentAndDragsNeighboursToKeepSpacing()
        {
            BodySpine spine = Straight(4);
            spine.MovePeg(3, new Vector3(0f, 0f, 100f));
            Assert.LessOrEqual(spine.GetPeg(3).Position.z, BodySpine.MaxExtent);
            AssertSpacingHolds(spine);

            spine.MovePeg(1, spine.GetPeg(2).Position);
            AssertSpacingHolds(spine);

            spine.MovePeg(0, new Vector3(0f, 2f, -2f));
            AssertSpacingHolds(spine);
            Assert.AreEqual(new Vector3(0f, 2f, -2f), spine.GetPeg(0).Position);
        }

        [Test]
        public void SampleRunsTailToHeadThroughTheEndPegsWithAnOrthonormalFrame()
        {
            BodySpine spine = Straight(4);
            BodySpineSample tail = spine.Sample(0f);
            BodySpineSample head = spine.Sample(1f);
            Assert.That(Vector3.Distance(tail.Center, spine.GetPeg(0).Position), Is.LessThan(1e-4f));
            Assert.That(Vector3.Distance(head.Center, spine.GetPeg(3).Position), Is.LessThan(1e-4f));

            for (int i = 0; i <= 20; i++)
            {
                BodySpineSample s = spine.Sample(i / 20f);
                Assert.AreEqual(1f, s.Tangent.magnitude, 1e-4f);
                Assert.AreEqual(0f, Vector3.Dot(s.Tangent, s.Up), 1e-4f);
                Assert.AreEqual(0f, Vector3.Dot(s.Tangent, s.Right), 1e-4f);
                Assert.AreEqual(0f, Vector3.Dot(s.Up, s.Right), 1e-4f);
                Assert.Greater(s.Tangent.z, 0.99f, "a straight spine points at the head");
                Assert.Greater(s.Right.x, 0.99f, "right is +X for an untwisted level body");
                Assert.AreEqual(0.1f, s.RadiusX, 1e-4f);
            }

            spine.ResizePeg(1, 0.3f, 0.3f);
            Assert.Greater(spine.Sample(1f / 3f).RadiusX, 0.29f, "the radius follows the peg");
            Assert.Greater(spine.Sample(0.25f).RadiusX, 0.1f, "and blends smoothly to its neighbours");
        }

        [Test]
        public void SampleKeepsMirrorSymmetryForARearingSpine()
        {
            BodySpine spine = CreatureTemplate.SpineFor(SpeciesId.PrayingMantis);
            for (int i = 0; i <= 20; i++)
            {
                BodySpineSample s = spine.Sample(i / 20f);
                Assert.AreEqual(1f, Mathf.Abs(s.Right.x), 1e-4f, "a body in the YZ plane has right along X");
                Assert.Greater(s.Up.y, 0f, "up never flips belly-side");
            }
        }

        [TestCase(SpeciesId.Dragonfly)]
        [TestCase(SpeciesId.Moth)]
        [TestCase(SpeciesId.PrayingMantis)]
        public void StarterTemplatesAreBareBodiesInSpeciesColours(SpeciesId species)
        {
            BodySpine spine = CreatureTemplate.SpineFor(species);
            Assert.IsTrue(spine.IsValid);
            Assert.That(spine.PegCount, Is.InRange(BodySpine.MinPegs, BodySpine.MaxPegs));

            CreatureBlueprint blueprint = CreatureTemplate.Create(species);
            Assert.AreEqual(species, blueprint.Species);
            Assert.AreEqual(SpeciesCatalog.Get(species).Name, blueprint.Name);
            Assert.AreEqual(CreatureBlueprint.CurrentVersion, blueprint.Version);
            Assert.AreEqual(0, blueprint.AttachmentCount, "players start from a clean canvas");
            Assert.AreEqual(spine.PegCount, blueprint.Spine.PegCount);
            Assert.AreEqual(CreatureTemplate.BaseColorFor(species), blueprint.BodyBaseColor);
            Assert.AreEqual(CreatureTemplate.AccentColorFor(species), blueprint.BodyAccentColor);
            Assert.IsTrue(blueprint.Sanitize(), "starter blueprints need no repairs");
        }

        [Test]
        public void StarterTemplatesKeepEachSpeciesShape()
        {
            BodySpine dragonfly = CreatureTemplate.SpineFor(SpeciesId.Dragonfly);
            BodySpine moth = CreatureTemplate.SpineFor(SpeciesId.Moth);
            BodySpine mantis = CreatureTemplate.SpineFor(SpeciesId.PrayingMantis);
            Assert.Greater(dragonfly.Length, 1.6f, "a long dragonfly tail");
            Assert.Less(moth.Length, 0.6f, "a short moth");
            Assert.Greater(moth.Sample(0.4f).RadiusX / moth.Length, dragonfly.Sample(0.4f).RadiusX / dragonfly.Length, "the moth is plumper");
            Assert.Greater(mantis.GetPeg(mantis.PegCount - 1).Position.y - mantis.GetPeg(0).Position.y, 0.3f, "the mantis rears up");
            Assert.AreNotSame(CreatureTemplate.SpineFor(SpeciesId.Moth), moth, "each call is a fresh copy");
        }

        [Test]
        public void EightEyedThreeWingedDragonflyMixesMirroredAndSingleParts()
        {
            var blueprint = new CreatureBlueprint("Argus", SpeciesId.Dragonfly, CreatureTemplate.SpineFor(SpeciesId.Dragonfly));
            const string eye = "df_compound_eyes";
            const string wing = "df_clear_wings";
            // Three mirrored pairs and two single eyes on the midline: eight eyes.
            Assert.IsTrue(blueprint.AddAttachment(new PartAttachment(eye, 0.95f, 50f, true)));
            Assert.IsTrue(blueprint.AddAttachment(new PartAttachment(eye, 0.92f, 80f, true)));
            Assert.IsTrue(blueprint.AddAttachment(new PartAttachment(eye, 0.9f, 110f, true)));
            Assert.IsTrue(blueprint.AddAttachment(new PartAttachment(eye, 0.96f, 0f, false)));
            Assert.IsTrue(blueprint.AddAttachment(new PartAttachment(eye, 0.98f, 180f, false)));
            // A mirrored pair of wings plus one odd wing on the back: three wings.
            Assert.IsTrue(blueprint.AddAttachment(new PartAttachment(wing, 0.66f, 75f, true, 0f, new Vector3(0f, 20f, 10f))));
            Assert.IsTrue(blueprint.AddAttachment(new PartAttachment(wing, 0.6f, 0f, false)));

            Assert.AreEqual(8, blueprint.CountPlaced(eye));
            Assert.AreEqual(3, blueprint.CountPlaced(wing));
            Assert.AreEqual(11, blueprint.PlacementCount);

            var placements = new List<PartPlacement>();
            Assert.AreEqual(11, blueprint.ExpandPlacements(placements));
            int eyes = 0, wings = 0, copies = 0;
            foreach (PartPlacement p in placements)
            {
                if (p.PartId == eye) eyes++;
                if (p.PartId == wing) wings++;
                if (p.IsMirrorCopy) copies++;
            }
            Assert.AreEqual(8, eyes);
            Assert.AreEqual(3, wings);
            Assert.AreEqual(4, copies);

            PartPlacement wingCopy = placements.Find(p => p.PartId == wing && p.IsMirrorCopy);
            Assert.AreEqual(285f, wingCopy.AngleDeg, 1e-4f, "the copy sits on the other side");
            Assert.AreEqual(new Vector3(0f, -20f, -10f), wingCopy.LocalEuler);
            Assert.AreEqual(5, wingCopy.SourceIndex);

            Pose left = CreatureBodyMeshBuilder.PartPose(blueprint.Spine, placements[9]);
            Pose right = CreatureBodyMeshBuilder.PartPose(blueprint.Spine, placements[8]);
            Assert.AreEqual(-right.position.x, left.position.x, 1e-4f, "a mirrored pair is reflected across the body");
            Assert.AreEqual(right.position.y, left.position.y, 1e-4f);
            Assert.AreEqual(right.position.z, left.position.z, 1e-4f);
        }

        [Test]
        public void MirroredPartOnTheMidlineIsPlacedOnce()
        {
            var attachment = new PartAttachment("df_clear_wings", 0.5f, 180f, true);
            Assert.IsTrue(attachment.IsOnMidline);
            Assert.AreEqual(1, attachment.PlacementCount);
            attachment.AngleDeg = 30f;
            Assert.AreEqual(2, attachment.PlacementCount);
            attachment.Mirrored = false;
            Assert.AreEqual(1, attachment.PlacementCount);
        }

        [Test]
        public void AttachmentValuesAreClampedAndBadPartsRejected()
        {
            var a = new PartAttachment("df_compound_eyes", 3f, -90f, false, 9f, new Vector3(370f, -190f, 0f), 0f);
            Assert.AreEqual(1f, a.SpineT);
            Assert.AreEqual(270f, a.AngleDeg, 1e-4f);
            Assert.AreEqual(PartAttachment.MaxSurfaceOffset, a.SurfaceOffset);
            Assert.AreEqual(10f, a.LocalEuler.x, 1e-3f);
            Assert.AreEqual(170f, a.LocalEuler.y, 1e-3f);
            Assert.AreEqual(PartAttachment.MinScale, a.Scale);

            var blueprint = new CreatureBlueprint("x", SpeciesId.Moth, null);
            Assert.IsTrue(blueprint.Spine.IsValid, "a missing spine becomes the species template");
            Assert.IsFalse(blueprint.AddAttachment(null));
            Assert.IsFalse(blueprint.AddAttachment(new PartAttachment(null, 0.5f, 0f, false)));
            Assert.IsTrue(blueprint.AddAttachment(new PartAttachment("not_a_part", 0.5f, 0f, false)));
            Assert.IsFalse(blueprint.Sanitize(), "unknown part ids are repaired away");
            Assert.AreEqual(0, blueprint.AttachmentCount);
        }

        [Test]
        public void NamesAreTrimmedAndFallBackToTheSpecies()
        {
            var blueprint = new CreatureBlueprint("   ", SpeciesId.PrayingMantis, null);
            Assert.AreEqual(SpeciesCatalog.Get(SpeciesId.PrayingMantis).Name, blueprint.Name);
            blueprint.Name = new string('a', 80);
            Assert.AreEqual(CreatureBlueprint.MaxNameLength, blueprint.Name.Length);
            blueprint.Species = (SpeciesId)42;
            Assert.AreEqual(SpeciesId.Dragonfly, blueprint.Species);
        }

        [Test]
        public void CloneIsDeep()
        {
            CreatureBlueprint original = CreatureTemplate.Create(SpeciesId.Dragonfly);
            original.AddAttachment(new PartAttachment("df_compound_eyes", 0.9f, 60f, true));
            original.AddAttachment(new PartAttachment("df_clear_wings", 0.6f, 75f, true));
            original.Attachments[1].Paint(new Color32(10, 20, 30, 255));
            CreatureBlueprint copy = original.Clone();
            copy.Attachments[1].Paint(new Color32(200, 0, 0, 255));
            copy.BodyBaseColor = new Color32(1, 2, 3, 255);
            copy.Spine.ResizePeg(0, 0.4f, 0.4f);
            copy.RemoveAttachment(0);
            Assert.AreNotEqual(0.4f, original.Spine.GetPeg(0).RadiusX);
            Assert.AreEqual(copy.AttachmentCount + 1, original.AttachmentCount);
            Assert.AreEqual(new Color32(10, 20, 30, 255), original.Attachments[1].Color);
            Assert.AreNotEqual(new Color32(1, 2, 3, 255), original.BodyBaseColor);
        }

        [Test]
        public void EveryPlacedPartAndTheBodyAreColouredSeparately()
        {
            CreatureBlueprint blueprint = CreatureTemplate.Create(SpeciesId.Dragonfly);
            var red = new Color32(220, 40, 30, 255);
            var gold = new Color32(240, 190, 40, 255);
            var plain = new PartAttachment("df_compound_eyes", 0.95f, 0f, false);
            Assert.IsFalse(plain.UseCustomColor, "new parts start uncoloured");
            Assert.AreEqual(PartAttachment.StarterColor, plain.Color);

            var redEyes = new PartAttachment("df_compound_eyes", 0.9f, 60f, true);
            redEyes.Paint(red);
            var goldWing = new PartAttachment("df_clear_wings", 0.6f, 0f, false);
            goldWing.Paint(new Color32(gold.r, gold.g, gold.b, 10));
            Assert.AreEqual(255, goldWing.Color.a, "part colours are always opaque");
            blueprint.AddAttachment(plain);
            blueprint.AddAttachment(redEyes);
            blueprint.AddAttachment(goldWing);
            blueprint.BodyBaseColor = new Color32(20, 30, 40, 0);
            blueprint.BodyAccentColor = new Color32(200, 210, 220, 255);
            Assert.AreEqual(new Color32(20, 30, 40, 255), blueprint.BodyBaseColor);

            var placements = new List<PartPlacement>();
            blueprint.ExpandPlacements(placements);
            Assert.AreEqual(4, placements.Count);
            Assert.IsFalse(placements[0].UseCustomColor);
            Assert.IsTrue(placements[1].UseCustomColor);
            Assert.AreEqual(red, placements[1].Color);
            Assert.AreEqual(red, placements[2].Color, "a mirrored pair shares its colour");
            Assert.IsTrue(placements[2].IsMirrorCopy);
            Assert.AreEqual(gold, placements[3].Color);

            redEyes.ClearColor();
            Assert.IsFalse(redEyes.UseCustomColor);
            Assert.AreEqual(PartAttachment.StarterColor, redEyes.Color);
            Assert.AreEqual(gold, goldWing.Color, "clearing one part leaves the others alone");
            Assert.AreEqual(new Color32(200, 210, 220, 255), blueprint.BodyAccentColor, "body colours are separate from parts");
        }

        private static void AssertSpacingHolds(BodySpine spine)
        {
            for (int i = 1; i < spine.PegCount; i++)
            {
                float d = Vector3.Distance(spine.GetPeg(i - 1).Position, spine.GetPeg(i).Position);
                Assert.That(d, Is.InRange(BodySpine.MinSpacing - 1e-4f, BodySpine.MaxSpacing + 1e-4f), $"gap {i}");
            }
        }
    }
}
