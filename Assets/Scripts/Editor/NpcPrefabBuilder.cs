using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using UnityEditor;
using UnityEngine;
using static DragonflyHunter.EditorTools.SceneBuildUtils;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// Builds the NPC bug prefabs the marsh's <see cref="MarshNpcSpawner"/> uses: a dragonfly with the real
    /// dragonfly body (in its own colours, so players can tell it apart), and placeholder moth and mantis bodies.
    /// Every one is host-driven: the host runs the brain and clients see the synced transform. The moth is also a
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

            GameObject b = Visual(PrimitiveType.Capsule, root.transform, body, "Body");
            b.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            b.transform.localScale = new Vector3(0.16f, 0.22f, 0.16f);
            GameObject w = Visual(PrimitiveType.Cube, root.transform, wing, "Wings");
            w.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            w.transform.localScale = new Vector3(0.9f, 0.01f, 0.4f);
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
            GameObject b = Visual(PrimitiveType.Capsule, root.transform, body, "Body");
            b.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            b.transform.localRotation = Quaternion.Euler(60f, 0f, 0f);
            b.transform.localScale = new Vector3(0.18f, 0.45f, 0.18f);
            GameObject head = Visual(PrimitiveType.Sphere, root.transform, body, "Head");
            head.transform.localPosition = new Vector3(0f, 0.72f, 0.35f);
            head.transform.localScale = new Vector3(0.22f, 0.16f, 0.16f);
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject arm = Visual(PrimitiveType.Cube, root.transform, body, side < 0 ? "ForelegL" : "ForelegR");
                arm.transform.localPosition = new Vector3(side * 0.09f, 0.5f, 0.45f);
                arm.transform.localRotation = Quaternion.Euler(-35f, 0f, 0f);
                arm.transform.localScale = new Vector3(0.05f, 0.05f, 0.35f);
            }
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
