using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    /// <summary>Scroll routing exclusivity and the Animate tab's procedural pose maths.</summary>
    public class CreatureEditorAnimateTests
    {
        private static readonly CreatureAnimationClip[] Clips =
            { CreatureAnimationClip.Idle, CreatureAnimationClip.Walk, CreatureAnimationClip.Fly, CreatureAnimationClip.Bite };

        private static readonly PartSlot[] Slots = { PartSlot.Wings, PartSlot.Mouth, PartSlot.Forelegs, PartSlot.Eyes, PartSlot.Abdomen };

        // ---------- Scroll routing ----------

        [Test]
        public void ScrollGoesToExactlyOneTarget()
        {
            foreach (bool ui in new[] { false, true })
            foreach (bool peg in new[] { false, true })
            foreach (bool editable in new[] { false, true })
            foreach (float delta in new[] { 120f, -120f, 0.5f })
            {
                CreatureScrollTarget target = CreatureScrollRouter.Route(delta, ui, peg, editable);
                CreatureScrollTarget expected = ui ? CreatureScrollTarget.Ui
                    : peg && editable ? CreatureScrollTarget.Peg
                    : CreatureScrollTarget.Camera;
                Assert.AreEqual(expected, target, $"ui={ui} peg={peg} editable={editable} delta={delta}");
                // Mutually exclusive: a peg resize never also zooms, and a panel blocks both.
                Assert.IsFalse(target == CreatureScrollTarget.Peg && ui);
                Assert.IsFalse(target == CreatureScrollTarget.Camera && (ui || (peg && editable)));
            }
        }

        [Test]
        public void NoScrollRoutesNowhere()
        {
            Assert.AreEqual(CreatureScrollTarget.None, CreatureScrollRouter.Route(0f, false, true));
            Assert.AreEqual(CreatureScrollTarget.None, CreatureScrollRouter.Route(0.005f, true, false));
            Assert.AreEqual(CreatureScrollTarget.None, CreatureScrollRouter.Route(float.NaN, false, false));
        }

        [Test]
        public void AJustScrolledPegKeepsTheWheelBriefly()
        {
            Assert.IsTrue(CreatureScrollRouter.KeepsPeg(0.1f, 30f, 0.45f, 48f));
            Assert.IsFalse(CreatureScrollRouter.KeepsPeg(0.6f, 30f, 0.45f, 48f), "too long ago");
            Assert.IsFalse(CreatureScrollRouter.KeepsPeg(0.1f, 80f, 0.45f, 48f), "cursor moved away");
            Assert.IsFalse(CreatureScrollRouter.KeepsPeg(-1f, 0f, 0.45f, 48f));
        }

        // ---------- Animation poses ----------

        [Test]
        public void EveryClipStaysInsideItsBounds()
        {
            foreach (CreatureAnimationClip clip in Clips)
            {
                for (float t = 0f; t < 12f; t += 0.013f)
                {
                    CreaturePoseOffset body = CreatureAnimationPose.Body(clip, t);
                    AssertBounded(body.Position, CreatureAnimationPose.MaxBodyLift, clip + " body position");
                    AssertBounded(body.Euler, CreatureAnimationPose.MaxBodyAngle, clip + " body angle");
                    foreach (PartSlot slot in Slots)
                    foreach (bool mirror in new[] { false, true })
                    {
                        CreaturePoseOffset part = CreatureAnimationPose.Part(clip, slot, t, 0.7f, mirror);
                        AssertBounded(part.Position, CreatureAnimationPose.MaxPartShift, clip + " " + slot + " shift");
                        AssertBounded(part.Euler, CreatureAnimationPose.MaxPartAngle, clip + " " + slot + " angle");
                    }
                }
            }
        }

        [Test]
        public void NoneAndResetAreTheIdentityPose()
        {
            for (float t = 0f; t < 3f; t += 0.37f)
            {
                Assert.IsTrue(CreatureAnimationPose.Body(CreatureAnimationClip.None, t).IsIdentity);
                foreach (PartSlot slot in Slots)
                    Assert.IsTrue(CreatureAnimationPose.Part(CreatureAnimationClip.None, slot, t, 0.5f, true).IsIdentity);
            }
            Assert.IsTrue(CreaturePoseOffset.Identity.IsIdentity);
            Assert.IsTrue(CreaturePoseOffset.Identity.Mirrored().IsIdentity);
        }

        [Test]
        public void ClipsActuallyMoveTheirParts()
        {
            Assert.Greater(MaxAngle(CreatureAnimationClip.Fly, PartSlot.Wings), 40f, "wings flap hard in flight");
            Assert.Greater(MaxAngle(CreatureAnimationClip.Walk, PartSlot.Forelegs), 20f, "legs stride");
            Assert.Greater(MaxAngle(CreatureAnimationClip.Bite, PartSlot.Mouth), 25f, "mandibles snap");
            Assert.Greater(MaxAngle(CreatureAnimationClip.Bite, PartSlot.Forelegs), 40f, "forelegs strike");
            Assert.Greater(MaxAngle(CreatureAnimationClip.Idle, PartSlot.Wings), 2f, "idle twitch");
            Assert.Greater(CreatureAnimationPose.Body(CreatureAnimationClip.Fly, 0.3f).Position.y, 0.2f, "flying lifts off");
            float lunge = 0f;
            for (float t = 0f; t < CreatureAnimationPose.BiteSeconds; t += 0.01f) lunge = Mathf.Max(lunge, CreatureAnimationPose.Body(CreatureAnimationClip.Bite, t).Position.z);
            Assert.Greater(lunge, 0.1f, "bite lunges forward");
        }

        [Test]
        public void WalkingLegsAlternateSidesAndMirrorCopiesMirror()
        {
            for (float t = 0.05f; t < 1f; t += 0.1f)
            {
                CreaturePoseOffset left = CreatureAnimationPose.Part(CreatureAnimationClip.Walk, PartSlot.Forelegs, t, 0.6f, false);
                CreaturePoseOffset right = CreatureAnimationPose.Part(CreatureAnimationClip.Walk, PartSlot.Forelegs, t, 0.6f, true);
                Assert.AreEqual(-left.Euler.x, right.Euler.x, 1e-3f, "half a stride out of step");
            }
            // Wings on both sides flap together, mirrored round the body.
            CreaturePoseOffset wing = CreatureAnimationPose.Part(CreatureAnimationClip.Fly, PartSlot.Wings, 0.21f, 0.5f, false);
            CreaturePoseOffset twin = CreatureAnimationPose.Part(CreatureAnimationClip.Fly, PartSlot.Wings, 0.21f, 0.5f, true);
            Assert.AreEqual(wing.Euler.x, twin.Euler.x, 1e-4f);
            Assert.AreEqual(-wing.Euler.z, twin.Euler.z, 1e-4f);
        }

        [Test]
        public void BiteCycleStartsAndEndsAtRest()
        {
            Assert.AreEqual(0f, CreatureAnimationPose.BiteLunge(0f), 1e-4f);
            Assert.AreEqual(0f, CreatureAnimationPose.BiteLunge(CreatureAnimationPose.BiteSeconds * 0.95f), 1e-4f);
            Assert.AreEqual(0f, CreatureAnimationPose.BiteSnap(0f), 1e-4f);
            Assert.AreEqual(0f, CreatureAnimationPose.BiteSnap(CreatureAnimationPose.BiteSeconds * 0.95f), 1e-4f);
            Assert.AreEqual(CreatureAnimationPose.Body(CreatureAnimationClip.Idle, 0f).Position.y, CreatureAnimationPose.Body(CreatureAnimationClip.Idle, float.NaN).Position.y,
                "bad time reads as 0");
        }

        private static float MaxAngle(CreatureAnimationClip clip, PartSlot slot)
        {
            float best = 0f;
            for (float t = 0f; t < 4f; t += 0.005f)
            {
                Vector3 e = CreatureAnimationPose.Part(clip, slot, t, 0.5f, false).Euler;
                best = Mathf.Max(best, Mathf.Abs(e.x), Mathf.Abs(e.y), Mathf.Abs(e.z));
            }
            return best;
        }

        private static void AssertBounded(Vector3 v, float limit, string what)
        {
            for (int k = 0; k < 3; k++)
            {
                Assert.IsFalse(float.IsNaN(v[k]), what);
                Assert.LessOrEqual(Mathf.Abs(v[k]), limit + 1e-4f, what);
            }
        }
    }
}
