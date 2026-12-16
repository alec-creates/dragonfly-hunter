using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>Finds a registered network prefab by one of its components, so a body needs no scene reference.</summary>
    public static class NetworkPrefabLookup
    {
        /// <summary>The first registered prefab carrying <typeparamref name="T"/>, or null.</summary>
        public static GameObject Find<T>(NetworkManager networkManager) where T : Component
        {
            if (networkManager == null) return null;
            // The flat list is only filled once the session starts, so look in the prefab lists as well.
            var prefabs = networkManager.NetworkConfig.Prefabs.Prefabs;
            for (int i = 0; i < prefabs.Count; i++)
            {
                GameObject prefab = prefabs[i].Prefab;
                if (prefab != null && prefab.GetComponent<T>() != null) return prefab;
            }
            foreach (NetworkPrefabsList list in networkManager.NetworkConfig.Prefabs.NetworkPrefabsLists)
            {
                if (list == null) continue;
                foreach (NetworkPrefab entry in list.PrefabList)
                    if (entry.Prefab != null && entry.Prefab.GetComponent<T>() != null) return entry.Prefab;
            }
            return null;
        }
    }
}
