using System.Collections.Generic;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Nymph
{
    /// <summary>
    /// Keeps the mantis nymph's prey alive on the ground of its reeds: a few springtails (<see cref="SpringtailMotion"/>)
    /// made from primitives, so no prefab is needed. Each is set on the reed ground the nymph walks on
    /// (<see cref="MantisNymphController.GroundAt"/>) and drawn large and warm-coloured so it reads against reeds and mud. Each is a <see cref="Prey"/>, so a catch pays growth and Evolution
    /// Points like a tadpole. While the nymph is in play they appear in small clusters on a ring round it
    /// (<see cref="FeedingFrenzyPlacement"/>) and any that hop far off are moved back near it, so the feeding frenzy is
    /// always a few steps from the next bite. Runs only while it is enabled (the live marsh switches it on for the mantis nymph stage)
    /// and clears its springtails when switched off. Like the pond's prey, they exist only on this player's machine.
    /// </summary>
    public class ReedCritterSpawner : MonoBehaviour
    {
        [SerializeField] private HabitatZone reeds;
        [SerializeField] private MantisNymphController nymph;
        [SerializeField] private int targetCount = 8;
        [SerializeField] private float respawnDelay = 1.2f;
        [Tooltip("Springtails also wander this many metres past the reeds.")]
        [SerializeField] private float margin = 3f;
        [SerializeField] private float minDistanceFromNymph = 2.5f;
        [Header("Feeding frenzy")]
        [Tooltip("Farthest a cluster's centre spawns from the nymph.")]
        [SerializeField] private float clusterRingMax = 5.5f;
        [Tooltip("Springtails in one cluster spawn within this many metres of its centre.")]
        [SerializeField] private float clusterSpread = 1f;
        [SerializeField, Min(1)] private int clusterSize = 3;
        [Tooltip("Springtails farther than this from the nymph are moved back to a cluster near it.")]
        [SerializeField] private float strandedDistance = 9f;
        [SerializeField] private float strandedCheckSeconds = 1f;
        [Tooltip("Body colour: warm and bright, so it stands out from the green reeds and brown mud.")]
        [SerializeField] private Color color = new Color(1f, 0.72f, 0.16f);
        [SerializeField] private Color headColor = new Color(0.16f, 0.1f, 0.06f);
        [Tooltip("Radius of the trigger the nymph's grab finds.")]
        [SerializeField] private float triggerRadius = 0.18f;

        private readonly List<Prey> alive = new List<Prey>();
        private readonly RaycastHit[] groundHits = new RaycastHit[8];
        private Material material;
        private Material headMaterial;
        private float respawnLeft;
        private float strandedLeft;
        private Vector2 clusterCentre;
        private int clusterLeft;

        public int AliveCount => alive.Count;

        /// <summary>The reeds to fill and the nymph that hunts them. Called by whoever builds it.</summary>
        public void Configure(HabitatZone zone, MantisNymphController hunter)
        {
            reeds = zone;
            nymph = hunter;
        }

        private void OnEnable()
        {
            for (int i = alive.Count; i < targetCount; i++) Spawn();
        }

        private void OnDisable()
        {
            for (int i = 0; i < alive.Count; i++)
            {
                if (alive[i] == null) continue;
                alive[i].Caught -= OnCaught;
                Destroy(alive[i].gameObject);
            }
            alive.Clear();
        }

        private void OnDestroy()
        {
            if (material != null) Destroy(material);
            if (headMaterial != null) Destroy(headMaterial);
        }

        private void Update()
        {
            ReturnStranded();
            if (alive.Count >= targetCount) return;
            respawnLeft -= Time.deltaTime;
            if (respawnLeft > 0f) return;
            Spawn();
            respawnLeft = respawnDelay;
        }

        private Vector3 HalfSize => reeds != null ? reeds.Size * 0.5f + new Vector3(margin, 0f, margin) : new Vector3(6f, 1f, 6f);

        private void Spawn()
        {
            if (reeds == null) return;
            bool avoid = MantisNymphController.IsInPlay(nymph);
            Prey prey = Make(Grounded(avoid ? NextClusterPoint() : ScatterPoint(), avoid));
            prey.Caught += OnCaught;
            alive.Add(prey);
        }

        private Vector3 ScatterPoint()
        {
            Vector3 centre = reeds.transform.position;
            Vector3 half = HalfSize;
            return centre + new Vector3(Random.Range(-half.x, half.x), 0f, Random.Range(-half.z, half.z));
        }

        // The next member of the current cluster round the nymph, inside the reeds (plus margin).
        private Vector3 NextClusterPoint()
        {
            Vector3 at = nymph.transform.position;
            if (clusterLeft <= 0)
            {
                float ringMin = Mathf.Min(minDistanceFromNymph, clusterRingMax);
                clusterCentre = FeedingFrenzyPlacement.ClusterCentre(new Vector2(at.x, at.z), ringMin, clusterRingMax, Random.value, Random.value);
                clusterLeft = clusterSize;
            }
            clusterLeft--;
            Vector2 point = FeedingFrenzyPlacement.Member(clusterCentre, clusterSpread, Random.value, Random.value);
            Vector3 c = reeds.transform.position;
            Vector3 half = HalfSize;
            point = FeedingFrenzyPlacement.ClampToBox(point, new Vector2(c.x, c.z), new Vector2(half.x, half.z));
            return new Vector3(point.x, 0f, point.y);
        }

        // Springtails that hopped far from the nymph rejoin a cluster near it, out of view.
        private void ReturnStranded()
        {
            if (reeds == null || !MantisNymphController.IsInPlay(nymph)) return;
            strandedLeft -= Time.deltaTime;
            if (strandedLeft > 0f) return;
            strandedLeft = strandedCheckSeconds;
            Vector3 at = nymph.transform.position;
            var hunter = new Vector2(at.x, at.z);
            for (int i = alive.Count - 1; i >= 0; i--)
            {
                Prey prey = alive[i];
                if (prey == null)
                {
                    alive.RemoveAt(i);
                    continue;
                }
                Vector3 p = prey.transform.position;
                if (FeedingFrenzyPlacement.IsStranded(new Vector2(p.x, p.z), hunter, strandedDistance))
                    prey.Relocate(Grounded(NextClusterPoint(), true));
            }
        }

        /// <summary>
        /// <paramref name="position"/> moved onto the reed ground. The probe starts at the nymph's height (or the reeds'
        /// floor), so a springtail never spawns on the zone's mid-height and floats above the nymph.
        /// </summary>
        private Vector3 Grounded(Vector3 position, bool nymphInPlay)
        {
            float floor = nymphInPlay ? nymph.FloorY : reeds.TopY - reeds.Size.y + reeds.SpawnHeight;
            position.y = floor;
            position.y = MantisNymphController.GroundAt(position, null, nymphInPlay ? nymph.transform : null, floor, groundHits);
            return position;
        }

        /// <summary>
        /// A springtail: a bright, chunky body with a dark head, so its silhouette reads from the nymph's camera, and a
        /// trigger collider the nymph's grab finds.
        /// </summary>
        private Prey Make(Vector3 position)
        {
            var go = new GameObject("Springtail");
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            go.SetActive(false);

            if (material == null) material = MakeMaterial(color, 0.35f);
            if (headMaterial == null) headMaterial = MakeMaterial(headColor, 0f);
            Part(go.transform, PrimitiveType.Capsule, "Body", new Vector3(0f, 0.06f, 0f), Quaternion.Euler(90f, 0f, 0f),
                new Vector3(0.12f, 0.14f, 0.12f), material);
            Part(go.transform, PrimitiveType.Sphere, "Head", new Vector3(0f, 0.07f, 0.15f), Quaternion.identity,
                new Vector3(0.09f, 0.08f, 0.09f), headMaterial);

            var trigger = go.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = triggerRadius;
            trigger.center = new Vector3(0f, 0.06f, 0f);
            var body = go.AddComponent<Rigidbody>();
            body.useGravity = false;

            Prey prey = go.AddComponent<Prey>();
            prey.UseCustomMovement(true);
            SpringtailMotion motion = go.AddComponent<SpringtailMotion>();
            motion.Configure(reeds, margin, nymph);
            go.SetActive(true);
            return prey;
        }

        private static void Part(Transform parent, PrimitiveType type, string name, Vector3 position, Quaternion rotation, Vector3 scale, Material mat)
        {
            GameObject shape = GameObject.CreatePrimitive(type);
            shape.name = name;
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = position;
            shape.transform.localRotation = rotation;
            shape.transform.localScale = scale;
            Object.Destroy(shape.GetComponent<Collider>());
            shape.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private void OnCaught(Prey prey)
        {
            prey.Caught -= OnCaught;
            alive.Remove(prey);
            respawnLeft = respawnDelay;
        }

        // A touch of emission keeps the body bright in the reeds' shade and at dusk.
        private static Material MakeMaterial(Color c, float glow)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var mat = new Material(shader) { color = c, name = "Springtail (runtime)" };
            if (glow > 0f && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", c * glow);
            }
            return mat;
        }
    }
}
