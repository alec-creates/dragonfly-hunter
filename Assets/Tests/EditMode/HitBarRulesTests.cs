using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class HitBarRulesTests
    {
        [Test]
        public void TimeAlpha_HoldsThenFades()
        {
            Assert.AreEqual(1f, HitBarRules.TimeAlpha(0f, false));
            Assert.AreEqual(1f, HitBarRules.TimeAlpha(HitBarRules.HoldSeconds, false));
            Assert.AreEqual(0.5f, HitBarRules.TimeAlpha(HitBarRules.HoldSeconds + HitBarRules.FadeSeconds / 2f, false), 0.001f);
            Assert.AreEqual(0f, HitBarRules.TimeAlpha(HitBarRules.HoldSeconds + HitBarRules.FadeSeconds, false), 0.0001f);
            Assert.IsTrue(HitBarRules.Expired(HitBarRules.HoldSeconds + HitBarRules.FadeSeconds + 0.1f, false));
            Assert.IsFalse(HitBarRules.Expired(1f, false));
        }

        [Test]
        public void TimeAlpha_EatenBugFadesSooner()
        {
            Assert.AreEqual(1f, HitBarRules.TimeAlpha(1f, false));
            Assert.Less(HitBarRules.TimeAlpha(1f, true), 1f);
        }

        [Test]
        public void RangeAlpha_FadesNearTheEdgeOfRange()
        {
            Assert.AreEqual(1f, HitBarRules.RangeAlpha(5f));
            Assert.AreEqual(1f, HitBarRules.RangeAlpha(HitBarRules.Range - HitBarRules.RangeFadeBand));
            Assert.AreEqual(0.5f, HitBarRules.RangeAlpha(HitBarRules.Range - HitBarRules.RangeFadeBand / 2f), 0.001f);
            Assert.AreEqual(0f, HitBarRules.RangeAlpha(HitBarRules.Range + 1f));
        }

        [Test]
        public void Fill_IsSafeWithoutAMaximum()
        {
            Assert.AreEqual(0.25f, HitBarRules.Fill(5f, 20f), 0.0001f);
            Assert.AreEqual(0f, HitBarRules.Fill(5f, 0f));
            Assert.AreEqual(1f, HitBarRules.Fill(30f, 20f));
        }

        [Test]
        public void Chip_WaitsThenDrainsToTheFill()
        {
            Assert.AreEqual(1f, HitBarRules.Chip(1f, 0.6f, 0.1f, 0.1f), "waits after the hit");
            float drained = HitBarRules.Chip(1f, 0.6f, 1f, 0.1f);
            Assert.Less(drained, 1f);
            Assert.GreaterOrEqual(drained, 0.6f);
            Assert.AreEqual(0.6f, HitBarRules.Chip(0.61f, 0.6f, 1f, 1f), 0.0001f);
            Assert.AreEqual(0.8f, HitBarRules.Chip(0.5f, 0.8f, 1f, 0.1f), 0.0001f, "healing lifts it at once");
        }
    }
}
