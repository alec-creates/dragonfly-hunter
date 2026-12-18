using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>The look a body pattern paints across the morphed body.</summary>
    public enum CreatureBodyPatternKind
    {
        /// <summary>Base colour on the back and sides, accent on the belly (the look before patterns existed).</summary>
        Plain,
        /// <summary>Dark back fading in steps to a pale belly (dorsal/ventral contrast).</summary>
        Countershade,
        /// <summary>A dorsal line and a stripe along each side, running head to tail.</summary>
        Veins,
        /// <summary>Soft blotchy camo in four tones.</summary>
        Mottled,
        /// <summary>Ragged bands round the body, like cracked bark.</summary>
        Bands,
        /// <summary>Ringed eyespots on each flank.</summary>
        Eyespots,
        /// <summary>A leaf midrib down the back with chevron side veins and a lighter belly.</summary>
        Leaf,
        /// <summary>Scattered round spots and flecks.</summary>
        Spots,
    }

    /// <summary>
    /// Paints a <see cref="CreatureBlueprint"/>'s body pattern straight onto the faceted body mesh from
    /// <see cref="CreatureBodyMeshBuilder.Build"/>, blending the body base and accent colours. Patterns are the
    /// <see cref="PartSlot.Coloration"/> parts of <see cref="PartCatalog"/> (an empty id is plain). Every facet gets one
    /// of <see cref="LevelCount"/> tones (0 = base, last = accent) from where its centre sits on the body: how far round
    /// from the back toward the belly (mirrored, so the left and right flanks always match) and how far from tail to
    /// head. Each facet's UVs then point at that tone's texel in a tiny point-filtered palette texture
    /// (<see cref="PaletteColors"/>), so the body stays one lit material with crisp, flat-shaded colour per facet.
    /// Output depends only on the inputs.
    /// </summary>
    public static class CreatureBodyPattern
    {
        /// <summary>Tones per pattern: base, two blends, accent.</summary>
        public const int LevelCount = 4;
        public const string PlainId = "";

        /// <summary>The pattern a <see cref="PartSlot.Coloration"/> part id paints; unknown or empty ids are plain.</summary>
        public static CreatureBodyPatternKind KindFor(string patternId)
        {
            switch (patternId)
            {
                case "df_blue_sheen": return CreatureBodyPatternKind.Countershade;
                case "df_iridescent_veins": return CreatureBodyPatternKind.Veins;
                case "mo_mottled_brown": return CreatureBodyPatternKind.Mottled;
                case "mo_bark_camo": return CreatureBodyPatternKind.Bands;
                case "mo_luna_eyespots": return CreatureBodyPatternKind.Eyespots;
                case "ma_leaf_green": return CreatureBodyPatternKind.Leaf;
                case "ma_lichen_shell": return CreatureBodyPatternKind.Spots;
                default: return CreatureBodyPatternKind.Plain;
            }
        }

        /// <summary>True for an empty id or a known <see cref="PartSlot.Coloration"/> part.</summary>
        public static bool IsValidId(string patternId)
        {
            if (string.IsNullOrEmpty(patternId)) return true;
            CatalogPart part = PartCatalog.Get(patternId);
            return part != null && part.Slot == PartSlot.Coloration;
        }

        /// <summary>Display name: the Coloration part's name, or "Plain".</summary>
        public static string NameFor(string patternId)
        {
            if (string.IsNullOrEmpty(patternId)) return "Plain";
            return PartCatalog.Get(patternId)?.Name ?? "Plain";
        }

        /// <summary>
        /// The tone (0 base to <see cref="LevelCount"/> - 1 accent) of a point on the body. <paramref name="lateral"/> runs
        /// from 0 on the dorsal midline to 1 on the belly midline (the same on both flanks); <paramref name="along"/> from
        /// 0 at the tail tip to 1 at the head tip.
        /// </summary>
        public static int Level(CreatureBodyPatternKind kind, float lateral, float along)
        {
            float a = Mathf.Clamp01(Finite(lateral));
            float v = Mathf.Clamp01(Finite(along));
            switch (kind)
            {
                case CreatureBodyPatternKind.Countershade:
                    return a < 0.38f ? 0 : a < 0.56f ? 1 : a < 0.74f ? 2 : 3;

                case CreatureBodyPatternKind.Veins:
                {
                    if (a < 0.09f) return 3;
                    if (Mathf.Abs(a - 0.46f) < 0.07f) return 3;
                    if (Mathf.Abs(a - 0.46f) < 0.12f) return 1;
                    return a > 0.8f ? 2 : 0;
                }

                case CreatureBodyPatternKind.Mottled:
                {
                    float n = Fbm(a * 5f, v * 9f, 11);
                    return Quantize(n, 0.40f, 0.52f, 0.62f);
                }

                case CreatureBodyPatternKind.Bands:
                {
                    float wobble = (Fbm(a * 6f, v * 3f, 23) - 0.5f) * 0.9f;
                    float band = Frac(v * 6.5f + wobble);
                    if (band < 0.30f) return 3;
                    if (band < 0.40f) return 1;
                    return Fbm(a * 10f, v * 20f, 29) > 0.7f ? 2 : 0;
                }

                case CreatureBodyPatternKind.Eyespots:
                {
                    int level = a > 0.82f ? 1 : 0;
                    for (int i = 0; i < EyespotCentres.Length; i++)
                    {
                        float dx = (a - 0.5f) / 0.26f;
                        float dy = (v - EyespotCentres[i]) / 0.11f;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        if (d < 0.45f) return 0;
                        if (d < 1f) return 3;
                        if (d < 1.25f) level = Mathf.Max(level, 2);
                    }
                    return level;
                }

                case CreatureBodyPatternKind.Leaf:
                {
                    if (a < 0.07f) return 3;
                    if (a < 0.62f && Frac(v * 7f + a * 1.6f) < 0.13f) return 2;
                    return a > 0.72f ? 2 : 0;
                }

                case CreatureBodyPatternKind.Spots:
                {
                    // Jittered grid: each cell holds one spot of its own size.
                    float x = a * 4f, y = v * 11f;
                    int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
                    int level = 0;
                    for (int oy = -1; oy <= 1; oy++)
                    {
                        for (int ox = -1; ox <= 1; ox++)
                        {
                            int gx = cx + ox, gy = cy + oy;
                            float px = gx + 0.2f + 0.6f * Hash(gx, gy, 41);
                            float py = gy + 0.2f + 0.6f * Hash(gx, gy, 43);
                            float r = 0.18f + 0.22f * Hash(gx, gy, 47);
                            float d = Mathf.Sqrt((x - px) * (x - px) + (y - py) * (y - py));
                            if (d < r) return Hash(gx, gy, 53) > 0.3f ? 3 : 2;
                            if (d < r + 0.1f) level = Mathf.Max(level, 1);
                        }
                    }
                    return level;
                }

                default:
                    return CreatureBodyPaint.IsBelly(a * 0.5f) ? 3 : 0;
            }
        }

        /// <summary>
        /// Paints <paramref name="patternId"/> onto <paramref name="mesh"/> (a faceted body of <paramref name="spine"/>,
        /// three unique vertices per face): each face's UV0 is set to its tone's texel centre in the palette texture.
        /// Fills <paramref name="faceLevels"/> (when given) with each face's tone and returns the face count.
        /// </summary>
        public static int Apply(Mesh mesh, BodySpine spine, string patternId, List<int> faceLevels = null)
        {
            if (mesh == null) throw new ArgumentNullException(nameof(mesh));
            if (spine == null) throw new ArgumentNullException(nameof(spine));
            CreatureBodyPatternKind kind = KindFor(patternId);
            Vector3[] vertices = mesh.vertices;
            var uvs = new List<Vector2>(vertices.Length);
            mesh.GetUVs(0, uvs);
            bool hasUv = uvs.Count == vertices.Length;
            int[] triangles = mesh.triangles;
            var outUv = new Vector2[vertices.Length];
            faceLevels?.Clear();
            int faces = 0;
            for (int i = 0; i + 2 < triangles.Length; i += 3, faces++)
            {
                int ia = triangles[i], ib = triangles[i + 1], ic = triangles[i + 2];
                Vector3 centre = (vertices[ia] + vertices[ib] + vertices[ic]) / 3f;
                float along = hasUv ? (uvs[ia].y + uvs[ib].y + uvs[ic].y) / 3f : 0.5f;
                int level = Level(kind, LateralAt(spine, along, centre), along);
                faceLevels?.Add(level);
                var texel = new Vector2(TexelU(level), 0.5f);
                outUv[ia] = texel;
                outUv[ib] = texel;
                outUv[ic] = texel;
            }
            mesh.uv = outUv;
            return faces;
        }

        /// <summary>The palette texture's colours: base, two even blends toward the accent, accent.</summary>
        public static Color32[] PaletteColors(Color32 baseColor, Color32 accentColor)
        {
            var colors = new Color32[LevelCount];
            for (int i = 0; i < LevelCount; i++)
            {
                Color32 c = Color32.Lerp(baseColor, accentColor, i / (float)(LevelCount - 1));
                c.a = 255;
                colors[i] = c;
            }
            return colors;
        }

        /// <summary>U of tone <paramref name="level"/>'s texel centre in a <see cref="LevelCount"/> x 1 palette.</summary>
        public static float TexelU(int level) => (Mathf.Clamp(level, 0, LevelCount - 1) + 0.5f) / LevelCount;

        /// <summary>
        /// How far round the body <paramref name="point"/> sits at <paramref name="along"/>: 0 on the dorsal midline,
        /// 1 on the belly midline, mirrored across the left/right plane.
        /// </summary>
        public static float LateralAt(BodySpine spine, float along, Vector3 point)
        {
            BodySpineSample s = spine.Sample(Mathf.Clamp01(along));
            Vector3 offset = point - s.Center;
            float up = Vector3.Dot(offset, s.Up) / Mathf.Max(1e-5f, s.RadiusY);
            float side = Mathf.Abs(Vector3.Dot(offset, s.Right)) / Mathf.Max(1e-5f, s.RadiusX);
            if (up * up + side * side < 1e-10f) return 0f;
            return Mathf.Atan2(side, up) / Mathf.PI;
        }

        private static readonly float[] EyespotCentres = { 0.34f, 0.62f };

        private static int Quantize(float n, float t1, float t2, float t3) => n < t1 ? 0 : n < t2 ? 1 : n < t3 ? 2 : 3;

        private static float Frac(float x) => x - Mathf.Floor(x);

        private static float Finite(float x) => float.IsNaN(x) || float.IsInfinity(x) ? 0f : x;

        private static float Fbm(float x, float y, int seed)
        {
            return ValueNoise(x, y, seed) * 0.65f + ValueNoise(x * 2.1f + 7.3f, y * 2.1f + 3.1f, seed + 1) * 0.35f;
        }

        private static float ValueNoise(float x, float y, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Hash(x0, y0, seed), b = Hash(x0 + 1, y0, seed);
            float c = Hash(x0, y0 + 1, seed), d = Hash(x0 + 1, y0 + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }
    }
}
