using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Named creature builds on disk: one <see cref="CreatureBlueprintJson"/> file per build in a folder
    /// (Application.persistentDataPath/Creatures in the game, see <see cref="AtPersistentData"/>). A build's file name
    /// comes from its name with unsafe characters replaced, so any name saves; saving the same name again overwrites it.
    /// Reading never throws: a missing or broken file just fails to load.
    /// </summary>
    public sealed class CreatureBuildStore
    {
        public const string FolderName = "Creatures";
        public const string Extension = ".json";
        public const string FallbackName = "Creature";

        public CreatureBuildStore(string root)
        {
            if (string.IsNullOrWhiteSpace(root)) throw new ArgumentException("A build folder is needed.", nameof(root));
            Root = root;
        }

        /// <summary>The folder the builds live in.</summary>
        public string Root { get; }

        /// <summary>The game's store, under Application.persistentDataPath/Creatures.</summary>
        public static CreatureBuildStore AtPersistentData() => new CreatureBuildStore(Path.Combine(Application.persistentDataPath, FolderName));

        /// <summary>
        /// The file-safe key for a build name: trimmed, letters, digits, spaces, '-' and '_' kept, anything else '_', at most
        /// <see cref="CreatureBlueprint.MaxNameLength"/> characters; blank becomes <see cref="FallbackName"/>.
        /// </summary>
        public static string KeyFor(string name)
        {
            string trimmed = name?.Trim() ?? "";
            var key = new StringBuilder(trimmed.Length);
            foreach (char c in trimmed)
            {
                if (key.Length >= CreatureBlueprint.MaxNameLength) break;
                bool safe = c < 128 && (char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_');
                key.Append(safe ? c : '_');
            }
            string result = key.ToString().Trim().TrimEnd('.');
            return result.Length > 0 ? result : FallbackName;
        }

        public string PathFor(string name) => Path.Combine(Root, KeyFor(name) + Extension);

        public bool Exists(string name) => File.Exists(PathFor(name));

        /// <summary>Writes <paramref name="blueprint"/> under its own name and returns the key it was saved as.</summary>
        public string Save(CreatureBlueprint blueprint)
        {
            if (blueprint == null) throw new ArgumentNullException(nameof(blueprint));
            Directory.CreateDirectory(Root);
            string key = KeyFor(blueprint.Name);
            string path = Path.Combine(Root, key + Extension);
            string temp = path + ".tmp";
            File.WriteAllText(temp, CreatureBlueprintJson.Save(blueprint, true));
            if (File.Exists(path)) File.Delete(path);
            File.Move(temp, path);
            return key;
        }

        /// <summary>Loads the build saved as <paramref name="name"/>. False (and null) when it is missing or unreadable.</summary>
        public bool TryLoad(string name, out CreatureBlueprint blueprint)
        {
            blueprint = null;
            string path = PathFor(name);
            string json;
            try
            {
                if (!File.Exists(path)) return false;
                json = File.ReadAllText(path);
            }
            catch (Exception)
            {
                return false;
            }
            if (!CreatureBlueprintJson.TryLoad(json, out CreatureBlueprint loaded)) return false;
            blueprint = loaded;
            return true;
        }

        /// <summary>
        /// Marks the build saved as <paramref name="name"/> as the one <paramref name="species"/> wears in the marsh
        /// (a small text file beside the builds, so <see cref="ListNames"/> never shows it). Returns the key stored.
        /// </summary>
        public string SetWorn(SpeciesId species, string name)
        {
            Directory.CreateDirectory(Root);
            string key = KeyFor(name);
            File.WriteAllText(WornPath(species), key);
            return key;
        }

        /// <summary>Goes back to the default species model for <paramref name="species"/>.</summary>
        public void ClearWorn(SpeciesId species)
        {
            string path = WornPath(species);
            if (File.Exists(path)) File.Delete(path);
        }

        /// <summary>The key of the build <paramref name="species"/> wears, or empty for the default model.</summary>
        public string WornKey(SpeciesId species)
        {
            try
            {
                string path = WornPath(species);
                return File.Exists(path) ? KeyFor(File.ReadAllText(path)) : "";
            }
            catch (Exception)
            {
                return "";
            }
        }

        /// <summary>
        /// The build <paramref name="species"/> wears. False (and null) for the default model: none chosen, the file is
        /// gone or unreadable, or it holds a creature of another species.
        /// </summary>
        public bool TryLoadWorn(SpeciesId species, out CreatureBlueprint blueprint)
        {
            blueprint = null;
            string key = WornKey(species);
            if (key.Length == 0 || !TryLoad(key, out CreatureBlueprint loaded) || loaded.Species != species) return false;
            blueprint = loaded;
            return true;
        }

        private string WornPath(SpeciesId species) => Path.Combine(Root, "worn-" + species + ".txt");

        public bool Delete(string name)
        {
            string path = PathFor(name);
            if (!File.Exists(path)) return false;
            File.Delete(path);
            return true;
        }

        /// <summary>The keys of every saved build, sorted A to Z (case ignored). Empty when the folder does not exist.</summary>
        public List<string> ListNames()
        {
            var names = new List<string>();
            if (!Directory.Exists(Root)) return names;
            foreach (string file in Directory.GetFiles(Root, "*" + Extension))
                names.Add(Path.GetFileNameWithoutExtension(file));
            names.Sort(StringComparer.OrdinalIgnoreCase);
            return names;
        }
    }
}
