using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// <see cref="MeshBatch"/>es sorted by material and by a coarse grid cell, so each cell's pieces become one mesh
    /// that the camera can cull on its own.
    /// </summary>
    internal sealed class MeshBatchSet
    {
        private readonly float cellSize;
        private readonly Dictionary<(Material, int, int), MeshBatch> batches = new Dictionary<(Material, int, int), MeshBatch>();

        public MeshBatchSet(float cellSize) => this.cellSize = cellSize;

        public MeshBatch Get(Material material, Vector3 position)
        {
            var key = (material, Mathf.FloorToInt(position.x / cellSize), Mathf.FloorToInt(position.z / cellSize));
            if (!batches.TryGetValue(key, out MeshBatch batch))
            {
                batch = new MeshBatch();
                batches.Add(key, batch);
            }
            return batch;
        }

        /// <summary>Saves every batch as a mesh asset and puts a renderer for each under <paramref name="parent"/>.</summary>
        public List<MeshRenderer> Emit(Transform parent, string name, bool castShadows)
        {
            var renderers = new List<MeshRenderer>();
            foreach (KeyValuePair<(Material, int, int), MeshBatch> pair in batches)
            {
                if (pair.Value.VertexCount == 0) continue;
                (Material material, int x, int z) = pair.Key;
                string meshName = $"{name}_{material.name}_{x}_{z}".Replace("-", "m");
                Mesh mesh = ProceduralAssets.SaveMesh(pair.Value.Build(meshName), meshName);

                var go = new GameObject(meshName);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                renderers.Add(renderer);
            }
            return renderers;
        }
    }
}
