using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// A box of marsh where one species lives in one life stage: the pond water for dragonfly nymphs, grass for moth
    /// larvae, reeds for mantis nymphs. New lives start inside the matching zone, and NPC spawns will pick points
    /// from the same zones. The box is centred on this transform; the bottom face is the ground the bug starts on.
    /// </summary>
    public class HabitatZone : MonoBehaviour
    {
        [SerializeField] private SpeciesId species = SpeciesId.Dragonfly;
        [SerializeField] private LifeStageId stage = LifeStageId.Nymph;
        [Tooltip("Full size of the zone in metres.")]
        [SerializeField] private Vector3 size = new Vector3(10f, 2f, 10f);
        [Tooltip("Height above the bottom face where a bug starts.")]
        [SerializeField] private float spawnHeight = 0.5f;
        [Tooltip("Placeholder zones mark where a species will live; nothing can start in them until it has a body.")]
        [SerializeField] private bool placeholder;

        public SpeciesId Species => species;
        public LifeStageId Stage => stage;
        public Vector3 Size => size;
        public bool IsPlaceholder => placeholder;
        /// <summary>Height above the bottom face where a bug starts.</summary>
        public float SpawnHeight => spawnHeight;
        /// <summary>World height of the zone's top face: the water surface for the pond.</summary>
        public float TopY => transform.position.y + size.y * 0.5f;

        public void Configure(SpeciesId zoneSpecies, LifeStageId zoneStage, Vector3 zoneSize, float startHeight, bool isPlaceholder)
        {
            species = zoneSpecies;
            stage = zoneStage;
            size = zoneSize;
            spawnHeight = startHeight;
            placeholder = isPlaceholder;
        }

        public bool Matches(SpeciesId zoneSpecies, LifeStageId zoneStage) => species == zoneSpecies && stage == zoneStage;

        /// <summary>True when <paramref name="world"/> is inside the zone's box.</summary>
        public bool Contains(Vector3 world)
        {
            Vector3 local = transform.InverseTransformPoint(world);
            Vector3 half = size * 0.5f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
        }

        /// <summary>A random start point inside the zone, kept off the walls by <paramref name="margin"/> metres.</summary>
        public Vector3 RandomStartPoint(float margin)
        {
            float halfX = Mathf.Max(0f, size.x * 0.5f - margin);
            float halfZ = Mathf.Max(0f, size.z * 0.5f - margin);
            Vector3 local = new Vector3(Random.Range(-halfX, halfX), -size.y * 0.5f + spawnHeight, Random.Range(-halfZ, halfZ));
            return transform.TransformPoint(local);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = placeholder ? new Color(1f, 0.8f, 0.2f, 0.35f) : new Color(0.2f, 0.8f, 1f, 0.35f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.zero, size);
        }
    }
}
