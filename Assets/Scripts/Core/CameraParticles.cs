using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Drifting pollen by day and faint glowing spores at dusk, always around the camera: the emitter rides with the
    /// main camera while its particles stay in the world, so they drift past as the camera moves.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public class CameraParticles : MonoBehaviour
    {
        [SerializeField] private MarshDayCycle cycle;
        [SerializeField] private Color dayColor = new Color(1f, 0.95f, 0.75f, 0.55f);
        [SerializeField] private Color duskColor = new Color(0.55f, 1f, 0.85f, 0.7f);

        private ParticleSystem system;
        private Transform cameraTransform;
        private float lastDusk = -1f;

        public void Configure(MarshDayCycle dayCycle) => cycle = dayCycle;

        private void Awake() => system = GetComponent<ParticleSystem>();

        private void LateUpdate()
        {
            if (cameraTransform == null)
            {
                Camera mainCamera = Camera.main;
                if (mainCamera == null) return;
                cameraTransform = mainCamera.transform;
            }
            transform.position = cameraTransform.position;

            float dusk = cycle != null ? cycle.Dusk : 0f;
            if (Mathf.Abs(dusk - lastDusk) < 0.01f) return;
            lastDusk = dusk;
            ParticleSystem.MainModule main = system.main;
            main.startColor = Color.Lerp(dayColor, duskColor, dusk);
        }
    }
}
