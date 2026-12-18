using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// A player-made creature: a name, its species, a morphable <see cref="BodySpine"/> and any number of freely placed
    /// <see cref="PartAttachment"/>s, plus body base and accent colours that are separate from every part's own colour.
    /// Plain data for <see cref="CreatureBlueprintJson"/>; the body mesh comes from
    /// <see cref="CreatureBodyMeshBuilder"/> and each part's pose from <see cref="CreatureBodyMeshBuilder.PartPose"/>.
    /// </summary>
    [Serializable]
    public class CreatureBlueprint
    {
        public const int CurrentVersion = 1;
        public const int MaxNameLength = 32;
        /// <summary>
        /// A safety ceiling on attachments in one blueprint so a hand-edited or hostile file cannot stall the game. It is
        /// not a per-slot limit: any mix of eyes, wings or legs fits under it.
        /// </summary>
        public const int MaxAttachments = 256;

        [SerializeField] private string name = "";
        [SerializeField] private SpeciesId species = SpeciesId.Dragonfly;
        [SerializeField] private BodySpine spine = new BodySpine();
        [SerializeField] private List<PartAttachment> attachments = new List<PartAttachment>();
        [SerializeField] private int version = CurrentVersion;
        [SerializeField] private Color32 bodyBaseColor = CreatureTemplate.BaseColorFor(SpeciesId.Dragonfly);
        [SerializeField] private Color32 bodyAccentColor = CreatureTemplate.AccentColorFor(SpeciesId.Dragonfly);
        // A PartSlot.Coloration part id painted across the body by CreatureBodyPattern; empty (and missing in older files) = plain.
        [SerializeField] private string bodyPatternId = CreatureBodyPattern.PlainId;

        public CreatureBlueprint()
        {
        }

        public CreatureBlueprint(string name, SpeciesId species, BodySpine spine)
        {
            Species = species;
            this.spine = spine != null && spine.IsValid ? spine : CreatureTemplate.SpineFor(Species);
            Name = name;
            bodyBaseColor = CreatureTemplate.BaseColorFor(Species);
            bodyAccentColor = CreatureTemplate.AccentColorFor(Species);
        }

        /// <summary>Display name, trimmed to <see cref="MaxNameLength"/>; blank falls back to the species name.</summary>
        public string Name
        {
            get => name;
            set
            {
                string trimmed = value?.Trim() ?? "";
                if (trimmed.Length > MaxNameLength) trimmed = trimmed.Substring(0, MaxNameLength).TrimEnd();
                name = trimmed.Length > 0 ? trimmed : DefaultName(species);
            }
        }

        /// <summary>The species this creature belongs to; unknown values fall back to <see cref="SpeciesId.Dragonfly"/>.</summary>
        public SpeciesId Species
        {
            get => species;
            set => species = Enum.IsDefined(typeof(SpeciesId), value) ? value : SpeciesId.Dragonfly;
        }

        public BodySpine Spine => spine;

        public int Version { get => version; internal set => version = value; }

        /// <summary>The main colour of the morphed body; always opaque.</summary>
        public Color32 BodyBaseColor { get => bodyBaseColor; set => bodyBaseColor = Opaque(value); }

        /// <summary>The body's second colour (markings, belly, stripes); always opaque.</summary>
        public Color32 BodyAccentColor { get => bodyAccentColor; set => bodyAccentColor = Opaque(value); }

        /// <summary>
        /// The <see cref="PartSlot.Coloration"/> pattern painted across the body with the base and accent colours
        /// (<see cref="CreatureBodyPattern"/>); empty for plain. Anything that is not a Coloration part reads as plain.
        /// </summary>
        public string BodyPatternId
        {
            get => bodyPatternId ?? CreatureBodyPattern.PlainId;
            set => bodyPatternId = CreatureBodyPattern.IsValidId(value) ? (value ?? CreatureBodyPattern.PlainId) : CreatureBodyPattern.PlainId;
        }

        // Before reading a file: colours it leaves out stay transparent, which Sanitize swaps for the species colours.
        internal void ClearBodyColors()
        {
            bodyBaseColor = default;
            bodyAccentColor = default;
        }

        public IReadOnlyList<PartAttachment> Attachments => attachments;

        public int AttachmentCount => attachments.Count;

        /// <summary>Swaps in a new body. Ignored (false) for a missing or invalid spine.</summary>
        public bool SetSpine(BodySpine newSpine)
        {
            if (newSpine == null || !newSpine.IsValid) return false;
            spine = newSpine;
            return true;
        }

        /// <summary>
        /// Adds <paramref name="attachment"/> (clamped) to the body. False for a missing or empty part id, for a
        /// <see cref="PartSlot.Coloration"/> part (patterns are painted on the body through <see cref="BodyPatternId"/>,
        /// never placed), or once the blueprint holds <see cref="MaxAttachments"/>.
        /// </summary>
        public bool AddAttachment(PartAttachment attachment)
        {
            if (attachment == null || string.IsNullOrEmpty(attachment.PartId)) return false;
            if (IsPattern(attachment.PartId)) return false;
            if (attachments.Count >= MaxAttachments) return false;
            attachment.Sanitize();
            attachments.Add(attachment);
            return true;
        }

        public bool RemoveAttachment(int index)
        {
            if (index < 0 || index >= attachments.Count) return false;
            attachments.RemoveAt(index);
            return true;
        }

        /// <summary>Total parts on the body once mirrored pairs are counted twice.</summary>
        public int PlacementCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < attachments.Count; i++) count += attachments[i].PlacementCount;
                return count;
            }
        }

        /// <summary>How many concrete parts with <paramref name="partId"/> the body carries, mirrored pairs counted twice.</summary>
        public int CountPlaced(string partId)
        {
            int count = 0;
            for (int i = 0; i < attachments.Count; i++)
                if (attachments[i].PartId == partId) count += attachments[i].PlacementCount;
            return count;
        }

        /// <summary>
        /// Clears <paramref name="into"/> and fills it with one <see cref="PartPlacement"/> per concrete part: the
        /// attachment itself, then for a mirrored one off the midline its reflection (angle 360 - a, Euler (x, -y, -z)).
        /// Returns the count.
        /// </summary>
        public int ExpandPlacements(List<PartPlacement> into)
        {
            if (into == null) throw new ArgumentNullException(nameof(into));
            into.Clear();
            for (int i = 0; i < attachments.Count; i++)
            {
                PartAttachment a = attachments[i];
                into.Add(new PartPlacement(a.PartId, a.SpineT, a.AngleDeg, a.SurfaceOffset, a.LocalEuler, a.Scale, false, i, a.UseCustomColor, a.Color));
                if (a.PlacementCount < 2) continue;
                float mirroredAngle = a.AngleDeg <= 0f ? 0f : 360f - a.AngleDeg;
                Vector3 e = a.LocalEuler;
                var mirroredEuler = new Vector3(e.x, Mathf.DeltaAngle(0f, -e.y), Mathf.DeltaAngle(0f, -e.z));
                into.Add(new PartPlacement(a.PartId, a.SpineT, mirroredAngle, a.SurfaceOffset, mirroredEuler, a.Scale, true, i, a.UseCustomColor, a.Color));
            }
            return into.Count;
        }

        /// <summary>
        /// Makes loaded data safe: known species, a valid spine (the species template if the stored one is unusable),
        /// attachments with known part ids only, every value clamped, opaque colours (the species colours where a file had
        /// none), a known body pattern (plain otherwise) and a name. Coloration parts placed as attachments by older files
        /// are removed; the first becomes the body pattern when none is set. True when nothing had to be replaced.
        /// </summary>
        public bool Sanitize()
        {
            bool clean = true;
            if (!Enum.IsDefined(typeof(SpeciesId), species))
            {
                species = SpeciesId.Dragonfly;
                clean = false;
            }
            if (spine == null || !spine.Sanitize())
            {
                spine = CreatureTemplate.SpineFor(species);
                clean = false;
            }
            if (attachments == null)
            {
                attachments = new List<PartAttachment>();
                clean = false;
            }
            if (!CreatureBodyPattern.IsValidId(bodyPatternId))
            {
                bodyPatternId = CreatureBodyPattern.PlainId;
                clean = false;
            }
            bodyPatternId ??= CreatureBodyPattern.PlainId;
            int before = attachments.Count;
            attachments.RemoveAll(a => a == null || PartCatalog.Get(a.PartId) == null);
            if (attachments.Count != before) clean = false;
            before = attachments.Count;
            for (int i = 0; i < attachments.Count; i++)
            {
                if (!IsPattern(attachments[i].PartId)) continue;
                if (bodyPatternId.Length == 0) bodyPatternId = attachments[i].PartId;
            }
            attachments.RemoveAll(a => IsPattern(a.PartId));
            if (attachments.Count > MaxAttachments) attachments.RemoveRange(MaxAttachments, attachments.Count - MaxAttachments);
            if (attachments.Count != before) clean = false;
            for (int i = 0; i < attachments.Count; i++) attachments[i].Sanitize();
            // Colours missing from a file read as transparent black.
            if (bodyBaseColor.a == 0) bodyBaseColor = CreatureTemplate.BaseColorFor(species);
            else bodyBaseColor = Opaque(bodyBaseColor);
            if (bodyAccentColor.a == 0) bodyAccentColor = CreatureTemplate.AccentColorFor(species);
            else bodyAccentColor = Opaque(bodyAccentColor);
            Name = name;
            return clean;
        }

        public CreatureBlueprint Clone()
        {
            var copy = new CreatureBlueprint
            {
                species = species,
                name = name,
                spine = spine?.Clone() ?? new BodySpine(),
                version = version,
                bodyBaseColor = bodyBaseColor,
                bodyAccentColor = bodyAccentColor,
                bodyPatternId = bodyPatternId,
            };
            for (int i = 0; i < attachments.Count; i++) copy.attachments.Add(attachments[i].Clone());
            return copy;
        }

        private static bool IsPattern(string partId) => PartCatalog.Get(partId)?.Slot == PartSlot.Coloration;

        private static Color32 Opaque(Color32 c) => new Color32(c.r, c.g, c.b, 255);

        private static string DefaultName(SpeciesId species) => SpeciesCatalog.Get(species)?.Name ?? species.ToString();
    }
}
