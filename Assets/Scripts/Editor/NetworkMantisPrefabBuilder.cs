using DragonflyHunter.Adult;
using DragonflyHunter.Networking;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;
using static DragonflyHunter.EditorTools.SceneBuildUtils;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// <c>Dragonfly Hunter &gt; Build Network Mantis Prefab</c>: the networked player mantis, host-driven like the bird (a
    /// server-authoritative NetworkTransform), with a walking collider, the controller, the primitive placeholder body (built
    /// at run time until a "Model" child is added), and the mantis network glue and combat. Registers it in the shared
    /// network prefab list so the Arena finds it. Safe to run again: it overwrites the prefab and never lists it twice.
    /// It also builds <c>NetworkJuvenile</c>, the copy of a player's juvenile (any species) that others see in an online
    /// marsh: an owner-authoritative NetworkTransform and the primitive mantis nymph body (other species swap in a copy of
    /// their local juvenile's meshes at run time), listed the same way.
    /// </summary>
    public static class NetworkMantisPrefabBuilder
    {
        public const string PrefabPath = PrefabFolder + "/NetworkMantis.prefab";
        public const string NymphPrefabPath = PrefabFolder + "/NetworkJuvenile.prefab";
        private const string PrefabListPath = "Assets/DefaultNetworkPrefabs.asset";

        [MenuItem("Dragonfly Hunter/Build Network Mantis Prefab")]
        public static void BuildFromMenu()
        {
            GameObject saved = Build();
            BuildNymph();
            EditorGUIUtility.PingObject(saved);
            Debug.Log("Dragonfly Hunter: built " + PrefabPath + " and " + NymphPrefabPath + " and listed them in " + PrefabListPath + ".");
        }

        /// <summary>The juvenile others see online. The owner's local juvenile moves it; the owner's own copy stays hidden.</summary>
        public static GameObject BuildNymph()
        {
            var root = new GameObject("NetworkJuvenile");
            var placeholder = root.AddComponent<MantisPlaceholderBody>();
            SetRef(placeholder, "bodyMaterial", MantisBuilder.BodyMaterial);
            SetRef(placeholder, "wingMaterial", MantisBuilder.BodyMaterial);
            var so = new SerializedObject(placeholder);
            so.FindProperty("nymph").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();

            root.AddComponent<NetworkObject>();
            var sync = root.AddComponent<NetworkTransform>();
            sync.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
            sync.SyncScaleX = sync.SyncScaleY = sync.SyncScaleZ = false;
            root.AddComponent<NetworkJuvenile>();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, NymphPrefabPath);
            Object.DestroyImmediate(root);
            Register(saved);
            return saved;
        }

        public static GameObject Build()
        {
            var root = new GameObject("NetworkMantis");
            var body = root.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            // Lying along the body with its underside at the root, so the root is where the feet touch the ground.
            var collider = root.AddComponent<CapsuleCollider>();
            collider.direction = 2;
            collider.radius = 0.25f;
            collider.height = 1.3f;
            collider.center = new Vector3(0f, 0.25f, -0.05f);

            var placeholder = root.AddComponent<MantisPlaceholderBody>();
            SetRef(placeholder, "bodyMaterial", MantisBuilder.BodyMaterial);
            SetRef(placeholder, "wingMaterial", MantisBuilder.WingMaterial);
            root.AddComponent<MantisController>();

            NetworkPrefabBuilder.MakeHostDriven(root);
            root.AddComponent<NetworkMantis>();
            root.AddComponent<PlayerCombat>();
            root.AddComponent<MantisGrabber>();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            Register(saved);
            return saved;
        }

        private static void Register(GameObject prefab)
        {
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(PrefabListPath);
            if (list == null)
            {
                Debug.LogWarning("Dragonfly Hunter: no " + PrefabListPath + " yet. Build the Marsh Run scene first, then run this again.");
                return;
            }
            if (list.Contains(prefab)) return;
            list.Add(new NetworkPrefab { Prefab = prefab });
            EditorUtility.SetDirty(list);
            AssetDatabase.SaveAssets();
        }
    }
}
