using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class TerrariumGlassRulesTests
    {
        private static readonly Rect Bounds = new Rect(-40f, -110f, 80f, 220f);
        private const float Strength = 6f;

        [Test]
        public void DistanceIsToTheNearestWallAndNegativeOutside()
        {
            Assert.AreEqual(40f, TerrariumGlassRules.DistanceToGlass(Bounds, Vector2.zero), 1e-4f);
            Assert.AreEqual(2f, TerrariumGlassRules.DistanceToGlass(Bounds, new Vector2(38f, 0f)), 1e-4f);
            Assert.AreEqual(5f, TerrariumGlassRules.DistanceToGlass(Bounds, new Vector2(0f, -105f)), 1e-4f);
            Assert.Less(TerrariumGlassRules.DistanceToGlass(Bounds, new Vector2(41f, 0f)), 0f);
        }

        [Test]
        public void InwardNormalPointsAwayFromTheNearestWall()
        {
            Assert.AreEqual(Vector2.left, TerrariumGlassRules.InwardNormal(Bounds, new Vector2(39f, 10f)));
            Assert.AreEqual(Vector2.right, TerrariumGlassRules.InwardNormal(Bounds, new Vector2(-39f, 10f)));
            Assert.AreEqual(Vector2.down, TerrariumGlassRules.InwardNormal(Bounds, new Vector2(0f, 109f)));
            Assert.AreEqual(Vector2.up, TerrariumGlassRules.InwardNormal(Bounds, new Vector2(0f, -109f)));
        }

        [Test]
        public void GlassIsInvisibleBeyondTheFadeInDistanceAndFullAtTheGlass()
        {
            Assert.AreEqual(0f, TerrariumGlassRules.Visibility(5f, 5f));
            Assert.AreEqual(0f, TerrariumGlassRules.Visibility(12f, 5f));
            Assert.AreEqual(1f, TerrariumGlassRules.Visibility(0f, 5f), 1e-5f);
            float half = TerrariumGlassRules.Visibility(2.5f, 5f);
            Assert.Greater(half, 0f);
            Assert.Less(half, 1f);
            Assert.Greater(TerrariumGlassRules.Visibility(1f, 5f), TerrariumGlassRules.Visibility(3f, 5f));
        }

        [Test]
        public void ZeroFadeInShowsOnlyAtTheGlass()
        {
            Assert.AreEqual(0f, TerrariumGlassRules.Visibility(0.1f, 0f));
            Assert.AreEqual(1f, TerrariumGlassRules.Visibility(0f, 0f));
        }

        [Test]
        public void AwayFromTheGlassVelocityIsUntouched()
        {
            var v = new Vector3(5f, 1f, -3f);
            Assert.AreEqual(v, TerrariumGlassRules.Bump(Bounds, new Vector3(30f, 2f, 0f), v, Strength));
        }

        [Test]
        public void AtTheGlassOutwardSpeedTurnsIntoAnInwardDriftOfTheBounceStrength()
        {
            var position = new Vector3(40f, 2f, 0f);
            Vector3 bumped = TerrariumGlassRules.Bump(Bounds, position, new Vector3(8f, 1f, 2f), Strength);
            Assert.AreEqual(-Strength, bumped.x, 1e-4f);
            Assert.AreEqual(1f, bumped.y, 1e-4f, "climb and sideways speed are kept");
            Assert.AreEqual(2f, bumped.z, 1e-4f);
        }

        [Test]
        public void TheBumpIsGentlerFurtherFromTheGlass()
        {
            Vector3 close = TerrariumGlassRules.Bump(Bounds, new Vector3(39.8f, 0f, 0f), Vector3.zero, Strength);
            Vector3 far = TerrariumGlassRules.Bump(Bounds, new Vector3(39.2f, 0f, 0f), Vector3.zero, Strength);
            Assert.Less(close.x, far.x);
            Assert.Less(far.x, 0f);
            Assert.GreaterOrEqual(close.x, -Strength);
        }

        [Test]
        public void ABugAlreadyMovingInFastEnoughKeepsItsSpeed()
        {
            var v = new Vector3(-10f, 0f, 0f);
            Assert.AreEqual(v, TerrariumGlassRules.Bump(Bounds, new Vector3(39.9f, 0f, 0f), v, Strength));
        }

        [Test]
        public void TheBumpWorksOnTheNorthAndSouthGlassToo()
        {
            Vector3 north = TerrariumGlassRules.Bump(Bounds, new Vector3(0f, 0f, 110f), new Vector3(0f, 0f, 4f), Strength);
            Vector3 south = TerrariumGlassRules.Bump(Bounds, new Vector3(0f, 0f, -110f), new Vector3(0f, 0f, -4f), Strength);
            Assert.AreEqual(-Strength, north.z, 1e-4f);
            Assert.AreEqual(Strength, south.z, 1e-4f);
        }

        [Test]
        public void ZeroBounceStrengthNeverPushes()
        {
            var v = new Vector3(3f, 0f, 0f);
            Assert.AreEqual(v, TerrariumGlassRules.Bump(Bounds, new Vector3(40f, 0f, 0f), v, 0f));
        }
    }
}
