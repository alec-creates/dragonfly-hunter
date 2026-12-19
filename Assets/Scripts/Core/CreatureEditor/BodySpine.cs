using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// A creature's morphable spine: an ordered list of <see cref="BodyPeg"/>s from the tail tip (t = 0) to the head tip
    /// (t = 1). Every edit clamps to fair limits (peg count, radii, spacing, extent) so no blueprint can grow a body that
    /// is huge, invisible or degenerate. <see cref="Sample"/> gives a smooth Catmull-Rom body between the pegs.
    /// The pegs behave as one chain: every link stays between <see cref="MinLink"/> and <see cref="MaxLink"/> (fractions
    /// of the spine's <see cref="RestLink"/>, its starter spacing), no link points back toward the tail (so pegs never
    /// cross and the head never ends up behind the tail, though links may stand straight up or down), and neighbouring
    /// links bend at most <see cref="MaxBendDeg"/>. Adjacent radii keep at least <see cref="NeighborRadiusRatio"/> of each
    /// other, so a bulb never sits next to a paper-thin pinch. The body has no twist.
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
        public const float DefaultRadius = 0.05f;
        /// <summary>Shortest link, as a fraction of <see cref="RestLink"/>.</summary>
        public const float MinLinkRatio = 0.3f;
        /// <summary>Longest link, as a fraction of <see cref="RestLink"/>.</summary>
        public const float MaxLinkRatio = 1.8f;
        /// <summary>Most two neighbouring links may bend away from each other, in degrees (90 lets a link stand upright).</summary>
        public const float MaxBendDeg = 90f;
        /// <summary>How much of a dragged peg's move each next peg along the chain takes (halving per link).</summary>
        public const float ChainFalloff = 0.5f;
        /// <summary>A peg's radius never drops below this fraction of either neighbour's radius (per axis).</summary>
        public const float NeighborRadiusRatio = 0.35f;
        public const float MinRestLink = 0.02f;
        public const float MaxRestLink = 0.45f;

        [SerializeField] private List<BodyPeg> pegs = new List<BodyPeg>();
        // The spine's natural spacing (mean link length when it was made); 0 in older files, then measured on load.
        [SerializeField] private float restLink;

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

        /// <summary>The spine's natural link length, measured from its starter pegs; link limits scale with it.</summary>
        public float RestLink => restLink > 0f ? restLink : MeasureRestLink();

        /// <summary>The shortest a link between neighbouring pegs may get.</summary>
        public float MinLink => Mathf.Max(MinSpacing, RestLink * MinLinkRatio);

        /// <summary>The longest a link between neighbouring pegs may get.</summary>
        public float MaxLink => Mathf.Min(MaxSpacing, RestLink * MaxLinkRatio);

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
                float spacing = Mathf.Clamp(step.magnitude, MinLink, MaxLink);
                Vector3 direction = step.sqrMagnitude > 1e-12f ? step.normalized : (tail ? Vector3.back : Vector3.forward);
                peg = new BodyPeg(end.Position + direction * spacing, end.RadiusX * 0.8f, end.RadiusY * 0.8f);
            }
            else
            {
                float t = SegmentMiddleT(index - 1);
                BodySpineSample s = Sample(t);
                peg = new BodyPeg(s.Center, s.RadiusX, s.RadiusY);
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
            Settle(Mathf.Min(index, pegs.Count - 1));
            LiftRadii();
            return true;
        }

        /// <summary>
        /// Drags peg <paramref name="index"/> to <paramref name="position"/> as part of one chain: each next peg along the
        /// spine takes <see cref="ChainFalloff"/> of the previous one's move, so the body curves smoothly, then a
        /// relaxation pass out from the dragged peg (FABRIK's follow-the-leader step) puts every link back inside the
        /// length, no-fold-back and bend limits. Finally the whole spine is shifted back inside the extent box if needed.
        /// </summary>
        public void MovePeg(int index, Vector3 position)
        {
            CheckIndex(index);
            Vector3 target = ClampPosition(position);
            Vector3 delta = target - pegs[index].Position;
            float share = 1f;
            for (int step = 1; step < pegs.Count; step++)
            {
                share *= ChainFalloff;
                if (index + step < pegs.Count) pegs[index + step].Position += delta * share;
                if (index - step >= 0) pegs[index - step].Position += delta * share;
            }
            pegs[index].Position = target;
            Settle(index);
        }

        /// <summary>
        /// Sets the cross-section radii of peg <paramref name="index"/>, clamped to the radius limits and to at least
        /// <see cref="NeighborRadiusRatio"/> of its neighbours. Neighbours that would now look pinched next to it are
        /// lifted, falling off along the chain, so inflating a peg makes a smooth bulb.
        /// </summary>
        public void ResizePeg(int index, float radiusX, float radiusY)
        {
            CheckIndex(index);
            float floorX = 0f, floorY = 0f;
            if (index > 0)
            {
                floorX = pegs[index - 1].RadiusX;
                floorY = pegs[index - 1].RadiusY;
            }
            if (index < pegs.Count - 1)
            {
                floorX = Mathf.Max(floorX, pegs[index + 1].RadiusX);
                floorY = Mathf.Max(floorY, pegs[index + 1].RadiusY);
            }
            pegs[index].RadiusX = Mathf.Max(ClampRadius(radiusX), floorX * NeighborRadiusRatio);
            pegs[index].RadiusY = Mathf.Max(ClampRadius(radiusY), floorY * NeighborRadiusRatio);
            LiftRadii();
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
            }
            if (!IsFinite(restLink) || restLink <= 0f) restLink = MeasureRestLink();
            restLink = Mathf.Clamp(restLink, MinRestLink, MaxRestLink);
            if (pegs.Count > 0) Settle(0);
            LiftRadii();
            return IsValid;
        }

        /// <summary>
        /// A spine from copies of <paramref name="source"/> that keeps a known <paramref name="restLink"/> (so the chain
        /// limits match the spine it was copied from), clamped. Null when fewer than <see cref="MinPegs"/> remain.
        /// </summary>
        internal static BodySpine FromPegs(IEnumerable<BodyPeg> source, float restLink)
        {
            var spine = new BodySpine { restLink = restLink };
            if (source != null)
                foreach (BodyPeg peg in source)
                    if (peg != null) spine.pegs.Add(peg.Clone());
            return spine.Sanitize() ? spine : null;
        }

        public BodySpine Clone()
        {
            var copy = new BodySpine { restLink = restLink };
            for (int i = 0; i < pegs.Count; i++) copy.pegs.Add(pegs[i].Clone());
            return copy;
        }

        /// <summary>
        /// The body at <paramref name="t"/> (0 tail tip, 1 head tip, measured by length along the pegs): a Catmull-Rom
        /// centre through every peg, a twist-free frame that keeps up toward +Y (and toward the back when the spine
        /// rears up), and smoothly blended radii. There is no twist, so the body never pinches or smears its UVs.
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

            Vector3 up = FrameUp(tangent);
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
            pegs.Insert(index, peg);
            Settle(index);
            LiftRadii();
        }

        // The relaxation pass: holding peg 'from' still, walk out to each end placing every peg inside the chain limits
        // relative to the one before it, then shift the spine back into the extent box.
        private void Settle(int from)
        {
            if (pegs.Count < 2 || from < 0) return;
            float min = MinLink, max = MaxLink;
            for (int i = from + 1; i < pegs.Count; i++)
                Constrain(i, i - 1, i - 2 >= 0 ? pegs[i - 1].Position - pegs[i - 2].Position : Vector3.zero, 1f, min, max);
            for (int i = from - 1; i >= 0; i--)
                Constrain(i, i + 1, i + 2 < pegs.Count ? pegs[i + 1].Position - pegs[i + 2].Position : Vector3.zero, -1f, min, max);
            KeepInsideExtent();
        }

        // Places peg 'index' from 'anchorIndex' (its neighbour on the settled side). 'along' is +1 walking toward the
        // head and -1 toward the tail: a link may never point the other way along Z, so the chain cannot fold back or
        // cross. 'previous' is the last placed link, in walking direction, for the bend limit (zero at the chain's start).
        private void Constrain(int index, int anchorIndex, Vector3 previous, float along, float min, float max)
        {
            Vector3 anchor = pegs[anchorIndex].Position;
            Vector3 offset = pegs[index].Position - anchor;
            Vector3 forward = Vector3.forward * along;
            // A peg that ended up on the wrong side of its neighbour is pushed back past it by as much, keeping the link's
            // length, so a body shoved backward slides as one piece instead of folding up.
            if (offset.z * along < 0f) offset.z = -offset.z;
            Vector3 direction;
            if (offset.sqrMagnitude > 1e-12f) direction = offset.normalized;
            else if (previous.sqrMagnitude > 1e-12f) direction = previous.normalized;
            else direction = forward;
            if (direction.z * along < 0f) direction = forward;

            if (previous.sqrMagnitude > 1e-12f)
            {
                Vector3 last = previous.normalized;
                if (Vector3.Angle(last, direction) > MaxBendDeg)
                    direction = Vector3.RotateTowards(last, direction, MaxBendDeg * Mathf.Deg2Rad, 0f).normalized;
            }

            float length = Mathf.Clamp(offset.magnitude, min, max);
            pegs[index].Position = anchor + direction * length;
        }

        // Shifts the whole spine (which keeps every link and bend) back inside the extent box; clamps only if it is wider.
        private void KeepInsideExtent()
        {
            Vector3 low = pegs[0].Position, high = low;
            for (int i = 1; i < pegs.Count; i++)
            {
                low = Vector3.Min(low, pegs[i].Position);
                high = Vector3.Max(high, pegs[i].Position);
            }
            var shift = new Vector3(Fit(low.x, high.x), Fit(low.y, high.y), Fit(low.z, high.z));
            if (shift == Vector3.zero) return;
            for (int i = 0; i < pegs.Count; i++) pegs[i].Position = ClampPosition(pegs[i].Position + shift);
        }

        private static float Fit(float low, float high)
        {
            if (low < -MaxExtent) return -MaxExtent - low;
            if (high > MaxExtent) return MaxExtent - high;
            return 0f;
        }

        // Every peg's radius is at least NeighborRadiusRatio of each neighbour's, per axis: lifting only, both ways.
        private void LiftRadii()
        {
            for (int i = 1; i < pegs.Count; i++) Lift(pegs[i], pegs[i - 1]);
            for (int i = pegs.Count - 2; i >= 0; i--) Lift(pegs[i], pegs[i + 1]);
        }

        private static void Lift(BodyPeg peg, BodyPeg neighbour)
        {
            peg.RadiusX = Mathf.Max(peg.RadiusX, ClampRadius(neighbour.RadiusX * NeighborRadiusRatio));
            peg.RadiusY = Mathf.Max(peg.RadiusY, ClampRadius(neighbour.RadiusY * NeighborRadiusRatio));
        }

        private float MeasureRestLink()
        {
            if (pegs == null || pegs.Count < 2) return 0.15f;
            float total = 0f;
            for (int i = 1; i < pegs.Count; i++) total += Vector3.Distance(pegs[i - 1].Position, pegs[i].Position);
            float mean = total / (pegs.Count - 1);
            return IsFinite(mean) && mean > 0f ? Mathf.Clamp(mean, MinRestLink, MaxRestLink) : MinRestLink;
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

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private void CheckIndex(int index)
        {
            if (index < 0 || index >= pegs.Count) throw new ArgumentOutOfRangeException(nameof(index));
        }
    }
}
