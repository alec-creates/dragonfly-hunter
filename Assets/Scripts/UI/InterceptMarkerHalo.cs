using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// A thin dark rim around the intercept marker, so its colour reads against bright water at noon as well as at dusk.
    /// It is the marker's own sphere, a little larger and drawn inside out, so only the edge past the marker shows and
    /// reeds still cover both. The rim keeps one thickness in every state: the marker's size is part of what it says.
    /// <see cref="FlightHUD"/> adds it and binds the flown dragonfly.
    /// </summary>
    public sealed class InterceptMarkerHalo : MonoBehaviour
    {
        private const string ShellName = "MarkerHalo";
        /// <summary>Rim thickness as a share of the marker's plain size: about 3 pixels at 1080p.</summary>
        private const float RimShare = 0.14f;

        private static readonly Color Rim = new Color(0.02f, 0.04f, 0.05f, 1f);
        // The scenes' and the network prefab's marker, then the one InterceptAssist makes for a body without any.
        private static readonly string[] MarkerNames = { "LeadMarker", "LeadPip" };
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int CullId = Shader.PropertyToID("_Cull");

        private InterceptAssist assist;
        private Transform marker;
        private Transform shell;
        private Material material;

        public void Bind(InterceptAssist source) => assist = source;

        private void OnDestroy()
        {
            if (shell != null) Destroy(shell.gameObject);
            if (material != null) Destroy(material);
        }

        // After InterceptAssist has placed and sized the marker for this frame.
        private void LateUpdate()
        {
            if (assist == null || !assist.IsFocused || assist.CurrentTarget == null) return;
            if (marker == null || !marker.gameObject.activeInHierarchy) FindMarker();
            if (marker == null || shell == null) return;

            float diameter = marker.localScale.x;
            if (diameter <= 0f) return;
            float distance = Vector3.Distance(marker.position, assist.transform.position);
            float rim = Mathf.Max(InterceptLock.MinMarkerSize, distance * InterceptLock.SizePerMetre) * RimShare;
            shell.localScale = Vector3.one * (1f + 2f * rim / diameter);
        }

        // Only the local player's marker is ever active, and the assist keeps its reference to itself.
        private void FindMarker()
        {
            for (int i = 0; i < MarkerNames.Length; i++)
            {
                GameObject found = GameObject.Find(MarkerNames[i]);
                if (found == null) continue;
                if (found.transform != marker) Wrap(found.transform);
                return;
            }
        }

        private void Wrap(Transform target)
        {
            if (!target.TryGetComponent(out MeshFilter mesh)) return;
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null) return;
                material = new Material(shader) { name = ShellName, hideFlags = HideFlags.DontSave };
                material.SetColor(BaseColorId, Rim);
                material.SetFloat(CullId, (float)CullMode.Front);
            }
            if (shell != null) Destroy(shell.gameObject);
            var body = new GameObject(ShellName) { layer = target.gameObject.layer };
            body.AddComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
            MeshRenderer look = body.AddComponent<MeshRenderer>();
            look.sharedMaterial = material;
            look.shadowCastingMode = ShadowCastingMode.Off;
            look.receiveShadows = false;
            shell = body.transform;
            shell.SetParent(target, false);
            marker = target;
        }
    }
}
