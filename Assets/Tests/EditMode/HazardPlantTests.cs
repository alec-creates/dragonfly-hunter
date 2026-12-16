using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class HazardPlantTests
    {
        private static HazardPlantTuning Defaults(HazardLook look)
        {
            var plant = ScriptableObject.CreateInstance<HazardPlant>();
            try
            {
                plant.UseDefaultsFor(look);
                return plant.Tuning;
            }
            finally
            {
                Object.DestroyImmediate(plant);
            }
        }

        // ---------- Who each plant affects ----------

        [Test]
        public void ThornbushHurtsEveryBugAFlyIsNotABug()
        {
            HazardPlantTuning thorn = Defaults(HazardLook.Thornbush);
            foreach (SpeciesId species in new[] { SpeciesId.Dragonfly, SpeciesId.Moth, SpeciesId.PrayingMantis })
            {
                HazardContact touch = HazardRules.Touch(thorn, HazardRules.TargetOf(species));
                Assert.IsTrue(touch.Hurts, species.ToString());
                Assert.AreEqual(5f, touch.Damage, 1e-4f, "Small damage.");
                Assert.IsFalse(touch.HasStatus, "Thorns only sting.");
            }
            Assert.IsTrue(HazardRules.Touch(thorn, HazardTargets.Fly).IsNothing);
            Assert.AreEqual(HazardTrigger.Contact, thorn.Trigger, "Brushing or dashing through both count: no part makes a bug immune.");
        }

        [Test]
        public void SundewHoldsSmallBugsAndOnlySlowsDragonflies()
        {
            HazardPlantTuning sundew = Defaults(HazardLook.Sundew);
            HazardContact moth = HazardRules.Touch(sundew, HazardTargets.Moth);
            Assert.IsTrue(moth.Holds);
            Assert.IsTrue(moth.Slows, "A held moth is slowed after it pulls free.");
            Assert.IsFalse(moth.Hurts, "Sticky, not sharp.");

            HazardContact fly = HazardRules.Touch(sundew, HazardTargets.Fly);
            Assert.IsTrue(fly.Holds);

            HazardContact dragonfly = HazardRules.Touch(sundew, HazardTargets.Dragonfly);
            Assert.IsFalse(dragonfly.Holds, "Too big to hold.");
            Assert.IsTrue(dragonfly.Slows);
            Assert.Greater(dragonfly.SlowScale, 0.3f, "Just slowed a bit.");
            Assert.Less(dragonfly.SlowScale, 1f);
            Assert.IsFalse(dragonfly.Hurts);
        }

        [Test]
        public void SnapTrapHurtsDragonfliesAndFliesAndIgnoresMoths()
        {
            HazardPlantTuning trap = Defaults(HazardLook.SnapTrap);
            Assert.AreEqual(HazardTrigger.Snap, trap.Trigger);
            Assert.IsTrue(HazardRules.SetsOff(trap, HazardTargets.Dragonfly));
            Assert.IsTrue(HazardRules.SetsOff(trap, HazardTargets.Fly));
            Assert.IsFalse(HazardRules.SetsOff(trap, HazardTargets.Moth), "Too light to set it off.");
            Assert.IsTrue(HazardRules.Touch(trap, HazardTargets.Moth).IsNothing, "Not hurt when it snaps on something else either.");
            Assert.IsTrue(HazardRules.Touch(trap, HazardTargets.Dragonfly).Hurts);
            Assert.Greater(HazardRules.Touch(trap, HazardTargets.Dragonfly).Damage, Defaults(HazardLook.Thornbush).Damage,
                "A snap bites harder than a thorn.");
        }

        [Test]
        public void BroadFernHidesMothsButNotDragonfliesAndDoesNoHarm()
        {
            HazardPlantTuning fern = Defaults(HazardLook.BroadFern);
            Assert.IsTrue(HazardRules.Conceals(fern, HazardTargets.Moth));
            Assert.IsFalse(HazardRules.Conceals(fern, HazardTargets.Dragonfly), "Dragonflies can't hide in it.");
            Assert.IsFalse(HazardRules.Conceals(fern, HazardTargets.Mantis));
            foreach (HazardTargets who in new[] { HazardTargets.Moth, HazardTargets.Dragonfly, HazardTargets.Fly })
                Assert.IsTrue(HazardRules.Touch(fern, who).IsNothing, who.ToString());
            Assert.Less(fern.ConcealBrightness, 1f, "Dimmed for other players.");
            Assert.Greater(fern.ConcealBrightness, 0f, "Dimmed, not invisible.");
        }

        [Test]
        public void FernHidesAMothOnlyWhileItIsInside()
        {
            HazardPlantTuning fern = Defaults(HazardLook.BroadFern);
            var plant = new Vector3(10f, 0f, 10f);
            Assert.IsTrue(HazardRules.Inside(fern, plant, new Vector3(10.5f, 0.8f, 10.5f)));
            Assert.IsFalse(HazardRules.Inside(fern, plant, new Vector3(10f + fern.Radius + 0.1f, 0.8f, 10f)), "Out to the side.");
            Assert.IsFalse(HazardRules.Inside(fern, plant, new Vector3(10f, fern.Height + 0.1f, 10f)), "Above the fronds.");
            Assert.IsTrue(HazardRules.Inside(fern, plant, new Vector3(10f, -0.3f, 10f)), "Hugging the ground just below its base.");
        }

        [Test]
        public void TargetsFollowSpecies()
        {
            Assert.AreEqual(HazardTargets.Dragonfly, HazardRules.TargetOf(SpeciesId.Dragonfly));
            Assert.AreEqual(HazardTargets.Moth, HazardRules.TargetOf(SpeciesId.Moth));
            Assert.AreEqual(HazardTargets.Mantis, HazardRules.TargetOf(SpeciesId.PrayingMantis));
            Assert.IsTrue(HazardRules.Affects(HazardTargets.Bugs, HazardTargets.Moth));
            Assert.IsFalse(HazardRules.Affects(HazardTargets.Bugs, HazardTargets.Fly));
            Assert.IsFalse(HazardRules.Affects(HazardTargets.All, HazardTargets.None));
        }

        // ---------- Damage ----------

        [Test]
        public void HazardsWoundButNeverKill()
        {
            Assert.AreEqual(95f, HazardRules.VitalityAfter(100f, 5f), 1e-4f);
            Assert.AreEqual(1f, HazardRules.VitalityAfter(4f, 18f), 1e-4f, "Always leaves at least 1.");
            Assert.AreEqual(1f, HazardRules.VitalityAfter(1f, 18f), 1e-4f);
            Assert.AreEqual(50f, HazardRules.VitalityAfter(50f, 0f), 1e-4f);
        }

        [Test]
        public void ThornbushStingsOncePerCooldownPerBug()
        {
            HazardPlantTuning thorn = Defaults(HazardLook.Thornbush);
            var clock = new HazardHitClock();
            Assert.IsTrue(clock.TryHit(7, 0f, thorn.HitCooldown));
            Assert.IsFalse(clock.TryHit(7, 0.5f, thorn.HitCooldown), "Still brushing through: no second sting yet.");
            Assert.IsTrue(clock.TryHit(8, 0.5f, thorn.HitCooldown), "Another bug has its own cooldown.");
            Assert.IsTrue(clock.TryHit(7, thorn.HitCooldown, thorn.HitCooldown));

            clock.Forget(100f);
            Assert.AreEqual(0, clock.Count, "Expired bugs are forgotten.");
        }

        // ---------- Hold and slow timing ----------

        [Test]
        public void HeldThenSlowedThenFree()
        {
            HazardPlantTuning sundew = Defaults(HazardLook.Sundew);
            var status = new HazardStatus();
            Assert.IsTrue(status.Apply(HazardRules.Touch(sundew, HazardTargets.Moth)));
            Assert.IsTrue(status.IsHeld);
            Assert.AreEqual(0f, status.SpeedScale, "Held fast.");

            status.Tick(sundew.HoldSeconds - 0.05f);
            Assert.IsTrue(status.IsHeld);
            Assert.AreEqual(sundew.SlowSeconds, status.SlowRemaining, 1e-4f, "The slow waits for the hold to end.");

            status.Tick(0.1f);
            Assert.IsFalse(status.IsHeld);
            Assert.IsTrue(status.IsSlowed);
            Assert.AreEqual(sundew.SlowScale, status.SpeedScale, 1e-4f);

            status.Tick(sundew.SlowSeconds - 0.2f);
            Assert.IsTrue(status.IsSlowed);
            status.Tick(0.3f);
            Assert.IsFalse(status.IsActive);
            Assert.AreEqual(1f, status.SpeedScale);
        }

        [Test]
        public void AHeldBugCanAlwaysPullFree()
        {
            HazardPlantTuning sundew = Defaults(HazardLook.Sundew);
            HazardContact touch = HazardRules.Touch(sundew, HazardTargets.Moth);
            var status = new HazardStatus();
            status.Apply(touch);
            status.Tick(sundew.HoldSeconds + 0.01f);
            Assert.IsFalse(status.IsHeld);

            status.Apply(touch);
            Assert.IsFalse(status.IsHeld, "Still inside right after the hold: not grabbed again at once.");

            status.Tick(sundew.RegrabSeconds);
            Assert.IsTrue(status.CanBeHeld);
            status.Apply(touch);
            Assert.IsTrue(status.IsHeld, "Back in after the regrab time: grabbed again.");
        }

        [Test]
        public void ADragonflyInASundewIsOnlySlowedAndNotSpammed()
        {
            HazardPlantTuning sundew = Defaults(HazardLook.Sundew);
            HazardContact touch = HazardRules.Touch(sundew, HazardTargets.Dragonfly);
            var status = new HazardStatus();
            Assert.IsTrue(status.Apply(touch), "First touch: tell the owner.");
            Assert.IsFalse(status.IsHeld);
            Assert.AreEqual(sundew.SlowScale, status.SpeedScale, 1e-4f);
            Assert.IsFalse(status.Apply(touch), "Refreshing a fresh slow every frame is not news.");
            status.Tick(sundew.SlowSeconds * 0.6f);
            Assert.IsTrue(status.Apply(touch), "Once it has run low, the refresh is sent.");
        }

        [Test]
        public void AnOwnerMirrorsTheHostsStatus()
        {
            var status = new HazardStatus();
            status.Mirror(1.2f, 1.5f, 0.6f);
            Assert.IsTrue(status.IsHeld);
            status.Tick(1.3f);
            Assert.AreEqual(0.6f, status.SpeedScale, 1e-4f);
            status.Mirror(0f, 0f, 0f);
            Assert.IsTrue(status.IsSlowed, "An empty update changes nothing.");
        }

        // ---------- The snap ----------

        [Test]
        public void SnapTrapTelegraphsThenSnapsThenRearms()
        {
            HazardPlantTuning trap = Defaults(HazardLook.SnapTrap);
            var cycle = new SnapTrapCycle();
            Assert.IsFalse(cycle.Tick(0.1f, false, trap.TelegraphSeconds, trap.RearmSeconds));
            Assert.AreEqual(SnapPhase.Open, cycle.Phase, "Nothing inside: it waits.");

            Assert.IsFalse(cycle.Tick(0.1f, true, trap.TelegraphSeconds, trap.RearmSeconds), "Set off: it telegraphs first.");
            Assert.AreEqual(SnapPhase.Telegraph, cycle.Phase);
            float t = 0f;
            while (t + 0.1f < trap.TelegraphSeconds - 1e-4f)
            {
                Assert.IsFalse(cycle.Tick(0.1f, true, trap.TelegraphSeconds, trap.RearmSeconds));
                t += 0.1f;
            }
            Assert.IsTrue(cycle.Tick(0.15f, true, trap.TelegraphSeconds, trap.RearmSeconds), "Snaps when the telegraph ends.");
            Assert.AreEqual(SnapPhase.Shut, cycle.Phase);

            Assert.IsFalse(cycle.Tick(trap.RearmSeconds - 0.1f, true, trap.TelegraphSeconds, trap.RearmSeconds), "Shut: no second snap.");
            Assert.AreEqual(SnapPhase.Shut, cycle.Phase);
            cycle.Tick(0.2f, false, trap.TelegraphSeconds, trap.RearmSeconds);
            Assert.AreEqual(SnapPhase.Open, cycle.Phase, "Rearmed.");
        }

        [Test]
        public void ABugThatLeavesDuringTheTelegraphEscapes()
        {
            HazardPlantTuning trap = Defaults(HazardLook.SnapTrap);
            var cycle = new SnapTrapCycle();
            cycle.Tick(0f, true, trap.TelegraphSeconds, trap.RearmSeconds);
            // It flew off: the trap still snaps on time, but only what is inside then is hit.
            Assert.IsTrue(cycle.Tick(trap.TelegraphSeconds, false, trap.TelegraphSeconds, trap.RearmSeconds));
            var plant = Vector3.zero;
            Assert.IsFalse(HazardRules.Inside(trap, plant, new Vector3(trap.Radius + 0.5f, 0.5f, 0f)));
        }

        [Test]
        public void PlantAssetsCarryTheirNumbersIntoTheRules()
        {
            var plant = ScriptableObject.CreateInstance<HazardPlant>();
            try
            {
                plant.UseDefaultsFor(HazardLook.Sundew);
                HazardPlantTuning a = plant.Tuning;
                HazardPlantTuning b = plant.Tuning;
                Assert.AreNotSame(a, b, "Each call is a fresh copy: no shared runtime state.");
                Assert.AreEqual("Sundew", a.Name);
                Assert.AreEqual(HazardLook.Sundew, a.Look);
                Assert.AreEqual(plant.DisplayName, a.Name);
                Assert.Greater(a.Radius, 0f);
                Assert.Greater(a.Height, 0f);
            }
            finally
            {
                Object.DestroyImmediate(plant);
            }
        }
    }
}
