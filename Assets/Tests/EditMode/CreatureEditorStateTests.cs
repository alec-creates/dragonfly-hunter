using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class CreatureEditorStateTests
    {
        [Test]
        public void StartsWithABareSpeciesBody()
        {
            var state = new CreatureEditorState(SpeciesId.Moth);
            Assert.AreEqual(SpeciesId.Moth, state.Species);
            Assert.AreEqual(0, state.Blueprint.AttachmentCount);
            Assert.AreEqual(CreatureTemplate.SpineFor(SpeciesId.Moth).PegCount, state.Blueprint.Spine.PegCount);
            Assert.AreEqual(CreatureEditorSelection.None, state.Selection);
        }

        [Test]
        public void SwitchingSpeciesLoadsThatStarterAndClearsSelection()
        {
            var state = new CreatureEditorState();
            state.PlacePart("df_compound_eyes", 0.9f, 60f);
            state.Arm("df_clear_wings");
            int structure = state.StructureRevision;
            state.SwitchSpecies(SpeciesId.PrayingMantis);
            Assert.AreEqual(SpeciesId.PrayingMantis, state.Species);
            Assert.AreEqual(0, state.Blueprint.AttachmentCount);
            Assert.AreEqual(CreatureEditorSelection.None, state.Selection);
            Assert.IsNull(state.ArmedPartId);
            Assert.Greater(state.StructureRevision, structure);
        }

        [Test]
        public void MirrorOnPlacesPairsAndOffPlacesSinglesWithNoSlotCap()
        {
            var state = new CreatureEditorState();
            state.MirrorNewParts = true;
            for (int i = 0; i < 4; i++) state.PlacePart("df_compound_eyes", 0.85f + i * 0.02f, 40f + i * 10f);
            Assert.AreEqual(8, state.Blueprint.CountPlaced("df_compound_eyes"), "8 eyes from 4 mirrored placements");

            state.MirrorNewParts = false;
            for (int i = 0; i < 3; i++) state.PlacePart("df_clear_wings", 0.6f, 20f + i * 30f);
            Assert.AreEqual(3, state.Blueprint.CountPlaced("df_clear_wings"), "3 single wings");
            Assert.AreEqual(11, state.Blueprint.PlacementCount);
        }

        [Test]
        public void PlacingSelectsTheNewPartAndArmedPartsStayArmed()
        {
            var state = new CreatureEditorState();
            Assert.AreEqual(-1, state.PlaceArmed(0.5f, 90f), "nothing armed");
            Assert.IsTrue(state.Arm("mo_scaled_wings"));
            int first = state.PlaceArmed(0.5f, 90f);
            int second = state.PlaceArmed(0.55f, 80f);
            Assert.AreEqual(0, first);
            Assert.AreEqual(1, second);
            Assert.AreEqual("mo_scaled_wings", state.ArmedPartId);
            Assert.AreEqual(CreatureEditorSelection.Part, state.Selection);
            Assert.AreEqual(1, state.SelectedIndex);
            Assert.IsTrue(state.Arm("mo_scaled_wings"), "arming the armed part toggles it off");
            Assert.IsNull(state.ArmedPartId);
            Assert.IsFalse(state.Arm("not_a_part"));
            Assert.AreEqual(-1, state.PlacePart("not_a_part", 0.5f, 0f));
        }

        [Test]
        public void SelectedPartCanBeMovedScaledRotatedMirroredPaintedAndDeleted()
        {
            var state = new CreatureEditorState();
            state.MirrorNewParts = false;
            state.PlacePart("df_hunter_jaws", 0.9f, 180f);
            Assert.IsTrue(state.MoveSelectedPart(0.8f, 100f));
            Assert.AreEqual(0.8f, state.SelectedPart.SpineT, 1e-6f);
            Assert.AreEqual(100f, state.SelectedPart.AngleDeg, 1e-6f);

            Assert.IsTrue(state.SetSelectedScale(2.5f));
            Assert.AreEqual(2.5f, state.SelectedPart.Scale, 1e-6f);
            Assert.IsTrue(state.SetSelectedScale(99f));
            Assert.AreEqual(PartAttachment.MaxScale, state.SelectedPart.Scale, 1e-6f);

            Assert.IsTrue(state.SetSelectedRotation(new Vector3(10f, 20f, 30f)));
            Assert.AreEqual(new Vector3(10f, 20f, 30f), state.SelectedPart.LocalEuler);
            Assert.IsTrue(state.SetSelectedOffset(0.05f));
            Assert.AreEqual(0.05f, state.SelectedPart.SurfaceOffset, 1e-6f);

            int structure = state.StructureRevision;
            Assert.IsTrue(state.ToggleSelectedMirror());
            Assert.IsTrue(state.SelectedPart.Mirrored);
            Assert.AreEqual(2, state.SelectedPart.PlacementCount);
            Assert.Greater(state.StructureRevision, structure);

            Assert.IsTrue(state.PaintSelected(new Color32(200, 10, 20, 128)));
            Assert.IsTrue(state.SelectedPart.UseCustomColor);
            Assert.AreEqual(new Color32(200, 10, 20, 255), state.SelectedPart.Color);
            Assert.IsTrue(state.ClearSelectedColor());
            Assert.IsFalse(state.SelectedPart.UseCustomColor);
            Assert.IsFalse(state.ClearSelectedColor(), "already clear");

            Assert.IsTrue(state.DeleteSelected());
            Assert.AreEqual(0, state.Blueprint.AttachmentCount);
            Assert.AreEqual(CreatureEditorSelection.None, state.Selection);
            Assert.IsFalse(state.DeleteSelected());
        }

        [Test]
        public void DraggingTheMirrorCopyMovesTheOriginalToTheReflectedAngle()
        {
            var state = new CreatureEditorState();
            state.PlacePart("df_clear_wings", 0.6f, 80f);
            Assert.IsTrue(state.MoveSelectedPart(0.62f, 290f, grabbedMirrorCopy: true));
            Assert.AreEqual(70f, state.SelectedPart.AngleDeg, 1e-4f);

            var placements = new List<PartPlacement>();
            state.Blueprint.ExpandPlacements(placements);
            Assert.AreEqual(2, placements.Count);
            Assert.AreEqual(290f, placements[1].AngleDeg, 1e-4f);
        }

        [Test]
        public void SlidingAPairOntoTheMidlineRebuildsVisuals()
        {
            var state = new CreatureEditorState();
            state.PlacePart("df_compound_eyes", 0.9f, 45f);
            int structure = state.StructureRevision;
            state.MoveSelectedPart(0.9f, 0f);
            Assert.AreEqual(1, state.SelectedPart.PlacementCount);
            Assert.Greater(state.StructureRevision, structure);
            structure = state.StructureRevision;
            int revision = state.Revision;
            state.MoveSelectedPart(0.88f, 0f);
            Assert.AreEqual(structure, state.StructureRevision, "a plain move only re-poses");
            Assert.Greater(state.Revision, revision);
        }

        [Test]
        public void PegCommandsShapeTheSpine()
        {
            var state = new CreatureEditorState();
            int pegs = state.Blueprint.Spine.PegCount;
            Assert.IsFalse(state.SetSelectedPegShape(0.1f, 0.1f), "no peg selected");
            Assert.IsTrue(state.SelectPeg(3));
            Assert.IsTrue(state.SetSelectedPegShape(0.2f, 0.15f));
            BodyPeg peg = state.SelectedPeg;
            Assert.AreEqual(0.2f, peg.RadiusX, 1e-6f);
            Assert.AreEqual(0.15f, peg.RadiusY, 1e-6f);
            state.SetSelectedPegShape(5f, -1f);
            Assert.AreEqual(BodySpine.MaxRadius, peg.RadiusX, 1e-6f);
            float widestNeighbourY = Mathf.Max(state.Blueprint.Spine.GetPeg(2).RadiusY, state.Blueprint.Spine.GetPeg(4).RadiusY);
            Assert.AreEqual(widestNeighbourY * BodySpine.NeighborRadiusRatio, peg.RadiusY, 1e-6f, "can't pinch below the neighbour ratio");

            Assert.IsTrue(state.AddPeg());
            Assert.AreEqual(pegs + 1, state.Blueprint.Spine.PegCount);
            Assert.AreEqual(4, state.SelectedIndex, "new peg goes after the selected one and is selected");

            Assert.IsTrue(state.RemoveSelectedPeg());
            Assert.AreEqual(pegs, state.Blueprint.Spine.PegCount);
            Assert.AreEqual(4, state.SelectedIndex);
        }

        [Test]
        public void PegCountStaysInsideTheSpineLimits()
        {
            var state = new CreatureEditorState(SpeciesId.Moth);
            state.ClearSelection();
            while (state.AddPeg()) { }
            Assert.AreEqual(BodySpine.MaxPegs, state.Blueprint.Spine.PegCount);
            state.SelectPeg(0);
            while (state.RemoveSelectedPeg()) { }
            Assert.AreEqual(BodySpine.MinPegs, state.Blueprint.Spine.PegCount);
            Assert.IsFalse(state.DeleteSelected(), "delete on a peg at the minimum does nothing");
        }

        [Test]
        public void SymmetricPegDragsStayOnTheMidline()
        {
            var state = new CreatureEditorState();
            state.SelectPeg(2);
            Assert.IsTrue(state.MoveSelectedPeg(new Vector3(0.3f, 0.2f, -0.6f)));
            Assert.AreEqual(0f, state.SelectedPeg.Position.x);
            Assert.AreEqual(0.2f, state.SelectedPeg.Position.y, 1e-5f);

            state.KeepBodySymmetric = false;
            state.MoveSelectedPeg(new Vector3(0.1f, 0.2f, -0.6f));
            Assert.AreEqual(0.1f, state.SelectedPeg.Position.x, 1e-5f);
        }

        [Test]
        public void PartsFollowTheMorphedBody()
        {
            var state = new CreatureEditorState();
            state.PlacePart("df_compound_eyes", 0.9f, 60f);
            var placements = new List<PartPlacement>();
            state.Blueprint.ExpandPlacements(placements);
            Pose before = CreatureBodyMeshBuilder.PartPose(state.Blueprint.Spine, placements[0]);

            state.SelectPeg(state.Blueprint.Spine.PegCount - 2);
            state.SetSelectedPegShape(0.3f, 0.25f);
            Pose after = CreatureBodyMeshBuilder.PartPose(state.Blueprint.Spine, placements[0]);
            BodySurfacePoint surface = CreatureBodyMeshBuilder.EvaluateSurface(state.Blueprint.Spine, 0.9f, 60f);
            Assert.Greater(Vector3.Distance(before.position, after.position), 0.01f);
            Assert.Less(Vector3.Distance(surface.Position, after.position), 1e-5f, "still flush on the new surface");
        }

        [Test]
        public void LoadEditsASanitizedCopyAndBodyColoursChange()
        {
            CreatureBlueprint source = CreatureTemplate.Create(SpeciesId.Moth);
            source.AddAttachment(new PartAttachment("mo_soft_eyes", 0.9f, 50f, true));
            var state = new CreatureEditorState();
            state.SelectPeg(1);
            Assert.IsTrue(state.Load(source));
            Assert.AreEqual(SpeciesId.Moth, state.Species);
            Assert.AreEqual(CreatureEditorSelection.None, state.Selection);
            state.PlacePart("mo_soft_eyes", 0.5f, 90f);
            Assert.AreEqual(1, source.AttachmentCount, "the loaded blueprint itself is not edited");
            Assert.IsFalse(state.Load(null));

            state.SetBodyBaseColor(new Color32(1, 2, 3, 0));
            state.SetBodyAccentColor(new Color32(4, 5, 6, 255));
            Assert.AreEqual(new Color32(1, 2, 3, 255), state.Blueprint.BodyBaseColor);
            Assert.AreEqual(new Color32(4, 5, 6, 255), state.Blueprint.BodyAccentColor);
        }

        [Test]
        public void SelectionRejectsBadIndices()
        {
            var state = new CreatureEditorState();
            Assert.IsFalse(state.SelectPart(0));
            Assert.IsFalse(state.SelectPeg(-1));
            Assert.IsFalse(state.SelectPeg(99));
            Assert.IsNull(state.SelectedPart);
            Assert.IsNull(state.SelectedPeg);
            Assert.IsFalse(state.MoveSelectedPart(0.5f, 0f));
        }

        [Test]
        public void PaletteListsEveryCatalogPartByCategory()
        {
            var parts = new List<CatalogPart>();
            int total = 0;
            foreach (PartSlot slot in CreatureEditorPalette.Categories)
            {
                CreatureEditorPalette.PartsIn(slot, parts);
                Assert.Greater(parts.Count, 0, slot.ToString());
                foreach (CatalogPart p in parts) Assert.AreEqual(slot, p.Slot);
                total += parts.Count;
            }
            var patterns = new List<string>();
            CreatureEditorPalette.Patterns(patterns);
            Assert.AreEqual(PartCatalog.All.Length, total + patterns.Count - 1, "sandbox: every part is browsable, Coloration as body patterns");
            CollectionAssert.DoesNotContain(CreatureEditorPalette.Categories, PartSlot.Coloration, "patterns are painted, never placed");
            Assert.AreEqual("Patterns", CreatureEditorPalette.CategoryLabel(PartSlot.Coloration));
            Assert.AreEqual("Wings", CreatureEditorPalette.CategoryLabel(PartSlot.Wings));
        }

        [Test]
        public void MirrorAngleReflectsAcrossTheMidline()
        {
            Assert.AreEqual(270f, CreatureEditorState.MirrorAngle(90f), 1e-6f);
            Assert.AreEqual(0f, CreatureEditorState.MirrorAngle(0f), 1e-6f);
            Assert.AreEqual(180f, CreatureEditorState.MirrorAngle(180f), 1e-6f);
        }
    }
}
