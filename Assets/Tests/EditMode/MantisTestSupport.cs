using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    internal static class MantisTestSupport
    {
        public const string Raptorial = "ma_raptorial_forelegs";

        public static readonly MantisTuning Tuning = MantisTuning.Default;

        public static PartBuild Build(SpeciesId species, params string[] ids)
        {
            PartBuildResult result = ArenaMatch.NormalizedBuild(species, ids);
            Assert.IsTrue(result.IsValid, string.Join(",", ids));
            return result.Build;
        }

        public static PartBuild DefaultMantis => PartsEvolutionService.DefaultBuild(SpeciesId.PrayingMantis);

        public static MantisGrab GrabWith(PartBuild build) => new MantisGrab(Tuning.Grab, build);

        /// <summary>Starts a grab and ticks it to the end of its wind-up.</summary>
        public static void WindUp(MantisGrab grab, bool ambush = false)
        {
            Assert.IsTrue(grab.TryBegin(ambush));
            int guard = 0;
            while (grab.Phase == MantisGrabPhase.WindUp && guard++ < 100) grab.Tick(0.05f);
            Assert.AreEqual(MantisGrabPhase.Resolving, grab.Phase);
        }

        /// <summary>A grab holding an adult dragonfly (id 1) from a mantis (id 4) in the default config.</summary>
        public static MantisGrab Holding(PartBuild build)
        {
            MantisGrab grab = GrabWith(build);
            WindUp(grab);
            MantisGrabResult result = grab.Resolve(PvpFixtures.Mantis(4), PvpFixtures.Dragonfly(1), 1.5f, PvpFixtures.Config);
            Assert.IsTrue(result.Connected, result.Miss.ToString());
            Assert.IsTrue(grab.IsHolding);
            return grab;
        }

        /// <summary>Ticks a hold to its end and returns the damage dealt over the hold.</summary>
        public static float RunHold(MantisGrab grab, float step = 0.05f)
        {
            float total = 0f;
            int guard = 0;
            while (grab.IsHolding && guard++ < 1000) total += grab.Tick(step).Damage;
            return total;
        }
    }
}
