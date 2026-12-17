using System.Collections.Generic;
using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using UnityEditor;
using UnityEngine;
using static DragonflyHunter.EditorTools.SceneBuildUtils;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// The praying mantis body, laid out like the dragonfly and moth models (a "Model" child with Thorax, Head, Abdomen
    /// and WingPivot L/R wings) so <see cref="PartLooks"/> can put the same part sockets on it: eyes on the head,
    /// mandibles under it, forelegs at the front of the thorax and the abdomen behind. The model is pitched up into the
    /// mantis's upright stance, and its forelegs come from the worn part (Grasping or Raptorial Forelegs), not the body.
    /// </summary>
    public static class MantisBuilder
    {
        /// <summary>How far the body is raised at the front, in degrees: the praying pose.</summary>
        public const float StancePitch = 32f;

        public static Material BodyMaterial => MakeMaterial("MantisBody", new Color(0.45f, 0.70f, 0.25f));
        public static Material WingMaterial => MakeMaterial("MantisWing", new Color(0.62f, 0.80f, 0.45f));

        /// <summary>
        /// A long thorax, a wide triangular head and short wings folded flat along the back. <paramref name="size"/>
        /// scales the whole model (a mantis is the marsh's biggest bug).
        /// </summary>
        public static Transform BuildModel(Transform root, Material body, Material wing, float size, float height)
        {
            var model = new GameObject("Model").transform;
            model.SetParent(root, false);
            model.localPosition = new Vector3(0f, height, 0f);
            model.localRotation = Quaternion.Euler(-StancePitch, 0f, 0f);
            model.localScale = Vector3.one * size;

            GameObject thorax = Visual(PrimitiveType.Capsule, model, body, "Thorax");
            thorax.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            thorax.transform.localScale = new Vector3(0.18f, 0.34f, 0.18f);

            GameObject head = Visual(PrimitiveType.Sphere, model, body, "Head");
            head.transform.localPosition = new Vector3(0f, 0.05f, 0.42f);
            head.transform.localScale = new Vector3(0.28f, 0.16f, 0.16f);

            GameObject abdomen = Visual(PrimitiveType.Cube, model, body, "Abdomen");
            abdomen.transform.localPosition = new Vector3(0f, -0.02f, -0.6f);
            abdomen.transform.localScale = new Vector3(0.12f, 0.08f, 0.8f);

            for (int side = -1; side <= 1; side += 2)
            {
                GameObject antenna = Visual(PrimitiveType.Cube, model, body, "Antenna");
                antenna.transform.localPosition = new Vector3(side * 0.05f, 0.1f, 0.55f);
                antenna.transform.localRotation = Quaternion.Euler(-40f, side * 18f, 0f);
                antenna.transform.localScale = new Vector3(0.012f, 0.012f, 0.22f);
            }

            var fore = new List<Transform>();
            var hind = new List<Transform>();
            fore.Add(MakeWing(model, wing, -1f, 0.0f));
            fore.Add(MakeWing(model, wing, 1f, 0.0f));
            hind.Add(MakeWing(model, wing, -1f, -0.12f));
            hind.Add(MakeWing(model, wing, 1f, -0.12f));
            // Folded wings hardly move: a slow shiver, not a flight beat.
            var flap = model.gameObject.AddComponent<WingFlap>();
            SetRefArray(flap, "foreWings", fore);
            SetRefArray(flap, "hindWings", hind);
            var so = new SerializedObject(flap);
            so.FindProperty("flapsPerSecond").floatValue = 1.5f;
            so.FindProperty("amplitudeDegrees").floatValue = 6f;
            so.ApplyModifiedPropertiesWithoutUndo();
            model.gameObject.AddComponent<CreatureMeshSkin>().Configure(CreatureKind.Mantis);
            return model;
        }

        private static Transform MakeWing(Transform model, Material mat, float side, float z)
        {
            var pivot = new GameObject(side < 0 ? "WingPivotL" : "WingPivotR").transform;
            pivot.SetParent(model, false);
            pivot.localPosition = new Vector3(side * 0.06f, 0.1f, z);
            GameObject blade = Visual(PrimitiveType.Cube, pivot, mat, "Wing");
            blade.transform.localPosition = new Vector3(side * 0.3f, 0f, 0f);
            blade.transform.localScale = new Vector3(0.6f, 0.01f, 0.18f);
            return pivot;
        }
    }
}
