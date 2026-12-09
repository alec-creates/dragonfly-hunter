using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// Cheap wing animation: rocks each wing pivot up and down. Fore and hind wings flap out of
    /// phase, which is how real dragonflies fly.
    /// </summary>
    public class WingFlap : MonoBehaviour
    {
        [SerializeField] private Transform[] foreWings;
        [SerializeField] private Transform[] hindWings;
        [SerializeField] private float flapsPerSecond = 18f;
        [SerializeField] private float amplitudeDegrees = 30f;

        private void Update()
        {
            float t = Time.time * flapsPerSecond * Mathf.PI * 2f;
            Apply(foreWings, Mathf.Sin(t));
            Apply(hindWings, Mathf.Sin(t + Mathf.PI * 0.5f));
        }

        private void Apply(Transform[] wings, float wave)
        {
            if (wings == null) return;
            foreach (Transform wing in wings)
            {
                if (wing == null) continue;
                // Left wings have negative local X; mirror so both sides flap up together.
                float side = wing.localPosition.x >= 0f ? 1f : -1f;
                wing.localRotation = Quaternion.Euler(0f, 0f, side * wave * amplitudeDegrees);
            }
        }
    }
}
