using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    /// <summary>Creature editor polish: scroll never leaks to the camera at peg limits, legs reach the floor, the walk gait alternates, and undo.</summary>
    public class CreatureEditorPolishTests
    {
        private const float LegSize = 0.5f;

        // ---------- Scroll at peg limits ----------

        [Test]
        public void ScrollOverMaxedOrClampedPegStillRoutesOnlyToPeg()
        {
            var state = new CreatureEditorState(SpeciesId.Dragonfly);
            const int peg = 4;
            for (int i = 0; i < 80; i++) Assert.IsTrue(state.ScrollPeg(peg, 3f), "every notch is spent on the peg");
            Assert.AreEqual(BodySpine.MaxRadius, state.Blueprint.Spine.GetPeg(peg).RadiusX, 1e-4f, "grown to the limit");

            Assert.IsTrue(state.ScrollPeg(peg, 3f, out bool resized), "a maxed peg still takes the notch");
            Assert.IsFalse(resized, "but nothing changes");
            foreach (float delta in new[] { 120f, 360f, -120f })
            {
                Assert.AreEqual(CreatureScrollTarget.Peg, CreatureScrollRouter.Route(delta, false, true, true, false), "pointer on the maxed peg");
                Assert.AreEqual(CreatureScrollTarget.Peg, CreatureScrollRouter.Route(delta, false, false, true, true), "pointer slipped off, lock held");
                Assert.AreEqual(CreatureScrollTarget.Peg, CreatureScrollRouter.Route(delta, false, true, true, true));
            }

            for (int i = 0; i < 120; i++) Assert.IsTrue(state.ScrollPeg(peg, -3f));
            float smallest = state.Blueprint.Spine.GetPeg(peg).RadiusX;
            Assert.GreaterOrEqual(smallest, BodySpine.MinRadius, "shrunk to its limit (radius floor or neighbour ratio)");
            Assert.IsTrue(state.ScrollPeg(peg, -3f, out resized));
            Assert.IsFalse(resized);
            Assert.AreEqual(smallest, state.Blueprint.Spine.GetPeg(peg).RadiusX, 1e-6f);
            Assert.AreEqual(CreatureScrollTarget.Peg, CreatureScrollRouter.Route(-120f, false, false, true, true), "a clamped small peg keeps the wheel");

            // The lock never steals the wheel from a panel, nor from the camera when pegs are hidden or nothing is locked.
            Assert.AreEqual(CreatureScrollTarget.Ui, CreatureScrollRouter.Route(120f, true, false, true, true));
            Assert.AreEqual(CreatureScrollTarget.Camera, CreatureScrollRouter.Route(120f, false, false, false, true));
            Assert.AreEqual(CreatureScrollTarget.Camera, CreatureScrollRouter.Route(120f, false, false, true, false));
            Assert.IsFalse(state.ScrollPeg(99, 1f), "no such peg");
        }

        // ---------- Leg grounding ----------

        [Test]
        public void FeetLandOnTheGroundAcrossBodyHeights()
        {
            foreach (float height in new[] { 0.06f, 0.15f, 0.3f, 0.6f, 1.0f, 1.8f })
            {
                foreach (float side in new[] { 1f, -1f })
                {
                    var hip = new Vector3(0.1f * side, height, 0.25f);
                    CreatureLegPose leg = CreatureLegGrounding.Solve(hip, new Vector3(side, -0.2f, 0f), Vector3.forward, 0f, LegSize);
                    Assert.AreEqual(0f, leg.Foot.y, 1e-5f, "foot on the floor at height " + height);
                    Assert.IsTrue(leg.Planted);
                    Assert.AreEqual(hip, leg.Hip, "the leg stays attached to the body");
                    Assert.AreEqual(hip.z, leg.Foot.z, 1e-5f, "rest stance splays sideways only");
                    Assert.Greater(leg.Foot.x * side, hip.x * side, "foot splays outward on its own side");
                    Assert.GreaterOrEqual(leg.Reach, CreatureLegGrounding.MinLength * LegSize - 1e-4f);
                    Assert.LessOrEqual(leg.Reach, CreatureLegGrounding.MaxLength * LegSize + 1e-4f);
                    Assert.AreEqual(leg.Femur, leg.Tibia, 1e-4f, "two equal segments");
                    Assert.Greater(leg.Femur + leg.Tibia, leg.Reach, "the knee bends");
                    Assert.Greater(leg.Knee.y, Mathf.Min(hip.y, leg.Foot.y), "knee raised");
                }
            }
        }

        [Test]
        public void LegsStretchAsTheBodyRisesAndStayPlantedWhenItSquats()
        {
            float last = 0f;
            for (float h = 0.1f; h <= 1.5f; h += 0.1f)
            {
                float reach = CreatureLegGrounding.Solve(new Vector3(0.1f, h, 0f), Vector3.right, Vector3.forward, 0f, LegSize).Reach;
                Assert.Greater(reach, last, "higher body, longer leg");
                last = reach;
            }

            // Dragged below the minimum clearance (even through the floor): feet stay planted on y = 0.
            foreach (float h in new[] { 0.02f, 0f, -0.04f })
            {
                CreatureLegPose squat = CreatureLegGrounding.Solve(new Vector3(0.1f, h, 0f), Vector3.right, Vector3.forward, 0f, LegSize);
                Assert.AreEqual(0f, squat.Foot.y, 1e-5f);
                Assert.IsTrue(squat.Planted);
                Assert.GreaterOrEqual(squat.Reach, CreatureLegGrounding.MinLength * LegSize - 1e-4f, "the leg never collapses");
            }

            // Out of reach: the leg hangs at full length instead of detaching.
            CreatureLegPose high = CreatureLegGrounding.Solve(new Vector3(0f, 50f, 0f), Vector3.right, Vector3.forward, 0f, LegSize);
            Assert.IsTrue(high.OverReach);
            Assert.IsFalse(high.Planted);
            Assert.AreEqual(CreatureLegGrounding.MaxLength * LegSize, high.Reach, 1e-3f);

            // A leg under the belly (outward straight down) still picks a side.
            CreatureLegPose belly = CreatureLegGrounding.Solve(new Vector3(0f, 0.3f, 0f), Vector3.down, Vector3.forward, 0f, LegSize, 0f, 0f, Vector3.left);
            Assert.AreEqual(0f, belly.Foot.y, 1e-5f);
            Assert.Less(belly.Foot.x, 0f);
        }

        [Test]
        public void LegsOnARealBodyReachTheFloorWhenPegsAreRaisedOrLowered()
        {
            const float stand = 0.3f;
            var state = new CreatureEditorState(SpeciesId.Dragonfly) { MirrorNewParts = true };
            Assert.GreaterOrEqual(state.PlacePart("df_basket_legs", 0.62f, 120f), 0);
            var placements = new List<PartPlacement>();
            foreach (float lift in new[] { -0.2f, 0f, 0.25f, 0.6f })
            {
                for (int i = 0; i < state.Blueprint.Spine.PegCount; i++)
                {
                    Vector3 p = CreatureTemplate.SpineFor(SpeciesId.Dragonfly).GetPeg(i).Position;
                    state.MovePeg(i, p + Vector3.up * lift);
                }
                state.Blueprint.ExpandPlacements(placements);
                Assert.AreEqual(2, placements.Count, "a mirrored pair");
                foreach (PartPlacement placement in placements)
                {
                    Pose pose = CreatureBodyMeshBuilder.PartPose(state.Blueprint.Spine, placement);
                    Vector3 hip = pose.position + Vector3.up * stand;
                    CreatureLegPose leg = CreatureLegGrounding.Solve(hip, pose.rotation * Vector3.up, Vector3.forward, 0f, LegSize);
                    Assert.AreEqual(0f, leg.Foot.y, 1e-5f, "body lifted " + lift);
                    Assert.AreEqual(Mathf.Sign(hip.x), Mathf.Sign(leg.Foot.x), "each twin stands on its own side");
                }
            }
        }

        // ---------- Walk gait ----------

        [Test]
        public void MirroredTwinsStepInOppositePhaseAndOnlyForward()
        {
            float period = 1f / CreatureWalkGait.CyclesPerSecond;
            const float dt = 0.002f;
            int swingSamples = 0;
            for (float t = 0.01f; t < period * 2f; t += 0.013f)
            {
                CreatureFootStep left = CreatureWalkGait.Foot(t, 0, false);
                CreatureFootStep right = CreatureWalkGait.Foot(t, 0, true);
                Assert.AreEqual(0.5f, Mathf.Repeat(right.Phase - left.Phase, 1f), 1e-4f, "twins half a cycle apart");
                CreatureFootStep later = CreatureWalkGait.Foot(t + period * 0.5f, 0, false);
                Assert.AreEqual(later.Forward, right.Forward, 1e-4f, "the right foot repeats the left half a cycle later");
                Assert.AreEqual(later.Lift, right.Lift, 1e-4f);
                if (Mathf.Abs(left.Phase - CreatureWalkGait.SwingFraction) > 0.01f && left.Phase > 0.01f && left.Phase < 0.99f)
                    Assert.AreNotEqual(left.Swinging, right.Swinging, "one twin steps while the other is planted");

                // A stepping foot only ever moves forward (+Z) and lifts; a planted one stays on the ground.
                CreatureFootStep next = CreatureWalkGait.Foot(t + dt, 0, false);
                if (left.Swinging && next.Swinging)
                {
                    swingSamples++;
                    Assert.GreaterOrEqual(next.Forward, left.Forward, "steps go forward, never back");
                    Assert.GreaterOrEqual(left.Lift, 0f);
                }
                else if (!left.Swinging) Assert.AreEqual(0f, left.Lift, "planted feet touch the ground");
            }
            Assert.Greater(swingSamples, 10);
        }

        [Test]
        public void NeighbouringLegPairsAlternateFrontToBack()
        {
            for (float t = 0f; t < 2f; t += 0.07f)
            {
                float front = CreatureWalkGait.Phase(t, 0, false);
                Assert.AreEqual(0.5f, Mathf.Repeat(CreatureWalkGait.Phase(t, 1, false) - front, 1f), 1e-4f, "middle pair opposite the front");
                Assert.AreEqual(0f, Mathf.Repeat(CreatureWalkGait.Phase(t, 2, false) - front + 1e-6f, 1f), 1e-3f, "back pair with the front");
                // Tripod: front-left, middle-right and back-left move together.
                Assert.AreEqual(front, CreatureWalkGait.Phase(t, 1, true), 1e-4f);
            }

            var ranks = new List<int>();
            CreatureWalkGait.RankFrontToBack(new[] { 0.3f, 0.7f, 0.5f, 0.705f }, ranks);
            CollectionAssert.AreEqual(new[] { 2, 0, 1, 0 }, ranks, "front first; legs on one row share a rank");
        }

        [Test]
        public void WalkStepMovesTheFootAlongBodyForwardOnly()
        {
            var hip = new Vector3(0.12f, 0.35f, 0.2f);
            Vector3 forward = Quaternion.Euler(0f, 30f, 0f) * Vector3.forward;
            CreatureLegPose rest = CreatureLegGrounding.Solve(hip, Vector3.right, forward, 0f, LegSize);
            CreatureFootStep step = CreatureWalkGait.Foot(0.2f, 0, false);
            Assert.IsTrue(step.Swinging);
            CreatureLegPose moving = CreatureLegGrounding.Solve(hip, Vector3.right, forward, 0f, LegSize, step.Forward, step.Lift);
            Vector3 delta = moving.Foot - rest.Foot;
            Vector3 flat = new Vector3(delta.x, 0f, delta.z);
            Assert.AreEqual(step.Forward * LegSize, Vector3.Dot(flat, forward), 1e-4f);
            Assert.AreEqual(0f, Vector3.Cross(forward, flat).magnitude, 1e-4f, "no sideways motion");
            Assert.AreEqual(step.Lift * LegSize, moving.Foot.y, 1e-4f, "lifted while stepping");
            Assert.IsFalse(moving.Planted);
        }

        // ---------- Undo ----------

        [Test]
        public void GestureCommitsOneStepOnlyWhenTheCreatureChanged()
        {
            var state = new CreatureEditorState(SpeciesId.Moth);
            var history = new CreatureUndoHistory();
            Assert.IsTrue(history.BeginGesture(state));
            Assert.IsFalse(history.BeginGesture(state), "a gesture is already open");
            state.SelectPeg(2);
            Assert.IsFalse(history.CommitGesture(state), "selecting is not an edit");
            Assert.AreEqual(0, history.UndoCount);

            float before = state.Blueprint.Spine.GetPeg(2).Position.y;
            history.BeginGesture(state);
            for (int i = 0; i < 30; i++) state.MovePeg(2, state.Blueprint.Spine.GetPeg(2).Position + Vector3.up * 0.005f);
            Assert.IsTrue(history.CommitGesture(state));
            Assert.AreEqual(1, history.UndoCount, "a whole drag is one step");

            // A scroll burst: many notches, one step.
            history.BeginGesture(state);
            for (int i = 0; i < 12; i++) state.ScrollPeg(3, 1f);
            history.CommitGesture(state);
            Assert.AreEqual(2, history.UndoCount);

            Assert.IsTrue(history.Undo(state));
            Assert.IsTrue(history.Undo(state));
            Assert.AreEqual(before, state.Blueprint.Spine.GetPeg(2).Position.y, 1e-5f, "back to before the drag");
            Assert.AreEqual(2, history.RedoCount);
            Assert.IsFalse(history.Undo(state), "nothing left");

            Assert.IsTrue(history.Redo(state));
            Assert.Greater(state.Blueprint.Spine.GetPeg(2).Position.y, before);
            history.Do(state, () => state.AddPeg());
            Assert.AreEqual(0, history.RedoCount, "a new action clears redo");
        }

        [Test]
        public void InstantActionsAndSymmetryAreUndoable()
        {
            var state = new CreatureEditorState(SpeciesId.Dragonfly);
            var history = new CreatureUndoHistory();
            int index = -1;
            history.Do(state, () => (index = state.PlacePart("df_basket_legs", 0.6f, 90f)) >= 0);
            history.Do(state, () => state.PaintSelected(new Color32(200, 30, 30, 255)));
            history.Do(state, () => state.SetBodyPattern("df_blue_sheen"));
            history.Do(state, () =>
            {
                state.MirrorNewParts = !state.MirrorNewParts;
                return true;
            });
            history.Do(state, state.DeleteSelected);
            Assert.IsFalse(history.Do(state, state.DeleteSelected), "nothing selected");
            Assert.AreEqual(5, history.UndoCount, "a failed action records nothing");

            history.Undo(state);
            Assert.AreEqual(1, state.Blueprint.AttachmentCount, "delete undone");
            history.Undo(state);
            Assert.IsTrue(state.MirrorNewParts, "symmetry toggle undone");
            history.Undo(state);
            Assert.AreEqual(CreatureBodyPattern.PlainId, state.Blueprint.BodyPatternId);
            history.Undo(state);
            Assert.IsFalse(state.Blueprint.Attachments[0].UseCustomColor);
            history.Undo(state);
            Assert.AreEqual(0, state.Blueprint.AttachmentCount);

            history.Do(state, () =>
            {
                state.SwitchSpecies(SpeciesId.PrayingMantis);
                return true;
            });
            history.Undo(state);
            Assert.AreEqual(SpeciesId.Dragonfly, state.Species, "species reset undone");
        }

        [Test]
        public void HistoryKeepsTheNewestFiftySteps()
        {
            var state = new CreatureEditorState(SpeciesId.Dragonfly);
            var history = new CreatureUndoHistory();
            Assert.AreEqual(50, history.Capacity);
            for (int i = 0; i < 70; i++) history.Do(state, () => state.ScrollPeg(4, i % 2 == 0 ? 1f : -0.5f));
            Assert.AreEqual(50, history.UndoCount);
            int undone = 0;
            while (history.Undo(state)) undone++;
            Assert.AreEqual(50, undone);

            var tiny = new CreatureUndoHistory(2);
            for (int i = 0; i < 5; i++) tiny.Do(state, () => state.ScrollPeg(4, 1f));
            Assert.AreEqual(2, tiny.UndoCount);
        }

        [Test]
        public void RestoreKeepsAValidSelectionAndIsIndependentOfTheSnapshot()
        {
            var state = new CreatureEditorState(SpeciesId.Dragonfly);
            var history = new CreatureUndoHistory();
            state.SelectPeg(3);
            history.Do(state, () => state.ScrollPeg(3, 2f));
            history.Undo(state);
            Assert.AreEqual(CreatureEditorSelection.Peg, state.Selection);
            Assert.AreEqual(3, state.SelectedIndex);

            // Editing after an undo must not alter the stored redo snapshot.
            float redoRadius = 0f;
            history.Redo(state);
            redoRadius = state.Blueprint.Spine.GetPeg(3).RadiusX;
            history.Undo(state);
            state.Blueprint.Spine.ResizePeg(3, 0.4f, 0.4f);
            history.Redo(state);
            Assert.AreEqual(redoRadius, state.Blueprint.Spine.GetPeg(3).RadiusX, 1e-5f);

            history.Do(state, () => state.AddPeg());
            state.SelectPeg(state.Blueprint.Spine.PegCount - 1);
            history.Undo(state);
            Assert.AreEqual(CreatureEditorSelection.None, state.Selection, "a selection past the end is dropped");
        }
    }
}
