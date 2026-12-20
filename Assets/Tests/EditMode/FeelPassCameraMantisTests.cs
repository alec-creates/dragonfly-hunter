using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;
using static DragonflyHunter.Tests.EditMode.MantisTestSupport;

namespace DragonflyHunter.Tests.EditMode
{
    /// <summary>Game-feel pass A: the orbiting juvenile camera, size-scaled adult cameras and the faster mantis.</summary>
    public class FeelPassCameraMantisTests
    {
        private const float Step = 0.02f;
        private const float OldWalkSpeed = 3.2f;

        private readonly List<GameObject> spawned = new List<GameObject>();

        [TearDown]
        public void CleanUp()
        {
            foreach (GameObject go in spawned)
                if (go != null) Object.DestroyImmediate(go);
            spawned.Clear();
        }

        // ---------- Juvenile orbit ----------

        [Test]
        public void MouseAndKeysOrbitTheYawAndWrapIt()
        {
            Assert.AreEqual(12f, JuvenileOrbit.Step(0f, 100f, 0f, 0.12f, 120f, 0.1f), 1e-4f, "100 px at 0.12 deg/px.");
            Assert.AreEqual(12f, JuvenileOrbit.Step(0f, 0f, 1f, 0.12f, 120f, 0.1f), 1e-4f, "Full right stick for 0.1 s at 120 deg/s.");
            Assert.AreEqual(348f, JuvenileOrbit.Step(0f, 0f, -1f, 0.12f, 120f, 0.1f), 1e-4f, "Left stick turns left and wraps below 0.");
            Assert.AreEqual(10f, JuvenileOrbit.Step(350f, 0f, 1f, 0.12f, 200f, 0.1f), 1e-4f, "Past 360 wraps.");
            Assert.AreEqual(20f, JuvenileOrbit.Step(20f, float.NaN, float.PositiveInfinity, 0.12f, 120f, 0.1f), 1e-4f,
                "Broken input is ignored.");
            Assert.AreEqual(12f, JuvenileOrbit.Step(0f, 0f, 5f, 0.12f, 120f, 0.1f), 1e-4f, "The stick axis is clamped to 1.");
        }

        [Test]
        public void OrbitSmoothingTakesTheShortWayRoundAndSettles()
        {
            float yaw = 350f;
            float first = JuvenileOrbit.Smooth(yaw, 10f, JuvenileOrbit.DefaultSharpness, Step);
            Assert.That(Mathf.DeltaAngle(yaw, first), Is.GreaterThan(0f), "350 to 10 goes up through 0, not down through 180.");
            for (int i = 0; i < 200; i++) yaw = JuvenileOrbit.Smooth(yaw, 10f, JuvenileOrbit.DefaultSharpness, Step);
            Assert.AreEqual(0f, Mathf.DeltaAngle(yaw, 10f), 1e-3f);
            Assert.AreEqual(10f, JuvenileOrbit.Smooth(200f, 10f, 0f, Step), 1e-4f, "No sharpness snaps.");
        }

        [Test]
        public void TheCameraOffsetSwingsRoundTheJuvenile()
        {
            Vector3 behind = JuvenileView.Offset(JuvenileView.MantisNymphHeight, JuvenileView.MantisNymphDistanceBehind);
            Vector3 atZero = JuvenileOrbit.Offset(behind, 0f);
            Assert.AreEqual(behind.x, atZero.x, 1e-4f);
            Assert.AreEqual(behind.z, atZero.z, 1e-4f);

            Vector3 atNinety = JuvenileOrbit.Offset(behind, 90f);
            Assert.AreEqual(-JuvenileView.MantisNymphDistanceBehind, atNinety.x, 1e-4f, "Looking along +X, the camera sits on -X.");
            Assert.AreEqual(0f, atNinety.z, 1e-4f);
            Assert.AreEqual(JuvenileView.MantisNymphHeight, atNinety.y, 1e-4f, "The mantis nymph's close 3.2 m framing is kept.");
            Assert.AreEqual(behind.magnitude, atNinety.magnitude, 1e-4f);

            Vector3 wet = JuvenileOrbit.Offset(UnderwaterView.Offset(UnderwaterView.DefaultPitch, UnderwaterView.DefaultDistance), 180f);
            Assert.Greater(wet.z, 0f, "The underwater tilt swings round too.");
            Assert.AreEqual(UnderwaterView.Offset(UnderwaterView.DefaultPitch, UnderwaterView.DefaultDistance).y, wet.y, 1e-4f);
        }

        [Test]
        public void WMovesWhereTheCameraLooksAndADStrafe()
        {
            AssertDir(new Vector3(0f, 0f, 1f), JuvenileOrbit.MoveDirection(Vector2.up, 0f), "W at yaw 0 is +Z.");
            AssertDir(new Vector3(1f, 0f, 0f), JuvenileOrbit.MoveDirection(Vector2.up, 90f), "W at yaw 90 is +X.");
            AssertDir(new Vector3(0f, 0f, -1f), JuvenileOrbit.MoveDirection(Vector2.right, 90f), "D at yaw 90 is the camera's right, -Z.");
            AssertDir(new Vector3(0f, 0f, 1f), JuvenileOrbit.MoveDirection(Vector2.down, 180f), "S under a turned-round camera walks +Z.");
            AssertDir(new Vector3(-1f, 0f, 0f), JuvenileOrbit.MoveDirection(Vector2.left, 0f), "A at yaw 0 is -X.");

            Vector3 diagonal = JuvenileOrbit.MoveDirection(new Vector2(1f, 1f), 37f);
            Assert.AreEqual(1f, diagonal.magnitude, 1e-4f, "A diagonal keyboard push is clamped to length 1.");
            Assert.AreEqual(Vector3.zero, JuvenileOrbit.MoveDirection(new Vector2(float.NaN, 0f), 0f));
        }

        [Test]
        public void YawOfReadsAFacingBack()
        {
            Assert.AreEqual(90f, JuvenileOrbit.YawOf(Vector3.right), 1e-4f);
            Assert.AreEqual(270f, JuvenileOrbit.YawOf(Vector3.left), 1e-4f);
            Assert.AreEqual(0f, JuvenileOrbit.YawOf(Vector3.up), 1e-4f, "A flat-less facing reads as 0.");
            float yaw = 123f;
            Assert.AreEqual(yaw, JuvenileOrbit.YawOf(JuvenileOrbit.MoveDirection(Vector2.up, yaw)), 1e-3f);
        }

        // ---------- Size-scaled adult cameras ----------

        [Test]
        public void TheDefaultLookKeepsItsCameraAndBlueprintsScaleIt()
        {
            Assert.AreEqual(1f, CreatureFraming.Scale(1.5f, 1.5f), 1e-5f, "The species model keeps its tuned camera.");
            float big = CreatureFraming.Scale(3f, 1.5f);
            Assert.That(big, Is.GreaterThan(1.5f).And.LessThan(2f), "Twice as long pulls back a little under twice as far.");
            Assert.AreEqual(CreatureFraming.MaxScale, CreatureFraming.Scale(100f, 1f), 1e-5f, "A giant is clamped.");
            Assert.AreEqual(CreatureFraming.MinScale, CreatureFraming.Scale(0.1f, 1.5f), 1e-5f, "A tiny build keeps clear of the lens.");
            Assert.AreEqual(1f, CreatureFraming.Scale(0f, 1.5f), "Unmeasured: no change.");
            Assert.AreEqual(1f, CreatureFraming.Scale(2f, float.NaN), "No reference: no change.");
        }

        [Test]
        public void TheMantisRigGrowsWithABigBlueprintAndStaysPutForTheDefault()
        {
            MantisCameraTuning tuning = MantisCameraTuning.Default;
            const float model = 1.474f;
            ChaseRig normal = tuning.Rig(CreatureFraming.RigLength(model, model, tuning.FallbackBodyLength));
            Assert.AreEqual(tuning.Rig(model).Distance, normal.Distance, 1e-4f, "The default mantis camera is unchanged.");

            ChaseRig small = tuning.Rig(CreatureFraming.RigLength(model, 0.7f, tuning.FallbackBodyLength));
            ChaseRig large = tuning.Rig(CreatureFraming.RigLength(model, 4.5f, tuning.FallbackBodyLength));
            Assert.Less(small.Distance, normal.Distance);
            Assert.Greater(large.Distance, normal.Distance * 2f, "A three-times-longer build gets real room.");
            Assert.Greater(large.Height, normal.Height);
            Assert.Less(large.Distance, tuning.Rig(4.5f).Distance, "But less than linear, so speed still reads.");

            Assert.AreEqual(0.8f, CreatureFraming.RigLength(0f, 0.8f, 0.9f), 1e-5f, "No model length: the measured length.");
            Assert.AreEqual(0.9f, CreatureFraming.RigLength(0f, 0f, 0.9f), 1e-5f, "Nothing measured: the fallback.");
        }

        [Test]
        public void MeasuringFindsTheWornBlueprintOverTheHiddenSpeciesModel()
        {
            GameObject bug = Spawn("Bug");
            Transform model = Child(bug.transform, "Model");
            Part(model, "Head", new Vector3(0f, 0f, 0.4f), new Vector3(0.2f, 0.2f, 0.2f));
            Part(model, "Abdomen", new Vector3(0f, 0f, -0.3f), new Vector3(0.2f, 0.2f, 0.6f));
            Part(model, "Wing", new Vector3(0f, 0f, 0f), new Vector3(2f, 0.02f, 3f));
            var buffer = new List<MeshFilter>();

            float alone = CreatureMeasure.BodyLength(bug.transform, CreatureMeasureMode.Visible, buffer);
            Assert.AreEqual(1.1f, alone, 1e-4f, "Head front 0.5 to abdomen tip -0.6; the 3 m wing is left out.");
            Assert.AreEqual(alone, CreatureMeasure.BodyLength(bug.transform, CreatureMeasureMode.Default, buffer), 1e-4f);

            Transform blueprint = Child(model, CreatureMeasure.BlueprintRootName);
            Part(Child(blueprint, "Animated"), "Body", Vector3.zero, new Vector3(0.5f, 0.5f, 3f));
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
                if (!r.transform.IsChildOf(blueprint)) r.forceRenderingOff = true;

            Assert.AreEqual(3f, CreatureMeasure.BodyLength(bug.transform, CreatureMeasureMode.Visible, buffer), 1e-4f, "The worn body is what shows.");
            Assert.AreEqual(1.1f, CreatureMeasure.BodyLength(bug.transform, CreatureMeasureMode.Default, buffer), 1e-4f, "The species model is still known.");
            Assert.AreEqual(0, buffer.Count, "The search buffer is handed back empty.");
        }

        [Test]
        public void MeasuringFallsBackToEveryMeshAndCountsWorldScale()
        {
            GameObject bug = Spawn("Bug");
            Part(bug.transform, "Shell", Vector3.zero, new Vector3(0.3f, 0.3f, 0.8f));
            Assert.AreEqual(0.8f, CreatureMeasure.BodyLength(bug.transform, CreatureMeasureMode.Visible, null), 1e-4f);
            bug.transform.localScale = new Vector3(2f, 2f, 2f);
            Assert.AreEqual(1.6f, CreatureMeasure.BodyLength(bug.transform, CreatureMeasureMode.Visible, null), 1e-4f);
            Assert.AreEqual(0f, CreatureMeasure.BodyLength(null, CreatureMeasureMode.Visible, null));
        }

        // ---------- FOV kick ----------

        [Test]
        public void SprintAndPounceOpenTheViewSixToTenDegrees()
        {
            Assert.AreEqual(52f, ChaseFovKick.Target(52f, false, false, 6f, 9f), 1e-5f);
            float sprint = ChaseFovKick.Target(52f, true, false, ChaseFovKick.DefaultSprintDegrees, ChaseFovKick.DefaultPounceDegrees) - 52f;
            float pounce = ChaseFovKick.Target(52f, true, true, ChaseFovKick.DefaultSprintDegrees, ChaseFovKick.DefaultPounceDegrees) - 52f;
            Assert.That(sprint, Is.InRange(6f, 10f));
            Assert.That(pounce, Is.InRange(6f, 10f));
            Assert.Greater(pounce, sprint, "A pounce kicks harder than a sprint, and they do not stack.");
            Assert.AreEqual(ChaseFovKick.MaxDegrees, ChaseFovKick.Target(0f, false, true, 0f, 90f), 1e-5f, "Kicks are capped.");
        }

        // ---------- Mantis movement ----------

        [Test]
        public void TheMantisWalksAndSprintsMuchFasterAndTurnsSnappier()
        {
            MantisMoveTuning move = MantisMoveTuning.Default;
            Assert.That(move.WalkSpeed / OldWalkSpeed, Is.InRange(1.6f, 1.8f), "Walk is about 1.7x the old 3.2 m/s.");
            Assert.Greater(move.SprintSpeed, move.WalkSpeed);
            Assert.GreaterOrEqual(move.TurnRateDegrees, 400f);

            MantisSettings settings = Resources.Load<MantisSettings>(MantisSettings.ResourcePath);
            Assert.IsNotNull(settings, "Resources/MantisSettings exists.");
            MantisMoveTuning shipped = settings.Tuning.Move;
            Assert.AreEqual(move.WalkSpeed, shipped.WalkSpeed, 1e-4f, "The asset ships the new walk.");
            Assert.AreEqual(move.SprintSpeed, shipped.SprintSpeed, 1e-4f);
            Assert.AreEqual(move.HopCooldown, shipped.HopCooldown, 1e-4f);
            Assert.AreEqual(move.HopForwardSpeed, shipped.HopForwardSpeed, 1e-4f);
            Assert.AreEqual(move.TurnRateDegrees, shipped.TurnRateDegrees, 1e-4f);
        }

        [Test]
        public void SprintOnlyCountsWhileMovingOnTheGround()
        {
            var body = new MantisLocomotion(Tuning.Move, DefaultMantis);
            body.Tick(Step, 1f, false, false, true, true);
            Assert.IsTrue(body.IsSprinting);
            Assert.AreEqual(Tuning.Move.SprintSpeed, body.HorizontalSpeedCap, 1e-5f);
            body.Tick(Step, 0f, false, false, true, true);
            Assert.IsFalse(body.IsSprinting, "Standing still with Shift held is not a sprint.");
            Assert.AreEqual(Tuning.Move.WalkSpeed, body.HorizontalSpeedCap, 1e-5f);

            var sprint = new MantisIntent(Vector2.up, 0f, false, false, true).Sanitized();
            Assert.IsTrue(sprint.SprintHeld, "Sanitizing keeps the sprint.");
            Assert.IsTrue(sprint.WithoutHop().SprintHeld);
            Assert.AreEqual(OldWalkSpeed * MantisMoveTuning.DefaultSprintRatio,
                new MantisMoveTuning(OldWalkSpeed, 220f, 7f, 5.5f, 1.2f, 1f, 20f, 0.1f, 4.5f, 2f).SprintSpeed, 1e-4f,
                "An old ten-number tuning gets a sprint from its walk.");
        }

        [Test]
        public void APounceIsAFastForwardBurstOnAShortCooldown()
        {
            MantisMoveTuning move = MantisMoveTuning.Default;
            Assert.That(move.HopCooldown, Is.InRange(1.6f, 2.0f));
            Assert.That(move.HopForwardSpeed, Is.GreaterThanOrEqualTo(2f * move.WalkSpeed), "The burst is at least twice the walk.");

            var body = new MantisLocomotion(Tuning.Move, DefaultMantis);
            body.Tick(Step, 0f, true, false, true);
            Assert.IsTrue(body.IsPouncing);
            Assert.AreEqual(Tuning.Move.HopImpulse, body.VerticalVelocity, 1e-5f);
            Assert.AreEqual(Tuning.Move.HopCooldown, body.HopCooldownRemaining, 1e-5f);

            Vector3 v = MantisBodyMotion.Velocity(body, new MantisIntent(Vector2.zero, 90f, false, false), false);
            Assert.AreEqual(Tuning.Move.HopForwardSpeed, v.x, 1e-4f, "With the stick idle the pounce still bursts ahead, along the facing.");
            Assert.AreEqual(0f, v.z, 1e-4f);
            Assert.Greater(v.y, 0f);

            // Rise, land, and try again before and after the cooldown.
            float t = Step;
            while (body.IsAirborne && t < 3f)
            {
                body.Tick(Step, 0f, false, false, body.VerticalVelocity < 0f);
                t += Step;
            }
            Assert.IsFalse(body.IsAirborne, "It lands.");
            Assert.Less(t, 1f, "A pounce is a snappy leap, not a float.");
            body.Tick(Step, 0f, true, false, true);
            Assert.IsFalse(body.IsPouncing, "Still on cooldown.");
            for (float wait = 0f; wait < Tuning.Move.HopCooldown; wait += Step) body.Tick(Step, 0f, false, false, true);
            body.Tick(Step, 0f, true, false, true);
            Assert.IsTrue(body.IsPouncing, "Ready again after the cooldown.");
        }

        [Test]
        public void APounceClearsAReedAndCoversRealGround()
        {
            MantisMoveTuning move = MantisMoveTuning.Default;
            float rise = move.HopImpulse / move.Gravity;
            float apex = move.HopImpulse * rise * 0.5f;
            float reach = move.HopForwardSpeed * rise * 2f;
            Assert.That(apex, Is.InRange(0.8f, 2f), "High enough to vault a reed clump.");
            Assert.That(reach, Is.InRange(5f, 10f), "Far enough to close a gap on prey.");
        }

        [Test]
        public void WalkingOffAnEdgeKeepsGroundSpeedNotThePounceBurst()
        {
            var body = new MantisLocomotion(Tuning.Move, DefaultMantis);
            body.Tick(Step, 1f, false, false, true, true);
            body.Tick(Step, 1f, false, false, false, true);
            Assert.AreEqual(MantisMoveState.Falling, body.State);
            Assert.IsFalse(body.IsPouncing);
            Assert.AreEqual(Tuning.Move.SprintSpeed, body.HorizontalSpeedCap, 1e-5f);
        }

        // ---------- Lunge-snap ----------

        [Test]
        public void AStrikeLungesAShortSnapTowardPreyInReach()
        {
            Assert.AreEqual(0f, MantisLunge.Distance(0.3f, 2.5f), "Already at the forelegs: no lunge.");
            Assert.AreEqual(0.25f, MantisLunge.Distance(0.6f, 2.5f), 1e-5f, "Closes to just short of the prey.");
            Assert.AreEqual(MantisLunge.MaxDistance, MantisLunge.Distance(2f, 2.5f), 1e-5f, "Never more than a short snap.");
            Assert.AreEqual(0f, MantisLunge.Distance(3f, 2.5f), "Out of reach: no lunge into thin air.");
            Assert.AreEqual(0f, MantisLunge.Distance(float.NaN, 2.5f));
            Assert.AreEqual(MantisLunge.MaxDistance / MantisLunge.Duration, MantisLunge.Speed(MantisLunge.MaxDistance), 1e-4f);
            Assert.Less(MantisLunge.Duration, Tuning.Grab.WindUpSeconds * Tuning.Grab.AmbushWindUpScale + 1e-4f,
                "The snap finishes inside even an ambush wind-up.");
        }

        // ---------- Helpers ----------

        private static void AssertDir(Vector3 expected, Vector3 actual, string message)
        {
            Assert.AreEqual(expected.x, actual.x, 1e-4f, message);
            Assert.AreEqual(expected.y, actual.y, 1e-4f, message);
            Assert.AreEqual(expected.z, actual.z, 1e-4f, message);
        }

        private GameObject Spawn(string name)
        {
            var go = new GameObject(name);
            spawned.Add(go);
            return go;
        }

        private static Transform Child(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        private static void Part(Transform parent, string name, Vector3 position, Vector3 scale)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            Object.DestroyImmediate(cube.GetComponent<Collider>());
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = position;
            cube.transform.localScale = scale;
        }
    }
}
