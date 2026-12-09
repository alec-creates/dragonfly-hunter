using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// Placeholder catch effect: a sphere that pops outward and shrinks away in a quarter second.
    /// Uses unscaled time so it still plays during hit-stop. Swap for a particle system later.
    /// </summary>
    public class CatchBurst : MonoBehaviour
    {
        private const float Lifetime = 0.25f;
        private const float MaxSize = 1.6f;
        private float age;

        public static void Spawn(Vector3 position, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.name = "CatchBurst";
            go.transform.position = position;
            go.transform.localScale = Vector3.one * 0.2f;
            if (material != null) go.GetComponent<Renderer>().sharedMaterial = material;
            go.AddComponent<CatchBurst>();
        }

        private void Update()
        {
            age += Time.unscaledDeltaTime;
            float t = age / Lifetime;
            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            // Grow fast, then shrink: reads as a pop.
            float size = Mathf.Sin(t * Mathf.PI) * MaxSize;
            transform.localScale = Vector3.one * Mathf.Max(0.01f, size);
        }
    }
}
