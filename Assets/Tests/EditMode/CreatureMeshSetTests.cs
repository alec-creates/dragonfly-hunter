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
    }
}
