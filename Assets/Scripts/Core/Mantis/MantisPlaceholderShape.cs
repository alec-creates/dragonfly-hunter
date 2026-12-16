using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The placeholder praying mantis as data, so the runtime builder stays a loop and the layout can be tested without
    /// a scene. It follows the Editor's NPC mantis (<c>MantisBuilder</c>) and the dragonfly and moth models: a
    /// "Model" pitched up into the praying stance with Thorax, Head, Abdomen and WingPivotL/R, which is where
    /// <c>PartLooks</c> puts the worn parts' sockets. The forelegs come from the worn part, so this body has none;
    /// it adds four walking legs, since a mantis walks. The nymph wears no parts, so it carries its own small forelegs. Parents are always listed before their children.
    /// Replace it with a real model by giving the controller a model child; the builder then does nothing.
    /// <see cref="NymphParts"/> is the wingless nymph: the same body plan, smaller, lower and with the abdomen curled up.
    /// </summary>
    public static class MantisPlaceholderShape
    {
        public const string ModelName = "Model";
        /// <summary>Degrees the front of the body is raised: the praying pose.</summary>
        public const float StancePitch = 32f;
        /// <summary>Model scale: the mantis is the marsh's biggest bug.</summary>
        public const float Size = 1.3f;
        /// <summary>Height of the model's centre above the body's root, in metres.</summary>
        public const float ModelHeight = 0.45f;

        /// <summary>The nymph's model scale: about a third of the adult's length.</summary>
        public const float NymphSize = 0.45f;
        /// <summary>The nymph crouches lower than the adult's praying stance.</summary>
        public const float NymphStancePitch = 18f;
        /// <summary>Height of the nymph model's centre above the body's root, in metres.</summary>
        public const float NymphModelHeight = 0.16f;

        private static readonly MantisShapePart[] parts = Build(false);
        private static readonly MantisShapePart[] nymphParts = Build(true);

        public static IReadOnlyList<MantisShapePart> Parts => parts;
        public static IReadOnlyList<MantisShapePart> NymphParts => nymphParts;

        private static MantisShapePart[] Build(bool nymph)
        {
            // A nymph's abdomen curls up over its back, which is how a mantis nymph is told from the adult at a glance.
            MantisShapePart abdomen = nymph
                ? Solid("Abdomen", MantisShapeKind.Cube, new Vector3(0f, 0.1f, -0.5f), new Vector3(-35f, 0f, 0f), new Vector3(0.14f, 0.1f, 0.55f))
                : Solid("Abdomen", MantisShapeKind.Cube, new Vector3(0f, -0.02f, -0.6f), Vector3.zero, new Vector3(0.12f, 0.08f, 0.8f));
            var list = new List<MantisShapePart>
            {
                Solid("Thorax", MantisShapeKind.Capsule, new Vector3(0f, 0f, 0f), new Vector3(90f, 0f, 0f), new Vector3(0.18f, 0.34f, 0.18f)),
                Solid("Head", MantisShapeKind.Sphere, new Vector3(0f, 0.05f, 0.42f), Vector3.zero, new Vector3(0.28f, 0.16f, 0.16f)),
                abdomen,
            };

            for (int side = -1; side <= 1; side += 2)
            {
                string s = side < 0 ? "L" : "R";
                list.Add(Solid("Antenna" + s, MantisShapeKind.Cube, new Vector3(side * 0.05f, 0.1f, 0.55f),
                    new Vector3(-40f, side * 18f, 0f), new Vector3(0.012f, 0.012f, 0.22f)));

                if (nymph)
                {
                    // No wings yet, but it hunts from birth: small raptorial forelegs folded under the head.
                    list.Add(Solid("Foreleg" + s, MantisShapeKind.Cube, new Vector3(side * 0.07f, -0.08f, 0.36f),
                        new Vector3(35f, 0f, 0f), new Vector3(0.035f, 0.035f, 0.24f)));
                }
                else
                {
                    string pivot = "WingPivot" + s;
                    list.Add(new MantisShapePart(pivot, null, MantisShapeKind.Pivot, MantisShapeRole.Wing,
                        new Vector3(side * 0.06f, 0.1f, 0f), Vector3.zero, Vector3.one));
                    list.Add(new MantisShapePart("Wing" + s, pivot, MantisShapeKind.Cube, MantisShapeRole.Wing,
                        new Vector3(side * 0.3f, 0f, 0f), Vector3.zero, new Vector3(0.6f, 0.01f, 0.18f)));
                }

                // Middle and hind legs splay out and down. The model is pitched back, so the hind legs reach further down.
                list.Add(Leg("LegMid" + s, side, -0.08f, 0.33f));
                list.Add(Leg("LegHind" + s, side, -0.32f, 0.48f));
            }
            return list.ToArray();
        }

        private static MantisShapePart Solid(string name, MantisShapeKind kind, Vector3 position, Vector3 euler, Vector3 scale) =>
            new MantisShapePart(name, null, kind, MantisShapeRole.Body, position, euler, scale);

        private static MantisShapePart Leg(string name, int side, float z, float length) =>
            new MantisShapePart(name, null, MantisShapeKind.Cube, MantisShapeRole.Body,
                new Vector3(side * 0.16f, -length * 0.5f, z), new Vector3(0f, 0f, side * -35f), new Vector3(0.02f, length, 0.02f));
    }
}
