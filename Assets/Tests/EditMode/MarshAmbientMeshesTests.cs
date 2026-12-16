using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class MarshAmbientMeshesTests
    {
        private static MarshLayout Generate(int seed) => MarshGenerator.Generate(seed, new MarshGenTuning());

        [Test]
        public void OuterBankMeetsTheMarshEdgeWithNoGap()
        {
            MarshHeightField field = Generate(42).Terrain;
            Mesh bank = MarshAmbientMeshes.OuterBank(field, 14f, 4.5f, 600f, MarshMeshes.GrainTile);
            try
            {
                var vertices = new HashSet<Vector3>(bank.vertices);
                for (int x = 0; x < field.CountX; x++)
                {
                    AssertHas(vertices, field, x, 0);
                    AssertHas(vertices, field, x, field.CountZ - 1);
                }
                for (int z = 0; z < field.CountZ; z++)
                {
                    AssertHas(vertices, field, 0, z);
                    AssertHas(vertices, field, field.CountX - 1, z);
                }
            }
            finally
            {
                Object.DestroyImmediate(bank);
            }
        }

        [Test]
        public void OuterBankLeavesTheMarshOpenFacesUpAndRisesOutside()
        {
            MarshLayout layout = Generate(7);
            MarshHeightField field = layout.Terrain;
            Mesh bank = MarshAmbientMeshes.OuterBank(field, 14f, 4.5f, 600f, MarshMeshes.GrainTile);
            try
            {
                Vector3[] v = bank.vertices;
                int[] t = bank.triangles;
                Assert.Greater(t.Length, 0);
                Rect inner = Rect.MinMaxRect(field.Origin.x, field.Origin.y,
                    field.Origin.x + (field.CountX - 1) * field.Spacing, field.Origin.y + (field.CountZ - 1) * field.Spacing);
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                    Vector3 mid = (a + b + c) / 3f;
                    Assert.IsFalse(mid.x > inner.xMin && mid.x < inner.xMax && mid.z > inner.yMin && mid.z < inner.yMax,
                        "a bank triangle covers the marsh at " + mid);
                    Assert.Greater(Vector3.Cross(b - a, c - a).y, 0f, "bank faces up");
                }
                float farthest = 0f;
                foreach (Vector3 p in v)
                {
                    float past = Mathf.Max(inner.xMin - p.x, p.x - inner.xMax, inner.yMin - p.z, p.z - inner.yMax);
                    farthest = Mathf.Max(farthest, past);
                    if (past >= 14f) Assert.That(p.y, Is.InRange(4.5f * 0.84f, 4.5f * 1.16f), "bank top at " + p);
                }
                Assert.AreEqual(600f, farthest, 1e-2f);
            }
            finally
            {
                Object.DestroyImmediate(bank);
            }
        }

        [Test]
        public void LilyPadMeshesFaceUpAndRepeat()
        {
            MarshLayout layout = Generate(1337);
            MarshAmbientLayout ambient = MarshAmbientPlanner.Plan(layout, new MarshAmbientTuning());
            Mesh a = MarshAmbientMeshes.LilyPads(ambient.LilyPads, false);
            Mesh b = MarshAmbientMeshes.LilyPads(ambient.LilyPads, false);
            try
            {
                CollectionAssert.AreEqual(a.vertices, b.vertices);
                Vector3[] v = a.vertices;
                int[] t = a.triangles;
                for (int i = 0; i < t.Length; i += 3)
                    Assert.Greater(Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).y, 0f, "pad faces up");
            }
            finally
            {
                Object.DestroyImmediate(a);
                Object.DestroyImmediate(b);
            }
        }

        [Test]
        public void GlowStemsAndCapsComeFromTheSameDraws()
        {
            var spots = new List<MarshGlowSpot>
            {
                new MarshGlowSpot(new Vector3(1f, 0f, 2f), MarshGlowKind.Fungus),
                new MarshGlowSpot(new Vector3(-3f, 0.4f, 5f), MarshGlowKind.Bulb),
            };
            Mesh stems = MarshAmbientMeshes.Fungus(spots, 9, false);
            Mesh caps = MarshAmbientMeshes.Fungus(spots, 9, true);
            Mesh again = MarshAmbientMeshes.Fungus(spots, 9, true);
            Mesh bulbs = MarshAmbientMeshes.Bulbs(spots, 9, true);
            try
            {
                Assert.Greater(stems.vertexCount, 0);
                CollectionAssert.AreEqual(caps.vertices, again.vertices);
                // Every cap sits above the fungus spot, on its stem; bulbs only at the bulb spot.
                foreach (Vector3 p in caps.vertices) Assert.Less(Vector2.Distance(new Vector2(p.x, p.z), new Vector2(1f, 2f)), 1.5f);
                foreach (Vector3 p in bulbs.vertices) Assert.Less(Vector2.Distance(new Vector2(p.x, p.z), new Vector2(-3f, 5f)), 1.5f);
            }
            finally
            {
                Object.DestroyImmediate(stems);
                Object.DestroyImmediate(caps);
                Object.DestroyImmediate(again);
                Object.DestroyImmediate(bulbs);
            }
        }

        private static void AssertHas(HashSet<Vector3> vertices, MarshHeightField field, int x, int z)
        {
            var p = new Vector3(field.Origin.x + x * field.Spacing, field[x, z], field.Origin.y + z * field.Spacing);
            Assert.IsTrue(vertices.Contains(p), $"no bank vertex on the marsh edge at {p}");
        }
    }
}
