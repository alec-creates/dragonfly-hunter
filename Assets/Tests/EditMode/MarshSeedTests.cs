using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class MarshSeedTests
    {
        [Test]
        public void CodesRoundTripForEdgeAndOrdinarySeeds()
        {
            foreach (int seed in new[] { 0, 1, -1, 42, int.MaxValue, int.MinValue, 123456789, -987654321 })
            {
                string code = MarshSeed.ToCode(seed);
                Assert.AreEqual(MarshSeed.CodeLength, code.Length, code);
                Assert.IsTrue(MarshSeed.TryParse(code, out int back), code);
                Assert.AreEqual(seed, back, code);
            }
        }

        [Test]
        public void NewSeedsRoundTripAndVary()
        {
            int first = MarshSeed.NewSeed();
            bool differs = false;
            for (int i = 0; i < 16; i++)
            {
                int seed = MarshSeed.NewSeed();
                differs |= seed != first;
                Assert.IsTrue(MarshSeed.TryParse(MarshSeed.ToCode(seed), out int back));
                Assert.AreEqual(seed, back);
            }
            Assert.IsTrue(differs, "Sixteen fresh seeds should not all match.");
        }

        [Test]
        public void CodesUseOnlyUnambiguousCharacters()
        {
            string code = MarshSeed.ToCode(-1);
            Assert.AreEqual("3ZZZZZZ", code);
            foreach (char c in MarshSeed.ToCode(0x7A3C91F5)) Assert.IsFalse("ILOU".Contains(c.ToString()), code);
        }

        [Test]
        public void ParsingForgivesCaseDashesAndLookAlikes()
        {
            string code = MarshSeed.ToCode(20261216);
            Assert.IsTrue(MarshSeed.TryParse(code.ToLowerInvariant(), out int lower));
            Assert.AreEqual(20261216, lower);
            Assert.IsTrue(MarshSeed.TryParse(code.Substring(0, 4) + "-" + code.Substring(4), out int dashed));
            Assert.AreEqual(20261216, dashed);

            Assert.IsTrue(MarshSeed.TryParse("0000O1L", out int lookAlike));
            Assert.IsTrue(MarshSeed.TryParse("0000011", out int plain));
            Assert.AreEqual(plain, lookAlike);
        }

        [Test]
        public void ParsingRejectsBadCodes()
        {
            Assert.IsFalse(MarshSeed.TryParse(null, out _));
            Assert.IsFalse(MarshSeed.TryParse("", out _));
            Assert.IsFalse(MarshSeed.TryParse("ABC", out _), "Too short.");
            Assert.IsFalse(MarshSeed.TryParse("ABCDEFGH", out _), "Too long.");
            Assert.IsFalse(MarshSeed.TryParse("ABCDEFU", out _), "U is not in the alphabet.");
            Assert.IsFalse(MarshSeed.TryParse("ABC!EFG", out _));
            Assert.IsFalse(MarshSeed.TryParse("4000000", out _), "Bigger than 32 bits.");
        }
    }
}
