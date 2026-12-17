using System.Collections.Generic;
using DragonflyHunter.Core;
using DragonflyHunter.Nymph;
using UnityEngine;
using UnityEngine.Rendering;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Style B under water: dresses the scene's nymph pond (a flat floor, square edges, cylinder reeds and bright nursery
    /// discs from the scene builder) at run time, so the scene file is untouched. A dark faceted floor with stones, folded
    /// underwater reeds in place of the cylinders, mossy nursery patches, lily pads overhead seen from below with their
    /// stems, and light coming down from the surface. Looks only: every collider, trigger and nursery stays as built.
    /// </summary>
    public sealed class NymphPondStyle : MonoBehaviour
    {
        // Matches the scene builder's pond: walls 24 m out, floor three times wider.
        private const float PondHalf = 24f;
        private const float FloorHalf = 40f;
        private const float SurfaceHeight = 4.2f;
        private const int Stones = 90;
        private const int Pads = 46;
        private const int Shafts = 7;
        private const float NurseryClear = 3.6f;
        private static readonly Vector2 ShaftNearFade = new Vector2(1.5f, 6f);
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private readonly List<Object> owned = new List<Object>();
        private readonly List<Renderer> shafts = new List<Renderer>();
        private MarshDayCycle cycle;
        private MarshPalette palette;
        private MaterialPropertyBlock block;

        /// <summary>Dresses the pond under <paramref name="pondRoot"/> once; a second call does nothing.</summary>
        public static NymphPondStyle Apply(Transform pondRoot, MarshDayCycle dayCycle, MarshPalette palette, MarshLook look)
        {
            if (pondRoot == null) return null;
            if (pondRoot.TryGetComponent(out NymphPondStyle done)) return done;
            NymphPondStyle style = pondRoot.gameObject.AddComponent<NymphPondStyle>();
            style.cycle = dayCycle;
            style.palette = palette != null ? palette : MarshPalette.Load();
            style.Build(look);
            return style;
        }

        private void Build(MarshLook look)
        {
            block = new MaterialPropertyBlock();
            Transform root = transform;
            int seed = 0x4E59;
            var holder = new GameObject("StyleB").transform;
            holder.SetParent(root, false);

            Material floor = Lit(palette.underwaterFloor, 0.05f);
            Transform oldFloor = root.Find("PondFloor");
            if (oldFloor != null && oldFloor.TryGetComponent(out Renderer floorRenderer)) floorRenderer.enabled = false;
            Part(holder, "Floor", UnderwaterMeshes.Floor(FloorHalf, 2f, seed), floor, false);

            // Stones keep off the nurseries, so a new life never starts behind one.
            var clear = new List<Vector3>();
            foreach (NymphNursery nursery in root.GetComponentsInChildren<NymphNursery>(true))
            {
                Vector3 local = root.InverseTransformPoint(nursery.transform.position);
                clear.Add(new Vector3(local.x, NurseryClear, local.z));
                foreach (Renderer patch in nursery.GetComponentsInChildren<Renderer>(true))
                {
                    patch.sharedMaterial = Lit(palette.underwaterNursery, 0.05f);
                    patch.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
            Part(holder, "Stones", UnderwaterMeshes.Stones(PondHalf - 1f, Stones, 0.2f, 0.75f, clear, seed + 1), Lit(palette.underwaterRock, 0.1f), true);

            Transform edges = root.Find("PondEdges");
            if (edges != null)
                foreach (Renderer edge in edges.GetComponentsInChildren<Renderer>(true)) edge.sharedMaterial = Lit(palette.underwaterFloor * 0.85f, 0.05f);

            BuildReeds(root, holder, look);

            Material pad = Lit(palette.underwaterPad, 0.2f);
            Part(holder, "Pads", UnderwaterMeshes.Pads(PondHalf, SurfaceHeight, Pads, false, seed + 2), pad, false);
            Part(holder, "PadStems", UnderwaterMeshes.Pads(PondHalf, SurfaceHeight, Pads, true, seed + 2), Lit(palette.underwaterReeds * 0.6f, 0.05f), false);

            BuildShafts(holder, seed + 3);
        }

        // The builder's cylinder reeds become clumps of folded blades with the palette's underwater colour.
        private void BuildReeds(Transform root, Transform holder, MarshLook look)
        {
            Transform beds = root.Find("ReedBeds");
            if (beds == null) return;
            var batch = new MarshMeshes.ReedBatch();
            int n = 0;
            foreach (Transform bed in beds)
            {
                foreach (Transform stalk in bed)
                {
                    if (!stalk.TryGetComponent(out Renderer r)) continue;
                    r.enabled = false;
                    Vector3 foot = root.InverseTransformPoint(stalk.position - Vector3.up * stalk.lossyScale.y);
                    float height = stalk.lossyScale.y * 2f;
                    for (int k = 0; k < 3; k++, n++)
                    {
                        float a = LowPolyMesh.Hash(91, n, 1) * 360f;
                        var off = new Vector3(LowPolyMesh.Hash(91, n, 2) - 0.5f, 0f, LowPolyMesh.Hash(91, n, 3) - 0.5f) * 0.5f;
                        batch.AddFoldedBlade(foot + off, height * Mathf.Lerp(0.7f, 1.25f, LowPolyMesh.Hash(91, n, 4)), 0.12f, a,
                            Mathf.Lerp(0.1f, 0.5f, LowPolyMesh.Hash(91, n, 5)), LowPolyMesh.Hash(91, n, 6));
                    }
                }
            }
            if (batch.BladeCount == 0) return;
            Material source = look != null && look.Reeds != null && look.Reeds.Length > 0 ? look.Reeds[0] : null;
            Material material = Own(source != null ? new Material(source) : new Material(Shader.Find("Universal Render Pipeline/Lit")));
            material.name = "UnderwaterReeds (style B)";
            if (material.HasProperty("_TipColor"))
            {
                material.SetColor("_BaseColor", palette.underwaterReeds * 0.3f);
                material.SetColor("_TipColor", palette.underwaterReeds);
                material.SetFloat("_Facet", 1f);
                material.SetFloat("_BaseShade", 0.3f);
                material.SetFloat("_Cull", (float)CullMode.Off);
            }
            else material.SetColor("_BaseColor", palette.underwaterReeds);
            Part(holder, "Reeds", batch.ToMesh("UnderwaterReeds"), material, true);
        }

        // Faceted additive cones slanting down from the surface; they fade as the camera comes into them and at night.
        private void BuildShafts(Transform holder, int seed)
        {
            Material cone = Resources.Load<Material>(LightShafts.ConeMaterialPath);
            if (cone == null || cone.shader == null || !cone.shader.isSupported) return;
            Mesh mesh = Own(LowPolyMesh.ShaftCone(6, 0.3f));
            List<Vector3> feet = UnderwaterMeshes.ShaftFeet(PondHalf - 4f, Shafts, seed);
            Quaternion slant = Quaternion.Euler(14f, 25f, 0f);
            for (int i = 0; i < feet.Count; i++)
            {
                var go = new GameObject("LightShaft");
                go.transform.SetParent(holder, false);
                float width = Mathf.Lerp(1.6f, 3.2f, LowPolyMesh.Hash(seed, i, 5));
                go.transform.localRotation = slant;
                go.transform.localPosition = feet[i] + slant * (Vector3.up * SurfaceHeight * 0.5f);
                go.transform.localScale = new Vector3(width, SurfaceHeight * 1.05f, width);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = cone;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                shafts.Add(r);
            }
        }

        private void LateUpdate()
        {
            if (shafts.Count == 0) return;
            Camera cam = Camera.main;
            if (cam == null) return;
            // Only worth drawing with the camera in the pond.
            bool under = UnderwaterView.IsUnder(cam.transform.position.y);
            float day = 1f - (cycle != null ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 0.95f, cycle.Dusk)) * 0.75f : 0f);
            Vector3 eye = cam.transform.position;
            for (int i = 0; i < shafts.Count; i++)
            {
                Renderer r = shafts[i];
                if (r == null) continue;
                Vector3 axis = r.transform.up;
                Vector3 toEye = Vector3.ProjectOnPlane(eye - r.transform.position, axis);
                Color c = palette.underwaterShaft;
                c.a *= day * Mathf.InverseLerp(ShaftNearFade.x, ShaftNearFade.y, toEye.magnitude);
                r.enabled = under && c.a > 0.002f;
                if (!r.enabled) continue;
                r.GetPropertyBlock(block);
                block.SetColor(BaseColorId, c);
                r.SetPropertyBlock(block);
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < owned.Count; i++)
                if (owned[i] != null) Destroy(owned[i]);
            owned.Clear();
        }

        private void Part(Transform parent, string name, Mesh mesh, Material material, bool shadows)
        {
            Own(mesh);
            GameObject go = MarshSpawner.MeshObject(name, parent, mesh, material);
            go.GetComponent<MeshRenderer>().shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }

        private Material Lit(Color color, float smoothness)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = Own(new Material(shader) { name = "NymphPond (style B)" });
            m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            return m;
        }

        private T Own<T>(T thing) where T : Object
        {
            owned.Add(thing);
            return thing;
        }
    }
}
