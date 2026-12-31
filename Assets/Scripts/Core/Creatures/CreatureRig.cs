using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Poses the loose pieces of a bug's model. The models have no bones: each piece is a direct child of "Model". This
    /// remembers how they rest and moves them together as one body, so the Model's own transform stays free for what already
    /// owns it (the flight controller's bank, which is networked, the mantis's tell, and growth's scale).
    /// Each frame: <see cref="Begin"/>, set the body and turn pieces, then <see cref="Commit"/>. Everything is in the
    /// model's space. A piece's scale is only touched once <see cref="Grow"/> is used on it: the wing beat owns the wings'.
    /// </summary>
    public sealed class CreatureRig
    {
        private struct Piece
        {
            public Transform Transform;
            public Vector3 RestPosition;
            public Quaternion RestRotation;
            public Vector3 RestScale;
            public Vector3 Position;
            public Quaternion Rotation;
            public float Growth;
            public bool KeepsRotation;
            public bool Grows;
            public bool IsPlaced;
        }

        private readonly Transform root;
        private readonly List<Piece> pieces = new List<Piece>();

        public Transform Root => root;
        public int Count => pieces.Count;
        /// <summary>Moves the whole body.</summary>
        public Vector3 BodyOffset { get; set; }
        /// <summary>Turns the whole body about the model's origin.</summary>
        public Quaternion BodyRotation { get; set; } = Quaternion.identity;
        /// <summary>Spreads the pieces apart along each axis: the stretch and squash of a body that has no skin to bend.</summary>
        public Vector3 BodyStretch { get; set; } = Vector3.one;

        public CreatureRig(Transform root)
        {
            this.root = root;
            Refresh();
        }

        /// <summary>
        /// Picks up pieces added since the last call (the species look adds some after the body wakes); known ones keep their
        /// rest. True when anything was added, so found indices must be looked up again.
        /// </summary>
        public bool Refresh()
        {
            if (root == null || root.childCount == pieces.Count) return false;
            bool added = false;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (IndexOf(child) >= 0) continue;
                pieces.Add(new Piece { Transform = child, RestPosition = child.localPosition, RestRotation = child.localRotation, RestScale = child.localScale });
                added = true;
            }
            for (int i = pieces.Count - 1; i >= 0; i--)
                if (pieces[i].Transform == null)
                {
                    pieces.RemoveAt(i);
                    added = true;
                }
            Begin();
            return added;
        }

        private int IndexOf(Transform piece)
        {
            for (int i = 0; i < pieces.Count; i++)
                if (pieces[i].Transform == piece) return i;
            return -1;
        }

        /// <summary>The first piece called <paramref name="name"/> that is switched on, or -1.</summary>
        public int Find(string name)
        {
            for (int i = 0; i < pieces.Count; i++)
                if (pieces[i].Transform != null && pieces[i].Transform.gameObject.activeSelf && pieces[i].Transform.name == name) return i;
            return -1;
        }

        /// <summary>Adds every switched-on piece whose name starts with <paramref name="prefix"/> to <paramref name="into"/>.</summary>
        public void FindAll(string prefix, List<int> into)
        {
            for (int i = 0; i < pieces.Count; i++)
                if (pieces[i].Transform != null && pieces[i].Transform.gameObject.activeSelf
                    && pieces[i].Transform.name.StartsWith(prefix, System.StringComparison.Ordinal)) into.Add(i);
        }

        public Transform PieceAt(int index) => pieces[index].Transform;
        public Vector3 RestPosition(int index) => index >= 0 ? pieces[index].RestPosition : Vector3.zero;

        public Quaternion RestRotation(int index) => index >= 0 ? pieces[index].RestRotation : Quaternion.identity;

        /// <summary>Someone else turns this piece (the wing beat, the tell's forelegs): only its position follows the body.</summary>
        public void KeepRotation(int index)
        {
            if (index < 0) return;
            Piece piece = pieces[index];
            piece.KeepsRotation = true;
            pieces[index] = piece;
        }

        /// <summary>As above, for every piece whose name starts with <paramref name="prefix"/>.</summary>
        public void KeepRotation(string prefix)
        {
            for (int i = 0; i < pieces.Count; i++)
                if (pieces[i].Transform != null && pieces[i].Transform.name.StartsWith(prefix, System.StringComparison.Ordinal)) KeepRotation(i);
        }

        /// <summary>Starts a frame with every piece at rest.</summary>
        public void Begin()
        {
            BodyOffset = Vector3.zero;
            BodyRotation = Quaternion.identity;
            BodyStretch = Vector3.one;
            for (int i = 0; i < pieces.Count; i++)
            {
                Piece piece = pieces[i];
                piece.Position = piece.RestPosition;
                piece.Rotation = piece.RestRotation;
                piece.Growth = 1f;
                piece.IsPlaced = false;
                pieces[i] = piece;
            }
        }

        /// <summary>Turns a piece about <paramref name="pivot"/>, on top of what it was already told this frame. A piece not found (-1) is ignored.</summary>
        public void Turn(int index, Vector3 pivot, Quaternion rotation)
        {
            if (index < 0) return;
            Piece piece = pieces[index];
            piece.Position = pivot + rotation * (piece.Position - pivot);
            piece.Rotation = rotation * piece.Rotation;
            pieces[index] = piece;
        }

        /// <summary>Turns several pieces about one pivot, such as a head with its eyes and mouth.</summary>
        public void Turn(List<int> group, Vector3 pivot, Quaternion rotation)
        {
            for (int i = 0; i < group.Count; i++) Turn(group[i], pivot, rotation);
        }

        /// <summary>Makes a piece larger or smaller about <paramref name="pivot"/>: the give of a leg that has no knee.</summary>
        public void Grow(int index, Vector3 pivot, float factor)
        {
            if (index < 0) return;
            Piece piece = pieces[index];
            piece.Position = pivot + (piece.Position - pivot) * factor;
            piece.Growth *= factor;
            piece.Grows = true;
            pieces[index] = piece;
        }

        public void Move(int index, Vector3 offset)
        {
            if (index < 0) return;
            Piece piece = pieces[index];
            piece.Position += offset;
            pieces[index] = piece;
        }

        /// <summary>Where a point of the resting model is once the body has moved, as set so far this frame.</summary>
        public Vector3 BodyPoint(Vector3 point) => BodyOffset + BodyRotation * Vector3.Scale(point, BodyStretch);

        /// <summary>Puts a piece exactly here in the model's space. It does not follow the body this frame: a leg whose foot is planted.</summary>
        public void Place(int index, Vector3 position, Quaternion rotation)
        {
            if (index < 0) return;
            Piece piece = pieces[index];
            piece.Position = position;
            piece.Rotation = rotation;
            piece.IsPlaced = true;
            pieces[index] = piece;
        }

        public void Commit()
        {
            for (int i = 0; i < pieces.Count; i++)
            {
                Piece piece = pieces[i];
                if (piece.Transform == null) continue;
                if (piece.IsPlaced)
                {
                    piece.Transform.SetLocalPositionAndRotation(piece.Position, piece.Rotation);
                    continue;
                }
                piece.Transform.localPosition = BodyPoint(piece.Position);
                if (!piece.KeepsRotation) piece.Transform.localRotation = BodyRotation * piece.Rotation;
                if (piece.Grows) piece.Transform.localScale = piece.RestScale * piece.Growth;
            }
        }

        /// <summary>Puts every piece back at rest, such as when its bug is switched off.</summary>
        public void Rest()
        {
            Begin();
            Commit();
        }
    }
}
