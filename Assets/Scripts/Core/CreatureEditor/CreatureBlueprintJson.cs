using System;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Saves and loads <see cref="CreatureBlueprint"/>s as versioned JsonUtility JSON. Loading never throws: fields a
    /// file leaves out keep safe defaults, every value is clamped, unknown part ids are dropped, an unusable spine is
    /// replaced by the species template, and unreadable text falls back to the starter dragonfly. Peg twist from older
    /// files is dropped (bodies no longer twist), and an older spine without a rest link length is measured from its pegs
    /// and then held to the chain and radius limits of <see cref="BodySpine"/>. A file without a body pattern
    /// ("bodyPatternId") loads plain; Coloration parts an older file placed as attachments become the body pattern.
    /// </summary>
    public static class CreatureBlueprintJson
    {
        /// <summary>The blueprint as JSON, stamped with <see cref="CreatureBlueprint.CurrentVersion"/>.</summary>
        public static string Save(CreatureBlueprint blueprint, bool prettyPrint = false)
        {
            if (blueprint == null) throw new ArgumentNullException(nameof(blueprint));
            CreatureBlueprint copy = blueprint.Clone();
            copy.Sanitize();
            copy.Version = CreatureBlueprint.CurrentVersion;
            return JsonUtility.ToJson(copy, prettyPrint);
        }

        /// <summary>A safe blueprint from <paramref name="json"/>; the starter dragonfly when it cannot be read at all.</summary>
        public static CreatureBlueprint Load(string json)
        {
            TryLoad(json, out CreatureBlueprint blueprint);
            return blueprint;
        }

        /// <summary>
        /// Reads <paramref name="json"/> into a safe, current-version blueprint. Returns false when the text could not be
        /// parsed (then <paramref name="blueprint"/> is the starter dragonfly); true otherwise, even if values were
        /// clamped or replaced. A file with no version (written before versioning) or a newer one loads best-effort.
        /// </summary>
        public static bool TryLoad(string json, out CreatureBlueprint blueprint)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                blueprint = CreatureTemplate.Create(SpeciesId.Dragonfly);
                return false;
            }

            var loaded = new CreatureBlueprint();
            // A missing "version" field reads as 0: the pre-versioning format, which has the same fields as version 1.
            loaded.Version = 0;
            loaded.ClearBodyColors();
            try
            {
                JsonUtility.FromJsonOverwrite(json, loaded);
            }
            catch (Exception)
            {
                blueprint = CreatureTemplate.Create(SpeciesId.Dragonfly);
                return false;
            }

            loaded.Sanitize();
            loaded.Version = CreatureBlueprint.CurrentVersion;
            blueprint = loaded;
            return true;
        }
    }
}
