using System.Collections.Generic;
using DragonflyHunter.Core;
using UnityEngine;
using UnityEngine.Rendering;
using static DragonflyHunter.EditorTools.MarshSceneLayout;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// The marsh's open water: see-through discs whose rims fade into the painted mud, with a ripple normal map that
    /// <see cref="WaterSurface"/> slides along so light glints drift. Each pond gets lily pads, and most get a few
    /// <see cref="WaterStriders"/>. Every disc sits at its own height so overlaps can never flicker.
    /// </summary>
    internal static class MarshWaterBuilder
    {
        private const float WaterHeight = 0.03f;

        public sealed class Result
        {
            public readonly List<Renderer> Surfaces = new List<Renderer>();
        }

        public static Result Build(Transform parent)
        {
            var result = new Result();
            Mesh disc = ProceduralAssets.SaveMesh(BuildDiscMesh(48), "WaterDisc");
            Texture2D rim = ProceduralAssets.SaveTexture("WaterRim", 128, 128, (u, v) =>
            {
                float d = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
                float a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.72f, 1f, d));
                return new Color(1f, 1f, 1f, a);
            }, alpha: true);
            Texture2D ripples = ProceduralAssets.SaveTexture("WaterRipples", 256, 256, (u, v) =>
            {
                // Whole-number wave counts across the tile keep it seamless.
                float h = 0.5f
                    + 0.18f * Mathf.Sin((u * 5f + v * 3f) * Mathf.PI * 2f)
                    + 0.14f * Mathf.Sin((u * -4f + v * 7f) * Mathf.PI * 2f + 1.1f)
                    + 0.10f * Mathf.Sin((u * 9f - v * 2f) * Mathf.PI * 2f + 2.3f)
                    + 0.08f * Mathf.Sin((u * 3f + v * 11f) * Mathf.PI * 2f + 0.4f);
                return new Color(h, h, h, 1f);
            }, ProceduralAssets.TextureKind.NormalFromHeight, repeat: true);

            Material pondMat = WaterMaterial("MarshWater", new Color(0.20f, 0.38f, 0.40f, 0.86f), rim, ripples);
            Material goalMat = WaterMaterial("MarshGoalWater", new Color(0.16f, 0.50f, 0.56f, 0.86f), rim, ripples);

            var root = new GameObject("Water").transform;
            root.SetParent(parent, false);
            Vector3[] water = AllWater();
            for (int i = 0; i < water.Length; i++)
            {
                bool goal = i == 1;
                // A hair higher per disc, so no two surfaces ever share a height.
                float y = WaterHeight + i * 0.002f;
                string name = i == 0 ? "BirthPond" : goal ? "BetterPondSurface" : "Puddle";
                Renderer r = MakeDisc(root, disc, goal ? goalMat : pondMat, name,
                    new Vector3(water[i].x, y, water[i].y), water[i].z);
                result.Surfaces.Add(r);
            }
            return result;
        }

        /// <summary>Lily pads on every pond except the birth pond, with a dense cluster on the Lily Pond landmark.</summary>
        public static void AddLilyPads(MeshBatchSet batches, Material padA, Material padB, Material flower, Material flowerHeart)
        {
            var rng = new System.Random(808);
            float Range(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            Vector3[] water = AllWater();
            for (int w = 1; w < water.Length; w++)
            {
                Vector3 pond = water[w];
                bool lilyPond = pond == LilyPond;
                float radius = pond.z * 0.5f;
                int pads = lilyPond ? 22 : w == 1 ? 9 : Mathf.Clamp(Mathf.RoundToInt(radius * 0.7f), 2, 5);
                var placed = new List<Vector3>();
                for (int attempt = 0; attempt < pads * 12 && placed.Count < pads; attempt++)
                {
                    float size = lilyPond && placed.Count < 4 ? Range(1.6f, 2.3f) : Range(0.5f, 1.3f);
                    float reach = (radius - size - 0.4f) * Mathf.Sqrt((float)rng.NextDouble());
                    float angle = Range(0f, Mathf.PI * 2f);
                    var p = new Vector3(pond.x + Mathf.Cos(angle) * reach, 0f, pond.y + Mathf.Sin(angle) * reach);
                    if (!Fits(placed, p, size)) continue;
                    placed.Add(new Vector3(p.x, size, p.z));
                    // Each pad at its own height so overlapping pads never flicker.
                    float y = 0.07f + placed.Count * 0.0015f + w * 0.0004f;
                    Matrix4x4 m = Matrix4x4.TRS(new Vector3(p.x, y, p.z), Quaternion.Euler(0f, Range(0f, 360f), 0f), Vector3.one);
                    batches.Get(rng.NextDouble() < 0.5 ? padA : padB, p).AddDisc(m, size, 20, Range(20f, 40f), 0f);
                }

                int flowers = lilyPond ? 6 : w == 1 ? 2 : 0;
                for (int f = 0; f < flowers && f < placed.Count; f++)
                {
                    Vector3 pad = placed[f];
                    Vector3 c = new Vector3(pad.x + Range(-0.3f, 0.3f), 0.12f, pad.z + Range(-0.3f, 0.3f));
                    AddFlower(batches, flower, flowerHeart, c, Range(0f, 360f), Range(0.8f, 1.2f));
                }
            }
        }

        /// <summary>Water striders and their ripple rings on the bigger puddles and the better pond.</summary>
        public static void AddStriders(Transform parent, Material striderMat)
        {
            Material ripple = MarshFx.ParticleMaterial("RippleRing", MarshFx.Ring, new Color(0.85f, 0.95f, 1f, 0.35f), additive: false);
            var root = new GameObject("WaterStriders").transform;
            root.SetParent(parent, false);
            var rng = new System.Random(404);
            Vector3[] water = AllWater();
            for (int w = 1; w < water.Length; w++)
            {
                float radius = water[w].z * 0.5f;
                if (radius < 5.5f) continue;
                var pond = new GameObject("Striders");
                pond.transform.SetParent(root, false);
                pond.transform.position = new Vector3(water[w].x, 0f, water[w].y);

                ParticleSystem rings = MarshFx.NewParticles("Ripples", pond.transform, ripple, 24);
                ParticleSystem.MainModule main = rings.main;
                main.startLifetime = 1.4f;
                main.startSize = 0.25f;
                ParticleSystem.EmissionModule emission = rings.emission;
                emission.rateOverTime = 0f;
                ParticleSystem.ShapeModule shape = rings.shape;
                shape.enabled = false;
                ParticleSystem.SizeOverLifetimeModule size = rings.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 6f));
                ParticleSystem.ColorOverLifetimeModule color = rings.colorOverLifetime;
                color.enabled = true;
                var fade = new Gradient();
                fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                             new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
                color.color = fade;
                var ringRenderer = rings.GetComponent<ParticleSystemRenderer>();
                ringRenderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;

                int count = 3 + rng.Next(3);
                var bugs = new Transform[count];
                for (int i = 0; i < count; i++)
                {
                    float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float r = radius * 0.6f * (float)rng.NextDouble();
                    bugs[i] = BuildStrider(pond.transform, striderMat, pond.transform.position + new Vector3(Mathf.Cos(a) * r, 0.07f, Mathf.Sin(a) * r));
                }
                pond.AddComponent<WaterStriders>().Configure(bugs, rings, radius - 1f, 0.07f + w * 0.002f);
            }
        }

        private static Transform BuildStrider(Transform parent, Material mat, Vector3 position)
        {
            var bug = new GameObject("Strider").transform;
            bug.SetParent(parent, false);
            bug.position = position;
            GameObject body = SceneBuildUtils.Visual(PrimitiveType.Cube, bug, mat, "Body");
            body.transform.localScale = new Vector3(0.05f, 0.04f, 0.22f);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int pair = 0; pair < 2; pair++)
                {
                    GameObject leg = SceneBuildUtils.Visual(PrimitiveType.Cube, bug, mat, "Leg");
                    leg.transform.localPosition = new Vector3(side * 0.12f, -0.01f, pair == 0 ? 0.08f : -0.1f);
                    leg.transform.localRotation = Quaternion.Euler(0f, side * (pair == 0 ? -35f : 35f), 0f);
                    leg.transform.localScale = new Vector3(0.22f, 0.01f, 0.01f);
                }
            }
            foreach (Renderer r in bug.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            return bug;
        }

        private static void AddFlower(MeshBatchSet batches, Material petals, Material heart, Vector3 centre, float yaw, float scale)
        {
            for (int p = 0; p < 7; p++)
            {
                Quaternion turn = Quaternion.Euler(0f, yaw + p * (360f / 7f), 0f) * Quaternion.Euler(-28f, 0f, 0f);
                Matrix4x4 m = Matrix4x4.TRS(centre, turn, Vector3.one * scale);
                // A petal: a flattened four-sided spindle pointing out and up.
                batches.Get(petals, centre).AddMesh(PetalMesh, m);
            }
            Matrix4x4 h = Matrix4x4.TRS(centre + Vector3.up * 0.04f * scale, Quaternion.identity, Vector3.one * scale);
            batches.Get(heart, centre).AddPrism(h, 6, 0.07f, 0.05f, 0.08f, 0f, 0f, 0f, capBase: true);
        }

        private static Mesh petalMesh;

        private static Mesh PetalMesh
        {
            get
            {
                if (petalMesh != null) return petalMesh;
                var v = new[] { new Vector3(0f, 0f, 0f), new Vector3(0.09f, 0.015f, 0.17f), new Vector3(0f, 0.03f, 0.34f), new Vector3(-0.09f, 0.015f, 0.17f) };
                petalMesh = new Mesh { name = "Petal", vertices = v, triangles = new[] { 0, 3, 2, 0, 2, 1 } };
                petalMesh.RecalculateNormals();
                return petalMesh;
            }
        }

        private static bool Fits(List<Vector3> placed, Vector3 p, float size)
        {
            for (int i = 0; i < placed.Count; i++)
            {
                float d = new Vector2(p.x - placed[i].x, p.z - placed[i].z).magnitude;
                if (d < size + placed[i].y * 0.85f) return false;
            }
            return true;
        }

        private static Renderer MakeDisc(Transform parent, Mesh mesh, Material mat, string name, Vector3 position, float diameter)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = new Vector3(diameter, 1f, diameter);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return renderer;
        }

        /// <summary>A flat disc of diameter 1 facing up, UVs mapped straight across it so the rim mask lines up.</summary>
        private static Mesh BuildDiscMesh(int segments)
        {
            var vertices = new Vector3[segments + 1];
            var uv = new Vector2[segments + 1];
            var normals = new Vector3[segments + 1];
            var triangles = new int[segments * 3];
            vertices[0] = Vector3.zero;
            uv[0] = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                vertices[i + 1] = new Vector3(Mathf.Cos(a) * 0.5f, 0f, Mathf.Sin(a) * 0.5f);
                uv[i + 1] = new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f);
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = 1 + (i + 1) % segments;
                triangles[i * 3 + 2] = 1 + i;
            }
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
            var mesh = new Mesh { name = "WaterDisc", vertices = vertices, uv = uv, normals = normals, triangles = triangles };
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>URP Lit, transparent, glossy, with a static ripple normal and a sliding detail ripple on top.</summary>
        private static Material WaterMaterial(string name, Color color, Texture2D rim, Texture2D ripples)
        {
            Material mat = SceneBuildUtils.MakeMaterial(name, color);
            mat.SetTexture("_BaseMap", rim);
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", 0.88f);
            mat.SetFloat("_Metallic", 0f);
            mat.SetTexture("_BumpMap", ripples);
            mat.SetFloat("_BumpScale", 0.25f);
            mat.EnableKeyword("_NORMALMAP");
            mat.SetTextureScale("_BaseMap", Vector2.one);
            mat.SetTexture("_DetailNormalMap", ripples);
            mat.SetFloat("_DetailNormalMapScale", 0.55f);
            mat.SetTextureScale("_DetailAlbedoMap", new Vector2(5f, 5f));
            mat.EnableKeyword("_DETAIL_MULX2");

            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetShaderPassEnabled("ShadowCaster", false);
            mat.SetShaderPassEnabled("DepthOnly", false);
            UnityEditor.EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
