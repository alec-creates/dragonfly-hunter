using System;
using System.Collections.Generic;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// Palette icons for the creature editor: one small <see cref="Texture2D"/> per placeable <see cref="PartCatalog"/>
    /// part, rendered once from the part's real <see cref="CreaturePartVisual"/> geometry by a temporary offscreen camera
    /// into a temporary <see cref="RenderTexture"/>, three-quarter view on a flat tile colour. The camera, the
    /// RenderTexture and every temporary part are destroyed straight after capture; the thumbnails live until
    /// <see cref="Dispose"/>.
    /// </summary>
    public sealed class CreaturePartThumbnails : IDisposable
    {
        public const int DefaultSize = 128;
        // Far from the studio so nothing else is in frame; the camera's clip range covers only the part.
        private static readonly Vector3 Stage = new Vector3(0f, -4000f, 0f);

        private readonly Dictionary<string, Texture2D> thumbnails = new Dictionary<string, Texture2D>();

        public int Count => thumbnails.Count;

        /// <summary>The icon for <paramref name="partId"/>, or null when it has none.</summary>
        public Texture2D Get(string partId) => partId != null && thumbnails.TryGetValue(partId, out Texture2D t) ? t : null;

        /// <summary>Renders an icon for every placeable part (Coloration patterns are painted, not placed).</summary>
        public static CreaturePartThumbnails Render(Material partMaterial, Color background, int size = DefaultSize)
        {
            var result = new CreaturePartThumbnails();
            if (partMaterial == null) return result;
            size = Mathf.Clamp(size, 32, 512);

            var rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32) { name = "PartThumbnail (temp)", antiAliasing = 4 };
            var camGo = new GameObject("PartThumbnailCamera (temp)");
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = background;
            cam.fieldOfView = 30f;
            cam.targetTexture = rt;
            var lightGo = new GameObject("PartThumbnailLight (temp)");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 20f;
            light.intensity = 1.2f;
            light.shadows = LightShadows.None;

            RenderTexture previous = RenderTexture.active;
            try
            {
                foreach (CatalogPart part in PartCatalog.All)
                {
                    if (!CreatureEditorState.IsPlaceable(part.Id)) continue;
                    Texture2D icon = Capture(part, partMaterial, cam, light, rt, size);
                    if (icon != null) result.thumbnails[part.Id] = icon;
                }
            }
            finally
            {
                RenderTexture.active = previous;
                cam.targetTexture = null;
                UnityEngine.Object.Destroy(camGo);
                UnityEngine.Object.Destroy(lightGo);
                rt.Release();
                UnityEngine.Object.Destroy(rt);
            }
            return result;
        }

        private static Texture2D Capture(CatalogPart part, Material material, Camera cam, Light light, RenderTexture rt, int size)
        {
            var placement = new PartPlacement(part.Id, 0.5f, 90f, 0f, Vector3.zero, 1f, false, -1);
            var holder = new GameObject("PartThumbnailStage (temp)").transform;
            holder.position = Stage;
            CreaturePartVisual visual = CreaturePartVisual.Create(holder, placement, material, 1f);
            try
            {
                Renderer[] renderers = visual.GetComponentsInChildren<Renderer>();
                if (renderers.Length == 0) return null;
                Bounds bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
                float radius = Mathf.Max(0.01f, bounds.extents.magnitude);

                // Three-quarter view: a little from the side and above, looking toward the part's head end.
                Vector3 view = Quaternion.Euler(24f, -38f, 0f) * Vector3.forward;
                float distance = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.85f;
                cam.transform.position = bounds.center - view * distance;
                cam.transform.rotation = Quaternion.LookRotation(view, Vector3.up);
                cam.nearClipPlane = Mathf.Max(0.001f, distance - radius * 2f);
                cam.farClipPlane = distance + radius * 2f;
                light.transform.position = cam.transform.position + cam.transform.up * radius * 1.5f;
                light.range = distance * 4f;

                cam.Render();
                RenderTexture.active = rt;
                var icon = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = part.Id + " thumbnail", wrapMode = TextureWrapMode.Clamp };
                icon.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                icon.Apply(false, true);
                return icon;
            }
            finally
            {
                // Hidden at once so the next capture never sees it; destroyed at the end of the frame.
                holder.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(holder.gameObject);
            }
        }

        public void Dispose()
        {
            foreach (Texture2D t in thumbnails.Values)
                if (t != null) UnityEngine.Object.Destroy(t);
            thumbnails.Clear();
        }
    }
}
