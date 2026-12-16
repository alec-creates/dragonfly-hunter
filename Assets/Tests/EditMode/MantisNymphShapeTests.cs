using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class MantisNymphShapeTests
    {
        private static IReadOnlyList<MantisShapePart> Parts => MantisPlaceholderShape.NymphParts;

        private static bool Has(string name)
        {
            for (int i = 0; i < Parts.Count; i++)
                if (Parts[i].Name == name) return true;
            return false;
        }

        [Test]
        public void TheNymphHasNoWings()
        {
            for (int i = 0; i < Parts.Count; i++)
            {
                Assert.AreNotEqual(MantisShapeRole.Wing, Parts[i].Role, Parts[i].Name);
                StringAssert.DoesNotContain("Wing", Parts[i].Name);
            }
        }

        [TestCase("Thorax")]
        [TestCase("Head")]
        [TestCase("Abdomen")]
        [TestCase("ForelegL")]
        [TestCase("ForelegR")]
        public void ItHasTheBodyAndItsOwnForelegs(string name)
        {
            Assert.IsTrue(Has(name), name);
        }

        [Test]
        public void ItWalksOnFourLegsLikeTheAdult()
        {
            int legs = 0;
            for (int i = 0; i < Parts.Count; i++)
                if (Parts[i].Name.StartsWith("Leg")) legs++;
            Assert.AreEqual(4, legs);
        }

        [Test]
        public void NamesAreUniqueAndParentsComeFirst()
        {
            var seen = new HashSet<string>();
            for (int i = 0; i < Parts.Count; i++)
            {
                if (Parts[i].Parent != null) Assert.IsTrue(seen.Contains(Parts[i].Parent), Parts[i].Name);
                Assert.IsTrue(seen.Add(Parts[i].Name), "Duplicate " + Parts[i].Name);
            }
        }

        [Test]
        public void ItIsSmallerAndLowerThanTheAdult()
        {
            Assert.Less(MantisPlaceholderShape.NymphSize, MantisPlaceholderShape.Size);
            Assert.Less(MantisPlaceholderShape.NymphModelHeight, MantisPlaceholderShape.ModelHeight);
            Assert.Less(MantisPlaceholderShape.NymphStancePitch, MantisPlaceholderShape.StancePitch);
        }

        [Test]
        public void TheAdultKeepsItsWingsAndNoForelegs()
        {
            int wings = 0;
            foreach (MantisShapePart part in MantisPlaceholderShape.Parts)
            {
                if (part.Role == MantisShapeRole.Wing) wings++;
                StringAssert.DoesNotContain("Fore", part.Name);
            }
            Assert.AreEqual(4, wings, "Two pivots and two blades.");
        }
    }
}
