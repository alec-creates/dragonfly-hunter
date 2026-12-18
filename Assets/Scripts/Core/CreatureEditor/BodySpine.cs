using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// A creature's morphable spine: an ordered list of <see cref="BodyPeg"/>s from the tail tip (t = 0) to the head tip
    /// (t = 1). Every edit clamps to fair limits (peg count, radii, spacing, extent) so no blueprint can grow a body that
    /// is huge, invisible or degenerate. <see cref="Sample"/> gives a smooth Catmull-Rom body between the pegs.
    /// </summary>
    [Serializable]
    public class BodySpine
    {
        public const int MinPegs = 3;
        public const int MaxPegs = 12;
        public const float MinRadius = 0.01f;
        public const float MaxRadius = 0.6f;
        /// <summary>Closest two neighbouring pegs may sit; keeps the spine from folding onto itself.</summary>
        public const float MinSpacing = 0.02f;
        /// <summary>Farthest two neighbouring pegs may sit; with <see cref="MaxPegs"/> it caps body length.</summary>
        public const float MaxSpacing = 0.8f;
        /// <summary>Every peg stays inside a box of this half size around the body origin.</summary>
        public const float MaxExtent = 3f;
        public const float MaxTwistDeg = 180f;
        public const float DefaultRadius = 0.05f;

        [SerializeField] private List<BodyPeg> pegs = new List<BodyPeg>();

        /// <summary>An empty spine, for serialization; fill it with <see cref="AddPeg(int, BodyPeg)"/> or use a template.</summary>
        public BodySpine()
        {
        }

        /// <summary>A spine from copies of <paramref name="source"/>, clamped. Throws if fewer than <see cref="MinPegs"/> remain.</summary>
        public BodySpine(IEnumerable<BodyPeg> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            foreach (BodyPeg peg in source)
                if (peg != null) pegs.Add(peg.Clone());
            if (!Sanitize()) throw new ArgumentException($"A body spine needs at least {MinPegs} pegs.", nameof(source));
        }

        public int PegCount => pegs.Count;

        /// <summary>True when there are enough pegs to loft a body.</summary>
        public bool IsValid => pegs.Count >= MinPegs;

        public BodyPeg GetPeg(int index)
        {
            CheckIndex(index);
            return pegs[index];
        }

        /// <summary>Length of the spine measured peg to peg.</summary>
        public float Length
        {
            get
            {
                float length = 0f;
                for (int i = 1; i < pegs.Count; i++) length += Vector3.Distance(pegs[i - 1].Position, pegs[i].Position);
                return length;
            }
        }

        /// <summary>
        /// Inserts a new peg before <paramref name="index"/> (0 extends the tail, <see cref="PegCount"/> extends the head),
        /// shaped like the body already there. False when the spine already has <see cref="MaxPegs"/> pegs.
        /// </summary>
        public bool AddPeg(int index)
        {
            if (index < 0 || index > pegs.Count) throw new ArgumentOutOfRangeException(nameof(index));
            if (pegs.Count >= MaxPegs) return false;
            BodyPeg peg;
            if (pegs.Count < 2)
            {
                Vector3 at = pegs.Count == 0 ? Vector3.zero : pegs[0].Position + (index == 0 ? Vector3.back : Vector3.forward) * 0.1f;
                peg = new BodyPeg(at, DefaultRadius, DefaultRadius);
            }
            else if (index == 0 || index == pegs.Count)
            {
                bool tail = index == 0;
                BodyPeg end = tail ? pegs[0] : pegs[pegs.Count - 1];
                BodyPeg inner = tail ? pegs[1] : pegs[pegs.Count - 2];
                Vector3 step = end.Position - inner.Position;
                float spacing = Mathf.Clamp(step.magnitude, MinSpacing, MaxSpacing);
                Vector3 direction = step.sqrMagnitude > 1e-12f ? step.normalized : (tail ? Vector3.back : Vector3.forward);
                peg = new BodyPeg(end.Position + direction * spacing, end.RadiusX * 0.8f, end.RadiusY * 0.8f, end.TwistDeg);
            }
            else
            {
                BodyPeg a = pegs[index - 1], b = pegs[index];
                float t = SegmentMiddleT(index - 1);
                BodySpineSample s = Sample(t);
                peg = new BodyPeg(s.Center, s.RadiusX, s.RadiusY, (a.TwistDeg + b.TwistDeg) * 0.5f);
            }
            InsertClamped(index, peg);
            return true;
        }

        /// <summary>Inserts a copy of <paramref name="peg"/> before <paramref name="index"/>, clamped. False when full.</summary>
        public bool AddPeg(int index, BodyPeg peg)
        {
            if (peg == null) throw new ArgumentNullException(nameof(peg));
            if (index < 0 || index > pegs.Count) throw new ArgumentOutOfRangeException(nameof(index));
            if (pegs.Count >= MaxPegs) return false;
            InsertClamped(index, peg.Clone());
            return true;
        }

        /// <summary>Removes peg <paramref name="index"/>. False when the spine is already at <see cref="MinPegs"/>.</summary>
        public bool RemovePeg(int index)
        {
            CheckIndex(index);
            if (pegs.Count <= MinPegs) return false;
            pegs.RemoveAt(index);
            KeepSpacingAround(Mathf.Min(index, pegs.Count - 1));
            return true;
        }

        /// <summary>
        /// Moves peg <paramref name="index"/> to <paramref name="position"/>, clamped to the extent box. Neighbours that end
        /// up too close or too far are dragged along like a chain, so spacing limits always hold.
        /// </summary>
        public void MovePeg(int index, Vector3 position)
        {
            CheckIndex(index);
            pegs[index].Position = ClampPosition(position);
            KeepSpacingAround(index);
        }

        /// <summary>Sets the cross-section radii of peg <paramref name="index"/>, clamped to the radius limits.</summary>
        public void ResizePeg(int index, float radiusX, float radiusY)
        {
            CheckIndex(index);
            pegs[index].RadiusX = ClampRadius(radiusX);
            pegs[index].RadiusY = ClampRadius(radiusY);
        }

        /// <summary>Sets the roll of peg <paramref name="index"/>'s cross-section, clamped to ±<see cref="MaxTwistDeg"/>.</summary>
        public void SetTwist(int index, float twistDeg)
        {
            CheckIndex(index);
            pegs[index].TwistDeg = ClampTwist(twistDeg);
        }

        /// <summary>
        /// Drops missing pegs and pegs past <see cref="MaxPegs"/>, clamps every value and restores spacing. Returns
        /// <see cref="IsValid"/>; an invalid spine needs replacing (for example with a <see cref="CreatureTemplate"/>).
        /// </summary>
        public bool Sanitize()
        {
            if (pegs == null) pegs = new List<BodyPeg>();
            pegs.RemoveAll(p => p == null);
            if (pegs.Count > MaxPegs) pegs.RemoveRange(MaxPegs, pegs.Count - MaxPegs);
            for (int i = 0; i < pegs.Count; i++)
            {
                BodyPeg peg = pegs[i];
                peg.Position = ClampPosition(peg.Position);
                peg.RadiusX = ClampRadius(peg.RadiusX);
                peg.RadiusY = ClampRadius(peg.RadiusY);
                peg.TwistDeg = ClampTwist(peg.TwistDeg);
            }
            for (int i = 1; i < pegs.Count; i++) Constrain(i, i - 1, Vector3.forward);
            return IsValid;
        }

        public BodySpine Clone()
        {
            var copy = new BodySpine();
            for (int i = 0; i < pegs.Count; i++) copy.pegs.Add(pegs[i].Clone());
            return copy;
        }

        /// <summary>
        /// The body at <paramref name="t"/> (0 tail tip, 1 head tip, measured by length along the pegs): a Catmull-Rom
        /// centre through every peg, a twist-free frame that keeps up toward +Y (and toward the back when the spine
        /// rears up), and smoothly blended radii and twist.
        /// </summary>
        public BodySpineSample Sample(float t)
        {
            if (!IsValid) throw new InvalidOperationException($"A body spine needs at least {MinPegs} pegs to sample.");
            int last = pegs.Count - 1;
            float total = Length;
            float target = Mathf.Clamp01(float.IsNaN(t) ? 0f : t) * total;
            int segment = 0;
            float u = 0f;
            float walked = 0f;
            for (int i = 0; i < last; i++)
            {
                float span = Vector3.Distance(pegs[i].Position, pegs[i + 1].Position);
                segment = i;
                if (walked + span >= target || i == last - 1)
                {
                    u = span > 1e-6f ? Mathf.Clamp01((target - walked) / span) : 0f;
                    break;
                }
                walked += span;
            }

            Vector3 p0 = PointAt(segment - 1), p1 = PointAt(segment), p2 = PointAt(segment + 1), p3 = PointAt(segment + 2);
            Vector3 center = CatmullRom(p0, p1, p2, p3, u);
            Vector3 tangent = CatmullRomDerivative(p0, p1, p2, p3, u);
            if (tangent.sqrMagnitude < 1e-10f) tangent = p2 - p1;
            tangent = tangent.sqrMagnitude > 1e-12f ? tangent.normalized : Vector3.forward;

            BodyPeg r0 = pegs[Mathf.Max(segment - 1, 0)], r1 = pegs[segment], r2 = pegs[segment + 1], r3 = pegs[Mathf.Min(segment + 2, last)];
            float radiusX = ClampRadius(CatmullRom(r0.RadiusX, r1.RadiusX, r2.RadiusX, r3.RadiusX, u));
            float radiusY = ClampRadius(CatmullRom(r0.RadiusY, r1.RadiusY, r2.RadiusY, r3.RadiusY, u));
            float twist = ClampTwist(CatmullRom(r0.TwistDeg, r1.TwistDeg, r2.TwistDeg, r3.TwistDeg, u));

            Vector3 up = FrameUp(tangent);
            if (Mathf.Abs(twist) > 1e-4f) up = Quaternion.AngleAxis(twist, tangent) * up;
            Vector3 right = Vector3.Cross(up, tangent).normalized;
            return new BodySpineSample(center, tangent, up, right, radiusX, radiusY);
        }

        // Up stays toward +Y for a level spine and swings toward the creature's back as the spine rears up or dips down,
        // so a body lying in the YZ plane always has right = ±X and mirrors cleanly.
        private static Vector3 FrameUp(Vector3 tangent)
        {
            float steep = Mathf.Abs(tangent.y);
            Vector3 back = tangent.y > 0f ? Vector3.back : Vector3.forward;
            Vector3 reference = Vector3.up * (1f - steep) + back * steep;
            Vector3 up = reference - tangent * Vector3.Dot(reference, tangent);
            if (up.sqrMagnitude < 1e-6f)
            {
                reference = Vector3.Cross(tangent, Vector3.right);
                up = reference - tangent * Vector3.Dot(reference, tangent);
                if (up.sqrMagnitude < 1e-6f) up = Vector3.Cross(tangent, Vector3.forward);
            }
            return up.normalized;
        }

        private float SegmentMiddleT(int segment)
        {
            float total = Length;
            if (total < 1e-6f) return 0.5f;
            float before = 0f;
            for (int i = 0; i < segment; i++) before += Vector3.Distance(pegs[i].Position, pegs[i + 1].Position);
            float span = Vector3.Distance(pegs[segment].Position, pegs[segment + 1].Position);
            return (before + span * 0.5f) / total;
        }

        private void InsertClamped(int index, BodyPeg peg)
        {
            peg.Position = ClampPosition(peg.Position);
            peg.RadiusX = ClampRadius(peg.RadiusX);
            peg.RadiusY = ClampRadius(peg.RadiusY);
            peg.TwistDeg = ClampTwist(peg.TwistDeg);
            pegs.Insert(index, peg);
            KeepSpacingAround(index);
        }

        // Drags pegs out from the edited one in both directions until every neighbour gap is within the spacing limits.
        private void KeepSpacingAround(int index)
        {
            if (pegs.Count < 2 || index < 0) return;
            for (int i = index + 1; i < pegs.Count; i++) Constrain(i, i - 1, Vector3.forward);
            for (int i = index - 1; i >= 0; i--) Constrain(i, i + 1, Vector3.back);
        }

        private void Constrain(int index, int anchorIndex, Vector3 fallback)
        {
            Vector3 anchor = pegs[anchorIndex].Position;
            Vector3 offset = pegs[index].Position - anchor;
            float distance = offset.magnitude;
            Vector3 direction = distance > 1e-6f ? offset / distance : fallback;
            if (distance < MinSpacing) pegs[index].Position = anchor + direction * MinSpacing;
            else if (distance > MaxSpacing) pegs[index].Position = anchor + direction * MaxSpacing;
        }

        private Vector3 PointAt(int index)
        {
            int last = pegs.Count - 1;
            if (index < 0) return 2f * pegs[0].Position - pegs[1].Position;
            if (index > last) return 2f * pegs[last].Position - pegs[last - 1].Position;
            return pegs[index].Position;
        }

        private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float u)
        {
            float u2 = u * u, u3 = u2 * u;
            return 0.5f * (2f * p1 + (p2 - p0) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * u2 + (3f * p1 - p0 - 3f * p2 + p3) * u3);
        }

        private static Vector3 CatmullRomDerivative(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float u)
        {
            return 0.5f * ((p2 - p0) + 2f * (2f * p0 - 5f * p1 + 4f * p2 - p3) * u + 3f * (3f * p1 - p0 - 3f * p2 + p3) * u * u);
        }

        private static float CatmullRom(float p0, float p1, float p2, float p3, float u)
        {
            float u2 = u * u, u3 = u2 * u;
            return 0.5f * (2f * p1 + (p2 - p0) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * u2 + (3f * p1 - p0 - 3f * p2 + p3) * u3);
        }

        private static Vector3 ClampPosition(Vector3 p)
        {
            return new Vector3(ClampAxis(p.x), ClampAxis(p.y), ClampAxis(p.z));
        }

        private static float ClampAxis(float value) => IsFinite(value) ? Mathf.Clamp(value, -MaxExtent, MaxExtent) : 0f;

        private static float ClampRadius(float value) => IsFinite(value) ? Mathf.Clamp(value, MinRadius, MaxRadius) : DefaultRadius;

        private static float ClampTwist(float value) => IsFinite(value) ? Mathf.Clamp(value, -MaxTwistDeg, MaxTwistDeg) : 0f;

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private void CheckIndex(int index)
        {
            if (index < 0 || index >= pegs.Count) throw new ArgumentOutOfRangeException(nameof(index));
        }
    }
}
