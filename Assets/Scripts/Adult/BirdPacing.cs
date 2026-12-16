using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// How often birds visit the marsh and how a visit plays out: arrive, circle for a while, warn with a shadow and
    /// a call, dive, then leave. Data only; <see cref="BirdSpawner"/> and <see cref="BirdPredator"/> read it.
    /// </summary>
    [CreateAssetMenu(menuName = "Dragonfly Hunter/Bird Pacing", fileName = "BirdPacing")]
    public class BirdPacing : ScriptableObject
    {
        [Header("Visits")]
        [Tooltip("Seconds after the marsh opens before the first bird can arrive (min, max).")]
        [SerializeField] private Vector2 firstVisitDelay = new Vector2(40f, 80f);
        [Tooltip("Seconds between visits, picked at random (min, max). The clock only runs while fewer than Max Active Birds are out, so with one bird it counts from when the last one left.")]
        [SerializeField] private Vector2 visitInterval = new Vector2(60f, 150f);
        [Tooltip("Most birds in the marsh at once.")]
        [SerializeField, Min(1)] private int maxActiveBirds = 1;
        [Tooltip("How often birds still come when no player is flying as a dragonfly but a player moth is out, as a share of the normal rate (0 never, 1 as often as for dragonflies). Each visit that comes due goes ahead with this chance.")]
        [SerializeField, Range(0f, 1f)] private float mothOnlyVisitRate = 0.4f;

        [Header("Circling")]
        [Tooltip("Usual seconds a bird circles before it commits (min, max).")]
        [SerializeField] private Vector2 shortHover = new Vector2(6f, 12f);
        [Tooltip("Seconds for the occasional long, patient circle (min, max).")]
        [SerializeField] private Vector2 longHover = new Vector2(18f, 30f);
        [Tooltip("Chance a visit uses the long circle.")]
        [SerializeField, Range(0f, 1f)] private float longHoverChance = 0.2f;
        [Tooltip("Extra seconds a bird keeps circling for a player it cannot see yet before it gives up and leaves.")]
        [SerializeField, Min(0f)] private float patienceSeconds = 6f;

        [Header("Attack")]
        [Tooltip("Seconds of shadow and call between the bird committing and the dive.")]
        [SerializeField, Min(0f)] private float warningSeconds = 1.8f;
        [Tooltip("Dives per visit before the bird leaves.")]
        [SerializeField, Min(1)] private int maxDivesPerVisit = 1;
        [Tooltip("Seconds a player is left alone by every bird after one dives at them.")]
        [SerializeField, Min(0f)] private float playerCooldownAfterAttack = 45f;

        [Header("Arrive and leave")]
        [Tooltip("Height birds fly in and out at.")]
        [SerializeField] private float travelHeight = 32f;
        [SerializeField, Min(1f)] private float travelSpeed = 14f;
        [Tooltip("How far past the marsh edge a bird appears and disappears.")]
        [SerializeField, Min(0f)] private float offstageDistance = 30f;

        public int MaxActiveBirds => maxActiveBirds;
        public float MothOnlyVisitRate => mothOnlyVisitRate;
        public float PatienceSeconds => patienceSeconds;
        public float WarningSeconds => warningSeconds;
        public int MaxDivesPerVisit => maxDivesPerVisit;
        public float PlayerCooldownAfterAttack => playerCooldownAfterAttack;
        public float TravelHeight => travelHeight;
        public float TravelSpeed => travelSpeed;
        public float OffstageDistance => offstageDistance;

        public float PickFirstVisitDelay() => Pick(firstVisitDelay);
        public float PickVisitInterval() => Pick(visitInterval);
        public float PickShortHover() => Pick(shortHover);

        /// <summary>Mostly a short circle, now and then a long one.</summary>
        public float PickHover() => Random.value < longHoverChance ? Pick(longHover) : Pick(shortHover);

        private static float Pick(Vector2 range) => Random.Range(range.x, Mathf.Max(range.x, range.y));

        private void OnValidate()
        {
            firstVisitDelay = Ordered(firstVisitDelay);
            visitInterval = Ordered(visitInterval);
            shortHover = Ordered(shortHover);
            longHover = Ordered(longHover);
        }

        private static Vector2 Ordered(Vector2 range)
        {
            range.x = Mathf.Max(0f, range.x);
            range.y = Mathf.Max(range.x, range.y);
            return range;
        }
    }
}
