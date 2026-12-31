using System.Collections.Generic;
using DragonflyHunter.Core;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// What is left of a bug that just died: a copy of its looks that curls up, tumbles down and shrinks away. Looks only:
    /// no collider, script or network identity comes along, and every machine drops its own. A few are kept and used again.
    /// </summary>
    public sealed class BugCorpse : MonoBehaviour
    {
        private const int MaxCorpses = 8;
        private const float LifeSeconds = 1.2f;
        private const float CurlSeconds = 0.4f;
        private const float ShrinkSeconds = 0.35f;
        private const float Gravity = 12f;
        private const float Drag = 1.5f;
        private const float GroundDrag = 10f;
        private const float MaxDrift = 10f;
        private const float MinSpin = 160f;
        private const float MaxSpin = 340f;
        private const float GroundProbe = 40f;
        /// <summary>How far above the ground the body's centre comes to rest, for a model at scale 1.</summary>
        private const float RestHeight = 0.08f;
        /// <summary>Height, in the dragonfly model's space, at which its legs leave the body.</summary>
        private const float LegTop = -0.07f;
        private const float FoldedLegs = 0.35f;
        private const float HipFold = 65f;
        private const float KneeFold = 50f;
        private const float WaistCurl = -55f;
        /// <summary>What each joint of a split abdomen curls on top of the waist.</summary>
        private const float JointCurl = -22f;

        private struct Piece
        {
            public Transform Transform;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
            public Vector3 Position;
            public Vector3 CurledPosition;
            public Quaternion Rotation;
            public Quaternion CurledRotation;
            public Vector3 Scale;
            public Vector3 CurledScale;
        }

        private static readonly List<BugCorpse> pool = new List<BugCorpse>();
        private static readonly List<MeshRenderer> found = new List<MeshRenderer>();
        private static readonly List<Material> materials = new List<Material>();
        private static readonly RaycastHit[] groundHits = new RaycastHit[8];
        private static MaterialPropertyBlock block;
        private static bool quitting;

        private readonly List<Piece> pieces = new List<Piece>();
        private int used;
        private float age;
        private Vector3 velocity;
        private Vector3 spinAxis;
        private float spin;
        private float floor;
        private Vector3 fullScale;

        // Domain reload is off in this project: start each play session clean.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            pool.Clear();
            quitting = false;
            Application.quitting -= OnQuitting;
            Application.quitting += OnQuitting;
        }

        private static void OnQuitting() => quitting = true;

        /// <summary>
        /// Drops a corpse where <paramref name="model"/> is now, drifting on with <paramref name="velocity"/>. Call it before
        /// the bug is hidden. Does nothing for a bug that is hidden or far from view, or while the session or scene closes.
        /// </summary>
        public static void Drop(Transform model, Vector3 velocity)
        {
            if (model == null || IsClosing(model) || !IsInView(model.position)) return;
            Vector3 scale = model.lossyScale;
            if (Mathf.Min(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)) < 0.001f) return;
            CollectShown(model);
            if (found.Count > 0) Take().Begin(model, velocity);
            found.Clear();
        }

        private static bool IsClosing(Transform model)
        {
            if (quitting || !model.gameObject.scene.isLoaded) return true;
            NetworkManager network = NetworkManager.Singleton;
            return network != null && network.ShutdownInProgress;
        }

        private static bool IsInView(Vector3 position)
        {
            Camera view = Camera.main;
            return view != null
                && (view.transform.position - position).sqrMagnitude <= SpawnSight.ClearDistance * SpawnSight.ClearDistance;
        }

        private static void CollectShown(Transform model)
        {
            model.GetComponentsInChildren(false, found);
            for (int i = found.Count - 1; i >= 0; i--)
                if (!found[i].enabled || found[i].forceRenderingOff) found.RemoveAt(i);
        }

        /// <summary>A free corpse, a new one, or the oldest still falling.</summary>
        private static BugCorpse Take()
        {
            BugCorpse oldest = null;
            for (int i = pool.Count - 1; i >= 0; i--)
            {
                BugCorpse corpse = pool[i];
                // Gone with the scene it lay in.
                if (corpse == null)
                {
                    pool.RemoveAt(i);
                    continue;
                }
                if (!corpse.gameObject.activeSelf) return corpse;
                if (oldest == null || corpse.age > oldest.age) oldest = corpse;
            }
            if (pool.Count >= MaxCorpses) return oldest;
            BugCorpse made = new GameObject("BugCorpse").AddComponent<BugCorpse>();
            pool.Add(made);
            return made;
        }

        private void Begin(Transform model, Vector3 drift)
        {
            age = 0f;
            velocity = Vector3.ClampMagnitude(drift, MaxDrift);
            spinAxis = Random.onUnitSphere;
            spin = Random.Range(MinSpin, MaxSpin);
            fullScale = model.lossyScale;
            transform.SetPositionAndRotation(model.position, model.rotation);
            transform.localScale = fullScale;
            floor = FloorUnder(model.position) + RestHeight * Mathf.Abs(fullScale.y);

            model.TryGetComponent(out MorphLook look);
            if (look == null && model.parent != null) model.parent.TryGetComponent(out look);
            Matrix4x4 toModel = model.worldToLocalMatrix;
            for (int i = 0; i < found.Count; i++) Copy(i, found[i], model, toModel, look);
            for (int i = found.Count; i < used; i++) pieces[i].Transform.gameObject.SetActive(false);
            used = found.Count;
            gameObject.SetActive(true);
        }

        private void Copy(int index, MeshRenderer source, Transform model, in Matrix4x4 toModel, MorphLook look)
        {
            if (index == pieces.Count) pieces.Add(MakePiece());
            Piece piece = pieces[index];
            Matrix4x4 pose = toModel * source.transform.localToWorldMatrix;
            piece.Position = pose.GetPosition();
            piece.Rotation = pose.rotation;
            piece.Scale = pose.lossyScale;
            Curl(ref piece, model, source.transform);

            piece.Filter.sharedMesh = source.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
            source.GetSharedMaterials(materials);
            piece.Renderer.SetSharedMaterials(materials);
            piece.Renderer.shadowCastingMode = source.shadowCastingMode;
            // Morph colours are asked for, not copied off the renderer: the block there now is often the white flash of the
            // killing blow, which would never fade from a copy.
            block ??= new MaterialPropertyBlock();
            block.Clear();
            piece.Renderer.SetPropertyBlock(look != null && look.TryFill(source, block, out _) ? block : null);
            piece.Transform.gameObject.layer = source.gameObject.layer;
            piece.Transform.gameObject.SetActive(true);
            pieces[index] = piece;
        }

        private Piece MakePiece()
        {
            var go = new GameObject("Piece");
            go.transform.SetParent(transform, false);
            return new Piece { Transform = go.transform, Filter = go.AddComponent<MeshFilter>(), Renderer = go.AddComponent<MeshRenderer>() };
        }

        /// <summary>Where a piece ends up once the bug has curled: legs folded in, abdomen tucked under, wings collapsed back.</summary>
        private static void Curl(ref Piece piece, Transform model, Transform source)
        {
            piece.CurledPosition = piece.Position;
            piece.CurledRotation = piece.Rotation;
            piece.CurledScale = piece.Scale;

            Transform part = source;
            while (part.parent != null && part.parent != model) part = part.parent;
            string name = part.name;
            Vector3 joint = part.localPosition;
            bool left = joint.x < 0f;
            float side = left ? -1f : 1f;
            if (EndsWith(name, CreatureJoints.UpperSuffix)) Fold(ref piece, joint, Quaternion.Euler(0f, 0f, side * -HipFold));
            else if (EndsWith(name, CreatureJoints.LowerSuffix))
            {
                // The knee folds first, then the hip carries it along.
                Fold(ref piece, joint, Quaternion.Euler(0f, 0f, side * -KneeFold));
                Transform upper = model.Find(name.Substring(0, name.Length - CreatureJoints.LowerSuffix.Length) + CreatureJoints.UpperSuffix);
                if (upper != null) Fold(ref piece, upper.localPosition, Quaternion.Euler(0f, 0f, side * -HipFold));
            }
            else if (StartsWith(name, "Wing")) Fold(ref piece, joint, Quaternion.Euler(0f, 0f, side * -25f) * Quaternion.Euler(0f, side * 60f, 0f));
            else if (StartsWith(name, "Foreleg")) Fold(ref piece, joint, Quaternion.Euler(50f, 0f, 0f));
            else if (StartsWith(name, MantisLegs.MiddlePrefix)) Fold(ref piece, MantisLegs.Hip(1, left), Quaternion.Euler(0f, 0f, side * -HipFold));
            else if (StartsWith(name, MantisLegs.HindPrefix)) Fold(ref piece, MantisLegs.Hip(2, left), Quaternion.Euler(0f, 0f, side * -HipFold));
            else if (name == "AbdomenTip")
            {
                CurlJoints(ref piece, part, source);
                Fold(ref piece, joint, Quaternion.Euler(WaistCurl, 0f, 0f));
            }
            else if (name == "Abdomen") Fold(ref piece, joint + part.localRotation * Vector3.forward * (part.localScale.z * 0.5f), Quaternion.Euler(WaistCurl, 0f, 0f));
            else if (name == "Legs")
            {
                // All six are one mesh, so they are drawn up against the belly instead of folded.
                piece.CurledScale.y *= FoldedLegs;
                piece.CurledPosition.y = LegTop + (piece.Position.y - LegTop) * FoldedLegs;
            }
        }

        /// <summary>Rolls a piece of a split abdomen up about every joint in front of it, the nearest first.</summary>
        private static void CurlJoints(ref Piece piece, Transform socket, Transform source)
        {
            if (source.parent != socket || !StartsWith(source.name, CreatureJoints.AbdomenPrefix)
                || !int.TryParse(source.name.Substring(CreatureJoints.AbdomenPrefix.Length), out int number)) return;
            // The dragonfly's abdomen has more pieces than the mantis's.
            CreatureKind kind = socket.Find(CreatureJoints.AbdomenPrefix + 4) != null ? CreatureKind.Dragonfly : CreatureKind.Mantis;
            IReadOnlyList<Vector3> places = CreatureJoints.Abdomen(kind);
            for (int i = Mathf.Min(number - 2, places.Count - 1); i >= 0; i--)
            {
                Transform behind = socket.Find(CreatureJoints.AbdomenPrefix + (i + 2));
                if (behind == null) continue;
                Vector3 place = behind.localPosition + behind.localRotation * Vector3.Scale(behind.localScale, places[i]);
                Fold(ref piece, socket.localPosition + socket.localRotation * place, Quaternion.Euler(JointCurl, 0f, 0f));
            }
        }

        private static bool EndsWith(string name, string suffix) => name.EndsWith(suffix, System.StringComparison.Ordinal);

        private static bool StartsWith(string name, string prefix) => name.StartsWith(prefix, System.StringComparison.Ordinal);

        /// <summary>Turns the curled pose about a joint, on top of the folds it already has.</summary>
        private static void Fold(ref Piece piece, Vector3 joint, Quaternion turn)
        {
            piece.CurledPosition = joint + turn * (piece.CurledPosition - joint);
            piece.CurledRotation = turn * piece.CurledRotation;
        }

        /// <summary>The ground below, or far down when there is none. Bugs are not ground: the killer is often right there.</summary>
        private static float FloorUnder(Vector3 point)
        {
            int count = Physics.RaycastNonAlloc(point + Vector3.up * 0.1f, Vector3.down, groundHits, GroundProbe,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = point.y - GroundProbe;
            for (int i = 0; i < count; i++)
            {
                Collider hit = groundHits[i].collider;
                if (hit.attachedRigidbody != null || hit is CharacterController) continue;
                best = Mathf.Max(best, groundHits[i].point.y);
            }
            return best;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            age += dt;
            if (age >= LifeSeconds)
            {
                gameObject.SetActive(false);
                return;
            }

            Vector3 position = transform.position;
            bool landed = position.y <= floor;
            float drag = Mathf.Exp(-(landed ? GroundDrag : Drag) * dt);
            velocity = new Vector3(velocity.x * drag, landed ? 0f : velocity.y - Gravity * dt, velocity.z * drag);
            if (landed) spin *= drag;
            position += velocity * dt;
            // A bug that died standing starts below the resting height: it stays where it is.
            if (!landed) position.y = Mathf.Max(position.y, floor);
            transform.SetPositionAndRotation(position, Quaternion.AngleAxis(spin * dt, spinAxis) * transform.rotation);
            transform.localScale = fullScale * Mathf.SmoothStep(0f, 1f, (LifeSeconds - age) / ShrinkSeconds);

            float curl = Mathf.SmoothStep(0f, 1f, age / CurlSeconds);
            for (int i = 0; i < used; i++)
            {
                Piece piece = pieces[i];
                piece.Transform.SetLocalPositionAndRotation(Vector3.Lerp(piece.Position, piece.CurledPosition, curl),
                    Quaternion.Slerp(piece.Rotation, piece.CurledRotation, curl));
                piece.Transform.localScale = Vector3.Lerp(piece.Scale, piece.CurledScale, curl);
            }
        }
    }
}
