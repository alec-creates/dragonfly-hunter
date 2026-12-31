using System.Collections.Generic;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Nymph
{
    /// <summary>
    /// The mantis nymph's walk on its four hind legs, its curled abdomen bobbing, and a head that looks about when it stands
    /// still. The forelegs belong to <see cref="MantisNymphController"/>, which snaps them shut on prey: they only ride
    /// along with the body. Add with <see cref="RigAnimator.Ensure{T}"/>, on the nymph's "Model".
    /// </summary>
    public sealed class MantisNymphWalk : RigAnimator
    {
        private const float WalkingSpeed = 0.4f;
        private const float Stride = 0.22f;
        // Longer steps at speed, or a scuttle would spin the legs too fast to see.
        private const float StridePerSpeed = 0.07f;
        private const float SwingDegrees = 28f;
        private const float LiftDegrees = 26f;
        private const float BobHeight = 0.02f;
        private const float BreathsPerSecond = 0.35f;
        private const float AbdomenDegrees = 5f;
        private const float LookDegrees = 22f;
        private const float TiltDegrees = 12f;
        private const float AntennaDegrees = 14f;
        private static readonly Vector3 Neck = new Vector3(0f, 0.03f, 0.32f);
        private static readonly Vector3 Waist = new Vector3(0f, 0f, -0.28f);

        private readonly List<int> head = new List<int>();
        private readonly int[] middle = new int[2];
        private readonly int[] hind = new int[2];
        private GaitCycle gait;
        private float clock;
        private int abdomen = -1;
        private int antennaLeft = -1;
        private int antennaRight = -1;
        private Vector3 face;

        protected override void FindPieces()
        {
            middle[0] = Rig.Find(MantisLegs.MiddlePrefix + "L");
            middle[1] = Rig.Find(MantisLegs.MiddlePrefix + "R");
            hind[0] = Rig.Find(MantisLegs.HindPrefix + "L");
            hind[1] = Rig.Find(MantisLegs.HindPrefix + "R");
            abdomen = Rig.Find("Abdomen");
            antennaLeft = Rig.Find("AntennaL");
            antennaRight = Rig.Find("AntennaR");
            face = Rig.RestPosition(Rig.Find("Head"));
            head.Clear();
            Rig.FindAll("Head", head);
            Rig.FindAll("Antenna", head);
            Rig.KeepRotation("Foreleg");
        }

        protected override void Pose(float deltaTime)
        {
            clock += deltaTime;
            float speed = Motion.GroundSpeed;
            float walking = Mathf.Clamp01(speed / WalkingSpeed);
            gait.Advance(speed * deltaTime, Stride + StridePerSpeed * speed);
            for (int side = 0; side < 2; side++)
            {
                Step(middle[side], 1, side == 0, walking);
                Step(hind[side], 2, side == 0, walking);
            }

            float breath = Mathf.Sin(clock * BreathsPerSecond * Mathf.PI * 2f);
            // Two steps to a cycle: the body dips once for each pair of feet.
            float dip = Mathf.Sin(gait.Phase * Mathf.PI * 4f);
            Rig.BodyOffset = Vector3.up * (Mathf.Lerp(breath * 0.4f, dip, walking) * BobHeight);
            Rig.Turn(abdomen, Waist, Quaternion.Euler(Mathf.Lerp(breath, dip, walking) * AbdomenDegrees, 0f, 0f));
            if (IsNear) LookAbout(1f - 0.7f * walking);
        }

        private void Step(int leg, int row, bool left, float walking)
        {
            float phase = gait.LegPhase(row, left);
            float side = left ? -1f : 1f;
            Quaternion swing = Quaternion.Euler(0f, -side * GaitCycle.Reach(phase) * SwingDegrees * walking, 0f);
            Quaternion lift = Quaternion.Euler(0f, 0f, side * GaitCycle.Lift(phase) * LiftDegrees * walking);
            Rig.Turn(leg, MantisLegs.Hip(row, left), swing * lift);
        }

        private void LookAbout(float amount)
        {
            float look = Mathf.PerlinNoise(clock * 0.5f, 3f) * 2f - 1f;
            float tilt = Mathf.PerlinNoise(clock * 0.4f, 17f) * 2f - 1f;
            Rig.Turn(antennaLeft, face, Quaternion.Euler(Mathf.Sin(clock * 2.3f) * AntennaDegrees, 0f, 0f));
            Rig.Turn(antennaRight, face, Quaternion.Euler(Mathf.Sin(clock * 2.9f + 1f) * AntennaDegrees, 0f, 0f));
            Rig.Turn(head, Neck, Quaternion.Euler(0f, look * LookDegrees * amount, tilt * TiltDegrees * amount));
        }
    }
}
