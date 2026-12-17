using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Turns the planned set dressing (<see cref="MarshDressingPlanner"/>) into a few batched, faceted meshes: blades by
    /// kind (for the swaying WindFoliage material) and solid props by kind, each split into square tiles so the camera
    /// culls what it cannot see. Plain mesh building, no GameObjects.
    /// </summary>
    public static class MarshDressingMeshes
    {
        /// <summary>Tiles are this many metres across.</summary>
        public const float TileSize = 40f;

        private const int PadSegments = 10;

        /// <summary>One batched mesh of one kind of dressing in one tile.</summary>
        public readonly struct Batch
        {
            public readonly MarshDressKind Kind;
            /// <summary>0 or 1: which of the kind's two shades (lighter, darker) this batch takes.</summary>
            public readonly int Shade;
            public readonly Mesh Mesh;

            public Batch(MarshDressKind kind, int shade, Mesh mesh)
            {
                Kind = kind;
                Shade = shade;
                Mesh = mesh;
            }
        }

        /// <summary>Whether a kind is a swaying blade (drawn with the foliage material) rather than a solid prop.</summary>
        public static bool IsBlade(MarshDressKind kind) =>
            kind == MarshDressKind.TallReed || kind == MarshDressKind.Reed || kind == MarshDressKind.Grass;

        /// <summary>
        /// Every kind's meshes, tile by tile. Mushrooms are left out (they go through the ambient life's glowing fungus
        /// meshes, see <see cref="MushroomSpots"/>).
        /// </summary>
        public static List<Batch> Build(IReadOnlyList<MarshDressItem> items)
        {
            var blades = new Dictionary<long, MarshMeshes.ReedBatch>();
            var solids = new Dictionary<long, Solid>();
            for (int i = 0; i < items.Count; i++)
            {
                MarshDressItem item = items[i];
                if (item.Kind == MarshDressKind.Mushroom) continue;
                long key = Key(item);
                if (IsBlade(item.Kind))
                {
                    if (!blades.TryGetValue(key, out MarshMeshes.ReedBatch batch)) blades[key] = batch = new MarshMeshes.ReedBatch();
                    float width = item.Kind == MarshDressKind.TallReed ? 0.11f : item.Kind == MarshDressKind.Reed ? 0.08f : 0.05f;
                    batch.AddFoldedBlade(item.Position + Vector3.down * 0.04f, item.Size, width, item.Yaw, item.Lean, item.Phase);
                    continue;
                }
                if (!solids.TryGetValue(key, out Solid solid)) solids[key] = solid = new Solid();
                switch (item.Kind)
                {
                    case MarshDressKind.Pebble: solid.AddPebble(item, i); break;
                    case MarshDressKind.Twig: solid.AddTwig(item); break;
                    case MarshDressKind.Leaf: solid.AddLeaf(item); break;
                    case MarshDressKind.ShorePad: solid.AddPad(item); break;
                }
            }

            var result = new List<Batch>();
            foreach (KeyValuePair<long, MarshMeshes.ReedBatch> pair in Sorted(blades))
                result.Add(new Batch(KindOf(pair.Key), ShadeOf(pair.Key), pair.Value.ToMesh("Dressing_" + KindOf(pair.Key))));
            foreach (KeyValuePair<long, Solid> pair in Sorted(solids))
                result.Add(new Batch(KindOf(pair.Key), ShadeOf(pair.Key), pair.Value.ToMesh("Dressing_" + KindOf(pair.Key))));
            return result;
        }

        /// <summary>The mushroom clusters as glow spots, for the ambient life's fungus meshes.</summary>
        public static List<MarshGlowSpot> MushroomSpots(IReadOnlyList<MarshDressItem> items)
        {
            var spots = new List<MarshGlowSpot>();
            for (int i = 0; i < items.Count; i++)
                if (items[i].Kind == MarshDressKind.Mushroom) spots.Add(new MarshGlowSpot(items[i].Position, MarshGlowKind.Fungus));
            return spots;
        }

        private static long Key(MarshDressItem item)
        {
            long tx = Mathf.FloorToInt(item.Position.x / TileSize) + 1000;
            long tz = Mathf.FloorToInt(item.Position.z / TileSize) + 1000;
            long shade = IsBlade(item.Kind) || item.Phase < 0.5f ? 0 : 1;
            return (shade << 40) | ((long)item.Kind << 32) | (tx << 16) | tz;
        }

        private static MarshDressKind KindOf(long key) => (MarshDressKind)(int)((key >> 32) & 0xFF);

        private static int ShadeOf(long key) => (int)((key >> 40) & 1);

        private static List<KeyValuePair<long, T>> Sorted<T>(Dictionary<long, T> d)
        {
            var list = new List<KeyValuePair<long, T>>(d);
            list.Sort((a, b) => a.Key.CompareTo(b.Key));
            return list;
        }

        private sealed class Solid
        {
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<Vector2> uv = new List<Vector2>();
            private readonly List<int> triangles = new List<int>();

            // A squashed, jittered double cone: a faceted stone half sunk in the ground.
            public void AddPebble(MarshDressItem item, int index)
            {
                const int sides = 6;
                float r = item.Size * 0.5f;
                Quaternion turn = Quaternion.Euler(0f, item.Yaw, 0f);
                Vector3 c = item.Position + Vector3.up * (r * 0.12f);
                int start = vertices.Count;
                Add(c + Vector3.up * (r * (0.55f + 0.25f * LowPolyMesh.Hash(index, 0, 7))), item.Phase);
                Add(c - Vector3.up * (r * 0.35f), item.Phase);
                for (int k = 0; k < sides; k++)
                {
                    float a = Mathf.PI * 2f * k / sides;
                    float j = 0.8f + 0.4f * LowPolyMesh.Hash(index, k + 1, 7);
                    Add(c + turn * new Vector3(Mathf.Cos(a) * r * j, (LowPolyMesh.Hash(index, k + 9, 7) - 0.5f) * r * 0.3f, Mathf.Sin(a) * r * j * 0.8f), item.Phase);
                }
                for (int k = 0; k < sides; k++)
                {
                    int a0 = start + 2 + k, a1 = start + 2 + (k + 1) % sides;
                    Tri(start, a1, a0);
                    Tri(start + 1, a0, a1);
                }
            }

            // A thin five-sided branch lying on the ground, a little lifted at one end.
            public void AddTwig(MarshDressItem item)
            {
                const int sides = 5;
                Quaternion turn = Quaternion.Euler(0f, item.Yaw, 0f) * Quaternion.Euler(-item.Lean, 0f, 0f);
                float r0 = 0.03f + item.Size * 0.02f, r1 = r0 * 0.5f;
                Vector3 a = item.Position + Vector3.up * r0 - turn * Vector3.forward * (item.Size * 0.5f);
                int start = vertices.Count;
                for (int k = 0; k < sides; k++)
                {
                    float ang = Mathf.PI * 2f * k / sides;
                    var ring = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f);
                    Add(a + turn * (ring * r0), item.Phase);
                    Add(a + turn * (ring * r1 + Vector3.forward * item.Size), item.Phase);
                }
                for (int k = 0; k < sides; k++)
                {
                    int a0 = start + k * 2, a1 = start + ((k + 1) % sides) * 2;
                    Tri(a0, a1, a0 + 1);
                    Tri(a1, a1 + 1, a0 + 1);
                }
            }

            // A pointed leaf: a diamond with a crease, tilted, drawn from both sides.
            public void AddLeaf(MarshDressItem item)
            {
                Quaternion turn = Quaternion.Euler(0f, item.Yaw, 0f) * Quaternion.Euler(item.Lean, 0f, item.Lean * 0.5f);
                float l = item.Size, w = item.Size * 0.45f;
                Vector3 c = item.Position + Vector3.up * 0.015f;
                int s = vertices.Count;
                Add(c + turn * new Vector3(0f, 0f, -l), item.Phase);
                Add(c + turn * new Vector3(-w, 0.01f, 0f), item.Phase);
                Add(c + turn * new Vector3(0f, -0.012f, 0f), item.Phase);
                Add(c + turn * new Vector3(w, 0.01f, 0f), item.Phase);
                Add(c + turn * new Vector3(0f, 0.004f, l), item.Phase);
                int[] faces = { 0, 1, 2, 0, 2, 3, 1, 4, 2, 2, 4, 3 };
                for (int f = 0; f < faces.Length; f += 3)
                {
                    Tri(s + faces[f], s + faces[f + 1], s + faces[f + 2]);
                    Tri(s + faces[f], s + faces[f + 2], s + faces[f + 1]);
                }
            }

            // A small faceted pad: a shallow ridged cone with a notch.
            public void AddPad(MarshDressItem item)
            {
                float r = item.Size;
                float yaw = item.Yaw * Mathf.Deg2Rad;
                const float gap = 0.45f;
                int start = vertices.Count;
                Add(item.Position + Vector3.up * (r * 0.05f), item.Phase);
                for (int k = 0; k <= PadSegments; k++)
                {
                    float a = yaw + gap * 0.5f + (Mathf.PI * 2f - gap) * k / PadSegments;
                    float ridge = (k % 2 == 0 ? 0.018f : -0.008f) * r;
                    Add(item.Position + new Vector3(Mathf.Cos(a) * r, ridge, Mathf.Sin(a) * r), item.Phase);
                }
                for (int k = 0; k < PadSegments; k++) Tri(start, start + k + 2, start + k + 1);
            }

            private void Add(Vector3 v, float shade)
            {
                vertices.Add(v);
                // u carries a per-item shade (0 to 1) the material may use; v is unused.
                uv.Add(new Vector2(shade, 0f));
            }

            private void Tri(int a, int b, int c)
            {
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(triangles, 0);
                return LowPolyMesh.Facet(mesh, 0.12f, vertices.Count);
            }
        }
    }
}
