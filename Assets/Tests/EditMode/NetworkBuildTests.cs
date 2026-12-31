using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class NetworkBuildTests
    {
        [Test]
        public void TheLocalTag_CombinesTheGameVersionAndTheProtocol()
        {
            Assert.AreEqual("0.1.0+net2", NetworkBuild.TagFor("0.1.0", 2));
            Assert.AreEqual(NetworkBuild.TagFor(Application.version, NetworkBuild.ProtocolRevision), NetworkBuild.LocalTag);
        }

        [Test, Category("Smoke")]
        public void OnlyTheSameVersionAndProtocol_Match()
        {
            string local = NetworkBuild.TagFor("0.1.0", 2);

            Assert.IsTrue(NetworkBuild.Matches(local, NetworkBuild.TagFor("0.1.0", 2)));
            Assert.IsFalse(NetworkBuild.Matches(local, NetworkBuild.TagFor("0.1.0", 3)), "Same version, other message layout.");
            Assert.IsFalse(NetworkBuild.Matches(local, NetworkBuild.TagFor("0.1.1", 2)));
            Assert.IsFalse(NetworkBuild.Matches(local, NetworkBuild.TagFor("0.1.0-dev", 2)), "A development build stays apart.");
            Assert.IsFalse(NetworkBuild.Matches(local, "0.1.0"), "A build from before protocols were tagged.");
        }

        [Test]
        public void AMissingTag_NeverMatches()
        {
            Assert.IsFalse(NetworkBuild.Matches(NetworkBuild.LocalTag, null));
            Assert.IsFalse(NetworkBuild.Matches(NetworkBuild.LocalTag, ""));
            Assert.IsFalse(NetworkBuild.Matches("", ""));
            Assert.IsFalse(NetworkBuild.Matches(null, null));
        }

        [Test]
        public void TheRefusal_ReadsAsPlainText()
        {
            Assert.AreEqual("This marsh runs game version 0.1.0 (network 2) and you have 0.1.0 (network 1). Update to join.",
                NetworkBuild.RefusalReason("marsh", "0.1.0+net2", "0.1.0+net1"));
            Assert.AreEqual("This arena runs game version 0.1.0 (network 2) and you have 0.1.0. Update to join.",
                NetworkBuild.RefusalReason("arena", "0.1.0+net2", "0.1.0"));
            StringAssert.Contains("you have unknown.", NetworkBuild.RefusalReason("marsh", "0.1.0+net2", ""));
        }
    }
}
