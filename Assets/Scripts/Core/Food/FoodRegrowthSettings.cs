using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Every number for food growing back in the marsh: eaten nectar flowers, larva leaves and flies return after a random
    /// delay, near where they were, with a soft grow-in, and never more than a cap per area. Data only: the asset lives at
    /// Resources/FoodRegrowthSettings so the host, every client and every scene read the same numbers; without it the
    /// defaults below are used. Made by Dragonfly Hunter > Build Hazard Plants and Food Settings.
    /// </summary>
    [CreateAssetMenu(fileName = "FoodRegrowthSettings", menuName = "Dragonfly Hunter/Food Regrowth Settings")]
    public sealed class FoodRegrowthSettings : ScriptableObject
    {
        public const string ResourcePath = "FoodRegrowthSettings";

        [System.Serializable]
        private sealed class Kind
        {
            [Tooltip("Fewest seconds before an eaten one grows back.")]
            public float minDelay = 60f;
            [Tooltip("Most seconds before an eaten one grows back. Each regrowth rolls between the two.")]
            public float maxDelay = 120f;
            [Tooltip("How far, in metres, from where it was eaten it may grow back.")]
            public float jitter = 0.8f;
            [Tooltip("Side of the square areas the cap counts in, in metres.")]
            public float areaSize = 12f;
            [Tooltip("Most alive at once in one area. A regrowth that would pass it waits and tries again.")]
            public int areaCap = 4;
            [Tooltip("Seconds a capped regrowth waits before trying again.")]
            public float capRetrySeconds = 8f;
            [Tooltip("Seconds the grow-in takes, from nothing to full size.")]
            public float growInSeconds = 2.5f;
            [Tooltip("Seconds an eaten one takes to shrink away.")]
            public float fadeOutSeconds = 0.6f;

            public Kind(float jitter, float areaSize, int areaCap)
            {
                this.jitter = jitter;
                this.areaSize = areaSize;
                this.areaCap = areaCap;
            }

            public FoodRegrowthTuning Tuning =>
                new FoodRegrowthTuning(minDelay, maxDelay, jitter, areaSize, areaCap, capRetrySeconds, growInSeconds, fadeOutSeconds);
        }

        [SerializeField] private Kind nectar = new Kind(0.8f, 12f, 4);
        [SerializeField] private Kind leaf = new Kind(0.6f, 10f, 5);
        [Tooltip("Flies come back near where they were caught (they roam, so the cap matters most here).")]
        [SerializeField] private Kind fly = new Kind(4f, 25f, 4);

        public FoodRegrowthTuning TuningFor(FoodKind kind)
        {
            switch (kind)
            {
                case FoodKind.Leaf: return leaf.Tuning;
                case FoodKind.Fly: return fly.Tuning;
                default: return nectar.Tuning;
            }
        }

        private static FoodRegrowthSettings cached;

        /// <summary>The project's settings asset, or the defaults when there is none.</summary>
        public static FoodRegrowthSettings Load()
        {
            if (cached != null) return cached;
            cached = Resources.Load<FoodRegrowthSettings>(ResourcePath);
            if (cached != null) return cached;
            cached = CreateInstance<FoodRegrowthSettings>();
            cached.hideFlags = HideFlags.DontSave;
            return cached;
        }

        // Domain reload is off in this project: forget the cached asset between play sessions so edits are picked up.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => cached = null;
    }
}
