using System;
using System.Collections.Generic;
using System.IO;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class BlueprintPayloadTests
    {
        // Indexed by SpeciesId: Dragonfly, Moth, PrayingMantis.
        private static UnlockClaim Claim(int dragonfly, int moth = 0, int mantis = 0) => new UnlockClaim(new[] { dragonfly, moth, mantis });

        private static PartAttachment Part(string id, float t, float angle, bool mirrored, float offset = 0f, Vector3 euler = default, float scale = 1f)
            => new PartAttachment(id, t, angle, mirrored, offset, euler, scale);

        /// <summary>A painted dragonfly with 8 eyes (4 mirrored pairs) and 3 wings (a mirrored pair plus one on the back midline).</summary>
        private static CreatureBlueprint EightEyesThreeWings()
        {
            CreatureBlueprint b = CreatureTemplate.Create(SpeciesId.Dragonfly);
            b.BodyBaseColor = new Color32(10, 200, 30, 255);
            b.BodyAccentColor = new Color32(250, 5, 120, 255);
            b.BodyPatternId = "df_iridescent_veins";
            for (int i = 0; i < 4; i++)
            {
                PartAttachment eye = Part("df_compound_eyes", 0.86f + i * 0.03f, 40f + i * 15f, true, 0.01f * i, new Vector3(5f * i, -12f, 30f), 0.5f + i * 0.2f);
                if (i % 2 == 0) eye.Paint(new Color32((byte)(40 * i), 90, 200, 255));
                Assert.IsTrue(b.AddAttachment(eye));
            }
            PartAttachment pair = Part("df_speedy_wings", 0.6f, 75f, true, 0.02f, new Vector3(0f, 20f, -10f), 1.3f);
            pair.Paint(new Color32(200, 220, 255, 255));
            Assert.IsTrue(b.AddAttachment(pair));
            Assert.IsTrue(b.AddAttachment(Part("df_clear_wings", 0.55f, 0f, false, 0f, new Vector3(-170f, 0f, 179f), 0.8f)));
            return b;
        }

        private static string Encode(CreatureBlueprint b)
        {
            Assert.IsTrue(BlueprintPayload.TryEncode(b, out string payload, out string problem), problem);
            return payload;
        }

        private static string Tamper(string payload, Action<List<byte>> change)
        {
            var bytes = new List<byte>(Convert.FromBase64String(payload));
            change(bytes);
            return Convert.ToBase64String(bytes.ToArray());
        }

        // Byte index of the first attachment's part index for a spine of pegCount pegs.
        private static int FirstAttachment(int pegCount) => BlueprintPayload.HeaderBytes + pegCount * BlueprintPayload.PegBytes;

        private static void AssertAngle(float expected, float actual, string what) =>
            Assert.AreEqual(0f, Mathf.DeltaAngle(expected, actual), 0.02f, what);

        [Test]
        public void RoundTrip_KeepsSpeciesColoursPatternPegsAndEveryPart()
        {
            CreatureBlueprint source = EightEyesThreeWings();
            source.Sanitize();
            Assert.IsTrue(BlueprintPayload.TryDecode(Encode(source), out CreatureBlueprint copy, out string problem));
            Assert.AreEqual("", problem);

            Assert.AreEqual(SpeciesId.Dragonfly, copy.Species);
            Assert.AreEqual(source.BodyBaseColor, copy.BodyBaseColor);
            Assert.AreEqual(source.BodyAccentColor, copy.BodyAccentColor);
            Assert.AreEqual("df_iridescent_veins", copy.BodyPatternId);
            Assert.AreEqual(source.Spine.PegCount, copy.Spine.PegCount);
            Assert.AreEqual(source.Spine.RestLink, copy.Spine.RestLink, 1e-4f);
            for (int i = 0; i < source.Spine.PegCount; i++)
            {
                BodyPeg a = source.Spine.GetPeg(i), b = copy.Spine.GetPeg(i);
                Assert.AreEqual(0f, Vector3.Distance(a.Position, b.Position), 1e-3f, "peg " + i);
                Assert.AreEqual(a.RadiusX, b.RadiusX, 1e-4f);
                Assert.AreEqual(a.RadiusY, b.RadiusY, 1e-4f);
            }

            Assert.AreEqual(8, copy.CountPlaced("df_compound_eyes"), "4 mirrored eye attachments = 8 eyes");
            Assert.AreEqual(2, copy.CountPlaced("df_speedy_wings"));
            Assert.AreEqual(1, copy.CountPlaced("df_clear_wings"), "the midline wing stays single");
            Assert.AreEqual(source.AttachmentCount, copy.AttachmentCount);
            for (int i = 0; i < source.AttachmentCount; i++)
            {
                PartAttachment a = source.Attachments[i], b = copy.Attachments[i];
                string what = "attachment " + i;
                Assert.AreEqual(a.PartId, b.PartId, what);
                Assert.AreEqual(a.Mirrored, b.Mirrored, what);
                Assert.AreEqual(a.PlacementCount, b.PlacementCount, what);
                Assert.AreEqual(a.SpineT, b.SpineT, 1e-4f, what);
                AssertAngle(a.AngleDeg, b.AngleDeg, what + " angle");
                Assert.AreEqual(a.SurfaceOffset, b.SurfaceOffset, 1e-4f, what);
                AssertAngle(a.LocalEuler.x, b.LocalEuler.x, what + " pitch");
                AssertAngle(a.LocalEuler.y, b.LocalEuler.y, what + " yaw");
                AssertAngle(a.LocalEuler.z, b.LocalEuler.z, what + " roll");
                Assert.AreEqual(a.Scale, b.Scale, 1e-3f, what);
                Assert.AreEqual(a.UseCustomColor, b.UseCustomColor, what);
                Assert.AreEqual(a.Color, b.Color, what);
            }
        }

        [Test]
        public void EveryMothAndMantisRoundTripsToo()
        {
            foreach (SpeciesId species in new[] { SpeciesId.Moth, SpeciesId.PrayingMantis })
            {
                CreatureBlueprint b = CreatureTemplate.Create(species);
                b.BodyPatternId = species == SpeciesId.Moth ? "mo_luna_eyespots" : "ma_lichen_shell";
                b.AddAttachment(Part(species == SpeciesId.Moth ? "mo_scaled_wings" : "ma_raptorial_forelegs", 0.7f, 100f, true));
                Assert.IsTrue(BlueprintPayload.TryDecode(Encode(b), out CreatureBlueprint copy, out _));
                Assert.AreEqual(species, copy.Species);
                Assert.AreEqual(b.BodyPatternId, copy.BodyPatternId);
                Assert.AreEqual(2, copy.PlacementCount);
            }
        }

        [Test]
        public void EncodingIsStable_AndTheHostReEncodesToTheSameText()
        {
            string payload = Encode(EightEyesThreeWings());
            Assert.IsTrue(BlueprintPayload.TryDecode(payload, out CreatureBlueprint copy, out _));
            Assert.AreEqual(payload, Encode(copy), "a decoded payload encodes to the same bytes");
            Assert.AreEqual(payload, BlueprintPayload.Validate(payload, SpeciesId.Dragonfly, out string problem));
            Assert.AreEqual("", problem);
        }

        [Test]
        public void AFullCreature_FitsTheNetworkBudget()
        {
            CreatureBlueprint b = CreatureTemplate.Create(SpeciesId.Dragonfly);
            while (b.Spine.PegCount < BodySpine.MaxPegs) b.Spine.AddPeg(1);
            for (int i = 0; i < BlueprintPayload.MaxAttachments; i++)
                Assert.IsTrue(b.AddAttachment(Part(i % 2 == 0 ? "df_compound_eyes" : "df_basket_legs", i / 64f, i * 5f, true)));

            string payload = Encode(b);
            Assert.AreEqual(BlueprintPayload.MaxRawBytes, Convert.FromBase64String(payload).Length);
            Assert.LessOrEqual(payload.Length, BlueprintPayload.MaxEncodedChars);
            Assert.AreEqual(1351, BlueprintPayload.MaxRawBytes, "15-byte header, 12 pegs x 10, 64 attachments x 19");
            Assert.AreEqual(1804, BlueprintPayload.MaxEncodedChars);
            Assert.Less(BlueprintPayload.MaxEncodedChars, 4093, "fits the FixedString4096Bytes NetworkVariable");
            Assert.IsTrue(BlueprintPayload.TryDecode(payload, out CreatureBlueprint copy, out _));
            Assert.AreEqual(BlueprintPayload.MaxAttachments, copy.AttachmentCount);
        }

        [Test]
        public void MoreAttachmentsThanTheCap_AreRefused_AndFallBackToTheDefaultModel()
        {
            CreatureBlueprint b = CreatureTemplate.Create(SpeciesId.Dragonfly);
            for (int i = 0; i <= BlueprintPayload.MaxAttachments; i++) b.AddAttachment(Part("df_compound_eyes", 0.9f, i, false));

            Assert.IsFalse(BlueprintPayload.TryEncode(b, out string payload, out string problem));
            Assert.AreEqual("", payload);
            StringAssert.Contains("at most 64", problem);
            Assert.AreEqual("", BlueprintPayload.EncodeOrEmpty(b));
        }

        [Test]
        public void OversizedOrMalformedPayloads_AreRejectedWhole()
        {
            string good = Encode(EightEyesThreeWings());
            int pegs = CreatureTemplate.SpineFor(SpeciesId.Dragonfly).PegCount;
            var bad = new Dictionary<string, string>
            {
                ["too long"] = new string('A', BlueprintPayload.MaxEncodedChars + 4),
                ["not base64"] = "!!not base64!!",
                ["cut short"] = Tamper(good, b => b.RemoveRange(b.Count - 5, 5)),
                ["padded"] = Tamper(good, b => b.Add(0)),
                ["header only"] = Tamper(good, b => b.RemoveRange(20, b.Count - 20)),
                ["wrong version"] = Tamper(good, b => b[0] = 99),
                ["unknown species"] = Tamper(good, b => b[1] = 7),
                ["other catalog"] = Tamper(good, b => b[2] ^= 0x5A),
                ["too few pegs"] = Tamper(good, b => b[BlueprintPayload.HeaderBytes - 2] = 2),
                ["too many pegs"] = Tamper(good, b => b[BlueprintPayload.HeaderBytes - 2] = 13),
                ["attachment count over the cap"] = Tamper(good, b => b[FirstAttachment(pegs) - 1] = BlueprintPayload.MaxAttachments + 1),
            };
            foreach (KeyValuePair<string, string> pair in bad)
            {
                Assert.IsFalse(BlueprintPayload.TryDecode(pair.Value, out CreatureBlueprint blueprint, out string problem), pair.Key);
                Assert.IsNull(blueprint, pair.Key);
                Assert.IsNotEmpty(problem, pair.Key);
                Assert.AreEqual("", BlueprintPayload.Validate(pair.Value, SpeciesId.Dragonfly, out _), pair.Key + ": the host falls back to the default model");
            }
            Assert.IsFalse(BlueprintPayload.TryDecode("", out _, out string none));
            Assert.AreEqual("", none, "empty text is the default model, not an error");
            Assert.AreEqual("", BlueprintPayload.Validate(null, SpeciesId.Dragonfly, out _));
        }

        [Test]
        public void UnknownPartIndices_AreDropped_AndTheRestOfTheCreatureKept()
        {
            CreatureBlueprint b = EightEyesThreeWings();
            int pegs = b.Spine.PegCount;
            string payload = Tamper(Encode(b), bytes =>
            {
                bytes[FirstAttachment(pegs)] = 250; // past the catalog
                bytes[FirstAttachment(pegs) + BlueprintPayload.AttachmentBytes] = (byte)Array.FindIndex(PartCatalog.All, p => p.Slot == PartSlot.Coloration);
            });

            Assert.IsTrue(BlueprintPayload.TryDecode(payload, out CreatureBlueprint copy, out string problem));
            StringAssert.Contains("dropped 2 unknown parts", problem);
            Assert.AreEqual(b.AttachmentCount - 2, copy.AttachmentCount);
            Assert.AreEqual(4, copy.CountPlaced("df_compound_eyes"));
            Assert.AreEqual("df_iridescent_veins", copy.BodyPatternId, "a placed Coloration index never replaces the pattern");
        }

        [Test]
        public void UnknownPartIds_NeverReachThePayload()
        {
            CreatureBlueprint b = CreatureTemplate.Create(SpeciesId.Moth);
            b.AddAttachment(Part("not_a_real_part", 0.5f, 90f, true));
            b.AddAttachment(Part("mo_soft_eyes", 0.9f, 60f, true));

            Assert.IsTrue(BlueprintPayload.TryDecode(Encode(b), out CreatureBlueprint copy, out _));
            Assert.AreEqual(1, copy.AttachmentCount);
            Assert.AreEqual("mo_soft_eyes", copy.Attachments[0].PartId);
            Assert.AreEqual(2, b.AttachmentCount, "encoding never changes the original");
        }

        [Test]
        public void TamperedPegs_AreClampedIntoALegalSpine()
        {
            CreatureBlueprint b = CreatureTemplate.Create(SpeciesId.Dragonfly);
            string payload = Tamper(Encode(b), bytes =>
            {
                // Peg 1 thrown to the far corner of the extent box and peg 2 inflated to the largest radius.
                int peg1 = BlueprintPayload.HeaderBytes - 1 + BlueprintPayload.PegBytes; // pegs start after the peg count byte
                for (int k = 0; k < 6; k++) bytes[peg1 + k] = k % 2 == 0 ? (byte)0xFF : (byte)0x7F;
                int peg2 = peg1 + BlueprintPayload.PegBytes;
                for (int k = 6; k < 10; k++) bytes[peg2 + k] = 0xFF;
            });

            Assert.IsTrue(BlueprintPayload.TryDecode(payload, out CreatureBlueprint copy, out _));
            BodySpine spine = copy.Spine;
            for (int i = 1; i < spine.PegCount; i++)
            {
                float link = Vector3.Distance(spine.GetPeg(i - 1).Position, spine.GetPeg(i).Position);
                Assert.LessOrEqual(link, spine.MaxLink + 1e-4f, "link " + i);
                Assert.GreaterOrEqual(link, spine.MinLink - 1e-4f, "link " + i);
            }
            for (int i = 0; i < spine.PegCount; i++)
            {
                Assert.LessOrEqual(spine.GetPeg(i).RadiusX, BodySpine.MaxRadius);
                Assert.LessOrEqual(Mathf.Abs(spine.GetPeg(i).Position.z), BodySpine.MaxExtent);
            }
        }

        [Test]
        public void TheHost_RefusesACreatureOfAnotherSpecies()
        {
            string moth = Encode(CreatureTemplate.Create(SpeciesId.Moth));
            Assert.AreEqual("", BlueprintPayload.Validate(moth, SpeciesId.Dragonfly, out string problem));
            StringAssert.Contains("cannot be worn", problem);
            Assert.AreEqual(moth, BlueprintPayload.Validate(moth, SpeciesId.Moth, out _));
        }

        [Test]
        public void BlueprintParts_MapToOnePartPerSlot_MostPlacedFirst()
        {
            CreatureBlueprint b = EightEyesThreeWings();
            b.AddAttachment(Part("df_hawk_eyes", 0.9f, 10f, true)); // 2 hawk eyes lose to 8 compound eyes
            List<string> ids = BlueprintLoadout.RequestedIds(b);

            CollectionAssert.AreEqual(new[] { "df_speedy_wings", "df_compound_eyes", "df_iridescent_veins" }, ids,
                "speedy wings (2 placed) beat the single clear wing; empty slots are left to the defaults");
            CollectionAssert.IsEmpty(BlueprintLoadout.RequestedIds(CreatureTemplate.Create(SpeciesId.Moth)));
        }

        [Test]
        public void BlueprintStats_MatchTheSameSlotBuild_AndLockedPartsFallBackToDefaults()
        {
            CreatureBlueprint b = EightEyesThreeWings();

            LoadoutVerdict unlocked = BlueprintLoadout.Check(b, SpeciesId.Dragonfly, Claim(PartsEvolutionRules.MaxLevel));
            Assert.IsTrue(unlocked.IsClean, unlocked.Describe("test"));
            Assert.AreEqual("df_speedy_wings", unlocked.Build.PartAt(PartSlot.Wings).Id);
            Assert.AreEqual("df_iridescent_veins", unlocked.Build.PartAt(PartSlot.Coloration).Id);
            Assert.AreEqual("df_hunter_jaws", unlocked.Build.PartAt(PartSlot.Mouth).Id, "no mouth placed: the species default");
            PartBuild slotBuild = LoadoutCheck.Check(SpeciesId.Dragonfly,
                new[] { "df_speedy_wings", "df_compound_eyes", "df_iridescent_veins" }, Claim(PartsEvolutionRules.MaxLevel)).Build;
            PartBuild defaults = PartsEvolutionService.DefaultBuild(SpeciesId.Dragonfly);

            LoadoutVerdict locked = BlueprintLoadout.Check(b, SpeciesId.Dragonfly, Claim(1));
            Assert.IsTrue(locked.HasIssue(PartBuildIssueKind.Locked));
            Assert.AreEqual("df_clear_wings", locked.Build.PartAt(PartSlot.Wings).Id);

            PartBuild bare = BlueprintLoadout.Check(CreatureTemplate.Create(SpeciesId.Dragonfly), SpeciesId.Dragonfly, Claim(1)).Build;
            foreach (Stat stat in (Stat[])Enum.GetValues(typeof(Stat)))
            {
                Assert.AreEqual(slotBuild.StatMultiplier(stat), unlocked.Build.StatMultiplier(stat), 1e-6f, stat + ": same numbers as the slot build");
                Assert.AreEqual(defaults.StatMultiplier(stat), bare.StatMultiplier(stat), 1e-6f, stat + ": a bare body is the default build");
            }
            Assert.Greater(unlocked.Build.StatMultiplier(Stat.FlySpeed), defaults.StatMultiplier(Stat.FlySpeed), "speedy wings still count once");
        }

        [Test]
        public void BlueprintStats_RespectFitAndBudgetOnTheBodyWearingThem()
        {
            CreatureBlueprint b = CreatureTemplate.Create(SpeciesId.Dragonfly);
            foreach (string id in new[] { "df_razor_wings", "df_snapping_jaws", "df_gripping_legs", "df_hawk_eyes", "df_fuel_abdomen" })
                b.AddAttachment(Part(id, 0.5f, 90f, true));

            LoadoutVerdict verdict = BlueprintLoadout.Check(b, SpeciesId.Dragonfly, Claim(PartsEvolutionRules.MaxLevel));
            Assert.LessOrEqual(verdict.Build.TotalComplexity, PartsEvolutionRules.ComplexityBudget);
            Assert.IsTrue(verdict.HasIssue(PartBuildIssueKind.OverComplexity), verdict.Describe("test"));
        }

        [Test]
        public void TheWornBuild_IsRememberedPerSpecies_AndKeptOutOfTheBuildList()
        {
            string root = Path.Combine(Path.GetTempPath(), "dh-worn-" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new CreatureBuildStore(root);
                CreatureBlueprint dragonfly = EightEyesThreeWings();
                dragonfly.Name = "Eight Eyes";
                store.Save(dragonfly);
                CreatureBlueprint moth = CreatureTemplate.Create(SpeciesId.Moth);
                moth.Name = "Dusty";
                store.Save(moth);

                Assert.IsFalse(store.TryLoadWorn(SpeciesId.Dragonfly, out _), "nothing worn yet: the default model");
                Assert.AreEqual("Eight Eyes", store.SetWorn(SpeciesId.Dragonfly, "Eight Eyes"));
                Assert.IsTrue(store.TryLoadWorn(SpeciesId.Dragonfly, out CreatureBlueprint worn));
                Assert.AreEqual(8, worn.CountPlaced("df_compound_eyes"));
                Assert.IsFalse(store.TryLoadWorn(SpeciesId.Moth, out _), "each species has its own");
                CollectionAssert.AreEqual(new[] { "Dusty", "Eight Eyes" }, store.ListNames());

                store.SetWorn(SpeciesId.PrayingMantis, "Dusty");
                Assert.IsFalse(store.TryLoadWorn(SpeciesId.PrayingMantis, out _), "a moth creature is never worn by a mantis");

                store.Delete("Eight Eyes");
                Assert.IsFalse(store.TryLoadWorn(SpeciesId.Dragonfly, out _), "a deleted build falls back to the default model");
                store.ClearWorn(SpeciesId.Dragonfly);
                Assert.AreEqual("", store.WornKey(SpeciesId.Dragonfly));
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }
    }
}
