using System.Collections.Generic;
using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// One placed part in the creature editor, built from faceted primitives in the shape <see cref="PartLookStyles"/>
    /// gives its look id (the same look vocabulary as <see cref="PartLooks"/>, laid out for a free surface mount instead of
    /// a fixed socket). Local frame: +Y out of the body along the surface normal, +Z toward the head. A mirror copy flips
    /// X (built into the pieces, so colliders never see a negative scale). Colours go on through a <see cref="MaterialPropertyBlock"/> per renderer so every part can be painted on its own.
    /// </summary>
    public sealed class CreaturePartVisual : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");

        private struct Piece
        {
            public Renderer Renderer;
            public Collider Collider;
            public bool Accent;
        }

        private readonly List<Piece> pieces = new List<Piece>();
        // Leg bones (Forelegs only): pieces laid along each bone's +Z, re-fitted to the bone's length on every pose.
        private struct BonePart
        {
            public Transform Transform;
            public float Along;
            public Vector3 Offset;
            public Vector3 Size;
            public bool Stretch;
        }

        private readonly List<BonePart> femurPieces = new List<BonePart>();
        private readonly List<BonePart> tibiaPieces = new List<BonePart>();
        private Transform femurBone;
        private Transform tibiaBone;
        private Transform kneeJoint;
        private MaterialPropertyBlock block;
        private PartLookStyle style;
        private Color primary;
        private Color accent;
        private float highlight = -1f;
        private bool pickable = true;

        /// <summary>Index of the attachment in the blueprint this visual shows.</summary>
        public int SourceIndex { get; private set; }

        /// <summary>True for the reflected half of a mirrored pair.</summary>
        public bool IsMirrorCopy { get; private set; }

        /// <summary>The catalog slot the part fills (drives its animation in the Animate tab).</summary>
        public PartSlot Slot { get; private set; }

        /// <summary>
        /// Builds the part under <paramref name="parent"/>. <paramref name="pickable"/> gives every piece a collider for the
        /// editor's picking; leave it false on a bug in play, where a collider would join the bug's own physics.
        /// </summary>
        public static CreaturePartVisual Create(Transform parent, in PartPlacement placement, Material material, float bodyScale, bool pickable = true)
        {
            CatalogPart part = PartCatalog.Get(placement.PartId);
            var go = new GameObject(part != null ? part.Name : placement.PartId);
            go.transform.SetParent(parent, false);
            var visual = go.AddComponent<CreaturePartVisual>();
            visual.SourceIndex = placement.SourceIndex;
            visual.IsMirrorCopy = placement.IsMirrorCopy;
            visual.pickable = pickable;
            visual.style = PartLookStyles.For(part?.LookId);
            visual.Slot = part != null ? part.Slot : PartSlot.Coloration;
            visual.Build(part != null ? part.Slot : PartSlot.Coloration, material, bodyScale);
            visual.SetColors(placement.UseCustomColor, placement.Color);
            return visual;
        }

        /// <summary>Puts the part at <paramref name="pose"/> (body space) at <paramref name="scale"/>.</summary>
        public void Place(Pose pose, float scale)
        {
            transform.SetLocalPositionAndRotation(pose.position, pose.rotation);
            transform.localScale = Vector3.one * scale;
        }

        /// <summary>The part's own look colours, or <paramref name="custom"/> (with a darker accent) when painted.</summary>
        public void SetColors(bool useCustom, Color32 custom)
        {
            primary = useCustom ? (Color)custom : style.Color;
            accent = useCustom ? Color.Lerp(custom, Color.black, 0.45f) : style.Accent;
            primary.a = accent.a = 1f;
            highlight = -1f;
            Paint(0f);
        }

        /// <summary>Brightens the part by <paramref name="amount"/> (0 to 1) to show it is selected.</summary>
        public void Highlight(float amount)
        {
            if (Mathf.Abs(amount - highlight) < 0.01f) return;
            Paint(amount);
        }

        /// <summary>Distance along <paramref name="ray"/> to this part, or false when the ray misses every piece.</summary>
        public bool Raycast(Ray ray, out float distance)
        {
            distance = float.PositiveInfinity;
            for (int i = 0; i < pieces.Count; i++)
                if (pieces[i].Collider != null && pieces[i].Collider.Raycast(ray, out RaycastHit hit, 1000f) && hit.distance < distance)
                    distance = hit.distance;
            return distance < float.PositiveInfinity;
        }

        private void Paint(float lift)
        {
            highlight = lift;
            block ??= new MaterialPropertyBlock();
            for (int i = 0; i < pieces.Count; i++)
            {
                Color c = pieces[i].Accent ? accent : primary;
                if (lift > 0f) c = Color.Lerp(c, Color.white, lift * 0.45f);
                pieces[i].Renderer.GetPropertyBlock(block);
                block.SetColor(BaseColorId, c);
                block.SetColor(ColorId, c);
                block.SetFloat(SmoothnessId, 0.22f + style.Metal * 0.45f);
                block.SetFloat(MetallicId, style.Metal * 0.5f);
                pieces[i].Renderer.SetPropertyBlock(block);
            }
        }

        // ---------- Shapes ----------

        private void Build(PartSlot slot, Material material, float u)
        {
            switch (slot)
            {
                case PartSlot.Wings: BuildWing(material, u); break;
                case PartSlot.Eyes: BuildEye(material, u); break;
                case PartSlot.Mouth: BuildMouth(material, u); break;
                case PartSlot.Forelegs: BuildLeg(material, u); break;
                case PartSlot.Abdomen: BuildAbdomen(material, u); break;
                default: BuildPattern(material, u); break;
            }
        }

        private void BuildWing(Material m, float u)
        {
            float span = 0.85f * style.Length * u;
            float chord = 0.22f * style.Width * u;
            float thick = 0.012f * u;
            // Swept back (tip toward the tail) and lifted a little above the body's side.
            var pivot = new GameObject("WingPivot").transform;
            pivot.SetParent(transform, false);
            pivot.localRotation = Quaternion.Euler(-Mathf.Clamp(style.Angle, 0f, 70f) - 6f, 0f, 0f);
            Add(PrimitiveType.Cube, pivot, m, false, new Vector3(0f, span * 0.5f, 0f), new Vector3(thick, span, chord));
            switch (style.Shape)
            {
                case PartLookShape.EdgedWing:
                    Add(PrimitiveType.Cube, pivot, m, true, new Vector3(0f, span * 0.5f, chord * 0.45f), new Vector3(thick * 1.6f, span * 1.02f, chord * 0.14f));
                    break;
                case PartLookShape.PointedWing:
                    Add(PrimitiveType.Cube, pivot, m, true, new Vector3(0f, span * 0.97f, -chord * 0.1f), new Vector3(thick * 1.4f, chord * 0.55f, chord * 0.55f),
                        Quaternion.Euler(45f, 0f, 0f));
                    break;
                case PartLookShape.FringedWing:
                    for (int f = 0; f < 5; f++)
                        Add(PrimitiveType.Cube, pivot, m, true, new Vector3(0f, span * (0.12f + f * 0.19f), -chord * 0.55f), new Vector3(thick * 1.2f, span * 0.08f, chord * 0.3f));
                    break;
                default:
                    Add(PrimitiveType.Cube, pivot, m, true, new Vector3(0f, span * 0.48f, chord * 0.12f), new Vector3(thick * 1.5f, span * 0.92f, chord * 0.06f));
                    break;
            }
        }

        private void BuildEye(Material m, float u)
        {
            float size = 0.34f * style.Length * u;
            switch (style.Shape)
            {
                case PartLookShape.StalkEyes:
                    Add(PrimitiveType.Cube, transform, m, true, new Vector3(0f, size * 0.6f, 0f), new Vector3(size * 0.22f, size * 1.2f, size * 0.22f));
                    Add(PrimitiveType.Sphere, transform, m, false, new Vector3(0f, size * 1.3f, 0f), Vector3.one * size * 0.8f);
                    break;
                case PartLookShape.BrowEyes:
                    Add(PrimitiveType.Sphere, transform, m, false, new Vector3(0f, size * 0.2f, 0f), new Vector3(size * 1.1f, size * 0.62f, size * 0.95f));
                    Add(PrimitiveType.Cube, transform, m, true, new Vector3(0f, size * 0.48f, size * 0.12f), new Vector3(size * 1.2f, size * 0.18f, size * 0.62f),
                        Quaternion.Euler(-12f, 0f, 0f));
                    break;
                case PartLookShape.CornerEyes:
                    Add(PrimitiveType.Sphere, transform, m, false, new Vector3(0f, size * 0.25f, 0f), new Vector3(size, size * 0.9f, size * 1.1f));
                    break;
                default:
                    Add(PrimitiveType.Sphere, transform, m, false, new Vector3(0f, size * 0.25f, 0f), Vector3.one * size);
                    // A dark catch spot on the front, so a single eye reads as an eye from any side.
                    Add(PrimitiveType.Sphere, transform, m, true, new Vector3(0f, size * 0.42f, size * 0.32f), Vector3.one * size * 0.32f);
                    break;
            }
        }

        private void BuildMouth(Material m, float u)
        {
            float length = 1.6f * style.Length * u;
            float width = Mathf.Max(0.012f * u, 1.6f * style.Width * u);
            switch (style.Shape)
            {
                case PartLookShape.Coil:
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * 80f * Mathf.Deg2Rad;
                        Add(PrimitiveType.Sphere, transform, m, i == 3, new Vector3(0f, (1f - Mathf.Cos(a)) * length * 0.5f, Mathf.Sin(a) * length * 0.5f),
                            Vector3.one * width * 1.6f);
                    }
                    break;
                case PartLookShape.Tube:
                {
                    float tilt = Mathf.Clamp(style.Angle, 5f, 80f) * Mathf.Deg2Rad;
                    Vector3 dir = new Vector3(0f, Mathf.Sin(tilt), Mathf.Cos(tilt));
                    Add(PrimitiveType.Cube, transform, m, false, dir * length * 0.5f, new Vector3(width, width, length), Quaternion.LookRotation(dir, Vector3.up));
                    Add(PrimitiveType.Sphere, transform, m, true, dir * length, Vector3.one * width * 1.5f);
                    break;
                }
                default:
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float a = Mathf.Clamp(style.Angle, 5f, 60f) * Mathf.Deg2Rad;
                        Vector3 dir = new Vector3(s * Mathf.Sin(a) * 0.6f, 0.35f, Mathf.Cos(a)).normalized;
                        Add(PrimitiveType.Cube, transform, m, false, new Vector3(s * width * 0.9f, 0f, 0f) + dir * length * 0.5f, new Vector3(width, width * 0.7f, length),
                            Quaternion.LookRotation(dir, Vector3.up));
                        Add(PrimitiveType.Cube, transform, m, true, new Vector3(s * width * 0.9f, 0f, 0f) + dir * length * 0.95f, new Vector3(width * 1.1f, width * 0.5f, length * 0.2f),
                            Quaternion.LookRotation(new Vector3(-s * 0.8f, 0f, 0.6f), Vector3.up));
                    }
                    break;
            }
        }

        // A leg is two posable bones (femur, tibia) and a knee joint so the editor can reach its foot to the floor at any
        // body height (CreatureLegGrounding). Each bone's pieces are laid along its +Z and re-fitted on every pose.
        private void BuildLeg(Material m, float u)
        {
            float length = 1.4f * style.Length * u;
            float width = Mathf.Max(0.012f * u, 1.4f * style.Width * u);
            bool raptor = style.Shape == PartLookShape.RaptorLegs;
            femurBone = Bone("Femur");
            tibiaBone = Bone("Tibia");

            float thick = raptor ? 1.15f : 1f;
            BonePiece(femurPieces, femurBone, PrimitiveType.Cube, m, false, 0.5f, Vector3.zero, new Vector3(width * thick, width * thick * (raptor ? 1.4f : 1f), 1f), true);
            kneeJoint = Add(PrimitiveType.Sphere, transform, m, false, Vector3.zero, Vector3.one * width * 1.5f);
            BonePiece(tibiaPieces, tibiaBone, PrimitiveType.Cube, m, true, 0.5f, Vector3.zero, new Vector3(width * 0.8f, width * 0.8f, 1f), true);
            switch (style.Shape)
            {
                case PartLookShape.RaptorLegs:
                    // Raptorial: a row of spikes under the thick femur.
                    for (int k = 0; k < 3; k++)
                        BonePiece(femurPieces, femurBone, PrimitiveType.Cube, m, true, 0.35f + k * 0.2f, new Vector3(0f, -width * 0.9f, 0f), new Vector3(width * 0.3f, width * 0.9f, width * 0.3f), false);
                    break;
                case PartLookShape.HookedLegs:
                    BonePiece(tibiaPieces, tibiaBone, PrimitiveType.Cube, m, true, 1f, new Vector3(0f, 0f, length * 0.05f), new Vector3(width * 1.1f, width * 1.1f, length * 0.14f), false);
                    break;
                default:
                    // Spines along the leg (the dragonfly basket, or bristles on any other plain leg).
                    for (int k = 1; k <= 2; k++)
                        BonePiece(tibiaPieces, tibiaBone, PrimitiveType.Cube, m, true, 0.3f * k, new Vector3(0f, width * 0.6f, 0f), new Vector3(width * 0.35f, width * 1.4f, width * 0.35f), false);
                    break;
            }
            BonePiece(tibiaPieces, tibiaBone, PrimitiveType.Sphere, m, true, 1f, Vector3.zero, Vector3.one * width * 1.05f, false);

            // Rest shape before any grounding (palette thumbnails): out from the body, then forward and down.
            float reach = Mathf.Clamp(style.Angle, 10f, 80f) * Mathf.Deg2Rad;
            Vector3 knee = new Vector3(0f, Mathf.Cos(reach), Mathf.Sin(reach)).normalized * length * 0.5f;
            PoseLegLocal(knee, knee + new Vector3(0f, 0.3f, 1f).normalized * length * 0.55f);
        }

        /// <summary>True for a leg (the Forelegs slot): its bones can be posed with <see cref="PoseLeg"/>.</summary>
        public bool IsLeg => femurBone != null;

        /// <summary>Fits the leg's bones to a solved pose (world space): hip at this part's pivot, then knee, then foot.</summary>
        public void PoseLeg(in CreatureLegPose pose)
        {
            if (!IsLeg) return;
            PoseLegLocal(transform.InverseTransformPoint(pose.Knee), transform.InverseTransformPoint(pose.Foot));
        }

        private void PoseLegLocal(Vector3 knee, Vector3 foot)
        {
            FitBone(femurBone, femurPieces, Vector3.zero, knee);
            FitBone(tibiaBone, tibiaPieces, knee, foot);
            kneeJoint.localPosition = knee;
        }

        private static void FitBone(Transform bone, List<BonePart> bits, Vector3 from, Vector3 to)
        {
            Vector3 span = to - from;
            float length = span.magnitude;
            bone.localPosition = from;
            if (length > 1e-6f)
            {
                Vector3 dir = span / length;
                Vector3 up = Mathf.Abs(Vector3.Dot(dir, Vector3.up)) > 0.98f ? Vector3.forward : Vector3.up;
                bone.localRotation = Quaternion.LookRotation(dir, up);
            }
            for (int i = 0; i < bits.Count; i++)
            {
                BonePart b = bits[i];
                b.Transform.localPosition = b.Offset + Vector3.forward * (b.Along * length);
                b.Transform.localScale = b.Stretch ? new Vector3(b.Size.x, b.Size.y, Mathf.Max(1e-4f, b.Size.z * length)) : b.Size;
            }
        }

        private Transform Bone(string name)
        {
            var bone = new GameObject(name).transform;
            bone.SetParent(transform, false);
            return bone;
        }

        private void BonePiece(List<BonePart> into, Transform bone, PrimitiveType type, Material m, bool accent, float along, Vector3 offset, Vector3 size, bool stretch)
        {
            Transform t = Add(type, bone, m, accent, offset, size);
            into.Add(new BonePart { Transform = t, Along = along, Offset = offset, Size = size, Stretch = stretch });
        }

        private void BuildAbdomen(Material m, float u)
        {
            float length = 0.9f * style.Length * u;
            float width = style.Width * u;
            switch (style.Shape)
            {
                case PartLookShape.Plump:
                {
                    var size = new Vector3(0.2f * width, 0.18f * width, 0.45f * length);
                    Add(PrimitiveType.Sphere, transform, m, false, new Vector3(0f, size.y * 0.3f, -size.z * 0.4f), size);
                    for (int i = 0; i < 3; i++)
                        Add(PrimitiveType.Sphere, transform, m, true, new Vector3(0f, size.y * 0.72f, -size.z * (0.1f + i * 0.25f)),
                            new Vector3(size.x * 0.7f, size.y * 0.2f, size.z * 0.1f));
                    break;
                }
                case PartLookShape.Leaf:
                    Add(PrimitiveType.Cube, transform, m, false, new Vector3(0f, 0.012f * u, -0.4f * length), new Vector3(0.07f * width, 0.02f * u, 0.8f * length));
                    Add(PrimitiveType.Cube, transform, m, true, new Vector3(0f, 0.022f * u, -0.4f * length), new Vector3(0.008f * u, 0.006f * u, 0.78f * length));
                    break;
                default:
                {
                    float thick = Mathf.Max(0.02f * u, 0.07f * width);
                    float span = 1.1f * length;
                    Add(PrimitiveType.Cube, transform, m, false, new Vector3(0f, thick * 0.4f, -span * 0.5f), new Vector3(thick, thick, span));
                    int bands = style.Shape == PartLookShape.Banded ? 4 : 1;
                    for (int i = 0; i < bands; i++)
                    {
                        float z = bands == 1 ? -span * 0.97f : -span * (0.2f + i * 0.2f);
                        Add(PrimitiveType.Cube, transform, m, true, new Vector3(0f, thick * 0.4f, z), new Vector3(thick * 1.14f, thick * 1.14f, span * 0.06f));
                    }
                    break;
                }
            }
        }

        private void BuildPattern(Material m, float u)
        {
            float size = 0.18f * u;
            Add(PrimitiveType.Sphere, transform, m, false, Vector3.zero, new Vector3(size, size * 0.14f, size * 1.25f));
            switch (style.Shape)
            {
                case PartLookShape.Spots:
                    Add(PrimitiveType.Sphere, transform, m, true, new Vector3(size * 0.18f, size * 0.05f, size * 0.25f), new Vector3(size * 0.32f, size * 0.12f, size * 0.32f));
                    Add(PrimitiveType.Sphere, transform, m, true, new Vector3(-size * 0.15f, size * 0.05f, -size * 0.28f), new Vector3(size * 0.26f, size * 0.12f, size * 0.26f));
                    break;
                case PartLookShape.Eyespots:
                    Add(PrimitiveType.Sphere, transform, m, true, new Vector3(0f, size * 0.04f, 0f), new Vector3(size * 0.6f, size * 0.12f, size * 0.6f));
                    Add(PrimitiveType.Sphere, transform, m, false, new Vector3(0f, size * 0.08f, 0f), new Vector3(size * 0.28f, size * 0.12f, size * 0.28f));
                    break;
                case PartLookShape.Veins:
                    Add(PrimitiveType.Cube, transform, m, true, new Vector3(0f, size * 0.05f, 0f), new Vector3(size * 0.08f, size * 0.08f, size * 1.2f));
                    Add(PrimitiveType.Cube, transform, m, true, new Vector3(0f, size * 0.05f, 0f), new Vector3(size * 0.9f, size * 0.08f, size * 0.08f));
                    break;
                default:
                    Add(PrimitiveType.Sphere, transform, m, true, new Vector3(0f, size * 0.05f, 0f), new Vector3(size * 0.45f, size * 0.12f, size * 0.6f));
                    break;
            }
        }

        private Transform Add(PrimitiveType type, Transform parent, Material material, bool isAccent, Vector3 position, Vector3 scale) =>
            Add(type, parent, material, isAccent, position, scale, Quaternion.identity);

        private Transform Add(PrimitiveType type, Transform parent, Material material, bool isAccent, Vector3 position, Vector3 scale, Quaternion rotation)
        {
            if (IsMirrorCopy)
            {
                // Reflect across the part's left/right plane: x flips, and the rotation's y and z turn the other way.
                position.x = -position.x;
                rotation = new Quaternion(rotation.x, -rotation.y, -rotation.z, rotation.w);
            }
            GameObject go;
            if (pickable) go = GameObject.CreatePrimitive(type);
            else
            {
                go = new GameObject();
                go.AddComponent<MeshFilter>();
                go.AddComponent<MeshRenderer>();
            }
            go.name = isAccent ? "Accent" : "Piece";
            go.GetComponent<MeshFilter>().sharedMesh = LowPolyMesh.Primitive(type);
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(position, rotation);
            go.transform.localScale = scale;
            go.layer = gameObject.layer;
            Renderer renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            // A pickable part keeps its collider for picking in the editor only; nothing there has a rigidbody or touches gameplay.
            pieces.Add(new Piece { Renderer = renderer, Collider = go.GetComponent<Collider>(), Accent = isAccent });
            return go.transform;
        }
    }
}
