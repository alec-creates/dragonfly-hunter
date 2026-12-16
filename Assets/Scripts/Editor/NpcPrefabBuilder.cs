using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using UnityEditor;
using UnityEngine;
using static DragonflyHunter.EditorTools.SceneBuildUtils;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// Builds the NPC bug prefabs the marsh's <see cref="MarshNpcSpawner"/> uses, each on its species' real model
    /// (dragonfly, moth, mantis) so <see cref="NpcPartLooks"/> dresses it in the parts it wears, the same looks players
    /// get. Every one is host-driven: the host runs the brain and clients see the synced transform. The moth is also a
    /// <see cref="FlyPrey"/> with custom movement, so a player dragonfly catches it like a fly.
    /// </summary>
    public static class NpcPrefabBuilder
    {
        public const string DragonflyPath = PrefabFolder + "/NpcDragonfly.prefab";
        public const string MothPath = PrefabFolder + "/NpcMoth.prefab";
        public const string MantisPath = PrefabFolder + "/NpcMantis.prefab";

        public static NpcBug BuildDragonfly(Material wingMat)
        {
            Material body = MakeMaterial("NpcDragonflyBody", new Color(0.75f, 0.28f, 0.12f));
            Material eyes = MakeMaterial("NpcDragonflyEyes", new Color(0.55f, 0.12f, 0.10f));
            var root = new GameObject("NpcDragonfly");
            NetworkPrefabBuilder.MakeHostDriven(root);
            FlightTestSceneBuilder.BuildDragonflyModel(root.transform, body, eyes, wingMat);
            NpcBug bug = AddBug(root, SpeciesId.Dragonfly, flies: true);
            return Save(root, DragonflyPath, bug);
        }

        public static NpcBug BuildMoth()
        {
            Material body = MakeMaterial("NpcMothBody", new Color(0.62f, 0.55f, 0.42f));
            Material wing = MakeMaterial("NpcMothWing", new Color(0.88f, 0.84f, 0.70f));
            var root = new GameObject("NpcMoth");
            var col = root.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.45f;
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            NetworkPrefabBuilder.MakeHostDriven(root);

            var prey = root.AddComponent<FlyPrey>();
            var so = new SerializedObject(prey);
            so.FindProperty("evolutionPoints").intValue = 8;
            so.FindProperty("useCustomMovement").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();

            // The player moth's model, so the worn parts sit where they do on a player.
            MothBuilder.BuildModel(root.transform, body, wing);
            // A faint glowing tail: with the marsh's bloom it shows moths up at dusk.
            Material glow = MakeGlowMaterial("NpcMothGlow", new Color(0.9f, 0.95f, 0.7f), new Color(1.6f, 1.8f, 0.9f));
            GameObject tail = Visual(PrimitiveType.Sphere, root.transform, glow, "GlowTail");
            tail.transform.localPosition = new Vector3(0f, 0f, -0.2f);
            tail.transform.localScale = Vector3.one * 0.09f;
            NpcBug bug = AddBug(root, SpeciesId.Moth, flies: true);
            // A patrolling moth is slow; a startled one bolts, so a hunting dragonfly has to work for it.
            var tuning = new SerializedObject(bug);
            tuning.FindProperty("fleeSpeedScale").floatValue = 3.5f;
            tuning.ApplyModifiedPropertiesWithoutUndo();
            return Save(root, MothPath, bug);
        }

        public static NpcBug BuildMantis()
        {
            Material body = MakeMaterial("NpcMantisBody", new Color(0.45f, 0.70f, 0.25f));
            var root = new GameObject("NpcMantis");
            NetworkPrefabBuilder.MakeHostDriven(root);
            // Bigger than a dragonfly, standing up in the reeds; the forelegs come from its worn part.
            MantisBuilder.BuildModel(root.transform, body, MantisBuilder.WingMaterial, 1.3f, 0.45f);
            NpcBug bug = AddBug(root, SpeciesId.PrayingMantis, flies: false);
            return Save(root, MantisPath, bug);
        }

        private static NpcBug AddBug(GameObject root, SpeciesId species, bool flies)
        {
            var bug = root.AddComponent<NpcBug>();
            var so = new SerializedObject(bug);
            so.FindProperty("species").enumValueIndex = (int)species;
            so.FindProperty("flies").boolValue = flies;
            so.ApplyModifiedPropertiesWithoutUndo();
            root.AddComponent<NpcPartLooks>();
            root.AddComponent<NpcAiDriver>();
            return bug;
        }

        private static NpcBug Save(GameObject root, string path, NpcBug bug)
        {
            EnsureFolder(PrefabFolder);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return saved.GetComponent<NpcBug>();
        }
    }
}
