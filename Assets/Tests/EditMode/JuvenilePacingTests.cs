using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class JuvenilePacingTests
    {
        private const float SceneGrowthToMolt = 100f;

        [TestCase(SpeciesId.Dragonfly)]
        [TestCase(SpeciesId.Moth)]
        [TestCase(SpeciesId.PrayingMantis)]
        public void AnActiveFeedingFrenzyMoltsInNinetyToOneHundredTwentySeconds(SpeciesId species)
        {
            float seconds = JuvenilePacing.SecondsToMolt(species);
            Assert.That(seconds, Is.InRange(JuvenilePacing.TargetMinSeconds, JuvenilePacing.TargetMaxSeconds), species.ToString());
            Assert.AreEqual(90f, JuvenilePacing.TargetMinSeconds);
            Assert.AreEqual(120f, JuvenilePacing.TargetMaxSeconds);
        }

        [TestCase(SpeciesId.Dragonfly)]
        [TestCase(SpeciesId.Moth)]
        [TestCase(SpeciesId.PrayingMantis)]
        public void ExactlyTheFoodBudgetFillsTheMoltBar(SpeciesId species)
        {
            int food = JuvenilePacing.FoodToMolt(species);
            float perFood = JuvenilePacing.GrowthPerFood(species, SceneGrowthToMolt);
            float growth = 0f;
            for (int i = 0; i < food - 1; i++) growth += perFood;
            Assert.Less(growth, SceneGrowthToMolt - 0.001f, "one food short is not grown");
            growth += perFood;
            // RunState.ReadyToMolt allows the same hair of float slack.
            Assert.GreaterOrEqual(growth, SceneGrowthToMolt - 0.001f, "the last food fills the bar");
            Assert.AreEqual(food, JuvenilePacing.FoodEaten(growth, SceneGrowthToMolt, perFood));
            Assert.AreEqual(food, JuvenilePacing.FoodNeeded(SceneGrowthToMolt, perFood));
        }

        [Test]
        public void ThePaceDoesNotDependOnTheScenesGrowthScale()
        {
            foreach (JuvenileDefinition juvenile in JuvenileCatalog.All)
            {
                foreach (float scale in new[] { 50f, 100f, 240f })
                    Assert.AreEqual(juvenile.FoodToMolt, JuvenilePacing.FoodNeeded(scale, JuvenilePacing.GrowthPerFood(juvenile.Species, scale)), juvenile.Name);
            }
        }

        [Test]
        public void RarePreyCountAsMoreThanOneFood()
        {
            float perFood = JuvenilePacing.GrowthPerFood(SpeciesId.Dragonfly, SceneGrowthToMolt);
            Assert.AreEqual(perFood, JuvenilePacing.GrowthForCatch(perFood, JuvenilePacing.StandardFoodGrowth), 1e-5f);
            Assert.AreEqual(perFood * 1.4f, JuvenilePacing.GrowthForCatch(perFood, 14f), 1e-5f, "the armored beetle larva");
            Assert.AreEqual(0f, JuvenilePacing.GrowthForCatch(perFood, -3f));
        }

        [Test]
        public void TheHudLabelCountsFoodTowardTheMolt()
        {
            float perFood = JuvenilePacing.GrowthPerFood(SpeciesId.Dragonfly, SceneGrowthToMolt);
            Assert.AreEqual("Molt 0/12", JuvenilePacing.ProgressLabel(0f, SceneGrowthToMolt, perFood));
            Assert.AreEqual("Molt 5/12", JuvenilePacing.ProgressLabel(perFood * 5f, SceneGrowthToMolt, perFood));
            Assert.AreEqual("Molt 12/12", JuvenilePacing.ProgressLabel(SceneGrowthToMolt * 3f, SceneGrowthToMolt, perFood), "capped at a full bar");
            // Quick Test Mode pays a tadpole's growth toward a three-tadpole bar.
            Assert.AreEqual("Molt 1/3", JuvenilePacing.ProgressLabel(10f, 30f, 10f));
        }

        [Test]
        public void EachJuvenileHasAPositiveFoodBudget()
        {
            foreach (JuvenileDefinition juvenile in JuvenileCatalog.All)
            {
                Assert.GreaterOrEqual(juvenile.FoodToMolt, 1, juvenile.Name);
                Assert.Greater(juvenile.SecondsPerFood, 0f, juvenile.Name);
            }
        }

        [Test]
        public void TheLandCameraFramesTheJuvenileFromSevenToTenMetresUp()
        {
            float height = JuvenileView.DefaultHeight;
            float back = JuvenileView.DefaultDistanceBehind;
            Assert.That(height, Is.InRange(7f, 10f));
            Assert.Less(JuvenileView.Distance(height, back), 11f, "much closer than the old 16 m");
            Assert.That(JuvenileView.Pitch(height, back), Is.InRange(55f, 75f), "top-down, but tilted so the screen keeps a forward");
            Vector3 offset = JuvenileView.Offset(height, back);
            Assert.AreEqual(0f, offset.x);
            Assert.AreEqual(height, offset.y);
            Assert.AreEqual(-back, offset.z, "behind, so the camera faces +Z and controls stay put");
        }

        [Test]
        public void TintRolesPutTheMostSharedMaterialOnTheBody()
        {
            var accent = new List<bool>();
            // The moth larva: a spotted head and five skin segments.
            JuvenileTint.Roles(new[] { 7, 3, 3, 3, 3, 3 }, accent);
            CollectionAssert.AreEqual(new[] { true, false, false, false, false, false }, accent);
            // The dragonfly nymph: body and jaw tie, so the first (the body) wins.
            JuvenileTint.Roles(new[] { 1, 2 }, accent);
            CollectionAssert.AreEqual(new[] { false, true }, accent);
            JuvenileTint.Roles(new int[0], accent);
            Assert.AreEqual(0, accent.Count);
        }

        [Test]
        public void TintPacksBothColoursAndNeverReadsAsNone()
        {
            var baseColor = new Color32(12, 200, 34, 255);
            var accentColor = new Color32(250, 1, 99, 255);
            ulong packed = JuvenileTint.Pack(baseColor, accentColor);
            Assert.AreNotEqual(JuvenileTint.None, packed);
            Assert.IsTrue(JuvenileTint.TryUnpack(packed, out Color32 b, out Color32 a));
            Assert.AreEqual(baseColor, b);
            Assert.AreEqual(accentColor, a);
            Assert.AreNotEqual(JuvenileTint.None, JuvenileTint.Pack(new Color32(0, 0, 0, 255), new Color32(0, 0, 0, 255)), "black is still a tint");
            Assert.IsFalse(JuvenileTint.TryUnpack(JuvenileTint.None, out _, out _));
        }
    }
}
