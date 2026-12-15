using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Soft sunbeams slanting through the reeds: each shaft is a long additive card that turns about its own axis to
    /// face the camera, warms toward sunset, fades out at dusk, and fades when the camera gets close enough to see
    /// that it is flat.
    /// </summary>
    public class LightShafts : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] private MarshDayCycle cycle;
        [SerializeField] private Renderer[] shafts = new Renderer[0];
        [SerializeField] private Color dayColor = new Color(1f, 0.97f, 0.85f, 0.10f);
        [SerializeField] private Color sunsetColor = new Color(1f, 0.70f, 0.40f, 0.14f);
        [Tooltip("Camera distances over which a shaft fades in as you back away from it.")]
        [SerializeField] private Vector2 nearFade = new Vector2(3f, 9f);

        private MaterialPropertyBlock block;
        private Transform cameraTransform;

        public void Configure(MarshDayCycle dayCycle, Renderer[] shaftRenderers)
        {
            cycle = dayCycle;
            shafts = shaftRenderers;
        }

        private void Awake() => block = new MaterialPropertyBlock();

        private void LateUpdate()
        {
            if (cameraTransform == null)
            {
                Camera main = Camera.main;
                if (main == null) return;
                cameraTransform = main.transform;
            }

            float dusk = cycle != null ? cycle.Dusk : 0f;
            float beams = cycle != null ? cycle.SunBeams : 1f;
            Color tint = Color.Lerp(dayColor, sunsetColor, Mathf.Clamp01(dusk * 2f));
            Vector3 eye = cameraTransform.position;

            for (int i = 0; i < shafts.Length; i++)
            {
                Renderer shaft = shafts[i];
                if (shaft == null) continue;
                shaft.enabled = beams > 0.01f;
                if (!shaft.enabled) continue;

                Transform t = shaft.transform;
                Vector3 axis = t.up;
                Vector3 toEye = Vector3.ProjectOnPlane(eye - t.position, axis);
                if (toEye.sqrMagnitude > 0.0001f) t.rotation = Quaternion.LookRotation(-toEye, axis);

                // Distance from the shaft's long axis, not its middle: shafts are long and the camera flies along them.
                float near = Mathf.InverseLerp(nearFade.x, nearFade.y, toEye.magnitude);
                Color c = tint;
                c.a *= beams * near;
                shaft.GetPropertyBlock(block);
                block.SetColor(BaseColorId, c);
                shaft.SetPropertyBlock(block);
            }
        }
    }
}
