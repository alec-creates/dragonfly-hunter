using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class MarshPaletteTests
    {
        private MarshPalette palette;

        [SetUp]
        public void SetUp() => palette = ScriptableObject.CreateInstance<MarshPalette>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(palette);

        private static float Saturation(Color c)
        {
            Color.RGBToHSV(c, out _, out float s, out _);
            return s;
        }

        [Test]
        public void TheAssetLoadsFromResources()
        {
            MarshPalette loaded = MarshPalette.Load();
            Assert.IsNotNull(loaded);
            Assert.AreSame(loaded, MarshPalette.Load());
        }

        [Test]
        public void TheGroundAndPlantsAreMutedGreensAndBrowns()
        {
            Color[] earth =
            {
                palette.grassDark, palette.grassLight, palette.moss, palette.dryGrass, palette.wetMud, palette.bark, palette.lilyPad, palette.leaf,
                palette.marshGrass.baseColor, palette.marshGrass.tipColor, palette.meadowGrass.tipColor, palette.mantisReeds.tipColor,
                palette.bulrush.tipColor, palette.cattailHead.tipColor,
            };
            foreach (Color c in earth)
            {
                Assert.Less(c.maxColorComponent, 0.5f, $"{c} is dark enough to read as marsh");
                Assert.Less(Saturation(c), 0.75f, $"{c} is muted");
                Assert.Greater(c.r + c.g, c.b * 2f, $"{c} leans green or brown, not blue");
            }
        }

        [Test]
        public void TheDaySunIsWarmGoldAndTheNightKeyIsCoolAndDim()
        {
            Assert.Greater(palette.day.key.r, palette.day.key.g);
            Assert.Greater(palette.day.key.g, palette.day.key.b);
            Assert.Greater(palette.night.key.b, palette.night.key.r);
            Assert.Less(palette.night.keyIntensity, palette.day.keyIntensity);
            Assert.Less(palette.night.fog.grayscale, palette.day.fog.grayscale);
        }

        [Test]
        public void TheWaterIsDarkAndMurky()
        {
            Assert.Less(palette.water.maxColorComponent, 0.2f);
            Assert.Greater(palette.water.a, 0.5f, "murky, not glassy");
            Assert.Greater(palette.underwaterFogDensity, palette.day.fogDensity);
        }

        [Test]
        public void ReedColoursWrapRoundTheListAndFallBackWithNone()
        {
            Assert.AreEqual(palette.reeds[0].baseColor, palette.Reed(palette.reeds.Length).baseColor);
            Assert.AreEqual(palette.reeds[1].tipColor, palette.Reed(-1 - palette.reeds.Length).tipColor);
            palette.reeds = new MarshPalette.Foliage[0];
            Assert.AreEqual(palette.grassDark, palette.Reed(3).baseColor);
        }

        [Test]
        public void ALookTakesTheLightFromThePaletteAndKeepsTheSkyDome()
        {
            var keep = new MarshDayCycle.Look { keyElevation = 33f, keyYaw = 120f, keyColor = Color.magenta, fogDensity = 1f };
            MarshDayCycle.Look look = palette.ToLook(palette.day, keep);
            Assert.AreEqual(33f, look.keyElevation);
            Assert.AreEqual(120f, look.keyYaw);
            Assert.AreEqual(palette.day.key, look.keyColor);
            Assert.AreEqual(palette.day.keyIntensity, look.keyIntensity);
            Assert.AreEqual(palette.day.fog, look.fogColor);
            Assert.AreEqual(palette.day.fogDensity, look.fogDensity);
        }

        [Test]
        public void TheHazeGlowRunsDayToSunsetToNight()
        {
            Assert.AreEqual(palette.day.hazeGlow, palette.HazeGlowAt(0f));
            Assert.AreEqual(palette.sunset.hazeGlow, palette.HazeGlowAt(0.5f));
            Assert.AreEqual(palette.night.hazeGlow, palette.HazeGlowAt(1f));
            Assert.AreEqual(palette.day.fog, palette.HazeColorAt(0f));
            Assert.AreEqual(palette.night.fog, palette.HazeColorAt(1f));
            Assert.Greater(palette.HazeColorAt(0f).r, palette.HazeColorAt(0f).b, "the day haze is warm");
        }

        [Test]
        public void TheFogIsGoldGreenByDayAmberAtDuskAndBlueGreenAtNight()
        {
            Color day = palette.day.fog, dusk = palette.sunset.fog, night = palette.night.fog;
            Assert.Greater(day.r, day.b, "day fog is warm");
            Assert.Greater(day.g, day.b, "day fog leans green-gold, not grey-blue");
            Assert.Greater(dusk.r, dusk.g);
            Assert.Greater(dusk.g, dusk.b, "dusk fog is amber");
            Assert.Greater(night.g, night.r, "night fog leans green");
            Assert.Greater(night.b, night.r, "night fog leans blue");
        }

        [Test]
        public void TheGradeRunsDayToSunsetToNightAndTurnsToTheMurkUnderWater()
        {
            Assert.AreEqual(palette.day.grade.temperature, palette.GradeAt(0f).temperature, 1e-5f);
            Assert.AreEqual(palette.sunset.grade.bloom, palette.GradeAt(0.5f).bloom, 1e-5f);
            Assert.AreEqual(palette.night.grade.exposure, palette.GradeAt(1f).exposure, 1e-5f);
            Assert.AreEqual(palette.underwaterGrade.tint, palette.GradeAt(0f, 1f).tint, 1e-5f);
            Assert.AreEqual(palette.GradeAt(0.3f).contrast, palette.GradeAt(0.3f, 0f).contrast, 1e-5f);
            float halfway = palette.GradeAt(0f, 0.5f).temperature;
            Assert.AreEqual((palette.day.grade.temperature + palette.underwaterGrade.temperature) * 0.5f, halfway, 1e-4f);
        }

        [Test]
        public void TheDayGradeIsWarmGoldWithTealShadowsAndTheNightIsCooler()
        {
            MarshPalette.Grade day = palette.day.grade, night = palette.night.grade;
            Assert.Greater(day.temperature, 0f, "warmer white balance by day");
            Assert.Greater(day.splitHighlights.r, day.splitHighlights.b, "gold highlights");
            Assert.Greater(day.splitShadows.g, day.splitShadows.r, "teal-green shadows");
            Assert.Greater(day.splitShadows.b, day.splitShadows.r, "teal-green shadows");
            Assert.Less(night.temperature, day.temperature);
            Assert.Greater(palette.sunset.grade.temperature, day.temperature, "dusk is the warmest");
            Assert.That(day.bloom, Is.InRange(0.1f, 1f), "gentle bloom");
        }

        [Test]
        public void GradeLerpBlendsEveryNumberAndClampsT()
        {
            MarshPalette.Grade a = MarshPalette.Grade.Neutral, b = palette.day.grade;
            MarshPalette.Grade mid = MarshPalette.Grade.Lerp(a, b, 0.5f);
            Assert.AreEqual(b.temperature * 0.5f, mid.temperature, 1e-5f);
            Assert.AreEqual(Vector4.Lerp(a.gain, b.gain, 0.5f), mid.gain);
            Assert.AreEqual(b.bloom, MarshPalette.Grade.Lerp(a, b, 7f).bloom, 1e-5f);
            Assert.AreEqual(a.contrast, MarshPalette.Grade.Lerp(a, b, -1f).contrast, 1e-5f);
        }

        [Test]
        public void ExposureRidesOnTheGainAndNeutralChangesNothing()
        {
            MarshPalette.Grade neutral = MarshPalette.Grade.Neutral;
            Assert.AreEqual(new Vector4(1f, 1f, 1f, 0f), neutral.GainWithExposure());
            Assert.AreEqual(new Color(0.5f, 0.5f, 0.5f), neutral.splitShadows);
            neutral.exposure = 1f;
            // URP strips the luminance from the rgb trackball, so the exposure has to ride on the offset.
            Assert.AreEqual(2f, neutral.GainWithExposure().w + 1f, 1e-5f, "one stop doubles");
            Assert.AreEqual(1f, neutral.GainWithExposure().x, 1e-5f, "the tint is left alone");
            neutral.exposure = -1f;
            Assert.AreEqual(0.5f, neutral.GainWithExposure().w + 1f, 1e-5f, "one stop down halves");
        }

        [Test]
        public void TheMantisEyesOnlyGlintAndGlintMoreAtNight()
        {
            Assert.Less(palette.mantisEyes.maxColorComponent, 0.3f, "dark eyes, not lamps");
            Assert.AreEqual(palette.mantisEyeGlintDay, palette.MantisEyeGlintAt(0f));
            Assert.AreEqual(palette.mantisEyeGlintNight, palette.MantisEyeGlintAt(1f));
            Assert.Greater(palette.MantisEyeGlintAt(1f).maxColorComponent, palette.MantisEyeGlintAt(0f).maxColorComponent);
            Assert.Less(palette.MantisEyeGlintAt(1f).maxColorComponent, 0.5f, "still subtle at night");
        }

        [Test]
        public void HazardColoursAreMutedButKeepTheirHue()
        {
            var tell = new Color(0.95f, 0.30f, 0.42f, 0.5f);
            Color muted = palette.MuteToMarsh(tell);
            Color.RGBToHSV(tell, out float h0, out float s0, out float v0);
            Color.RGBToHSV(muted, out float h1, out float s1, out float v1);
            Assert.AreEqual(h0, h1, 1e-3f);
            Assert.Less(s1, s0);
            Assert.Less(v1, v0);
            Assert.AreEqual(tell.a, muted.a);
        }

        [Test]
        public void TheWingsAreMostlyClearWithDarkVeins()
        {
            Assert.That(palette.dragonflyWing.a, Is.InRange(0.25f, 0.35f));
            Assert.Less(palette.wingVein.maxColorComponent, 0.2f);
            Assert.Greater(palette.wingIridescence.g, palette.wingIridescence.r, "teal-green sheen");
        }

        [Test]
        public void TheAssetMatchesTheStyleRules()
        {
            MarshPalette asset = MarshPalette.Load();
            Assert.Greater(asset.day.grade.temperature, 0f);
            Assert.Greater(asset.day.fog.g, asset.day.fog.b);
            Assert.Greater(asset.night.fog.g, asset.night.fog.r);
            Assert.Greater(asset.underwaterGrade.gain.y, 0f, "the underwater grade is filled in, not black");
            Assert.Greater(asset.night.grade.gamma.x, 0f, "the night grade is filled in, not black");
        }
    }
}
