using System.Collections.Generic;
using DragonflyHunter.Networking;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// Puts one bird over each circle centre. Offline the birds are local. In a network session only
    /// the host spawns them, as networked objects every player sees; clients show the host's birds.
    /// Switching between the two replaces the flock.
    /// </summary>
    public class BirdSpawner : MonoBehaviour
    {
        [SerializeField] private BirdPredator birdPrefab;
        [Tooltip("World positions the birds circle over. The height is the circling height.")]
        [SerializeField] private List<Vector3> circleCentres = new List<Vector3>();

        private readonly List<BirdPredator> birds = new List<BirdPredator>();
        private WorldRole role;
        private bool started;

        private void Start()
        {
            role = NetSession.Role;
            Refill();
            started = true;
        }

        private void Update()
        {
            if (!started) return;
            WorldRole current = NetSession.Role;
            if (current == role) return;

            role = current;
            for (int i = 0; i < birds.Count; i++)
            {
                if (birds[i] != null) NetSession.Remove(birds[i].gameObject);
            }
            birds.Clear();
            Refill();
        }

        private void Refill()
        {
            if (role == WorldRole.Remote || birdPrefab == null) return;
            Transform parent = role == WorldRole.Offline ? transform : null;
            for (int i = 0; i < circleCentres.Count; i++)
            {
                BirdPredator bird = Instantiate(birdPrefab, circleCentres[i], Quaternion.identity, parent);
                birds.Add(bird);
                NetSession.SpawnIfAuthority(bird.gameObject);
            }
        }
    }
}
