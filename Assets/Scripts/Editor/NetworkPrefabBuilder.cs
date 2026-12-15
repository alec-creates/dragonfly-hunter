using DragonflyHunter.Adult;
using DragonflyHunter.Networking;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEngine;
using static DragonflyHunter.EditorTools.SceneBuildUtils;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// Builds the networked pieces of the marsh: the NetworkDragonfly player prefab, the Bird prefab,
    /// the shared network prefab list, and a NetworkManager on UnityTransport. The MarshRun scene
    /// builder calls these, so rebuilding the scene keeps multiplayer wired.
    /// </summary>
    public static class NetworkPrefabBuilder
    {
        public const string PlayerPrefabPath = PrefabFolder + "/NetworkDragonfly.prefab";
        public const string BirdPrefabPath = PrefabFolder + "/Bird.prefab";
        // Netcode's own default list, which it also keeps up to date as network prefabs are imported.
        private const string PrefabListPath = "Assets/DefaultNetworkPrefabs.asset";
        private const string LocalAddress = "127.0.0.1";
        private const ushort LocalPort = 7777;

        /// <summary>
        /// Adds a NetworkObject and a host-driven NetworkTransform to a new prefab root. Call before
        /// adding NetworkBehaviours such as FlyPrey or BirdPredator.
        /// </summary>
        public static void MakeHostDriven(GameObject root)
        {
            root.AddComponent<NetworkObject>();
            var sync = root.AddComponent<NetworkTransform>();
            sync.AuthorityMode = NetworkTransform.AuthorityModes.Server;
            sync.SyncScaleX = sync.SyncScaleY = sync.SyncScaleZ = false;
        }

        /// <summary>The player prefab. Owner-authoritative movement; owner-only gameplay starts switched off.</summary>
        public static GameObject BuildPlayerPrefab(Material bodyMat, Material eyeMat, Material wingMat, Material leadMat,
                                                   Material burstMat, Vector3 spawnPosition, Vector2 arenaHalfSize)
        {
            GameObject marker = Visual(PrimitiveType.Sphere, null, leadMat, "LeadMarker");
            marker.transform.localScale = Vector3.one * 0.35f;

            DragonflyController controller = FlightTestSceneBuilder.BuildDragonfly(bodyMat, eyeMat, wingMat, marker.transform, burstMat);
            GameObject root = controller.gameObject;
            root.name = "NetworkDragonfly";
            root.transform.SetPositionAndRotation(spawnPosition, Quaternion.identity);
            marker.transform.SetParent(root.transform, false);
            var hunger = root.AddComponent<DragonflyHunger>();

            var so = new SerializedObject(controller);
            so.FindProperty("arenaHalfSize").vector2Value = arenaHalfSize;
            so.ApplyModifiedPropertiesWithoutUndo();

            root.AddComponent<NetworkObject>();
            var sync = root.AddComponent<NetworkTransform>();
            sync.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
            sync.SyncScaleX = sync.SyncScaleY = sync.SyncScaleZ = false;

            // The model child carries the bank and pitch, which the root's yaw-only rotation does not show.
            Transform model = root.transform.Find("Model");
            var modelSync = model.gameObject.AddComponent<NetworkTransform>();
            modelSync.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
            modelSync.InLocalSpace = true;
            modelSync.SyncPositionX = modelSync.SyncPositionY = modelSync.SyncPositionZ = false;
            modelSync.SyncScaleX = modelSync.SyncScaleY = modelSync.SyncScaleZ = false;

            Behaviour[] ownerOnly =
            {
                controller,
                root.GetComponent<InterceptAssist>(),
                root.GetComponent<DragonflyCatcher>(),
                hunger,
            };
            foreach (Behaviour behaviour in ownerOnly) behaviour.enabled = false;

            var network = root.AddComponent<NetworkDragonfly>();
            root.AddComponent<PlayerCombat>();
            var nso = new SerializedObject(network);
            SerializedProperty list = nso.FindProperty("ownerOnly");
            list.arraySize = ownerOnly.Length;
            for (int i = 0; i < ownerOnly.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = ownerOnly[i];
            nso.FindProperty("leadMarker").objectReferenceValue = marker.transform;
            nso.ApplyModifiedPropertiesWithoutUndo();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        /// <summary>
        /// A visiting bird the host runs and every player sees, with its warning: a ground shadow in
        /// <paramref name="shadowMat"/> and the <paramref name="call"/> it gives before a dive.
        /// </summary>
        public static BirdPredator BuildBirdPrefab(Material mat, Material shadowMat, AudioClip call)
        {
            var root = new GameObject("Bird");
            MakeHostDriven(root);
            BirdPredator bird = root.AddComponent<BirdPredator>();

            GameObject body = Visual(PrimitiveType.Capsule, root.transform, mat, "Body");
            body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            body.transform.localScale = new Vector3(0.8f, 1.1f, 0.7f);
            GameObject wings = Visual(PrimitiveType.Cube, root.transform, mat, "Wings");
            wings.transform.localPosition = new Vector3(0f, 0.15f, 0.1f);
            wings.transform.localScale = new Vector3(4f, 0.08f, 0.8f);
            GameObject beak = Visual(PrimitiveType.Cube, root.transform, mat, "Beak");
            beak.transform.localPosition = new Vector3(0f, 0f, 1.2f);
            beak.transform.localScale = new Vector3(0.15f, 0.15f, 0.5f);

            GameObject shadow = Visual(PrimitiveType.Quad, root.transform, shadowMat, "WarningShadow");
            var shadowRenderer = shadow.GetComponent<MeshRenderer>();
            shadowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shadowRenderer.receiveShadows = false;
            var voice = root.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 1f;
            voice.rolloffMode = AudioRolloffMode.Linear;
            voice.minDistance = 10f;
            voice.maxDistance = 90f;
            var cue = root.AddComponent<BirdWarningCue>();
            SetRef(cue, "bird", bird);
            SetRef(cue, "shadow", shadowRenderer);
            SetRef(cue, "callSource", voice);
            SetRef(cue, "callClip", call);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, BirdPrefabPath);
            Object.DestroyImmediate(root);
            return saved.GetComponent<BirdPredator>();
        }

        /// <summary>Adds a NetworkManager on UnityTransport at 127.0.0.1:7777 with the given player prefab.</summary>
        public static NetworkManager AddNetworkManager(GameObject playerPrefab, params Component[] spawnablePrefabs)
        {
            NetworkPrefabsList prefabList = GetOrCreatePrefabList();
            foreach (Component prefab in spawnablePrefabs)
            {
                if (prefab != null && !prefabList.Contains(prefab.gameObject)) prefabList.Add(new NetworkPrefab { Prefab = prefab.gameObject });
            }
            EditorUtility.SetDirty(prefabList);

            var go = new GameObject("NetworkManager");
            var transport = go.AddComponent<UnityTransport>();
            UnityTransport.ConnectionAddressData address = transport.ConnectionData;
            address.Address = LocalAddress;
            address.Port = LocalPort;
            transport.ConnectionData = address;

            var manager = go.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                PlayerPrefab = playerPrefab,
                // Both players already have MarshRun open; nothing for Netcode to load or sync.
                EnableSceneManagement = false,
            };
            manager.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(prefabList);
            return manager;
        }

        private static NetworkPrefabsList GetOrCreatePrefabList()
        {
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(PrefabListPath);
            if (list != null) return list;
            list = ScriptableObject.CreateInstance<NetworkPrefabsList>();
            AssetDatabase.CreateAsset(list, PrefabListPath);
            return list;
        }

        /// <summary>The scene panel with Host, Join and Disconnect, wired to the offline dragonfly.</summary>
        public static NetworkConnectUI AddConnectUI(DragonflyController offlineDragonfly, params GameObject[] offlineOnly)
        {
            var ui = new GameObject("NetworkSession").AddComponent<NetworkConnectUI>();
            var so = new SerializedObject(ui);
            so.FindProperty("address").stringValue = LocalAddress;
            so.FindProperty("port").intValue = LocalPort;
            so.FindProperty("offlineDragonfly").objectReferenceValue = offlineDragonfly;
            SerializedProperty list = so.FindProperty("offlineOnly");
            list.arraySize = offlineOnly.Length;
            for (int i = 0; i < offlineOnly.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = offlineOnly[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return ui;
        }
    }
}
