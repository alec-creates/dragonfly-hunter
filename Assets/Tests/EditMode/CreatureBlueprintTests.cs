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
        public void ResizeIsClampedAndNeverLeavesAPinchedNeighbour()
        {
            BodySpine spine = Straight(4);
            spine.ResizePeg(1, 0.3f, 0.2f);
            Assert.AreEqual(0.3f, spine.GetPeg(1).RadiusX, 1e-6f);
            Assert.AreEqual(0.2f, spine.GetPeg(1).RadiusY, 1e-6f);
            Assert.AreEqual(0.3f * BodySpine.NeighborRadiusRatio, spine.GetPeg(0).RadiusX, 1e-6f, "a thin neighbour is lifted");
            Assert.AreEqual(0.1f, spine.GetPeg(0).RadiusY, 1e-6f, "a neighbour that is wide enough is left alone");

            spine.ResizePeg(1, 50f, -2f);
            Assert.AreEqual(BodySpine.MaxRadius, spine.GetPeg(1).RadiusX);
            Assert.AreEqual(0.1f * BodySpine.NeighborRadiusRatio, spine.GetPeg(1).RadiusY, 1e-6f, "can't pinch below the neighbour ratio");

            spine.ResizePeg(2, float.NaN, float.PositiveInfinity);
            Assert.AreEqual(BodySpine.MaxRadius * BodySpine.NeighborRadiusRatio, spine.GetPeg(2).RadiusX, 1e-6f, "bad input falls back, then keeps the ratio");
            Assert.AreEqual(BodySpine.DefaultRadius, spine.GetPeg(2).RadiusY, 1e-6f);
            AssertNoPinch(spine);
        }

        [Test]
        public void InflatingOnePegLiftsTinyNeighboursAlongAFalloffAndKeepsStemAndBulb()
        {
            var list = new List<BodyPeg>();
            for (int i = 0; i < 7; i++) list.Add(new BodyPeg(new Vector3(0f, 0f, i * 0.2f), 0.03f, 0.03f));
            var spine = new BodySpine(list);
            float ratio = BodySpine.NeighborRadiusRatio;

            spine.ResizePeg(3, 0.3f, 0.3f);
            Assert.AreEqual(0.3f, spine.GetPeg(3).RadiusX, 1e-6f, "the bulb gets what was asked");
            Assert.AreEqual(0.3f * ratio, spine.GetPeg(2).RadiusX, 1e-6f);
            Assert.AreEqual(0.3f * ratio, spine.GetPeg(4).RadiusY, 1e-6f);
            Assert.AreEqual(0.3f * ratio * ratio, spine.GetPeg(1).RadiusX, 1e-6f, "the lift falls off along the chain");
            Assert.AreEqual(0.3f * ratio * ratio, spine.GetPeg(5).RadiusY, 1e-6f);
            Assert.AreEqual(0.03f, spine.GetPeg(0).RadiusX, 1e-6f, "far pegs keep their stem");
            Assert.AreEqual(0.03f, spine.GetPeg(6).RadiusX, 1e-6f);
            for (int i = 0; i < 7; i++)
                if (i != 3) Assert.Less(spine.GetPeg(i).RadiusX, spine.GetPeg(3).RadiusX * 0.5f, "still a clear bulb on a stem");
            AssertNoPinch(spine);

            // Trying to carve a paper-thin pinch right next to the bulb stops at the ratio.
            spine.ResizePeg(2, 0.01f, 0.01f);
            Assert.AreEqual(0.3f * ratio, spine.GetPeg(2).RadiusX, 1e-6f);
            // Shrinking the bulb again is allowed down to the ratio of its (lifted) neighbours.
            spine.ResizePeg(3, 0.03f, 0.03f);
            Assert.AreEqual(0.3f * ratio * ratio, spine.GetPeg(3).RadiusX, 1e-6f);
            AssertNoPinch(spine);

            for (int i = 0; i <= 40; i++)
                Assert.That(spine.Sample(i / 40f).RadiusX, Is.GreaterThan(0f));
        }

        [Test]
        public void DraggingTheHeadFarBehindTheTailCannotCrossOrOverstretch()
        {
            BodySpine spine = Straight(6);
            Vector3 neck = spine.GetPeg(4).Position;
            Vector3 head = spine.GetPeg(5).Position;
            // A mouse drag: many small moves toward a point far behind the tail.
            var target = new Vector3(0f, 0.1f, -2f);
            for (int step = 1; step <= 40; step++) spine.MovePeg(5, Vector3.Lerp(head, target, step / 40f));

            AssertChainHolds(spine);
            for (int i = 1; i < spine.PegCount; i++)
                Assert.GreaterOrEqual(spine.GetPeg(i).Position.z, spine.GetPeg(i - 1).Position.z - 1e-4f, "pegs keep their order tail to head");
            Assert.GreaterOrEqual(spine.GetPeg(5).Position.z, spine.GetPeg(0).Position.z, "the head never ends up behind the tail");
            Assert.Greater(Vector3.Distance(spine.GetPeg(4).Position, neck), 0.5f, "the neighbours were pulled along");

            // One big jump the other way can't stretch any link past the limit either.
            spine.MovePeg(5, new Vector3(0f, 0f, 3f));
            AssertChainHolds(spine);
            Assert.AreEqual(3f, spine.GetPeg(5).Position.z, 1e-4f);
            Assert.LessOrEqual(spine.GetPeg(5).Position.z - spine.GetPeg(4).Position.z, spine.MaxLink + 1e-4f);
        }

        [Test]
        public void ChainLimitsComeFromTheStarterSpacing()
        {
            BodySpine spine = Straight(4);
            Assert.AreEqual(0.2f, spine.RestLink, 1e-5f);
            Assert.AreEqual(0.2f * BodySpine.MinLinkRatio, spine.MinLink, 1e-5f);
            Assert.AreEqual(0.2f * BodySpine.MaxLinkRatio, spine.MaxLink, 1e-5f);
            spine.MovePeg(3, new Vector3(0f, 0f, 2f));
            Assert.AreEqual(0.2f, spine.RestLink, 1e-5f, "stretching does not raise the limits");
            Assert.AreEqual(0.2f, spine.Clone().RestLink, 1e-5f);

            foreach (SpeciesId species in new[] { SpeciesId.Dragonfly, SpeciesId.Moth, SpeciesId.PrayingMantis })
            {
                BodySpine starter = CreatureTemplate.SpineFor(species);
                AssertChainHolds(starter);
                AssertNoPinch(starter);
            }
        }

        [Test]
        public void PegMovesKeepTheExtentAndTheChain()
        {
            BodySpine spine = Straight(4);
            spine.MovePeg(3, new Vector3(0f, 0f, 100f));
            Assert.LessOrEqual(spine.GetPeg(3).Position.z, BodySpine.MaxExtent);
            AssertChainHolds(spine);

            spine.MovePeg(1, spine.GetPeg(2).Position);
            AssertChainHolds(spine);

            spine.MovePeg(0, new Vector3(0f, 2f, -2f));
            AssertChainHolds(spine);
            Assert.AreEqual(new Vector3(0f, 2f, -2f), spine.GetPeg(0).Position, "the dragged peg goes where it is put");
        }

        [Test]
        public void TwistIsAlwaysZeroEvenForOldFiles()
        {
            const string json = "{\"species\":0,\"spine\":{\"pegs\":[" +
                "{\"position\":{\"x\":0,\"y\":0,\"z\":0},\"radiusX\":0.1,\"radiusY\":0.06,\"twistDeg\":90}," +
                "{\"position\":{\"x\":0,\"y\":0,\"z\":0.2},\"radiusX\":0.1,\"radiusY\":0.06,\"twistDeg\":-170}," +
                "{\"position\":{\"x\":0,\"y\":0,\"z\":0.4},\"radiusX\":0.1,\"radiusY\":0.06,\"twistDeg\":45}]}}";
            Assert.IsTrue(CreatureBlueprintJson.TryLoad(json, out CreatureBlueprint loaded));
            for (int i = 0; i <= 10; i++)
            {
                BodySpineSample s = loaded.Spine.Sample(i / 10f);
                Assert.AreEqual(1f, s.Right.x, 1e-4f, "no roll: right stays +X");
                Assert.AreEqual(1f, s.Up.y, 1e-4f, "no roll: up stays +Y");
            }
            string saved = CreatureBlueprintJson.Save(loaded);
            StringAssert.DoesNotContain("twist", saved, "twist is no longer written");
            Assert.AreEqual(0.2f, loaded.Spine.RestLink, 1e-5f, "an old file's rest link is measured from its pegs");
            StringAssert.Contains("restLink", saved);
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

        /// <summary>Every link inside the chain limits, never pointing back toward the tail, and no joint bent past the limit.</summary>
        internal static void AssertChainHolds(BodySpine spine)
        {
            float min = spine.MinLink, max = spine.MaxLink;
            for (int i = 1; i < spine.PegCount; i++)
            {
                Vector3 link = spine.GetPeg(i).Position - spine.GetPeg(i - 1).Position;
                Assert.That(link.magnitude, Is.InRange(min - 1e-4f, max + 1e-4f), $"link {i} length");
                Assert.GreaterOrEqual(link.z, -1e-4f, $"link {i} folds back toward the tail");
                if (i >= 2)
                {
                    Vector3 before = spine.GetPeg(i - 1).Position - spine.GetPeg(i - 2).Position;
                    Assert.LessOrEqual(Vector3.Angle(before, link), BodySpine.MaxBendDeg + 0.1f, $"joint {i - 1} bend");
                }
            }
        }

        /// <summary>Every pair of neighbours keeps the radius ratio, on both axes.</summary>
        internal static void AssertNoPinch(BodySpine spine)
        {
            for (int i = 1; i < spine.PegCount; i++)
            {
                BodyPeg a = spine.GetPeg(i - 1), b = spine.GetPeg(i);
                float r = BodySpine.NeighborRadiusRatio - 1e-5f;
                Assert.GreaterOrEqual(a.RadiusX, b.RadiusX * r, $"pinch X at {i - 1}");
                Assert.GreaterOrEqual(b.RadiusX, a.RadiusX * r, $"pinch X at {i}");
                Assert.GreaterOrEqual(a.RadiusY, b.RadiusY * r, $"pinch Y at {i - 1}");
                Assert.GreaterOrEqual(b.RadiusY, a.RadiusY * r, $"pinch Y at {i}");
            }
        }
    }
}
