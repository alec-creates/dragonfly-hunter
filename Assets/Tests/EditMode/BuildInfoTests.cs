using System;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class BuildInfoTests
    {
        [Test]
        public void DisplayLabel_MatchesTheCornerFormat()
        {
            BuildInfo info = BuildInfo.FirstEdition("0.1.3", "abc1234");
            Assert.AreEqual("First Edition v0.1.3 (abc1234)", info.DisplayLabel);
            Assert.AreEqual(info.DisplayLabel, info.ToString());
        }

        [Test]
        public void DisplayLabel_OmitsAnEmptyCommit_AndShortensALongHash()
        {
            Assert.AreEqual("First Edition v0.1.3", BuildInfo.FirstEdition("v0.1.3").DisplayLabel);
            BuildInfo full = BuildInfo.FirstEdition("0.1.3", "abc1234deadbeef");
            Assert.AreEqual("First Edition v0.1.3 (abc1234)", full.DisplayLabel);
            Assert.AreEqual("abc1234deadbeef", full.Commit);
            Assert.AreEqual(
                "First Edition v0.1.3 (abc1234deadbeef) built 2026-12-14T01:24:00Z",
                BuildInfo.FirstEdition("0.1.3", "abc1234deadbeef", new DateTime(2026, 12, 14, 1, 24, 0, DateTimeKind.Utc)).BugReportLabel);
        }

        [Test]
        public void BugReport_UsesTheUtcInstant()
        {
            DateTime local = new DateTime(2026, 12, 14, 1, 24, 0, DateTimeKind.Local);
            BuildInfo info = BuildInfo.FirstEdition("0.1.3", "abc1234", local);
            Assert.AreEqual(DateTimeKind.Utc, info.BuiltAtUtc.Value.Kind);
            string expected = info.BuiltAtUtc.Value.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", System.Globalization.CultureInfo.InvariantCulture);
            StringAssert.Contains("built " + expected, info.BugReportLabel);

            DateTime unspecified = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Unspecified);
            BuildInfo stamped = BuildInfo.Create("First Edition", "0.1.3", null, unspecified);
            Assert.AreEqual(DateTimeKind.Utc, stamped.BuiltAtUtc.Value.Kind);
            Assert.AreEqual(unspecified.Ticks, stamped.BuiltAtUtc.Value.Ticks);
        }

        [Test]
        public void Tokens_DropControlCharacters_AndCanonicalizeNumericVersions()
        {
            BuildInfo info = BuildInfo.Create(" First\nEdition ", "V0.1.03", "ab\nc1234");
            Assert.AreEqual("FirstEdition", info.Edition);
            Assert.AreEqual("0.1.3", info.Version);
            Assert.AreEqual("abc1234", info.Commit);
            Assert.AreEqual("FirstEdition v0.1.3 (abc1234)", info.DisplayLabel);
        }

        [Test]
        public void EmptyPieces_StillProduceALabel()
        {
            Assert.AreEqual("unknown build", BuildInfo.Create(null, null).DisplayLabel);
            Assert.AreEqual("v0.1.3", BuildInfo.Create("", "0.1.3").DisplayLabel);
            Assert.AreEqual("First Edition", BuildInfo.Create("First Edition", "  ").DisplayLabel);
            Assert.AreEqual("local-build", BuildInfo.FirstEdition("0.1.3", "local-build").ShortCommit);
        }

        [Test]
        public void SameBuild_RequiresEditionVersionAndCommit()
        {
            BuildInfo local = BuildInfo.FirstEdition("v0.1.3", "abc1234");
            BuildInfo host = BuildInfo.Create("first edition", "0.1.03", "ABC1234DEADBEEF");

            BuildCompatibility match = BuildCompatibility.Check(local, host);
            Assert.AreEqual(BuildCompatibility.Result.SameBuild, match.Kind);
            Assert.IsTrue(match.IsSameBuild);
            Assert.IsTrue(match.SharesRelease);
            Assert.AreEqual("Same build.", match.Summary);
            Assert.AreEqual(match.Kind, local.CompareWith(host).Kind);
        }

        [Test]
        public void ShortPrefixUnderSevenCharacters_IsNotTheSameCommit()
        {
            BuildInfo local = BuildInfo.FirstEdition("0.1.3", "abc123");
            BuildInfo host = BuildInfo.FirstEdition("0.1.3", "abc1234");
            BuildCompatibility result = BuildCompatibility.Check(local, host);
            Assert.AreEqual(BuildCompatibility.Result.DifferentCommit, result.Kind);
            Assert.IsFalse(result.IsSameBuild);
            Assert.IsTrue(result.SharesRelease);
            StringAssert.Contains("abc1234", result.Summary);
        }

        [Test]
        public void NonHexTokens_MatchOnlyWhenTheWholeCommitMatches()
        {
            BuildInfo local = BuildInfo.FirstEdition("0.1.3", "editor");
            Assert.AreEqual(
                BuildCompatibility.Result.DifferentCommit,
                BuildCompatibility.Check(local, BuildInfo.FirstEdition("0.1.3", "editor-2")).Kind);
            Assert.AreEqual(
                BuildCompatibility.Result.SameBuild,
                BuildCompatibility.Check(local, BuildInfo.FirstEdition("0.1.3", "Editor")).Kind);
        }

        [Test]
        public void MissingCommit_SharesTheReleaseWithoutClaimingTheSameBuild()
        {
            BuildInfo local = BuildInfo.FirstEdition("0.1.3", "abc1234");
            BuildCompatibility result = BuildCompatibility.Check(local, BuildInfo.FirstEdition("0.1.3"));
            Assert.AreEqual(BuildCompatibility.Result.VersionMatchedCommitMissing, result.Kind);
            Assert.IsFalse(result.IsSameBuild);
            Assert.IsTrue(result.SharesRelease);
            StringAssert.Contains("v0.1.3", result.Summary);

            BuildCompatibility neither = BuildCompatibility.Check(BuildInfo.FirstEdition("0.1.3"), BuildInfo.FirstEdition("0.1.0"));
            Assert.IsFalse(neither.IsSameBuild);
            Assert.IsFalse(neither.SharesRelease);
            Assert.IsTrue(BuildCompatibility.Check(BuildInfo.FirstEdition("1.0"), BuildInfo.FirstEdition("1.0.0")).SharesRelease);
        }

        [Test]
        public void DifferentVersionOrEdition_DoesNotShareARelease()
        {
            BuildInfo local = BuildInfo.FirstEdition("0.1.3", "abc1234");
            BuildCompatibility version = local.CompareWith(BuildInfo.FirstEdition("0.1.4", "abc1234"));
            Assert.AreEqual(BuildCompatibility.Result.DifferentVersion, version.Kind);
            Assert.IsFalse(version.SharesRelease);
            StringAssert.Contains("v0.1.4", version.Summary);

            BuildCompatibility edition = local.CompareWith(BuildInfo.Create("Second Edition", "0.1.3", "abc1234"));
            Assert.AreEqual(BuildCompatibility.Result.DifferentEdition, edition.Kind);
            Assert.IsFalse(edition.IsSameBuild);
            StringAssert.Contains("Second Edition", edition.Summary);
        }

        [Test]
        public void MissingBuildInfo_IsNotAMatch()
        {
            BuildInfo local = BuildInfo.FirstEdition("0.1.3", "abc1234");
            Assert.AreEqual(BuildCompatibility.Result.MissingInfo, BuildCompatibility.Check(local, null).Kind);
            Assert.AreEqual(BuildCompatibility.Result.MissingInfo, BuildCompatibility.Check(null, local).Kind);
            Assert.AreEqual(BuildCompatibility.Result.MissingInfo, local.CompareWith(BuildInfo.Create("First Edition", "")).Kind);

            BuildCompatibility blank = default(BuildCompatibility);
            Assert.IsFalse(blank.IsSameBuild);
            Assert.IsFalse(blank.SharesRelease);
            Assert.AreEqual("Build info is missing.", blank.Summary);
        }

        [Test]
        public void Equality_FollowsTheNormalizedValues()
        {
            DateTime built = new DateTime(2026, 12, 14, 1, 24, 0, DateTimeKind.Utc);
            BuildInfo left = BuildInfo.FirstEdition("v0.1.3", "ABC1234", built);
            BuildInfo right = BuildInfo.FirstEdition("0.1.3", "abc1234", built);
            Assert.AreEqual(left, right);
            Assert.AreEqual(left.GetHashCode(), right.GetHashCode());
            Assert.IsFalse(left.Equals(BuildInfo.Create("first edition", "0.1.3", "abc1234", built)));
        }
    }
}
