using DragonflyHunter.Adult;
using UnityEngine;
using UnityEngine.Rendering;
using static DragonflyHunter.EditorTools.MarshSceneLayout;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// The marsh floor and its edge: one painted ground mesh (soft patches of green, wet mud round every pond, the
    /// meadow's lighter grass) that rises into banks all round, a plain far ground beyond that the fog swallows,
    /// invisible walls just inside the banks, and return volumes past them and under the floor.
    /// </summary>
    internal static class MarshTerrainBuilder
    {
        private const float GridStep = 2f;
        private const float FarReach = 600f;

        public static void Build(Transform parent)
        {
            var root = new GameObject("Terrain").transform;
            root.SetParent(parent, false);
            BuildGround(root);
            BuildFarGround(root);
            BuildWalls(root);
            BuildReturnVolumes(root);
        }

        private static void BuildGround(Transform parent)
        {
            float extentX = FlatHalfWidth + BankDepth;
            float extentZ = FlatHalfLength + BankDepth;
            int columns = Mathf.CeilToInt(extentX * 2f / GridStep) + 1;
            int rows = Mathf.CeilToInt(extentZ * 2f / GridStep) + 1;

            var vertices = new Vector3[columns * rows];
            var uv = new Vector2[vertices.Length];
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < columns; c++)
                {
                    float x = Mathf.Lerp(-extentX, extentX, c / (float)(columns - 1));
                    float z = Mathf.Lerp(-extentZ, extentZ, r / (float)(rows - 1));
                    int i = r * columns + c;
                    vertices[i] = new Vector3(x, GroundHeight(x, z), z);
                    uv[i] = new Vector2(c / (float)(columns - 1), r / (float)(rows - 1));
                }
            }
            var triangles = new int[(columns - 1) * (rows - 1) * 6];
            int t = 0;
            for (int r = 0; r < rows - 1; r++)
            {
                for (int c = 0; c < columns - 1; c++)
                {
                    int i = r * columns + c;
                    // Clockwise seen from above.
                    triangles[t++] = i; triangles[t++] = i + columns; triangles[t++] = i + 1;
                    triangles[t++] = i + 1; triangles[t++] = i + columns; triangles[t++] = i + columns + 1;
                }
            }
            var mesh = new Mesh { name = "MarshGround", indexFormat = IndexFormat.UInt32 };
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            ProceduralAssets.SaveMesh(mesh, "MarshGround");

            Texture2D paint = PaintGround(extentX, extentZ);
            Texture2D grain = ProceduralAssets.SaveTexture("GroundGrain", 256, 256,
                (u, v) => Grey(0.5f + (ProceduralAssets.Fbm(u * 16f, v * 16f, 5) - 0.5f) * 0.22f),
                ProceduralAssets.TextureKind.Linear, repeat: true);
            Material mat = SceneBuildUtils.MakeMaterial("MarshGround", Color.white);
            mat.SetTexture("_BaseMap", paint);
            mat.SetTexture("_DetailAlbedoMap", grain);
            mat.SetTextureScale("_DetailAlbedoMap", new Vector2(70f, 140f));
            mat.EnableKeyword("_DETAIL_MULX2");
            mat.SetFloat("_Smoothness", 0.12f);

            var ground = new GameObject("MarshGround");
            ground.transform.SetParent(parent, false);
            ground.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = ground.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            // The nymph pond lies under the ground: it must not sit in the ground's shadow.
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            ground.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        private static Texture2D PaintGround(float extentX, float extentZ)
        {
            Color grassA = new Color(0.34f, 0.43f, 0.21f);
            Color grassB = new Color(0.42f, 0.49f, 0.25f);
            Color moss = new Color(0.25f, 0.36f, 0.17f);
            Color dry = new Color(0.52f, 0.50f, 0.32f);
            Color meadow = new Color(0.52f, 0.66f, 0.30f);
            Color wetMud = new Color(0.22f, 0.19f, 0.13f);
            Color damp = new Color(0.30f, 0.32f, 0.18f);
            Color bank = new Color(0.44f, 0.42f, 0.27f);

            return ProceduralAssets.SaveTexture("MarshGroundPaint", 512, 1024, (u, v) =>
            {
                float x = Mathf.Lerp(-extentX, extentX, u);
                float z = Mathf.Lerp(-extentZ, extentZ, v);
                Color c = Color.Lerp(grassA, grassB, ProceduralAssets.Fbm(x * 0.035f, z * 0.035f, 1));
                c = Color.Lerp(c, moss, SoftAbove(ProceduralAssets.Fbm(x * 0.05f, z * 0.05f, 2), 0.56f, 0.12f) * 0.8f);
                c = Color.Lerp(c, dry, SoftAbove(ProceduralAssets.Fbm(x * 0.045f + 40f, z * 0.045f, 3), 0.62f, 0.1f) * 0.6f);

                float meadowEdge = Mathf.Max(Mathf.Abs(x - MeadowCentre.x) - MeadowHalfSize.x, Mathf.Abs(z - MeadowCentre.z) - MeadowHalfSize.y);
                c = Color.Lerp(c, meadow, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-2f, 3f, meadowEdge)));

                c = Color.Lerp(c, bank, Mathf.SmoothStep(0f, 1f, DistancePastFloor(x, z) / 12f));

                // Wet ground round the water: dark mud at the edge (seen through the water's soft rim), damp beyond.
                float shore = DistanceToWater(x, z);
                float wobble = (ProceduralAssets.ValueNoise(x * 0.4f, z * 0.4f, 9) - 0.5f) * 1.2f;
                c = Color.Lerp(c, damp, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 5f, shore + wobble)));
                c = Color.Lerp(c, wetMud, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-1.5f, 1.8f, shore + wobble)));
                c.a = 1f;
                return c;
            });
        }

        private static float SoftAbove(float value, float threshold, float softness) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(threshold - softness, threshold + softness, value));

        private static Color Grey(float g) => new Color(g, g, g, 1f);

        /// <summary>Four plain slabs at bank-top height out to the far clip, so there is never a void past the banks.</summary>
        private static void BuildFarGround(Transform parent)
        {
            Material mat = SceneBuildUtils.MakeMaterial("MarshFarGround", new Color(0.40f, 0.41f, 0.26f));
            mat.SetFloat("_Smoothness", 0.05f);
            float innerX = FlatHalfWidth + BankDepth - GridStep;
            float innerZ = FlatHalfLength + BankDepth - GridStep;
            // Just under the lowest bank top, so the slabs never poke up through the banks.
            float y = BankHeight * 0.8f;
            var root = new GameObject("FarGround").transform;
            root.SetParent(parent, false);
            // North and south slabs span the full width; east and west fill between them.
            FarSlab(root, mat, new Vector3(0f, y, (innerZ + FarReach) * 0.5f), new Vector2(FarReach * 2f, FarReach - innerZ));
            FarSlab(root, mat, new Vector3(0f, y, -(innerZ + FarReach) * 0.5f), new Vector2(FarReach * 2f, FarReach - innerZ));
            FarSlab(root, mat, new Vector3((innerX + FarReach) * 0.5f, y, 0f), new Vector2(FarReach - innerX, innerZ * 2f));
            FarSlab(root, mat, new Vector3(-(innerX + FarReach) * 0.5f, y, 0f), new Vector2(FarReach - innerX, innerZ * 2f));
        }

        private static void FarSlab(Transform parent, Material mat, Vector3 centre, Vector2 size)
        {
            GameObject slab = SceneBuildUtils.Visual(PrimitiveType.Quad, parent, mat, "FarGround");
            slab.transform.position = centre;
            slab.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            slab.transform.localScale = new Vector3(size.x, size.y, 1f);
            var renderer = slab.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        /// <summary>Solid, invisible walls just past the flight limits: the physical edge of the marsh.</summary>
        private static void BuildWalls(Transform parent)
        {
            var root = new GameObject("InvisibleWalls").transform;
            root.SetParent(parent, false);
            const float height = 60f;
            const float thick = 2f;
            float x = HalfWidth + 0.5f + thick * 0.5f;
            float z = HalfLength + 0.5f + thick * 0.5f;
            Wall(root, new Vector3(x, height * 0.5f, 0f), new Vector3(thick, height, z * 2f + thick));
            Wall(root, new Vector3(-x, height * 0.5f, 0f), new Vector3(thick, height, z * 2f + thick));
            Wall(root, new Vector3(0f, height * 0.5f, z), new Vector3(x * 2f + thick, height, thick));
            Wall(root, new Vector3(0f, height * 0.5f, -z), new Vector3(x * 2f + thick, height, thick));
        }

        private static void Wall(Transform parent, Vector3 centre, Vector3 size)
        {
            var wall = new GameObject("Wall");
            wall.transform.SetParent(parent, false);
            wall.transform.position = centre;
            wall.AddComponent<BoxCollider>().size = size;
        }

        /// <summary>
        /// Return volumes: thick slabs past each wall and one under the floor (above the sunken nymph pond, which no
        /// flyer ever reaches by flying). A flyer inside one is put back in the marsh.
        /// </summary>
        private static void BuildReturnVolumes(Transform parent)
        {
            var root = new GameObject("ReturnVolumes").transform;
            root.SetParent(parent, false);
            const float thick = 40f;
            float x = HalfWidth + 2.5f + thick * 0.5f;
            float z = HalfLength + 2.5f + thick * 0.5f;
            float spanX = (HalfWidth + 2.5f + thick) * 2f;
            float spanZ = (HalfLength + 2.5f + thick) * 2f;
            ReturnVolume(root, new Vector3(x, 25f, 0f), new Vector3(thick, 80f, spanZ));
            ReturnVolume(root, new Vector3(-x, 25f, 0f), new Vector3(thick, 80f, spanZ));
            ReturnVolume(root, new Vector3(0f, 25f, z), new Vector3(spanX, 80f, thick));
            ReturnVolume(root, new Vector3(0f, 25f, -z), new Vector3(spanX, 80f, thick));
            ReturnVolume(root, new Vector3(0f, -7f, 0f), new Vector3(spanX, 10f, spanZ));
        }

        private static void ReturnVolume(Transform parent, Vector3 centre, Vector3 size)
        {
            var go = new GameObject("ReturnVolume");
            go.transform.SetParent(parent, false);
            go.transform.position = centre;
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;
            go.AddComponent<MarshBoundsVolume>().Configure(Vector3.zero, new Vector2(HalfWidth - 4f, HalfLength - 4f), new Vector2(3f, 20f));
        }
    }
}
