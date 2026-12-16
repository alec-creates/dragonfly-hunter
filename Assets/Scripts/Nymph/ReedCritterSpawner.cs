using System.Collections.Generic;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Nymph
{
    /// <summary>
    /// Keeps the mantis nymph's prey alive on the ground of its reeds: a few springtails (<see cref="SpringtailMotion"/>)
    /// made from primitives, so no prefab is needed. Each is a <see cref="Prey"/>, so a catch pays growth and Evolution
    /// Points like a tadpole. Runs only while it is enabled (the live marsh switches it on for the mantis nymph stage)
    /// and clears its springtails when switched off. Like the pond's prey, they exist only on this player's machine.
    /// </summary>
    public class ReedCritterSpawner : MonoBehaviour
    {
        [SerializeField] private HabitatZone reeds;
        [SerializeField] private MantisNymphController nymph;
        [SerializeField] private int targetCount = 7;
        [SerializeField] private float respawnDelay = 2f;
        [Tooltip("Springtails also wander this many metres past the reeds.")]
        [SerializeField] private float margin = 3f;
        [SerializeField] private float minDistanceFromNymph = 4f;
        [SerializeField] private Color color = new Color(0.55f, 0.58f, 0.66f);

        private readonly List<Prey> alive = new List<Prey>();
        private Material material;
        private float respawnLeft;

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
        }

        private void Update()
        {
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
            Vector3 centre = reeds.transform.position;
            Vector3 half = HalfSize;
            Vector3 position = centre;
            bool avoid = MantisNymphController.IsInPlay(nymph);
            for (int attempt = 0; attempt < 10; attempt++)
            {
                position = centre + new Vector3(Random.Range(-half.x, half.x), 0f, Random.Range(-half.z, half.z));
                if (!avoid) break;
                Vector3 to = position - nymph.transform.position;
                to.y = 0f;
                if (to.sqrMagnitude >= minDistanceFromNymph * minDistanceFromNymph) break;
            }

            Prey prey = Make(position);
            prey.Caught += OnCaught;
            alive.Add(prey);
        }

        /// <summary>A springtail: a small grey body with a trigger collider the nymph's grab finds.</summary>
        private Prey Make(Vector3 position)
        {
            var go = new GameObject("Springtail");
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            go.SetActive(false);

            GameObject shape = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            shape.name = "Body";
            shape.transform.SetParent(go.transform, false);
            shape.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            shape.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            shape.transform.localScale = new Vector3(0.07f, 0.08f, 0.07f);
            Object.Destroy(shape.GetComponent<Collider>());
            if (material == null) material = MakeMaterial(color);
            shape.GetComponent<Renderer>().sharedMaterial = material;

            var trigger = go.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 0.12f;
            trigger.center = new Vector3(0f, 0.04f, 0f);
            var body = go.AddComponent<Rigidbody>();
            body.useGravity = false;

            Prey prey = go.AddComponent<Prey>();
            prey.UseCustomMovement();
            SpringtailMotion motion = go.AddComponent<SpringtailMotion>();
            motion.Configure(reeds, margin, nymph);
            go.SetActive(true);
            return prey;
        }

        private void OnCaught(Prey prey)
        {
            prey.Caught -= OnCaught;
            alive.Remove(prey);
            respawnLeft = respawnDelay;
        }

        private static Material MakeMaterial(Color c)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            return new Material(shader) { color = c, name = "Springtail (runtime)" };
        }
    }
}
