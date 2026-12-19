using System;
using System.Collections.Generic;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// A frozen copy of everything an undo step restores in the creature editor: the blueprint and the Symmetry
    /// (mirror new parts) setting. <see cref="Key"/> is the blueprint's saved JSON plus that flag, so two snapshots
    /// with equal keys are the same creature.
    /// </summary>
    public sealed class CreatureEditorSnapshot
    {
        private readonly CreatureBlueprint blueprint;

        private CreatureEditorSnapshot(CreatureBlueprint blueprint, bool mirrorNewParts)
        {
            this.blueprint = blueprint;
            MirrorNewParts = mirrorNewParts;
            Key = (mirrorNewParts ? "M1|" : "M0|") + CreatureBlueprintJson.Save(blueprint);
        }

        public bool MirrorNewParts { get; }

        public string Key { get; }

        /// <summary>A fresh copy of the stored blueprint (the snapshot itself never changes).</summary>
        public CreatureBlueprint CopyBlueprint() => blueprint.Clone();

        public static CreatureEditorSnapshot Of(CreatureEditorState state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            return new CreatureEditorSnapshot(state.Blueprint.Clone(), state.MirrorNewParts);
        }

        public bool SameAs(CreatureEditorSnapshot other) => other != null && other.Key == Key;
    }

    /// <summary>
    /// The creature editor's undo / redo stack of whole-creature snapshots, one entry per completed user action
    /// (at most <see cref="Capacity"/>, oldest dropped first). Continuous edits are batched as gestures:
    /// <see cref="BeginGesture"/> captures the state before a drag or scroll burst and <see cref="CommitGesture"/> pushes
    /// one step at its end, only if the creature actually changed. Instant actions call <see cref="Record"/> with the
    /// state from just before them. Any new step clears the redo stack.
    /// </summary>
    public sealed class CreatureUndoHistory
    {
        public const int DefaultCapacity = 50;

        private readonly List<CreatureEditorSnapshot> undo = new List<CreatureEditorSnapshot>();
        private readonly List<CreatureEditorSnapshot> redo = new List<CreatureEditorSnapshot>();
        private CreatureEditorSnapshot pending;

        public CreatureUndoHistory(int capacity = DefaultCapacity)
        {
            Capacity = Math.Max(1, capacity);
        }

        public int Capacity { get; }

        public int UndoCount => undo.Count;

        public int RedoCount => redo.Count;

        public bool CanUndo => undo.Count > 0;

        public bool CanRedo => redo.Count > 0;

        /// <summary>True between <see cref="BeginGesture"/> and <see cref="CommitGesture"/> / <see cref="CancelGesture"/>.</summary>
        public bool GestureOpen => pending != null;

        /// <summary>
        /// Captures <paramref name="state"/> as the "before" of a drag or scroll burst. Does nothing (returns false) when
        /// a gesture is already open, so nested starts keep the earliest state.
        /// </summary>
        public bool BeginGesture(CreatureEditorState state)
        {
            if (pending != null || state == null) return false;
            pending = CreatureEditorSnapshot.Of(state);
            return true;
        }

        /// <summary>Ends the open gesture: pushes one undo step if <paramref name="state"/> differs from its start.</summary>
        public bool CommitGesture(CreatureEditorState state)
        {
            if (pending == null) return false;
            CreatureEditorSnapshot before = pending;
            pending = null;
            return state != null && Push(before, CreatureEditorSnapshot.Of(state));
        }

        /// <summary>Drops the open gesture without recording anything.</summary>
        public void CancelGesture() => pending = null;

        /// <summary>
        /// Records an instant action: <paramref name="before"/> is the state captured just before it. Pushes a step only
        /// if <paramref name="state"/> now differs. Commits any open gesture first so steps stay in order.
        /// </summary>
        public bool Record(CreatureEditorSnapshot before, CreatureEditorState state)
        {
            if (pending != null) CommitGesture(state);
            if (before == null || state == null) return false;
            return Push(before, CreatureEditorSnapshot.Of(state));
        }

        /// <summary>Runs <paramref name="action"/> on <paramref name="state"/> as one undoable step. Returns the action's result.</summary>
        public bool Do(CreatureEditorState state, Func<bool> action)
        {
            if (state == null || action == null) return false;
            if (pending != null) CommitGesture(state);
            CreatureEditorSnapshot before = CreatureEditorSnapshot.Of(state);
            bool result = action();
            Push(before, CreatureEditorSnapshot.Of(state));
            return result;
        }

        /// <summary>Steps <paramref name="state"/> back one action. False when there is nothing to undo.</summary>
        public bool Undo(CreatureEditorState state)
        {
            if (state == null) return false;
            if (pending != null) CommitGesture(state);
            if (undo.Count == 0) return false;
            CreatureEditorSnapshot target = undo[undo.Count - 1];
            undo.RemoveAt(undo.Count - 1);
            redo.Add(CreatureEditorSnapshot.Of(state));
            state.Restore(target.CopyBlueprint(), target.MirrorNewParts);
            return true;
        }

        /// <summary>Re-applies the last undone action. False when there is nothing to redo.</summary>
        public bool Redo(CreatureEditorState state)
        {
            if (state == null) return false;
            if (pending != null) CommitGesture(state);
            if (redo.Count == 0) return false;
            CreatureEditorSnapshot target = redo[redo.Count - 1];
            redo.RemoveAt(redo.Count - 1);
            undo.Add(CreatureEditorSnapshot.Of(state));
            Trim();
            state.Restore(target.CopyBlueprint(), target.MirrorNewParts);
            return true;
        }

        public void Clear()
        {
            undo.Clear();
            redo.Clear();
            pending = null;
        }

        private bool Push(CreatureEditorSnapshot before, CreatureEditorSnapshot after)
        {
            if (before.SameAs(after)) return false;
            undo.Add(before);
            redo.Clear();
            Trim();
            return true;
        }

        private void Trim()
        {
            while (undo.Count > Capacity) undo.RemoveAt(0);
        }
    }
}
