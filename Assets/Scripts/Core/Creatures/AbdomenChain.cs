using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Bends a split abdomen (<see cref="CreatureSkin.SplitAbdomen"/>) along its joints. The first piece stays with the
    /// socket, which the animator turns at the waist; each joint behind it turns everything further back. A swing given to
    /// <see cref="Follow"/> runs down the chain from joint to joint, so the tip comes last.
    /// </summary>
    public sealed class AbdomenChain
    {
        /// <summary>How far each joint's breath trails the one before it, in radians.</summary>
        private const float BreathLag = 0.6f;

        private struct Joint
        {
            public Transform Piece;
            // In the socket's space, at rest.
            public Vector3 Place;
            public float Yaw, YawSpeed;
            public float Pitch, PitchSpeed;
        }

        private readonly Joint[] joints;
        // Every piece is the same unit box with another part of the mesh in it, so they all rest alike.
        private readonly Vector3 restPosition;
        private readonly Quaternion restRotation;

        private AbdomenChain(Joint[] joints, Transform first)
        {
            this.joints = joints;
            restPosition = first.localPosition;
            restRotation = first.localRotation;
        }

        /// <summary>The chain under <paramref name="socket"/>, whose pieces must be at rest now, or null when its abdomen is in one piece.</summary>
        public static AbdomenChain Find(Transform socket, CreatureKind kind)
        {
            Transform first = socket != null ? socket.Find(CreatureJoints.AbdomenPrefix + 1) : null;
            if (first == null) return null;
            IReadOnlyList<Vector3> places = CreatureJoints.Abdomen(kind);
            var found = new Joint[places.Count];
            for (int i = 0; i < found.Length; i++)
            {
                Transform piece = socket.Find(CreatureJoints.AbdomenPrefix + (i + 2));
                if (piece == null) return null;
                found[i] = new Joint
                {
                    Piece = piece,
                    Place = first.localPosition + first.localRotation * Vector3.Scale(first.localScale, places[i]),
                };
            }
            return new AbdomenChain(found, first);
        }

        /// <summary>Passes the waist's swing (degrees) down the joints, each following the one before it.</summary>
        public void Follow(float yaw, float pitch, float seconds, float deltaTime)
        {
            for (int i = 0; i < joints.Length; i++)
            {
                ref Joint joint = ref joints[i];
                yaw = joint.Yaw = Mathf.SmoothDamp(joint.Yaw, yaw, ref joint.YawSpeed, seconds, Mathf.Infinity, deltaTime);
                pitch = joint.Pitch = Mathf.SmoothDamp(joint.Pitch, pitch, ref joint.PitchSpeed, seconds, Mathf.Infinity, deltaTime);
            }
        }

        /// <param name="swing">Share of the followed swing each joint turns by.</param>
        /// <param name="breath">Degrees each joint breathes.</param>
        /// <param name="breathPhase">Radians.</param>
        /// <param name="curl">Degrees every joint is held at. Negative curls the tip under the belly.</param>
        public void Pose(float swing, float breath, float breathPhase, float curl)
        {
            Vector3 place = Vector3.zero;
            Vector3 before = Vector3.zero;
            Quaternion turn = Quaternion.identity;
            for (int i = 0; i < joints.Length; i++)
            {
                ref Joint joint = ref joints[i];
                place += turn * (joint.Place - before);
                before = joint.Place;
                float pitch = joint.Pitch * swing + Mathf.Sin(breathPhase - BreathLag * (i + 1)) * breath + curl;
                turn *= Quaternion.Euler(pitch, joint.Yaw * swing, 0f);
                if (joint.Piece != null)
                    joint.Piece.SetLocalPositionAndRotation(place + turn * (restPosition - joint.Place), turn * restRotation);
            }
        }

        /// <summary>Straight again, with no swing left in it.</summary>
        public void Rest()
        {
            for (int i = 0; i < joints.Length; i++)
            {
                ref Joint joint = ref joints[i];
                joint.Yaw = joint.YawSpeed = joint.Pitch = joint.PitchSpeed = 0f;
            }
            Pose(0f, 0f, 0f, 0f);
        }
    }
}
