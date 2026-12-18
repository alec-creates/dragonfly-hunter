using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    /// <summary>Body patterns, scroll-wheel peg sizing and rotation ring maths for the Spore-style creature editor.</summary>
    public class CreatureEditorUxTests
    {
        private static readonly string[] PatternIds =
        {
            "df_blue_sheen", "df_iridescent_veins", "mo_mottled_brown", "mo_bark_camo", "mo_luna_eyespots", "ma_leaf_green", "ma_lichen_shell",
        };

        // ---------- bodyPatternId ----------

        [Test]
        public void BodyPatternRoundTripsThroughJson()
        {
            CreatureBlueprint original = CreatureTemplate.Create(SpeciesId.Moth);
            original.BodyPatternId = "mo_bark_camo";
            string json = CreatureBlueprintJson.Save(original);
            StringAssert.Contains("\"bodyPatternId\":\"mo_bark_camo\"", json);

            Assert.IsTrue(CreatureBlueprintJson.TryLoad(json, out CreatureBlueprint loaded));
            Assert.AreEqual("mo_bark_camo", loaded.BodyPatternId);
            Assert.AreEqual(json, CreatureBlueprintJson.Save(loaded), "saving again gives the same text");
            Assert.AreEqual("mo_bark_camo", loaded.Clone().BodyPatternId);
        }

        [Test]
        public void NewAndOlderBlueprintsArePlain()
        {
            Assert.AreEqual(CreatureBodyPattern.PlainId, CreatureTemplate.Create(SpeciesId.Dragonfly).BodyPatternId);
            Assert.IsTrue(CreatureBlueprintJson.TryLoad("{\"name\":\"Old\",\"species\":0}", out CreatureBlueprint old));
            Assert.AreEqual(CreatureBodyPattern.PlainId, old.BodyPatternId, "a file from before patterns loads plain");
        }

        [Test]
        public void UnknownOrNonColorationPatternIdsReadAsPlain()
        {
            Assert.AreEqual("", CreatureBlueprintJson.Load("{\"species\":1,\"bodyPatternId\":\"no_such_pattern\"}").BodyPatternId);
            Assert.AreEqual("", CreatureBlueprintJson.Load("{\"species\":1,\"bodyPatternId\":\"df_compound_eyes\"}").BodyPatternId, "eyes are not a pattern");
            var blueprint = new CreatureBlueprint { BodyPatternId = "ma_triangle_eyes" };
            Assert.AreEqual("", blueprint.BodyPatternId);
            blueprint.BodyPatternId = null;
            Assert.AreEqual("", blueprint.BodyPatternId);
        }

        [Test]
        public void OlderPlacedColorationPartsBecomeTheBodyPattern()
        {
            string json = "{\"species\":1,\"attachments\":[" +
                          "{\"partId\":\"mo_luna_eyespots\",\"spineT\":0.5,\"scale\":1}," +
                          "{\"partId\":\"mo_soft_eyes\",\"spineT\":0.9,\"scale\":1}," +
                          "{\"partId\":\"mo_bark_camo\",\"spineT\":0.3,\"scale\":1}]}";
            CreatureBlueprint blueprint = CreatureBlueprintJson.Load(json);
            Assert.AreEqual("mo_luna_eyespots", blueprint.BodyPatternId, "the first placed pattern is kept as the body pattern");
            foreach (PartAttachment a in blueprint.Attachments)
                Assert.AreNotEqual(PartSlot.Coloration, PartCatalog.Get(a.PartId).Slot, "no circle part is left on the body");
        }

        [Test]
        public void ColorationPartsCannotBePlaced()
        {
            var blueprint = CreatureTemplate.Create(SpeciesId.Dragonfly);
            Assert.IsFalse(blueprint.AddAttachment(new PartAttachment("df_blue_sheen", 0.5f, 0f, false)));
            var state = new CreatureEditorState();
            Assert.AreEqual(-1, state.PlacePart("df_blue_sheen", 0.5f, 0f));
            Assert.IsFalse(state.Arm("df_blue_sheen"));
            Assert.AreEqual(0, state.Blueprint.AttachmentCount);
            Assert.IsFalse(CreatureEditorState.IsPlaceable("df_blue_sheen"));
            Assert.IsTrue(CreatureEditorState.IsPlaceable("df_compound_eyes"));
        }

        [Test]
        public void StateSetsBodyPatternAndPaletteListsEveryPattern()
        {
            var state = new CreatureEditorState();
            int revision = state.Revision;
            Assert.IsTrue(state.SetBodyPattern("ma_lichen_shell"));
            Assert.AreEqual("ma_lichen_shell", state.Blueprint.BodyPatternId);
            Assert.Greater(state.Revision, revision);
            Assert.IsFalse(state.SetBodyPattern("ma_lichen_shell"), "same pattern again changes nothing");
            Assert.IsFalse(state.SetBodyPattern("df_compound_eyes"));
            Assert.IsTrue(state.SetBodyPattern(""));

            var patterns = new List<string>();
            CreatureEditorPalette.Patterns(patterns);
            Assert.AreEqual("", patterns[0], "plain first");
            CollectionAssert.AreEquivalent(PatternIds, patterns.GetRange(1, patterns.Count - 1));
            Assert.AreEqual("Plain", CreatureBodyPattern.NameFor(""));
            Assert.AreEqual("Bark Camo", CreatureBodyPattern.NameFor("mo_bark_camo"));
        }

        // ---------- Pattern generation ----------

        [Test]
        public void EveryColorationPartHasItsOwnPattern()
        {
            var kinds = new HashSet<CreatureBodyPatternKind>();
            foreach (string id in PatternIds)
            {
                CreatureBodyPatternKind kind = CreatureBodyPattern.KindFor(id);
                Assert.AreNotEqual(CreatureBodyPatternKind.Plain, kind, id);
                kinds.Add(kind);
            }
            Assert.AreEqual(PatternIds.Length, kinds.Count);
            Assert.AreEqual(CreatureBodyPatternKind.Plain, CreatureBodyPattern.KindFor(""));
            Assert.AreEqual(CreatureBodyPatternKind.Plain, CreatureBodyPattern.KindFor("nope"));
        }

        [Test]
        public void PlainPaintsTheBellyAccentAndTheBackBase()
        {
            BodySpine spine = CreatureTemplate.SpineFor(SpeciesId.Dragonfly);
            Mesh mesh = CreatureBodyMeshBuilder.Build(spine, 20, 12);
            try
            {
                var levels = new List<int>();
                int faces = CreatureBodyPattern.Apply(mesh, spine, "", levels);
                Assert.AreEqual(mesh.triangles.Length / 3, faces);
                Assert.AreEqual(faces, levels.Count);

                Vector3[] v = mesh.vertices;
                int[] tris = mesh.triangles;
                Vector2[] uv = mesh.uv;
                int checkedTop = 0, checkedBelly = 0;
                for (int f = 0; f < faces; f++)
                {
                    Vector3 n = Vector3.Cross(v[tris[f * 3 + 1]] - v[tris[f * 3]], v[tris[f * 3 + 2]] - v[tris[f * 3]]).normalized;
                    if (n.y > 0.9f) { Assert.AreEqual(0, levels[f], "top face is base"); checkedTop++; }
                    if (n.y < -0.9f) { Assert.AreEqual(CreatureBodyPattern.LevelCount - 1, levels[f], "belly face is accent"); checkedBelly++; }
                    // Each face points at its tone's palette texel, flat across the face.
                    for (int k = 0; k < 3; k++)
                    {
                        Assert.AreEqual(CreatureBodyPattern.TexelU(levels[f]), uv[tris[f * 3 + k]].x, 1e-5f);
                        Assert.AreEqual(0.5f, uv[tris[f * 3 + k]].y, 1e-5f);
                    }
                }
                Assert.Greater(checkedTop, 0);
                Assert.Greater(checkedBelly, 0);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void EveryPatternMixesTonesAcrossTheBodyAndIsRepeatable()
        {
            BodySpine spine = CreatureTemplate.SpineFor(SpeciesId.PrayingMantis);
            foreach (string id in PatternIds)
            {
                Mesh a = CreatureBodyMeshBuilder.Build(spine, 30, 12);
                Mesh b = CreatureBodyMeshBuilder.Build(spine, 30, 12);
                try
                {
                    var first = new List<int>();
                    var second = new List<int>();
                    CreatureBodyPattern.Apply(a, spine, id, first);
                    CreatureBodyPattern.Apply(b, spine, id, second);
                    CollectionAssert.AreEqual(first, second, id + " is deterministic");
                    var used = new HashSet<int>(first);
                    Assert.GreaterOrEqual(used.Count, 2, id + " uses both colours");
                    foreach (int level in used) Assert.That(level, Is.InRange(0, CreatureBodyPattern.LevelCount - 1));
                }
                finally
                {
                    Object.DestroyImmediate(a);
                    Object.DestroyImmediate(b);
                }
            }
        }

        [Test]
        public void PatternsMirrorLeftToRight()
        {
            BodySpine spine = CreatureTemplate.SpineFor(SpeciesId.Moth);
            for (float t = 0.1f; t < 0.95f; t += 0.2f)
            {
                for (float angle = 10f; angle < 180f; angle += 25f)
                {
                    Vector3 right = CreatureBodyMeshBuilder.EvaluateSurface(spine, t, angle).Position;
                    Vector3 left = CreatureBodyMeshBuilder.EvaluateSurface(spine, t, 360f - angle).Position;
                    float lr = CreatureBodyPattern.LateralAt(spine, t, right);
                    Assert.AreEqual(lr, CreatureBodyPattern.LateralAt(spine, t, left), 1e-4f);
                    Assert.AreEqual(angle / 180f, lr, 0.02f, "lateral runs 0 on the back to 1 on the belly");
                    foreach (string id in PatternIds)
                    {
                        CreatureBodyPatternKind kind = CreatureBodyPattern.KindFor(id);
                        Assert.AreEqual(CreatureBodyPattern.Level(kind, lr, t), CreatureBodyPattern.Level(kind, CreatureBodyPattern.LateralAt(spine, t, left), t));
                    }
                }
            }
        }

        [Test]
        public void PaletteBlendsBaseToAccentOpaque()
        {
            var baseColor = new Color32(0, 30, 60, 255);
            var accent = new Color32(240, 210, 180, 10);
            Color32[] palette = CreatureBodyPattern.PaletteColors(baseColor, accent);
            Assert.AreEqual(CreatureBodyPattern.LevelCount, palette.Length);
            Assert.AreEqual(new Color32(0, 30, 60, 255), palette[0]);
            Assert.AreEqual(new Color32(240, 210, 180, 255), palette[palette.Length - 1]);
            for (int i = 1; i < palette.Length; i++) Assert.Greater(palette[i].r, palette[i - 1].r);
        }

        // ---------- Scroll-wheel peg sizing ----------

        [Test]
        public void ScrollGrowsAndShrinksAPegsWidthAndHeightTogether()
        {
            var state = new CreatureEditorState();
            BodySpine spine = state.Blueprint.Spine;
            int index = spine.PegCount / 2;
            float rx = spine.GetPeg(index).RadiusX, ry = spine.GetPeg(index).RadiusY;

            Assert.IsTrue(state.ScrollPeg(index, 1f));
            Assert.AreEqual(rx * CreatureEditorState.PegScrollStep, spine.GetPeg(index).RadiusX, 1e-5f);
            Assert.AreEqual(ry * CreatureEditorState.PegScrollStep, spine.GetPeg(index).RadiusY, 1e-5f);
            Assert.AreEqual(CreatureEditorSelection.Peg, state.Selection);
            Assert.AreEqual(index, state.SelectedIndex);

            Assert.IsTrue(state.ScrollPeg(index, -1f));
            Assert.AreEqual(rx, spine.GetPeg(index).RadiusX, 1e-4f, "one notch down undoes one notch up");
            Assert.AreEqual(ry, spine.GetPeg(index).RadiusY, 1e-4f);

            Assert.IsFalse(state.ScrollPeg(-1, 1f));
            Assert.IsFalse(state.ScrollPeg(spine.PegCount, 1f));
            Assert.IsFalse(state.ScalePeg(index, 0f));
            Assert.IsFalse(state.ScalePeg(index, float.NaN));
        }

        [Test]
        public void ScrollingAPegKeepsNeighboursSmoothAndInLimits()
        {
            var state = new CreatureEditorState(SpeciesId.Moth);
            BodySpine spine = state.Blueprint.Spine;
            int index = spine.PegCount / 2;
            for (int i = 0; i < 40; i++) state.ScrollPeg(index, 3f);
            Assert.AreEqual(BodySpine.MaxRadius, spine.GetPeg(index).RadiusX, 1e-5f, "growth stops at the radius limit");
            AssertSmooth(spine, "after growing");

            for (int i = 0; i < 80; i++) state.ScrollPeg(index, -3f);
            BodyPeg peg = spine.GetPeg(index);
            Assert.GreaterOrEqual(peg.RadiusX, BodySpine.MinRadius - 1e-6f);
            AssertSmooth(spine, "after shrinking");
        }

        private static void AssertSmooth(BodySpine spine, string when)
        {
            for (int i = 1; i < spine.PegCount; i++)
            {
                BodyPeg a = spine.GetPeg(i - 1), b = spine.GetPeg(i);
                Assert.GreaterOrEqual(a.RadiusX, b.RadiusX * BodySpine.NeighborRadiusRatio - 1e-5f, when);
                Assert.GreaterOrEqual(b.RadiusX, a.RadiusX * BodySpine.NeighborRadiusRatio - 1e-5f, when);
                Assert.GreaterOrEqual(a.RadiusY, b.RadiusY * BodySpine.NeighborRadiusRatio - 1e-5f, when);
                Assert.GreaterOrEqual(b.RadiusY, a.RadiusY * BodySpine.NeighborRadiusRatio - 1e-5f, when);
            }
        }

        // ---------- Rotation rings ----------

        [Test]
        public void PlaneDragAngleIsSignedRoundTheAxis()
        {
            Vector3 c = new Vector3(1f, 2f, 3f);
            Assert.AreEqual(90f, CreatureRotationRing.PlaneDragAngle(c, Vector3.up, c + Vector3.forward, c + Vector3.right), 1e-3f);
            Assert.AreEqual(-90f, CreatureRotationRing.PlaneDragAngle(c, Vector3.up, c + Vector3.right, c + Vector3.forward), 1e-3f);
            Assert.AreEqual(45f, CreatureRotationRing.PlaneDragAngle(c, Vector3.up, c + Vector3.forward * 2f + Vector3.up * 5f, c + new Vector3(1f, -3f, 1f)), 1e-3f,
                "height along the axis is ignored");
            Assert.AreEqual(0f, CreatureRotationRing.PlaneDragAngle(c, Vector3.up, c + Vector3.up, c + Vector3.right), "a point on the axis gives no angle");
            Assert.AreEqual(0f, CreatureRotationRing.PlaneDragAngle(c, Vector3.zero, c + Vector3.forward, c + Vector3.right));

            // Matches what AngleAxis does with the same angle.
            Vector3 from = new Vector3(0.3f, 0.1f, 0.8f), axis = new Vector3(0.2f, 1f, -0.4f).normalized;
            Vector3 to = Quaternion.AngleAxis(37f, axis) * from;
            Assert.AreEqual(37f, CreatureRotationRing.PlaneDragAngle(Vector3.zero, axis, from, to), 1e-2f);
        }

        [Test]
        public void ScreenDragAngleFollowsTheRingTangent()
        {
            var tangent = new Vector2(80f, 0f); // ring radius 80 px on screen
            Assert.AreEqual(90f, CreatureRotationRing.ScreenDragAngle(tangent, new Vector2(80f * Mathf.PI * 0.5f, 40f)), 1e-2f);
            Assert.AreEqual(-45f, CreatureRotationRing.ScreenDragAngle(tangent, new Vector2(-80f * Mathf.PI * 0.25f, 0f)), 1e-2f);
            Assert.AreEqual(0f, CreatureRotationRing.ScreenDragAngle(Vector2.zero, new Vector2(10f, 10f)));
        }

        [Test]
        public void RotateTurnsRoundThePartsOwnAxis()
        {
            Assert.AreEqual(90f, CreatureRotationRing.Rotate(Vector3.zero, CreatureRotationAxis.Yaw, 90f).y, 1e-3f);
            var start = new Vector3(20f, -35f, 10f);
            foreach (CreatureRotationAxis axis in new[] { CreatureRotationAxis.Pitch, CreatureRotationAxis.Yaw, CreatureRotationAxis.Roll })
            {
                Vector3 turned = CreatureRotationRing.Rotate(start, axis, 30f);
                Quaternion expected = Quaternion.Euler(start) * Quaternion.AngleAxis(30f, CreatureRotationRing.LocalAxis(axis));
                Assert.Less(Quaternion.Angle(expected, Quaternion.Euler(turned)), 0.01f, axis.ToString());
                // The axis being turned round stays put.
                Vector3 before = Quaternion.Euler(start) * CreatureRotationRing.LocalAxis(axis);
                Vector3 after = Quaternion.Euler(turned) * CreatureRotationRing.LocalAxis(axis);
                Assert.Less(Vector3.Angle(before, after), 0.01f);
                for (int k = 0; k < 3; k++) Assert.That(turned[k], Is.InRange(-180f, 180f));
            }
        }

        [Test]
        public void TurningTheMirrorCopyTurnsItAndKeepsTheTwinMirrored()
        {
            var state = new CreatureEditorState { MirrorNewParts = true };
            int index = state.PlacePart("df_clear_wings", 0.6f, 80f);
            Assert.AreEqual(2, state.Blueprint.Attachments[index].PlacementCount);
            state.SetSelectedRotation(new Vector3(10f, 20f, -5f));
            var placements = new List<PartPlacement>();
            state.Blueprint.ExpandPlacements(placements);
            Vector3 copyBefore = placements[1].LocalEuler;

            Assert.IsTrue(state.RotateSelected(CreatureRotationAxis.Roll, 25f, true));
            state.Blueprint.ExpandPlacements(placements);
            Quaternion expectedCopy = Quaternion.Euler(copyBefore) * Quaternion.AngleAxis(25f, Vector3.forward);
            Assert.Less(Quaternion.Angle(expectedCopy, Quaternion.Euler(placements[1].LocalEuler)), 0.05f, "the copy under the mouse turned by the drag");
            Assert.Less(Vector3.Distance(CreatureRotationRing.Mirror(placements[0].LocalEuler), placements[1].LocalEuler), 1e-3f, "twin still mirrors it");

            Vector3 original = state.SelectedPart.LocalEuler;
            Assert.IsTrue(state.RotateSelected(CreatureRotationAxis.Pitch, -15f));
            Quaternion expected = Quaternion.Euler(original) * Quaternion.AngleAxis(-15f, Vector3.right);
            Assert.Less(Quaternion.Angle(expected, Quaternion.Euler(state.SelectedPart.LocalEuler)), 0.05f);

            state.ClearSelection();
            Assert.IsFalse(state.RotateSelected(CreatureRotationAxis.Yaw, 10f));
        }

        [Test]
        public void MirrorThroughIsItsOwnInverse()
        {
            var e = new Vector3(33f, -71f, 120f);
            Vector3 twice = CreatureRotationRing.Mirror(CreatureRotationRing.Mirror(e));
            Assert.AreEqual(e.x, twice.x, 1e-4f);
            Assert.AreEqual(e.y, twice.y, 1e-4f);
            Assert.AreEqual(e.z, twice.z, 1e-4f);
            Assert.AreEqual(0f, Vector3.Distance(e, CreatureRotationRing.RotateThroughMirror(e, CreatureRotationAxis.Yaw, 0f)), 1e-3f);
        }
    }
}
