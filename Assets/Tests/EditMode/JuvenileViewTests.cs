using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    /// <summary>The juvenile camera's land framing per species.</summary>
    public class JuvenileViewTests
    {
        [Test]
        public void TheMantisNymphIsFramedCloseEnoughToReadItAndItsPrey()
        {
            float height = JuvenileView.HeightFor(SpeciesId.PrayingMantis);
            Assert.GreaterOrEqual(height, 2.8f);
            Assert.LessOrEqual(height, 3.5f);
            float distance = JuvenileView.Distance(height, JuvenileView.DistanceBehindFor(SpeciesId.PrayingMantis));
            Assert.Less(distance, 4f, "Springtails under a metre away must read on screen.");
            Assert.Less(distance, JuvenileView.Distance(JuvenileView.DefaultHeight, JuvenileView.DefaultDistanceBehind) * 0.5f);
        }

        [Test]
        public void TheMantisNymphViewStillLooksMostlyDownSoControlsStayReadable()
        {
            float pitch = JuvenileView.Pitch(JuvenileView.MantisNymphHeight, JuvenileView.MantisNymphDistanceBehind);
            Assert.Greater(pitch, 50f);
            Assert.Less(pitch, 75f);
        }

        [Test]
        public void TheDragonflyNymphAndMothLarvaKeepThePondFraming()
        {
            Assert.AreEqual(JuvenileView.DefaultHeight, JuvenileView.HeightFor(SpeciesId.Dragonfly));
            Assert.AreEqual(JuvenileView.DefaultDistanceBehind, JuvenileView.DistanceBehindFor(SpeciesId.Dragonfly));
            Assert.AreEqual(JuvenileView.DefaultHeight, JuvenileView.HeightFor(SpeciesId.Moth));
            Assert.AreEqual(JuvenileView.DefaultDistanceBehind, JuvenileView.DistanceBehindFor(SpeciesId.Moth));
        }
    }
}
