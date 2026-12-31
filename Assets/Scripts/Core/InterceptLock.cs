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
        private const float TiredSize = 0.8f;
        private const float OutOfReachSize = 0.55f;

        /// <summary>Tiredness comes first: flying closer would not help.</summary>
        public static InterceptVerdict Judge(bool inReach, bool hasStamina) =>
            !hasStamina ? InterceptVerdict.NoStamina : inReach ? InterceptVerdict.Ready : InterceptVerdict.OutOfReach;

        /// <summary>The marker's diameter in metres at <paramref name="distance"/> from the hunter.</summary>
        public static float MarkerSize(InterceptVerdict verdict, float distance, float time)
        {
            float size = Mathf.Max(MinMarkerSize, distance * SizePerMetre);
            switch (verdict)
            {
                case InterceptVerdict.Ready: return size * (1f + BeatDepth * Mathf.Sin(time * BeatsPerSecond * 2f * Mathf.PI));
                case InterceptVerdict.NoStamina: return size * TiredSize;
                default: return size * OutOfReachSize;
            }
        }
    }
}
