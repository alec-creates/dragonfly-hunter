using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class CreatureBlueprintJsonTests
    {
        [Test]
        public void RoundTripKeepsEverything()
        {
            CreatureBlueprint original = CreatureTemplate.Create(SpeciesId.PrayingMantis);
            original.Name = "Reed Ghost";
            original.Spine.ResizePeg(2, 0.12f, 0.09f);
            original.Spine.SetTwist(3, 15f);
            original.Spine.AddPeg(4);
            original.AddAttachment(new PartAttachment("ma_triangle_eyes", 0.4f, 200f, false, 0.03f, new Vector3(5f, 10f, -15f), 1.5f));
            original.AddAttachment(new PartAttachment("ma_folded_wings", 0.5f, 30f, true));
            original.AddAttachment(new PartAttachment("ma_folded_wings", 0.45f, 0f, false));
            original.Attachments[0].Paint(new Color32(250, 10, 120, 255));
            original.Attachments[1].Paint(new Color32(15, 200, 90, 255));
            original.BodyBaseColor = new Color32(70, 80, 90, 255);
            original.BodyAccentColor = new Color32(240, 230, 10, 255);

            string json = CreatureBlueprintJson.Save(original, true);
            Assert.IsTrue(CreatureBlueprintJson.TryLoad(json, out CreatureBlueprint loaded));

            Assert.AreEqual("Reed Ghost", loaded.Name);
            Assert.AreEqual(SpeciesId.PrayingMantis, loaded.Species);
            Assert.AreEqual(CreatureBlueprint.CurrentVersion, loaded.Version);
            Assert.AreEqual(new Color32(70, 80, 90, 255), loaded.BodyBaseColor);
            Assert.AreEqual(new Color32(240, 230, 10, 255), loaded.BodyAccentColor);
            Assert.AreEqual(original.Spine.PegCount, loaded.Spine.PegCount);
            for (int i = 0; i < original.Spine.PegCount; i++)
            {
                BodyPeg a = original.Spine.GetPeg(i), b = loaded.Spine.GetPeg(i);
                Assert.AreEqual(a.Position, b.Position);
                Assert.AreEqual(a.RadiusX, b.RadiusX, 1e-6f);
                Assert.AreEqual(a.RadiusY, b.RadiusY, 1e-6f);
                Assert.AreEqual(a.TwistDeg, b.TwistDeg, 1e-6f);
            }
            Assert.AreEqual(original.AttachmentCount, loaded.AttachmentCount);
            for (int i = 0; i < original.AttachmentCount; i++)
            {
                PartAttachment a = original.Attachments[i], b = loaded.Attachments[i];
                Assert.AreEqual(a.PartId, b.PartId);
                Assert.AreEqual(a.SpineT, b.SpineT, 1e-6f);
                Assert.AreEqual(a.AngleDeg, b.AngleDeg, 1e-6f);
                Assert.AreEqual(a.SurfaceOffset, b.SurfaceOffset, 1e-6f);
                Assert.AreEqual(a.LocalEuler, b.LocalEuler);
                Assert.AreEqual(a.Scale, b.Scale, 1e-6f);
                Assert.AreEqual(a.Mirrored, b.Mirrored);
                Assert.AreEqual(a.UseCustomColor, b.UseCustomColor);
                Assert.AreEqual(a.Color, b.Color);
            }
            Assert.AreEqual(new Color32(250, 10, 120, 255), loaded.Attachments[0].Color);
            Assert.AreEqual(new Color32(15, 200, 90, 255), loaded.Attachments[1].Color);
            Assert.IsFalse(loaded.Attachments[2].UseCustomColor);
            Assert.AreEqual(PartAttachment.StarterColor, loaded.Attachments[2].Color);
            Assert.AreEqual(json, CreatureBlueprintJson.Save(loaded, true), "saving again gives the same text");
        }

        [Test]
        public void EightEyedDragonflySurvivesARoundTrip()
        {
            CreatureBlueprint blueprint = CreatureTemplate.Create(SpeciesId.Dragonfly);
            for (int i = 0; i < 3; i++) blueprint.AddAttachment(new PartAttachment("df_compound_eyes", 0.85f + i * 0.04f, 40f + i * 30f, true));
            blueprint.AddAttachment(new PartAttachment("df_compound_eyes", 0.96f, 0f, false));
            blueprint.AddAttachment(new PartAttachment("df_compound_eyes", 0.98f, 180f, false));
            blueprint.AddAttachment(new PartAttachment("df_clear_wings", 0.66f, 75f, true));
            blueprint.AddAttachment(new PartAttachment("df_clear_wings", 0.6f, 0f, false));
            for (int i = 0; i < blueprint.AttachmentCount; i++) blueprint.Attachments[i].Paint(new Color32((byte)(i * 30), 100, 200, 255));
            CreatureBlueprint loaded = CreatureBlueprintJson.Load(CreatureBlueprintJson.Save(blueprint));
            Assert.AreEqual(8, loaded.CountPlaced("df_compound_eyes"));
            Assert.AreEqual(3, loaded.CountPlaced("df_clear_wings"));
            for (int i = 0; i < loaded.AttachmentCount; i++)
                Assert.AreEqual(new Color32((byte)(i * 30), 100, 200, 255), loaded.Attachments[i].Color, $"part {i} keeps its own colour");
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("not json at all")]
        [TestCase("{\"name\": \"broken\", \"spine\": {\"pegs\": [")]
        public void UnreadableTextFallsBackToTheStarterDragonfly(string json)
        {
            Assert.IsFalse(CreatureBlueprintJson.TryLoad(json, out CreatureBlueprint blueprint));
            Assert.AreEqual(SpeciesId.Dragonfly, blueprint.Species);
            Assert.IsTrue(blueprint.Spine.IsValid);
            Assert.AreEqual(0, blueprint.AttachmentCount, "the fallback is the bare starter body");
            Assert.IsNotNull(CreatureBlueprintJson.Load(json));
        }

        [Test]
        public void OldFileWithoutVersionOrSpineLoadsWithSafeDefaults()
        {
            Assert.IsTrue(CreatureBlueprintJson.TryLoad("{\"name\":\"Old Moth\",\"species\":1}", out CreatureBlueprint blueprint));
            Assert.AreEqual("Old Moth", blueprint.Name);
            Assert.AreEqual(SpeciesId.Moth, blueprint.Species);
            Assert.AreEqual(CreatureBlueprint.CurrentVersion, blueprint.Version);
            Assert.AreEqual(CreatureTemplate.SpineFor(SpeciesId.Moth).PegCount, blueprint.Spine.PegCount, "no spine: the species template");
            Assert.AreEqual(0, blueprint.AttachmentCount);
            Assert.AreEqual(CreatureTemplate.BaseColorFor(SpeciesId.Moth), blueprint.BodyBaseColor, "no colours: the species colours");
            Assert.AreEqual(CreatureTemplate.AccentColorFor(SpeciesId.Moth), blueprint.BodyAccentColor);
        }

        [Test]
        public void OldPartsWithoutColoursGetTheStarterTint()
        {
            const string json = "{\"species\":0,\"attachments\":[{\"partId\":\"df_clear_wings\",\"spineT\":0.6,\"angleDeg\":75,\"mirrored\":true}]}";
            CreatureBlueprint blueprint = CreatureBlueprintJson.Load(json);
            Assert.AreEqual(1, blueprint.AttachmentCount);
            Assert.IsFalse(blueprint.Attachments[0].UseCustomColor);
            Assert.AreEqual(PartAttachment.StarterColor, blueprint.Attachments[0].Color);
        }

        [Test]
        public void TranslucentColoursInAFileLoadOpaque()
        {
            const string json = "{\"species\":2,\"bodyBaseColor\":{\"r\":10,\"g\":20,\"b\":30,\"a\":128}," +
                "\"attachments\":[{\"partId\":\"ma_triangle_eyes\",\"useCustomColor\":true,\"color\":{\"r\":200,\"g\":100,\"b\":50,\"a\":7}}]}";
            CreatureBlueprint blueprint = CreatureBlueprintJson.Load(json);
            Assert.AreEqual(new Color32(10, 20, 30, 255), blueprint.BodyBaseColor);
            Assert.AreEqual(CreatureTemplate.AccentColorFor(SpeciesId.PrayingMantis), blueprint.BodyAccentColor);
            Assert.IsTrue(blueprint.Attachments[0].UseCustomColor);
            Assert.AreEqual(new Color32(200, 100, 50, 255), blueprint.Attachments[0].Color);
        }

        [Test]
        public void InvalidFieldsAreClampedOrReplaced()
        {
            const string json = "{\"name\":\"\",\"species\":9,\"version\":99," +
                "\"spine\":{\"pegs\":[{\"position\":{\"x\":0,\"y\":0,\"z\":-50},\"radiusX\":40,\"radiusY\":-1,\"twistDeg\":900}," +
                "{\"position\":{\"x\":0,\"y\":0,\"z\":0},\"radiusX\":0.1,\"radiusY\":0.1,\"twistDeg\":0}," +
                "{\"position\":{\"x\":0,\"y\":0,\"z\":0},\"radiusX\":0.1,\"radiusY\":0.1,\"twistDeg\":0}]}," +
                "\"attachments\":[{\"partId\":\"df_compound_eyes\",\"spineT\":7,\"angleDeg\":-45,\"surfaceOffset\":3,\"scale\":100,\"mirrored\":true}," +
                "{\"partId\":\"made_up_part\",\"spineT\":0.5}," +
                "{\"partId\":\"\",\"spineT\":0.5}]}";
            Assert.IsTrue(CreatureBlueprintJson.TryLoad(json, out CreatureBlueprint blueprint));

            Assert.AreEqual(SpeciesId.Dragonfly, blueprint.Species, "unknown species falls back");
            Assert.AreEqual(SpeciesCatalog.Get(SpeciesId.Dragonfly).Name, blueprint.Name);
            Assert.AreEqual(CreatureBlueprint.CurrentVersion, blueprint.Version);

            Assert.AreEqual(3, blueprint.Spine.PegCount);
            BodyPeg first = blueprint.Spine.GetPeg(0);
            Assert.AreEqual(-BodySpine.MaxExtent, first.Position.z, 1e-5f);
            Assert.AreEqual(BodySpine.MaxRadius, first.RadiusX);
            Assert.AreEqual(BodySpine.MinRadius, first.RadiusY);
            Assert.AreEqual(BodySpine.MaxTwistDeg, first.TwistDeg);
            for (int i = 1; i < blueprint.Spine.PegCount; i++)
            {
                float gap = Vector3.Distance(blueprint.Spine.GetPeg(i - 1).Position, blueprint.Spine.GetPeg(i).Position);
                Assert.That(gap, Is.InRange(BodySpine.MinSpacing - 1e-4f, BodySpine.MaxSpacing + 1e-4f));
            }

            Assert.AreEqual(1, blueprint.AttachmentCount, "unknown and empty part ids are dropped");
            PartAttachment eye = blueprint.Attachments[0];
            Assert.AreEqual(1f, eye.SpineT);
            Assert.AreEqual(315f, eye.AngleDeg, 1e-4f);
            Assert.AreEqual(PartAttachment.MaxSurfaceOffset, eye.SurfaceOffset);
            Assert.AreEqual(PartAttachment.MaxScale, eye.Scale);
            Assert.IsTrue(eye.Mirrored);
        }

        [Test]
        public void TooFewPegsUseTheSpeciesTemplateAndTooManyAreTrimmed()
        {
            CreatureBlueprint few = CreatureBlueprintJson.Load("{\"species\":2,\"spine\":{\"pegs\":[{\"radiusX\":0.1,\"radiusY\":0.1}]}}");
            Assert.AreEqual(CreatureTemplate.SpineFor(SpeciesId.PrayingMantis).PegCount, few.Spine.PegCount);

            var sb = new System.Text.StringBuilder("{\"spine\":{\"pegs\":[");
            for (int i = 0; i < 20; i++)
                sb.Append(i > 0 ? "," : "").Append("{\"position\":{\"x\":0,\"y\":0,\"z\":").Append((i * 0.1f).ToString(System.Globalization.CultureInfo.InvariantCulture)).Append("},\"radiusX\":0.05,\"radiusY\":0.05}");
            sb.Append("]}}");
            CreatureBlueprint many = CreatureBlueprintJson.Load(sb.ToString());
            Assert.AreEqual(BodySpine.MaxPegs, many.Spine.PegCount);
        }
    }
}
