using DragonflyHunter.Core;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static DragonflyHunter.EditorTools.MarshSceneLayout;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// Every reed and blade of grass in the marsh, drawn as a few big swaying meshes (see the WindFoliage shader):
    /// reed clumps spread evenly over the marsh (straight reeds, cattails and stout bulrushes in four tints, each
    /// leaning and turned its own way), a ring of clumps round the better pond, thick reed walls along the banks,
    /// and grass tufts in the meadow and along the shores.
    /// Clump reeds keep thin capsule colliders to weave through, spaced in 3D (leans included) so a dragonfly can
    /// always pass between any two: no gap is ever about as wide as the dragonfly, which is what used to wedge it.
    /// </summary>
    internal static class MarshFoliageBuilder
    {
        /// <summary>
        /// Closest approach between any two stalk colliders' centre lines, anywhere along them. Leaves a gap of at
        /// least about 1.4 m, over three times the dragonfly's 0.4 m width.
        /// </summary>
        private const float MinStalkSpacing = 1.8f;
        private const float ColliderRadius = 0.16f;

        private struct Stalk
        {
            public Vector3 Base;
            public Quaternion Rotation;
            public float Height;
            public float Radius;
            public float Phase;
            public bool Bulrush;
            public bool Cattail;
            public Vector3 Tip => Base + Rotation * (Vector3.up * Height);
        }

        private sealed class Palette
        {
            public Material[] Reeds;
            public Material Bulrush;
            public Material CattailHead;
            public Material Grass;
            public Material MeadowGrass;
            public Material MantisReed;
        }

        public static void Build(Transform parent)
        {
            Palette palette = MakePalette();
            var root = new GameObject("Foliage").transform;
            root.SetParent(parent, false);

            var near = new MeshBatchSet(48f);
            var colliders = new GameObject("ReedColliders").transform;
            colliders.SetParent(root, false);
            var rng = new System.Random(4321);
            var segments = new List<Stalk>();

            foreach (Vector3 c in ClumpCentres(rng)) AddClump(near, colliders, palette, rng, segments, c, 6 + rng.Next(5), 2.8f);
            foreach (Vector3 c in GoalPondRing(rng)) AddClump(near, colliders, palette, rng, segments, c, 5 + rng.Next(4), 2.4f);
            AddEmergenceReeds(near, palette);
            AddMantisReeds(near, palette);
            AddLilyPondCattails(near, palette);
            near.Emit(root, "Reeds", castShadows: true);

            var banks = new MeshBatchSet(80f);
            AddBankReeds(banks, palette, rng);
            banks.Emit(root, "BankReeds", castShadows: false);

            var grass = new MeshBatchSet(60f);
            AddGrass(grass, palette, rng);
            grass.Emit(root, "Grass", castShadows: false);
        }

        // Style B: every colour comes from Resources/MarshPalette (the runtime recolours the scene the same way).
        private static Palette MakePalette()
        {
            Shader wind = WindShader();
            MarshPalette p = MarshPalette.Load();
            return new Palette
            {
                Reeds = new[]
                {
                    Foliage(wind, "ReedGreen", p.Reed(0).baseColor, p.Reed(0).tipColor, 0.35f, ReedStorm),
                    Foliage(wind, "ReedOlive", p.Reed(1).baseColor, p.Reed(1).tipColor, 0.35f, ReedStorm),
                    Foliage(wind, "ReedDeep", p.Reed(2).baseColor, p.Reed(2).tipColor, 0.35f, ReedStorm),
                    Foliage(wind, "ReedStraw", p.Reed(3).baseColor, p.Reed(3).tipColor, 0.35f, ReedStorm),
                },
                Bulrush = Foliage(wind, "Bulrush", p.bulrush.baseColor, p.bulrush.tipColor, 0.22f,
                    new WindStorm(0.5f, 0.8f, 0.35f, 0.7f)),
                CattailHead = Foliage(wind, "CattailHead", p.cattailHead.baseColor, p.cattailHead.tipColor, 0.35f, ReedStorm),
                Grass = Foliage(wind, "MarshGrass", p.marshGrass.baseColor, p.marshGrass.tipColor, 0.12f,
                    new WindStorm(0.3f, 1.2f, 0.3f, 0.35f)),
                MeadowGrass = Foliage(wind, "MeadowGrass", p.meadowGrass.baseColor, p.meadowGrass.tipColor, 0.10f,
                    new WindStorm(0.15f, 1.2f, 0.3f, 0.18f)),
                MantisReed = Foliage(wind, "MantisReeds", p.mantisReeds.baseColor, p.mantisReeds.tipColor, 0.3f,
                    new WindStorm(0.6f, 1f, 0.4f, 0.8f)),
            };
        }

        private static readonly WindStorm ReedStorm = new WindStorm(0.7f, 1f, 0.4f, 0.9f);

        /// <summary>How a WindFoliage material moves in bad weather (see the shader's storm properties).</summary>
        internal readonly struct WindStorm
        {
            public readonly float Lean;
            public readonly float Flutter;
            public readonly float RainStir;
            public readonly float MaxBend;

            public WindStorm(float lean, float flutter, float rainStir, float maxBend)
            {
                Lean = lean;
                Flutter = flutter;
                RainStir = rainStir;
                MaxBend = maxBend;
            }
        }

        /// <summary>The WindFoliage shader, or null (with a warning) if it failed to compile.</summary>
        internal static Shader WindShader()
        {
            Shader wind = Shader.Find("DragonflyHunter/WindFoliage");
            if (wind != null && !ShaderUtil.ShaderHasError(wind)) return wind;
            Debug.LogWarning("Dragonfly Hunter: the WindFoliage shader did not compile, so reeds and grass use plain URP Lit and will not sway.");
            return null;
        }

        /// <summary>A WindFoliage material, or plain Lit in the base colour if the shader failed to compile.</summary>
        internal static Material Foliage(Shader wind, string name, Color baseColor, Color tip, float strength, WindStorm storm)
        {
            Material mat = SceneBuildUtils.MakeMaterial(name, baseColor);
            if (wind == null) return mat;
            mat.shader = wind;
            mat.SetColor("_BaseColor", baseColor);
            mat.SetColor("_TipColor", tip);
            mat.SetFloat("_WindStrength", strength);
            mat.SetFloat("_StormLean", storm.Lean);
            mat.SetFloat("_StormFlutter", storm.Flutter);
            mat.SetFloat("_RainStir", storm.RainStir);
            mat.SetFloat("_MaxBend", storm.MaxBend);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>One clump per cell of a jittered grid over the marsh, more often in the open north.</summary>
        private static List<Vector3> ClumpCentres(System.Random rng)
        {
            var centres = new List<Vector3>();
            const float cell = 13f;
            for (float z = -HalfLength + 6f; z < HalfLength - 6f; z += cell)
            {
                for (float x = -HalfWidth + 4f; x < HalfWidth - 4f; x += cell)
                {
                    bool open = z > 30f && z < 80f;
                    if (rng.NextDouble() > (open ? 0.8 : 0.55)) continue;
                    float px = x + (float)rng.NextDouble() * cell;
                    float pz = z + (float)rng.NextDouble() * cell;
                    if (ClearForClump(px, pz)) centres.Add(new Vector3(px, 0f, pz));
                }
            }
            return centres;
        }

        /// <summary>Cover round the better pond, with a wide gap on the south side where players fly in.</summary>
        private static List<Vector3> GoalPondRing(System.Random rng)
        {
            var centres = new List<Vector3>();
            float radius = GoalPondDiameter * 0.5f + 3.5f;
            for (int i = 0; i < 12; i++)
            {
                float angle = i * 30f + (float)rng.NextDouble() * 12f;
                if (angle > 230f && angle < 310f) continue; // the approach from the south
                float a = angle * Mathf.Deg2Rad;
                float r = radius + (float)rng.NextDouble() * 2f;
                float x = GoalPond.x + Mathf.Cos(a) * r;
                float z = GoalPond.z + Mathf.Sin(a) * r;
                if (Mathf.Abs(x) < HalfWidth - 3f && z < HalfLength - 3f) centres.Add(new Vector3(x, 0f, z));
            }
            return centres;
        }

        /// <summary>Reeds with colliders round a centre, each kept clear of every collider stalk placed so far.</summary>
        private static void AddClump(MeshBatchSet batches, Transform colliders, Palette palette, System.Random rng,
                                     List<Stalk> placed, Vector3 centre, int stalks, float radius)
        {
            int added = 0;
            for (int attempt = 0; attempt < stalks * 15 && added < stalks; attempt++)
            {
                float r = radius * Mathf.Sqrt((float)rng.NextDouble());
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                var p = new Vector3(centre.x + Mathf.Cos(a) * r, 0f, centre.z + Mathf.Sin(a) * r);
                if (DistanceToWater(p.x, p.z) < 0.5f) continue;
                Stalk stalk = RollStalk(rng, p, tall: true);
                if (TooClose(placed, stalk)) continue;
                placed.Add(stalk);
                added++;
                DrawStalk(batches, palette, rng, stalk);
                AddCollider(colliders, stalk);
            }
        }

        /// <summary>
        /// One reed's shape: a straight reed, a cattail (reed with a brown head) or a stout bulrush, leaning and
        /// turned at random.
        /// </summary>
        private static Stalk RollStalk(System.Random rng, Vector3 basePoint, bool tall)
        {
            double kind = rng.NextDouble();
            bool bulrush = kind < 0.15;
            float lean = Range(rng, 0f, 9f);
            return new Stalk
            {
                Base = basePoint,
                Bulrush = bulrush,
                Cattail = !bulrush && kind < 0.4,
                Height = bulrush ? Range(rng, 4f, 8f) : tall ? Range(rng, 6f, 16f) : Range(rng, 3f, 7f),
                Radius = bulrush ? Range(rng, 0.2f, 0.26f) : Range(rng, 0.11f, 0.16f),
                Rotation = Quaternion.Euler(0f, Range(rng, 0f, 360f), 0f) * Quaternion.Euler(lean, 0f, 0f),
                Phase = (float)rng.NextDouble(),
            };
        }

        /// <summary>Adds a reed's blade (and cattail head) to the batches, in one of the tints.</summary>
        private static void DrawStalk(MeshBatchSet batches, Palette palette, System.Random rng, Stalk stalk)
        {
            Matrix4x4 m = Matrix4x4.TRS(stalk.Base, stalk.Rotation, Vector3.one);
            Material mat = stalk.Bulrush ? palette.Bulrush : palette.Reeds[rng.Next(palette.Reeds.Length)];
            batches.Get(mat, stalk.Base).AddPrism(m, stalk.Bulrush ? 5 : 3, stalk.Radius, 0.015f, stalk.Height, stalk.Phase,
                startAngle: Range(rng, 0f, 6.28f));
            if (!stalk.Cattail) return;

            float at = Range(rng, 0.72f, 0.82f);
            float length = Mathf.Min(1.4f, stalk.Height * 0.12f);
            Matrix4x4 head = m * Matrix4x4.Translate(new Vector3(0f, stalk.Height * at, 0f));
            batches.Get(palette.CattailHead, stalk.Base).AddPrism(head, 6, 0.2f, 0.17f, length, stalk.Phase,
                at, at + length / stalk.Height, capBase: true);
        }

        /// <summary>A capsule along the reed's lean, so it is solid to fly into.</summary>
        private static void AddCollider(Transform parent, Stalk stalk)
        {
            var go = new GameObject("ReedCollider");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation((stalk.Base + stalk.Tip) * 0.5f, stalk.Rotation);
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.direction = 1;
            capsule.radius = stalk.Bulrush ? ColliderRadius + 0.06f : ColliderRadius;
            capsule.height = stalk.Height;
        }

        /// <summary>The reeds rising from the birth pond over the nymph's reed beds, where an adult climbs out.
        /// Same spots and heights as before; no colliders, so a fresh adult is never boxed in.</summary>
        private static void AddEmergenceReeds(MeshBatchSet batches, Palette palette)
        {
            var rng = new System.Random(2468);
            Vector3 pond = new Vector3(BirthPond.x, 0f, BirthPond.z);
            for (int bed = 0; bed < NymphTestSceneBuilder.ReedBedOffsets.Length; bed++)
            {
                Vector3 c = NymphTestSceneBuilder.ReedBedOffsets[bed];
                float r = NymphTestSceneBuilder.ReedBedRadii[bed];
                for (int i = 0; i < 7; i++)
                {
                    float h = 2.5f + (float)rng.NextDouble() * 2.5f;
                    float x = pond.x + c.x + ((float)rng.NextDouble() * 2f - 1f) * r * 0.8f;
                    float z = pond.z + c.z + ((float)rng.NextDouble() * 2f - 1f) * r * 0.8f;
                    var p = new Vector3(x, 0f, z);
                    Matrix4x4 m = Matrix4x4.TRS(p, Quaternion.Euler(0f, i * 53f, 0f) * Quaternion.Euler(4f + i, 0f, 0f), Vector3.one);
                    // Old reeds were cylinders scaled by h, so 2h tall.
                    batches.Get(palette.Reeds[i % palette.Reeds.Length], p).AddPrism(m, 3, 0.1f, 0.012f, h * 2f, i / 7f);
                }
            }
        }

        /// <summary>The placeholder mantis reeds: same spots as before, now darker swaying blades, still no colliders.</summary>
        private static void AddMantisReeds(MeshBatchSet batches, Palette palette)
        {
            var rng = new System.Random(777);
            for (int i = 0; i < 30; i++)
            {
                float h = 2f + (float)rng.NextDouble() * 3f;
                var p = new Vector3(MantisThicket.x + ((float)rng.NextDouble() * 2f - 1f) * 7f, 0f,
                                    MantisThicket.z + ((float)rng.NextDouble() * 2f - 1f) * 11f);
                Matrix4x4 m = Matrix4x4.TRS(p, Quaternion.Euler(0f, i * 47f, 0f) * Quaternion.Euler(3f + i % 5, 0f, 0f), Vector3.one);
                batches.Get(palette.MantisReed, p).AddPrism(m, 3, 0.12f, 0.012f, h * 2f, i / 30f);
            }
        }

        /// <summary>Cattails round the Lily Pond's north shore, so the landmark reads from a distance. No colliders.</summary>
        private static void AddLilyPondCattails(MeshBatchSet batches, Palette palette)
        {
            float radius = LilyPond.z * 0.5f + 0.6f;
            for (int i = 0; i < 14; i++)
            {
                float a = (20f + i * 10f) * Mathf.Deg2Rad;
                var at = new Vector3(LilyPond.x + Mathf.Cos(a) * radius, 0f, LilyPond.y + Mathf.Sin(a) * radius);
                float h = 3.5f + (i * 7 % 5) * 0.5f;
                Quaternion lean = Quaternion.Euler(0f, i * 41f, 0f) * Quaternion.Euler(6f, 0f, 0f);
                Matrix4x4 m = Matrix4x4.TRS(at, lean, Vector3.one);
                float phase = i / 14f;
                batches.Get(palette.Reeds[i % palette.Reeds.Length], at).AddPrism(m, 3, 0.07f, 0.012f, h, phase);
                Matrix4x4 top = m * Matrix4x4.Translate(new Vector3(0f, h * 0.78f, 0f));
                batches.Get(palette.CattailHead, at).AddPrism(top, 6, 0.13f, 0.11f, 0.6f, phase, 0.78f, 0.78f + 0.6f / h, capBase: true);
            }
        }

        /// <summary>Thick reed walls on the bank slopes and scattered reeds on the bank tops: the marsh's natural edge.</summary>
        private static void AddBankReeds(MeshBatchSet batches, Palette palette, System.Random rng)
        {
            float extentX = FlatHalfWidth + BankDepth - 3f;
            float extentZ = FlatHalfLength + BankDepth - 3f;
            const float step = 1.3f;
            for (float z = -extentZ; z <= extentZ; z += step)
            {
                for (float x = -extentX; x <= extentX; x += step)
                {
                    float past = DistancePastFloor(x, z);
                    if (past <= 0.5f) continue;
                    // Dense on the slope, sparse on the top.
                    double chance = past < 11f ? 0.75 : 0.12;
                    if (rng.NextDouble() > chance) continue;
                    float px = x + Range(rng, -0.6f, 0.6f);
                    float pz = z + Range(rng, -0.6f, 0.6f);
                    var p = new Vector3(px, GroundHeight(px, pz) - 0.2f, pz);
                    DrawStalk(batches, palette, rng, RollStalk(rng, p, tall: past < 11f));
                }
            }
        }

        /// <summary>Grass tufts: thick in the meadow, along every shore, and dotted over the open marsh.</summary>
        private static void AddGrass(MeshBatchSet batches, Palette palette, System.Random rng)
        {
            for (int i = 0; i < 6000; i++)
            {
                float x = Range(rng, -HalfWidth + 1f, HalfWidth - 1f);
                float z = Range(rng, -HalfLength + 1f, HalfLength - 1f);
                float shore = DistanceToWater(x, z);
                bool meadow = InMeadow(x, z, 0f);
                double chance = meadow ? 0.9 : shore > 0.3f && shore < 3f ? 0.85 : 0.18;
                if (shore < 0.3f || rng.NextDouble() > chance) continue;
                AddTuft(batches.Get(meadow ? palette.MeadowGrass : palette.Grass, new Vector3(x, 0f, z)), rng, new Vector3(x, 0f, z), meadow);
            }
        }

        private static void AddTuft(MeshBatch batch, System.Random rng, Vector3 at, bool meadow)
        {
            int blades = 3 + rng.Next(2);
            float phase = (float)rng.NextDouble();
            for (int b = 0; b < blades; b++)
            {
                // Meadow grass stays short so the moth larva is still easy to see from above.
                float h = meadow ? Range(rng, 0.25f, 0.5f) : Range(rng, 0.45f, 1.1f);
                Quaternion r = Quaternion.Euler(0f, b * (360f / blades) + Range(rng, -20f, 20f), 0f) * Quaternion.Euler(Range(rng, 12f, 28f), 0f, 0f);
                batch.AddPrism(Matrix4x4.TRS(at, r, Vector3.one), 3, 0.035f, 0.004f, h, phase);
            }
        }

        private static bool TooClose(List<Stalk> placed, Stalk stalk)
        {
            Vector3 a = stalk.Base, b = stalk.Tip;
            for (int i = 0; i < placed.Count; i++)
            {
                if ((placed[i].Base - a).sqrMagnitude > 900f) continue; // too far apart to ever meet
                if (SegmentDistance(a, b, placed[i].Base, placed[i].Tip) < MinStalkSpacing) return true;
            }
            return false;
        }

        /// <summary>Closest distance between segments p1-q1 and p2-q2 (Ericson, Real-Time Collision Detection 5.1.9).</summary>
        private static float SegmentDistance(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
        {
            Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
            float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
            float c = Vector3.Dot(d1, r), b = Vector3.Dot(d1, d2);
            float denom = a * e - b * b;
            float s = denom > 1e-6f ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
            float t = (b * s + f) / e;
            if (t < 0f)
            {
                t = 0f;
                s = Mathf.Clamp01(-c / a);
            }
            else if (t > 1f)
            {
                t = 1f;
                s = Mathf.Clamp01((b - c) / a);
            }
            return Vector3.Distance(p1 + d1 * s, p2 + d2 * t);
        }

        private static float Range(System.Random rng, float min, float max) => min + (float)rng.NextDouble() * (max - min);
    }
}
