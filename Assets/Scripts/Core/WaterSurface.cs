using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Keeps the marsh's water moving: slowly slides the ripple detail map across every water surface, so light
    /// glints drift over the ponds. Works on runtime copies of the water materials, never the assets.
    /// </summary>
    public class WaterSurface : MonoBehaviour
    {
        private static readonly int DetailMapId = Shader.PropertyToID("_DetailAlbedoMap");

        [SerializeField] private Renderer[] surfaces = new Renderer[0];
        [Tooltip("How fast the ripples slide, in texture tiles per second.")]
        [SerializeField] private Vector2 rippleDrift = new Vector2(0.012f, 0.007f);

        private readonly List<Material> instances = new List<Material>();

        public void Configure(Renderer[] waterRenderers) => surfaces = waterRenderers;

        private void Awake()
        {
            var copies = new Dictionary<Material, Material>();
            for (int i = 0; i < surfaces.Length; i++)
            {
                Renderer surface = surfaces[i];
                if (surface == null || surface.sharedMaterial == null) continue;
                if (!copies.TryGetValue(surface.sharedMaterial, out Material copy))
                {
                    copy = new Material(surface.sharedMaterial);
                    copies.Add(surface.sharedMaterial, copy);
                    instances.Add(copy);
                }
                surface.sharedMaterial = copy;
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < instances.Count; i++) Destroy(instances[i]);
        }

        private void Update()
        {
            Vector2 offset = rippleDrift * Time.time;
            offset.x = Mathf.Repeat(offset.x, 1f);
            offset.y = Mathf.Repeat(offset.y, 1f);
            for (int i = 0; i < instances.Count; i++) instances[i].SetTextureOffset(DetailMapId, offset);
        }
    }
}
