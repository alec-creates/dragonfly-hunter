using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class CreatureMeshSetTests
    {
        [Test]
        public void PieceMeshFindsTheWornPartByNameForTheRightCreature()
        {
            var set = ScriptableObject.CreateInstance<CreatureMeshSet>();
            var abdomen = new Mesh();
            var foreleg = new Mesh();
            try
            {
                set.Set(
                    new[] { new CreatureMeshSet.Part { path = "Abdomen", mesh = abdomen, partPiece = "Abdomen" }, new CreatureMeshSet.Part { path = "Head", mesh = foreleg } },
                    new[] { new CreatureMeshSet.Part { path = "ForelegL|ForelegR", mesh = foreleg, partPiece = "Foreleg" } });
                Assert.AreSame(abdomen, set.PieceMesh(CreatureKind.Dragonfly, "Abdomen"));
                Assert.IsNull(set.PieceMesh(CreatureKind.Dragonfly, "Foreleg"));
                Assert.IsNull(set.PieceMesh(CreatureKind.Dragonfly, ""), "a part with no piece name is never a worn piece");
                Assert.AreSame(foreleg, set.PieceMesh(CreatureKind.Mantis, "Foreleg"));
                Assert.IsNull(set.PieceMesh(CreatureKind.None, "Abdomen"));
                Assert.AreEqual(0, set.For(CreatureKind.None).Length);
            }
            finally
            {
                Object.DestroyImmediate(set);
                Object.DestroyImmediate(abdomen);
                Object.DestroyImmediate(foreleg);
            }
        }

        [Test]
        public void TheShippedSetDressesBothCreaturesWithLowPolyMeshes()
        {
            CreatureMeshSet set = CreatureMeshSet.Load();
            Assert.IsNotNull(set, "Resources/CreatureMeshes is built by Apply Style B Creatures");
            foreach (CreatureKind kind in new[] { CreatureKind.Dragonfly, CreatureKind.Mantis })
            {
                int tris = 0;
                foreach (CreatureMeshSet.Part part in set.For(kind))
                {
                    Assert.IsNotNull(part.mesh, $"{kind} {part.path}");
                    tris += part.mesh.triangles.Length / 3;
                }
                Assert.Greater(tris, 100, kind.ToString());
                Assert.Less(tris, 3000, $"{kind} stays under the low poly budget");
            }
        }

        [Test]
        public void TheShippedSplitPiecesLieOnTheirJoints()
        {
            CreatureMeshSet set = CreatureMeshSet.Load();
            foreach (CreatureKind kind in new[] { CreatureKind.Dragonfly, CreatureKind.Mantis })
            {
                Assert.IsTrue(set.HasSplitLegs(kind), $"{kind} legs");
                Assert.IsTrue(set.HasSplitAbdomen(kind), $"{kind} abdomen");
                Assert.IsNull(set.SplitProblem(kind));
            }
        }

        [Test]
        public void ApplySwapsThePiecesAndAddsTheDragonflysLegs()
        {
            var model = new GameObject("Model").transform;
            try
            {
                foreach (string name in new[] { "Thorax", "Head", "Abdomen" })
                {
                    var piece = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    piece.name = name;
                    piece.transform.SetParent(model, false);
                }
                int changed = CreatureSkin.Apply(model, CreatureKind.Dragonfly);
                Assert.GreaterOrEqual(changed, 4);
                Assert.AreEqual("Head", model.Find("Head").GetComponent<MeshFilter>().sharedMesh.name);
                Transform legs = model.Find("Legs");
                Assert.IsNotNull(legs, "the walking legs are added");
                Assert.Less(legs.GetComponent<MeshFilter>().sharedMesh.bounds.center.y, 0f, "under the body");
                Assert.IsNull(legs.GetComponent<Collider>(), "added pieces never collide");
            }
            finally
            {
                Object.DestroyImmediate(model.gameObject);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LegsAreOnlySwappedForJointedOnesWhenEveryPieceIsThere(bool complete)
        {
            var model = new GameObject("Model").transform;
            var set = ScriptableObject.CreateInstance<CreatureMeshSet>();
            var mesh = new Mesh();
            try
            {
                new GameObject("Thorax", typeof(MeshFilter), typeof(MeshRenderer)).transform.SetParent(model, false);
                var split = new CreatureMeshSet.Part[CreatureJoints.LegCount * 2];
                for (int i = 0; i < split.Length; i++)
                    split[i] = new CreatureMeshSet.Part
                    {
                        path = CreatureJoints.LegName(i / 2) + (i % 2 == 0 ? CreatureJoints.UpperSuffix : CreatureJoints.LowerSuffix),
                        mesh = complete || i > 0 ? mesh : null,
                    };
                var whole = new CreatureMeshSet.Part { path = CreatureJoints.AllLegs, mesh = mesh, modelSpace = true, addIfMissing = true };
                set.Set(new[] { whole }, null, split);

                CreatureSkin.Apply(model, CreatureKind.Dragonfly, set);

                Assert.AreEqual(!complete, model.Find(CreatureJoints.AllLegs).gameObject.activeSelf, "the legs in one piece");
                Assert.AreEqual(complete, model.Find(split[1].path) != null, "a jointed leg");
                Assert.IsFalse(set.HasSplitAbdomen(CreatureKind.Dragonfly), "no abdomen pieces were given");
            }
            finally
            {
                Object.DestroyImmediate(model.gameObject);
                Object.DestroyImmediate(set);
                Object.DestroyImmediate(mesh);
            }
        }
    }
}
