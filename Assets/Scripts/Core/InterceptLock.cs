using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// What the lead marker says while the hunter focuses. Size and motion carry the answer as well as colour, so it
    /// reads at a distance and without telling the colours apart: only a strike that would fly beats.
    /// </summary>
    public static class InterceptLock
    {
        /// <summary>The marker's smallest diameter in metres, for prey close by.</summary>
        public const float MinMarkerSize = 0.22f;
        /// <summary>Diameter per metre of distance, which holds its size on screen from about 9 m out.</summary>
        public const float SizePerMetre = 0.025f;

        private const float BeatsPerSecond = 3f;
        private const float BeatDepth = 0.18f;
        private const float SteadySize = 0.8f;
        // The smallest, but still wider than the fly it can sit on.
        private const float OutOfReachSize = 0.72f;
        // Wide open and still: past the top of the ready beat, so it closes in the moment the strike comes free.
        private const float BusySize = 1.4f;

        /// <summary>
        /// Tiredness comes first: flying closer would not help. <paramref name="isFree"/> is whether the body could start a
        /// strike at all right now, which passes by itself and so comes last.
        /// </summary>
        public static InterceptVerdict Judge(bool inReach, bool hasStamina, bool isFree)
        {
            if (!hasStamina) return InterceptVerdict.NoStamina;
            if (!inReach) return InterceptVerdict.OutOfReach;
            return isFree ? InterceptVerdict.Ready : InterceptVerdict.Busy;
        }

        /// <summary>The marker's diameter in metres at <paramref name="distance"/> from the hunter.</summary>
        public static float MarkerSize(InterceptVerdict verdict, float distance, float time)
        {
            float size = Mathf.Max(MinMarkerSize, distance * SizePerMetre);
            switch (verdict)
            {
                case InterceptVerdict.Ready: return size * (1f + BeatDepth * Mathf.Sin(time * BeatsPerSecond * 2f * Mathf.PI));
                case InterceptVerdict.NoStamina: return size * SteadySize;
                case InterceptVerdict.Busy: return size * BusySize;
                default: return size * OutOfReachSize;
            }
        }
    }
}
