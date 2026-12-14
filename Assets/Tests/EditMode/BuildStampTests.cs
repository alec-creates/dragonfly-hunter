using System.IO;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class BuildStampTests
    {
        [Test]
        public void PrettyReleaseStamp_MatchesTheReleasingContract()
        {
            const string json = "{\n"
                + "  \"version\": \"0.1.0\",\n"
                + "  \"playerVersion\": \"0.1.0\",\n"
                + "  \"commit\": \"abc1234\",\n"
                + "  \"dirty\": false,\n"
                + "  \"label\": \"0.1.0+abc1234\",\n"
                + "  \"platform\": \"StandaloneWindows64\",\n"
                + "  \"development\": false,\n"
                + "  \"builtAtUtc\": \"2026-12-14T01:24:00Z\",\n"
                + "  \"extra\": { \"ignored\": true }\n"
                + "}\n";
            BuildStamp stamp = BuildStamp.Parse(json);
            Assert.IsTrue(stamp.Found);
            Assert.AreEqual("0.1.0", stamp.Version);
            Assert.AreEqual("0.1.0", stamp.PlaytestVersion);
            Assert.AreEqual("abc1234", stamp.Commit);
            Assert.AreEqual("0.1.0+abc1234", stamp.Label);
            Assert.IsFalse(stamp.Development);
            Assert.AreEqual("2026-12-14T01:24:00Z", stamp.BuiltAtUtc);
        }

        [Test]
        public void PlayerVersion_Wins_AndControlsAreStripped()
        {
            BuildStamp stamp = BuildStamp.Parse("{\"version\":\"0.1.0\",\"playerVersion\":\"0.1.0-dev\",\"commit\":\"ab\\nc\"}");
            Assert.AreEqual("0.1.0-dev", stamp.PlaytestVersion);
            Assert.AreEqual("abc", stamp.Commit);
        }

        [Test]
        public void EmptyOrGarbageDocuments_AreMissing()
        {
            Assert.IsFalse(BuildStamp.Parse("").Found);
            Assert.IsFalse(BuildStamp.Parse("{").Found);
            Assert.IsFalse(BuildStamp.Parse("{}").Found);
            Assert.IsFalse(BuildStamp.Parse("[]").Found);
            Assert.IsFalse(BuildStamp.Missing.Found);
            Assert.AreEqual("", BuildStamp.Missing.PlaytestVersion);
        }

        [Test]
        public void ReadFile_AcceptsABom_AndAMissingPath()
        {
            using (var fx = new DiagnosticsTestSupport())
            {
                Assert.IsFalse(BuildStamp.ReadFile(null).Found);
                Assert.IsFalse(BuildStamp.ReadFile(Path.Combine(fx.Root, "nope.json")).Found);
                string path = Path.Combine(fx.Root, DiagnosticsLayout.BuildInfoFileName);
                File.WriteAllText(path, "\uFEFF{\"label\":\"First Edition v0.1.0\"}");
                BuildStamp stamp = BuildStamp.ReadFile(path);
                Assert.IsTrue(stamp.Found);
                Assert.AreEqual("First Edition v0.1.0", stamp.Label);
                Assert.AreEqual("", stamp.PlaytestVersion);
            }
        }
    }
}
