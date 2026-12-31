using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class MantisPlaceholderShapeTests
    {
        private static IReadOnlyList<MantisShapePart> Parts => MantisPlaceholderShape.Parts;

        private static bool TryFind(string name, out MantisShapePart part)
        {
            for (int i = 0; i < Parts.Count; i++)
            {
                if (Parts[i].Name != name) continue;
                part = Parts[i];
                return true;
            }
            part = default;
            return false;
        }

        [Test]
        public void NamesAreUniqueAndEveryParentComesFirst()
        {
            var seen = new HashSet<string>();
            for (int i = 0; i < Parts.Count; i++)
            {
                MantisShapePart part = Parts[i];
                Assert.IsFalse(string.IsNullOrEmpty(part.Name));
                if (part.Parent != null) Assert.IsTrue(seen.Contains(part.Parent), part.Name + " is listed before " + part.Parent);
                Assert.IsTrue(seen.Add(part.Name), "Duplicate " + part.Name);
            }
        }

        [TestCase("Thorax")]
        [TestCase("Head")]
        [TestCase("Abdomen")]
        [TestCase("WingPivotL")]
        [TestCase("WingPivotR")]
        public void TheSocketsTheSpeciesLookNeedsArePresent(string name)
        {
            Assert.IsTrue(TryFind(name, out _), name);
        }

        [Test]
        public void TheWingPivotsAreEmptyAndCarryTheWings()
        {
            Assert.IsTrue(TryFind("WingPivotL", out MantisShapePart pivot));
            Assert.AreEqual(MantisShapeKind.Pivot, pivot.Kind);
            Assert.IsTrue(TryFind("WingL", out MantisShapePart wing));
            Assert.AreEqual("WingPivotL", wing.Parent);
            Assert.AreEqual(MantisShapeRole.Wing, wing.Role);
        }

        [Test]
        public void TheBodyHasNoForelegsOfItsOwnBecauseTheWornPartSuppliesThem()
        {
            for (int i = 0; i < Parts.Count; i++)
                StringAssert.DoesNotContain("Fore", Parts[i].Name);
        }

        [Test]
        public void ItStandsOnFourWalkingLegs()
        {
            int legs = 0;
            for (int i = 0; i < Parts.Count; i++)
            {
                if (!Parts[i].Name.StartsWith("Leg")) continue;
                legs++;
                Assert.Less(Parts[i].LocalPosition.y, 0f, "Legs reach down from the body.");
            }
            Assert.AreEqual(4, legs);
        }

        [Test]
        public void LeftAndRightPartsMirrorEachOther()
        {
            int pairs = 0;
            for (int i = 0; i < Parts.Count; i++)
            {
                MantisShapePart left = Parts[i];
                if (!left.Name.EndsWith("L")) continue;
                string rightName = left.Name.Substring(0, left.Name.Length - 1) + "R";
                Assert.IsTrue(TryFind(rightName, out MantisShapePart right), rightName);
                Assert.AreEqual(-left.LocalPosition.x, right.LocalPosition.x, 1e-5f, left.Name);
                Assert.AreEqual(left.LocalPosition.y, right.LocalPosition.y, 1e-5f, left.Name);
                Assert.AreEqual(left.LocalPosition.z, right.LocalPosition.z, 1e-5f, left.Name);
                Assert.AreEqual(left.LocalScale, right.LocalScale, left.Name);
                pairs++;
            }
            Assert.GreaterOrEqual(pairs, 4);
        }

        [Test]
        public void EverySolidHasAPositiveSizeAndTheBodyIsLongerThanWide()
        {
            for (int i = 0; i < Parts.Count; i++)
            {
                Vector3 s = Parts[i].LocalScale;
                Assert.IsTrue(s.x > 0f && s.y > 0f && s.z > 0f, Parts[i].Name);
            }
            Assert.IsTrue(TryFind("Head", out MantisShapePart head));
            Assert.IsTrue(TryFind("Abdomen", out MantisShapePart abdomen));
            Assert.Greater(head.LocalPosition.z - abdomen.LocalPosition.z, 0.8f);
        }
    }
}
