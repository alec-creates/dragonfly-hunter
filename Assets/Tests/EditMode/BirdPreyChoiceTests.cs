using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class BirdPreyChoiceTests
    {
        private const float DetectRange = 24f;

        [Test]
        public void DragonfliesRankByPlainDistance()
        {
            Assert.AreEqual(30f, BirdPreyChoice.Rank(SpeciesId.Dragonfly, 30f, 1f, DetectRange));
            // Out of sight still counts for a dragonfly: the bird drifts over it as before moths were on the menu.
            Assert.AreEqual(30f, BirdPreyChoice.Rank(SpeciesId.Dragonfly, 30f, BugVisibility.Floor, DetectRange));
        }

        [Test]
        public void AMothMustBeClearlyCloserToWin()
        {
            float moth = BirdPreyChoice.Rank(SpeciesId.Moth, 18f, 1f, DetectRange);
            Assert.AreEqual(18f / BirdPreyChoice.MothInterest, moth, 1e-4f);
            Assert.Greater(moth, BirdPreyChoice.Rank(SpeciesId.Dragonfly, 40f, 1f, DetectRange), "a dragonfly at 40 m still beats a moth at 18 m");
            Assert.Less(BirdPreyChoice.Rank(SpeciesId.Moth, 15f, 1f, DetectRange),
                BirdPreyChoice.Rank(SpeciesId.Dragonfly, 60f, 1f, DetectRange));
        }

        [Test]
        public void AHiddenMothIsNeverPicked()
        {
            // In a Broad Fern its visibility is the floor: 24 m x 0.2 = 4.8 m, far below a circling bird.
            Assert.IsTrue(float.IsPositiveInfinity(BirdPreyChoice.Rank(SpeciesId.Moth, 15f, BugVisibility.Floor, DetectRange)));
            Assert.IsFalse(float.IsPositiveInfinity(BirdPreyChoice.Rank(SpeciesId.Moth, 15f, 1f, DetectRange)));
        }

        [Test]
        public void MantisesAndBadDistancesAreIgnored()
        {
            Assert.IsTrue(float.IsPositiveInfinity(BirdPreyChoice.Rank(SpeciesId.PrayingMantis, 5f, 1f, DetectRange)));
            Assert.IsTrue(float.IsPositiveInfinity(BirdPreyChoice.Rank(SpeciesId.Dragonfly, float.NaN, 1f, DetectRange)));
            Assert.IsTrue(float.IsPositiveInfinity(BirdPreyChoice.Rank(SpeciesId.Dragonfly, -1f, 1f, DetectRange)));
        }
    }
}
