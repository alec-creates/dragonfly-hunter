using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class CreatureEditorPaintTests
    {
        [Test]
        public void SplitsTheBodyIntoBaseAndBellySubmeshesWithoutLosingFaces()
        {
            Mesh mesh = CreatureBodyMeshBuilder.Build(CreatureTemplate.SpineFor(SpeciesId.Dragonfly));
            try
            {
                int before = mesh.triangles.Length / 3;
                int accent = CreatureBodyPaint.SplitAccent(mesh);
                Assert.AreEqual(2, mesh.subMeshCount);
                int body = mesh.GetTriangles(0).Length / 3;
                Assert.AreEqual(accent, mesh.GetTriangles(1).Length / 3);
                Assert.AreEqual(before, body + accent);
                Assert.Greater(accent, 0);
                Assert.Greater(body, accent, "the back and sides are bigger than the belly band");
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void BellyFacesFaceDownAndBaseFacesUpOnALevelBody()
        {
            Mesh mesh = CreatureBodyMeshBuilder.Build(CreatureTemplate.SpineFor(SpeciesId.Moth));
            try
            {
                CreatureBodyPaint.SplitAccent(mesh);
                var normals = new List<Vector3>();
                mesh.GetNormals(normals);
                int[] belly = mesh.GetTriangles(1);
                float bellyY = 0f;
                for (int i = 0; i < belly.Length; i++) bellyY += normals[belly[i]].y;
                Assert.Less(bellyY / belly.Length, -0.3f);
                int[] back = mesh.GetTriangles(0);
                float backY = 0f;
                for (int i = 0; i < back.Length; i++) backY += normals[back[i]].y;
                Assert.Greater(backY / back.Length, 0f);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void SplittingTwiceKeepsTheSameFaces()
        {
            Mesh mesh = CreatureBodyMeshBuilder.Build(CreatureTemplate.SpineFor(SpeciesId.PrayingMantis));
            try
            {
                int first = CreatureBodyPaint.SplitAccent(mesh);
                int second = CreatureBodyPaint.SplitAccent(mesh);
                Assert.AreEqual(first, second);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void BellyBandBounds()
        {
            Assert.IsTrue(CreatureBodyPaint.IsBelly(0.5f));
            Assert.IsFalse(CreatureBodyPaint.IsBelly(0f));
            Assert.IsFalse(CreatureBodyPaint.IsBelly(0.95f));
        }
    }
}
