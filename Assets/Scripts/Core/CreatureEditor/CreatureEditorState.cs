using System;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>What is selected in the creature editor.</summary>
    public enum CreatureEditorSelection
    {
        None,
        Peg,
        Part,
    }

    /// <summary>
    /// The creature editor's model and every edit it can make, as plain C# so the editor scene is only input and drawing.
    /// It owns the <see cref="CreatureBlueprint"/> being edited, the selection (one skeleton peg or one placed part), the
    /// palette part armed for placing and the mirror setting for new parts. Every command returns false and changes
    /// nothing when it does not apply. <see cref="Revision"/> goes up on every change; <see cref="StructureRevision"/>
    /// only when the set of part visuals must be rebuilt (parts added, removed, re-coloured, mirrored, or a new body).
    /// </summary>
    public sealed class CreatureEditorState
    {
        public CreatureEditorState(SpeciesId species = SpeciesId.Dragonfly)
        {
            NewCreature(species);
        }

        public CreatureBlueprint Blueprint { get; private set; }

        public SpeciesId Species => Blueprint.Species;

        public CreatureEditorSelection Selection { get; private set; }

        /// <summary>Index of the selected peg or attachment, or -1.</summary>
        public int SelectedIndex { get; private set; } = -1;

        /// <summary>True when newly placed parts go on as a left/right pair.</summary>
        public bool MirrorNewParts { get; set; } = true;

        /// <summary>When true (the default) pegs stay on the body's midline (x = 0), so the body mirrors cleanly.</summary>
        public bool KeepBodySymmetric { get; set; } = true;

        /// <summary>The palette part the next click on the body places, or null.</summary>
        public string ArmedPartId { get; private set; }

        public int Revision { get; private set; }

        public int StructureRevision { get; private set; }

        public PartAttachment SelectedPart => Selection == CreatureEditorSelection.Part ? Blueprint.Attachments[SelectedIndex] : null;

        public BodyPeg SelectedPeg => Selection == CreatureEditorSelection.Peg ? Blueprint.Spine.GetPeg(SelectedIndex) : null;

        /// <summary>The angle of a part's mirror image across the body's left/right plane.</summary>
        public static float MirrorAngle(float angleDeg) => angleDeg <= 0f ? 0f : 360f - angleDeg;

        // ---------- Whole creature ----------

        /// <summary>Starts over with <paramref name="species"/>' bare starter body.</summary>
        public void NewCreature(SpeciesId species)
        {
            Blueprint = CreatureTemplate.Create(species);
            ClearSelectionQuietly();
            ArmedPartId = null;
            Structure();
        }

        /// <summary>Species switcher: loads that species' bare starter template (the current build is replaced).</summary>
        public void SwitchSpecies(SpeciesId species) => NewCreature(species);

        /// <summary>Edits a copy of <paramref name="blueprint"/>, made safe first. False for null.</summary>
        public bool Load(CreatureBlueprint blueprint)
        {
            if (blueprint == null) return false;
            CreatureBlueprint copy = blueprint.Clone();
            copy.Sanitize();
            Blueprint = copy;
            ClearSelectionQuietly();
            Structure();
            return true;
        }

        /// <summary>
        /// Puts back an undo / redo snapshot: edits <paramref name="blueprint"/> (taken as is, not copied) with the given
        /// Symmetry setting. The selection survives when it still points at something; the armed part is kept.
        /// </summary>
        public void Restore(CreatureBlueprint blueprint, bool mirrorNewParts)
        {
            if (blueprint == null) return;
            Blueprint = blueprint;
            MirrorNewParts = mirrorNewParts;
            bool keep = Selection == CreatureEditorSelection.Peg ? SelectedIndex < Blueprint.Spine.PegCount
                : Selection == CreatureEditorSelection.Part && SelectedIndex < Blueprint.AttachmentCount;
            if (!keep) ClearSelectionQuietly();
            Structure();
        }

        public void SetName(string name)
        {
            string before = Blueprint.Name;
            Blueprint.Name = name;
            if (Blueprint.Name != before) Touch();
        }

        public void SetBodyBaseColor(Color32 color)
        {
            Blueprint.BodyBaseColor = color;
            Touch();
        }

        public void SetBodyAccentColor(Color32 color)
        {
            Blueprint.BodyAccentColor = color;
            Touch();
        }

        /// <summary>
        /// Paints <paramref name="patternId"/> (a <see cref="PartSlot.Coloration"/> part, or empty for plain) across the
        /// body. False for anything else, or when it is already the pattern.
        /// </summary>
        public bool SetBodyPattern(string patternId)
        {
            patternId ??= CreatureBodyPattern.PlainId;
            if (!CreatureBodyPattern.IsValidId(patternId) || Blueprint.BodyPatternId == patternId) return false;
            Blueprint.BodyPatternId = patternId;
            Touch();
            return true;
        }

        // ---------- Selection and palette ----------

        public bool SelectPeg(int index)
        {
            if (index < 0 || index >= Blueprint.Spine.PegCount) return false;
            Selection = CreatureEditorSelection.Peg;
            SelectedIndex = index;
            Touch();
            return true;
        }

        public bool SelectPart(int index)
        {
            if (index < 0 || index >= Blueprint.AttachmentCount) return false;
            Selection = CreatureEditorSelection.Part;
            SelectedIndex = index;
            Touch();
            return true;
        }

        public void ClearSelection()
        {
            if (Selection == CreatureEditorSelection.None) return;
            ClearSelectionQuietly();
            Touch();
        }

        /// <summary>
        /// Arms <paramref name="partId"/> for placing; arming the armed part again disarms it. False for an unknown id or a
        /// <see cref="PartSlot.Coloration"/> pattern (patterns are painted with <see cref="SetBodyPattern"/>).
        /// </summary>
        public bool Arm(string partId)
        {
            if (!IsPlaceable(partId)) return false;
            ArmedPartId = ArmedPartId == partId ? null : partId;
            Touch();
            return true;
        }

        public void Disarm()
        {
            if (ArmedPartId == null) return;
            ArmedPartId = null;
            Touch();
        }

        // ---------- Parts ----------

        /// <summary>
        /// Places <paramref name="partId"/> at (<paramref name="spineT"/>, <paramref name="angleDeg"/>), mirrored when
        /// <see cref="MirrorNewParts"/> is on, and selects it. There is no limit per slot. Returns its index, or -1 (also
        /// for a <see cref="PartSlot.Coloration"/> pattern, which is painted on the body instead).
        /// </summary>
        public int PlacePart(string partId, float spineT, float angleDeg)
        {
            if (!IsPlaceable(partId)) return -1;
            var attachment = new PartAttachment(partId, spineT, angleDeg, MirrorNewParts);
            if (!Blueprint.AddAttachment(attachment)) return -1;
            int index = Blueprint.AttachmentCount - 1;
            Selection = CreatureEditorSelection.Part;
            SelectedIndex = index;
            Structure();
            return index;
        }

        /// <summary>Places the armed part (it stays armed, so several can go on in a row). -1 when nothing is armed.</summary>
        public int PlaceArmed(float spineT, float angleDeg) => ArmedPartId == null ? -1 : PlacePart(ArmedPartId, spineT, angleDeg);

        /// <summary>
        /// Moves the selected part over the surface. When the mouse holds the mirrored copy of a pair
        /// (<paramref name="grabbedMirrorCopy"/>), the angle is reflected so the original follows correctly.
        /// </summary>
        public bool MoveSelectedPart(float spineT, float angleDeg, bool grabbedMirrorCopy = false)
        {
            PartAttachment part = SelectedPart;
            if (part == null) return false;
            int countBefore = part.PlacementCount;
            part.SpineT = spineT;
            part.AngleDeg = grabbedMirrorCopy ? MirrorAngle(angleDeg) : angleDeg;
            // Sliding a pair onto or off the midline adds or drops its mirrored copy.
            if (part.PlacementCount != countBefore) Structure();
            else Touch();
            return true;
        }

        public bool SetSelectedScale(float scale)
        {
            PartAttachment part = SelectedPart;
            if (part == null) return false;
            part.Scale = scale;
            Touch();
            return true;
        }

        public bool SetSelectedRotation(Vector3 localEuler)
        {
            PartAttachment part = SelectedPart;
            if (part == null) return false;
            part.LocalEuler = localEuler;
            Touch();
            return true;
        }

        /// <summary>
        /// Turns the selected part <paramref name="degrees"/> round its own <paramref name="axis"/> (a rotation ring drag).
        /// With <paramref name="onMirrorCopy"/> the turn is made on the reflected copy of a pair and written back to the
        /// original, so the copy under the mouse turns the way it is dragged and its twin mirrors it.
        /// </summary>
        public bool RotateSelected(CreatureRotationAxis axis, float degrees, bool onMirrorCopy = false)
        {
            PartAttachment part = SelectedPart;
            if (part == null || float.IsNaN(degrees) || float.IsInfinity(degrees)) return false;
            part.LocalEuler = onMirrorCopy && part.PlacementCount == 2
                ? CreatureRotationRing.RotateThroughMirror(part.LocalEuler, axis, degrees)
                : CreatureRotationRing.Rotate(part.LocalEuler, axis, degrees);
            Touch();
            return true;
        }

        public bool SetSelectedOffset(float surfaceOffset)
        {
            PartAttachment part = SelectedPart;
            if (part == null) return false;
            part.SurfaceOffset = surfaceOffset;
            Touch();
            return true;
        }

        public bool SetSelectedMirror(bool mirrored)
        {
            PartAttachment part = SelectedPart;
            if (part == null || part.Mirrored == mirrored) return false;
            part.Mirrored = mirrored;
            Structure();
            return true;
        }

        public bool ToggleSelectedMirror() => SelectedPart != null && SetSelectedMirror(!SelectedPart.Mirrored);

        public bool PaintSelected(Color32 color)
        {
            PartAttachment part = SelectedPart;
            if (part == null) return false;
            part.Paint(color);
            Structure();
            return true;
        }

        /// <summary>Drops the selected part's colour override so it shows its own look again.</summary>
        public bool ClearSelectedColor()
        {
            PartAttachment part = SelectedPart;
            if (part == null || !part.UseCustomColor) return false;
            part.ClearColor();
            Structure();
            return true;
        }

        /// <summary>Deletes the selected part, or removes the selected peg (never below <see cref="BodySpine.MinPegs"/>).</summary>
        public bool DeleteSelected()
        {
            if (Selection == CreatureEditorSelection.Peg) return RemoveSelectedPeg();
            if (Selection != CreatureEditorSelection.Part) return false;
            if (!Blueprint.RemoveAttachment(SelectedIndex)) return false;
            ClearSelectionQuietly();
            Structure();
            return true;
        }

        // ---------- Skeleton pegs ----------

        /// <summary>Moves peg <paramref name="index"/> (pinned to the midline when <see cref="KeepBodySymmetric"/>).</summary>
        public bool MovePeg(int index, Vector3 bodyPosition)
        {
            if (index < 0 || index >= Blueprint.Spine.PegCount) return false;
            if (KeepBodySymmetric) bodyPosition.x = 0f;
            Blueprint.Spine.MovePeg(index, bodyPosition);
            Touch();
            return true;
        }

        public bool MoveSelectedPeg(Vector3 bodyPosition) => Selection == CreatureEditorSelection.Peg && MovePeg(SelectedIndex, bodyPosition);

        /// <summary>
        /// Sets the selected peg's width (radius X) and height (radius Y), clamped by the spine, which also lifts any
        /// neighbour that would look pinched next to it.
        /// </summary>
        public bool SetSelectedPegShape(float radiusX, float radiusY)
        {
            if (Selection != CreatureEditorSelection.Peg) return false;
            Blueprint.Spine.ResizePeg(SelectedIndex, radiusX, radiusY);
            Touch();
            return true;
        }

        /// <summary>Scroll-wheel step: how much one wheel notch grows (or, inverted, shrinks) a peg.</summary>
        public const float PegScrollStep = 1.08f;

        /// <summary>
        /// Grows (<paramref name="factor"/> above 1) or shrinks peg <paramref name="index"/>'s width and height together,
        /// clamped by the spine, whose neighbour smoothing (<see cref="BodySpine.NeighborRadiusRatio"/>) keeps the
        /// body from pinching. Selects the peg. False for a bad index or factor.
        /// </summary>
        public bool ScalePeg(int index, float factor)
        {
            if (index < 0 || index >= Blueprint.Spine.PegCount) return false;
            if (!(factor > 0f) || float.IsInfinity(factor)) return false;
            BodyPeg peg = Blueprint.Spine.GetPeg(index);
            Blueprint.Spine.ResizePeg(index, peg.RadiusX * factor, peg.RadiusY * factor);
            Selection = CreatureEditorSelection.Peg;
            SelectedIndex = index;
            Touch();
            return true;
        }

        /// <summary>
        /// Scales peg <paramref name="index"/> by <paramref name="notches"/> scroll-wheel notches (negative shrinks). True
        /// whenever the peg exists, even when it is already at <see cref="BodySpine.MinRadius"/> or
        /// <see cref="BodySpine.MaxRadius"/> and nothing changes: the notch is still spent on the peg, so the caller must
        /// never pass it on to the camera.
        /// </summary>
        public bool ScrollPeg(int index, float notches) => ScrollPeg(index, notches, out _);

        /// <summary>As <see cref="ScrollPeg(int, float)"/>; <paramref name="resized"/> says whether the peg's size actually changed.</summary>
        public bool ScrollPeg(int index, float notches, out bool resized)
        {
            resized = false;
            if (index < 0 || index >= Blueprint.Spine.PegCount) return false;
            BodyPeg peg = Blueprint.Spine.GetPeg(index);
            float rx = peg.RadiusX, ry = peg.RadiusY;
            if (float.IsNaN(notches)) notches = 0f;
            ScalePeg(index, Mathf.Pow(PegScrollStep, Mathf.Clamp(notches, -10f, 10f)));
            peg = Blueprint.Spine.GetPeg(index);
            resized = !Mathf.Approximately(rx, peg.RadiusX) || !Mathf.Approximately(ry, peg.RadiusY);
            return true;
        }

        /// <summary>
        /// Adds a peg after the selected one (between it and the next, or past the head), or at the head when no peg is
        /// selected, and selects it. False once the spine has <see cref="BodySpine.MaxPegs"/>.
        /// </summary>
        public bool AddPeg()
        {
            BodySpine spine = Blueprint.Spine;
            int at = Selection == CreatureEditorSelection.Peg ? SelectedIndex + 1 : spine.PegCount;
            if (!spine.AddPeg(at)) return false;
            Selection = CreatureEditorSelection.Peg;
            SelectedIndex = at;
            Touch();
            return true;
        }

        /// <summary>Removes the selected peg and selects its neighbour. False at <see cref="BodySpine.MinPegs"/>.</summary>
        public bool RemoveSelectedPeg()
        {
            if (Selection != CreatureEditorSelection.Peg) return false;
            if (!Blueprint.Spine.RemovePeg(SelectedIndex)) return false;
            SelectedIndex = Mathf.Min(SelectedIndex, Blueprint.Spine.PegCount - 1);
            Touch();
            return true;
        }

        /// <summary>True for a known part that goes on the body as an attachment (every slot but Coloration).</summary>
        public static bool IsPlaceable(string partId)
        {
            CatalogPart part = PartCatalog.Get(partId);
            return part != null && part.Slot != PartSlot.Coloration;
        }

        // ---------- Revisions ----------

        private void ClearSelectionQuietly()
        {
            Selection = CreatureEditorSelection.None;
            SelectedIndex = -1;
        }

        private void Touch() => Revision++;

        private void Structure()
        {
            StructureRevision++;
            Revision++;
        }
    }
}
