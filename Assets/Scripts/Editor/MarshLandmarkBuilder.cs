using UnityEngine;
using static DragonflyHunter.EditorTools.MarshSceneLayout;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// Four big, simple shapes to steer by and call out ("meet at the Dead Tree"): the Fallen Log in the open north,
    /// the Big Rock near the birth pond and the Dead Tree on the west side. The fourth, the Lily Pond, is water
    /// (<see cref="MarshWaterBuilder"/>) ringed by cattails (<see cref="MarshFoliageBuilder"/>). Each has solid
    /// colliders shaped to it.
    /// </summary>
    internal static class MarshLandmarkBuilder
    {
        public static void Build(Transform parent)
        {
            var root = new GameObject("Landmarks").transform;
            root.SetParent(parent, false);
            Material bark = SceneBuildUtils.MakeMaterial("LogBark", new Color(0.36f, 0.27f, 0.18f));
            Material deadwood = SceneBuildUtils.MakeMaterial("Deadwood", new Color(0.58f, 0.55f, 0.48f));
            Material moss = SceneBuildUtils.MakeMaterial("Moss", new Color(0.30f, 0.44f, 0.18f));
            Material rock = SceneBuildUtils.MakeMaterial("Rock", new Color(0.48f, 0.49f, 0.46f));
            foreach (Material m in new[] { bark, deadwood, moss, rock }) m.SetFloat("_Smoothness", 0.1f);

            var batches = new MeshBatchSet(1000f);
            BuildFallenLog(root, batches, bark, moss);
            BuildBigRock(root, batches, rock, moss);
            BuildDeadTree(root, batches, deadwood);
            batches.Emit(root, "Landmarks", castShadows: true);
        }

        private static void BuildFallenLog(Transform root, MeshBatchSet batches, Material bark, Material moss)
        {
            Transform log = Landmark(root, "Landmark_FallenLog", FallenLog);
            const float length = 15f;
            const float radius = 1.2f;
            Quaternion lying = Quaternion.Euler(0f, 32f, 0f) * Quaternion.Euler(0f, 0f, 90f);
            Vector3 centre = FallenLog + Vector3.up * (radius - 0.25f);
            Vector3 axis = lying * Vector3.up;
            Matrix4x4 m = Matrix4x4.TRS(centre - axis * length * 0.5f, lying, Vector3.one);
            batches.Get(bark, centre).AddPrism(m, 10, radius, radius * 0.85f, length, 0f, capBase: true);

            // Broken branch stubs and a few moss pads along the top.
            // Tilting about the log's own axis points a stub up and out to one side.
            AddBranch(batches, bark, centre + axis * 3f, Quaternion.LookRotation(axis) * Quaternion.Euler(0f, 0f, 35f), 2.5f, 0.35f, log);
            AddBranch(batches, bark, centre - axis * 4f, Quaternion.LookRotation(-axis) * Quaternion.Euler(0f, 0f, -50f), 1.8f, 0.3f, log);
            for (int i = 0; i < 4; i++)
            {
                Vector3 at = centre + axis * (-5f + i * 3.2f) + Vector3.up * (radius * 0.9f);
                Matrix4x4 pad = Matrix4x4.TRS(at, Quaternion.Euler(0f, i * 70f, 0f), new Vector3(1.6f - i * 0.15f, 0.25f, 1.1f));
                batches.Get(moss, at).AddMesh(PrimitiveMesh(PrimitiveType.Sphere), pad);
            }

            AddCapsule(log, centre, lying, radius, length);
        }

        private static void BuildBigRock(Transform root, MeshBatchSet batches, Material rock, Material moss)
        {
            Transform landmark = Landmark(root, "Landmark_BigRock", BigRock);
            Mesh lump = RockMesh();
            var parts = new[]
            {
                // Heights put each lump's flat underside (0.15 of its height below its centre) just into the ground.
                (new Vector3(0f, 0.95f, 0f), new Vector3(8f, 7f, 7f), 0f),
                (new Vector3(3.4f, 0.32f, 1.9f), new Vector3(3.6f, 2.6f, 3.2f), 40f),
                (new Vector3(-3.1f, 0.22f, -2.1f), new Vector3(3f, 2f, 2.6f), 75f),
            };
            foreach ((Vector3 offset, Vector3 size, float yaw) in parts)
            {
                Vector3 at = BigRock + offset;
                Matrix4x4 m = Matrix4x4.TRS(at, Quaternion.Euler(0f, yaw, 0f), size);
                batches.Get(rock, at).AddMesh(lump, m);

                var go = new GameObject("RockCollider");
                go.transform.SetParent(landmark, false);
                go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                go.transform.localScale = size;
                var collider = go.AddComponent<MeshCollider>();
                // Static, so no need for convex: the lump is over PhysX's 256-triangle convex limit and would only get a partial hull.
                collider.sharedMesh = lump;
            }
            Vector3 top = BigRock + new Vector3(-0.6f, 4.6f, 0.4f);
            batches.Get(moss, top).AddMesh(PrimitiveMesh(PrimitiveType.Sphere), Matrix4x4.TRS(top, Quaternion.Euler(0f, 20f, 0f), new Vector3(3.2f, 0.5f, 2.4f)));
        }

        private static void BuildDeadTree(Transform root, MeshBatchSet batches, Material wood)
        {
            Transform tree = Landmark(root, "Landmark_DeadTree", DeadTree);
            const float height = 15f;
            Quaternion lean = Quaternion.Euler(0f, 20f, 0f) * Quaternion.Euler(5f, 0f, 0f);
            Matrix4x4 trunk = Matrix4x4.TRS(DeadTree + Vector3.down * 0.3f, lean, Vector3.one);
            batches.Get(wood, DeadTree).AddPrism(trunk, 8, 0.85f, 0.25f, height, 0f);
            AddCapsule(tree, DeadTree + lean * (Vector3.up * height * 0.5f), lean, 0.6f, height);

            // Bare branches reaching up and out, a couple with a twig of their own.
            var rng = new System.Random(99);
            float[] heights = { 6.5f, 8.5f, 10.5f, 12f, 13.5f };
            for (int i = 0; i < heights.Length; i++)
            {
                Vector3 from = DeadTree + lean * (Vector3.up * heights[i]);
                Quaternion dir = Quaternion.Euler(0f, i * 137f + (float)rng.NextDouble() * 30f, 0f) * Quaternion.Euler(45f + (float)rng.NextDouble() * 20f, 0f, 0f);
                float length = 6.5f - i * 0.8f;
                AddBranch(batches, wood, from, dir, length, 0.32f - i * 0.03f, tree);
                if (i % 2 == 0)
                {
                    Vector3 mid = from + dir * (Vector3.up * length * 0.6f);
                    AddBranch(batches, wood, mid, dir * Quaternion.Euler(-35f, 50f, 0f), length * 0.45f, 0.12f, null);
                }
            }
        }

        private static void AddBranch(MeshBatchSet batches, Material mat, Vector3 from, Quaternion direction, float length, float radius, Transform colliderParent)
        {
            Matrix4x4 m = Matrix4x4.TRS(from, direction, Vector3.one);
            batches.Get(mat, from).AddPrism(m, 6, radius, radius * 0.35f, length, 0f);
            if (colliderParent != null) AddCapsule(colliderParent, from + direction * (Vector3.up * length * 0.5f), direction, radius, length);
        }

        private static void AddCapsule(Transform parent, Vector3 centre, Quaternion rotation, float radius, float height)
        {
            var go = new GameObject("Collider");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(centre, rotation);
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.direction = 1;
            capsule.radius = radius;
            capsule.height = Mathf.Max(height, radius * 2f);
        }

        private static Transform Landmark(Transform root, string name, Vector3 position)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = position;
            return go.transform;
        }

        /// <summary>A unit lump: a sphere pushed in and out by noise, smoothed, saved as an asset.</summary>
        private static Mesh RockMesh()
        {
            Mesh sphere = PrimitiveMesh(PrimitiveType.Sphere);
            Vector3[] v = sphere.vertices;
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 n = v[i].normalized;
                float bump = ProceduralAssets.Fbm(n.x * 1.7f + 3f, n.z * 1.7f + n.y * 1.3f, 17, 3);
                v[i] = n * 0.5f * Mathf.Lerp(0.82f, 1.12f, bump);
                if (v[i].y < -0.15f) v[i].y = -0.15f; // flat underside sits on the ground
            }
            var mesh = new Mesh { name = "RockLump", vertices = v, triangles = sphere.triangles, uv = sphere.uv };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return ProceduralAssets.SaveMesh(mesh, "RockLump");
        }

        /// <summary>The built-in mesh of a primitive, borrowed from a throwaway object.</summary>
        private static Mesh PrimitiveMesh(PrimitiveType type)
        {
            GameObject temp = GameObject.CreatePrimitive(type);
            Mesh mesh = temp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(temp);
            return mesh;
        }
    }
}
