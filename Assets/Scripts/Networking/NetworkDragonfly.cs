using DragonflyHunter.Adult;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Network glue for the player dragonfly prefab. The owner flies it: flight input, aim assist,
    /// catching and hunger start disabled on the prefab and are switched on only for the owner,
    /// which also takes over the scene's chase camera and HUD. Every other copy is a puppet moved
    /// by the owner-authoritative NetworkTransform, with physics and triggers switched off so it
    /// never catches flies, enters the goal pond, or bumps the local player.
    /// </summary>
    [RequireComponent(typeof(DragonflyController))]
    public class NetworkDragonfly : NetworkBehaviour
    {
        [Tooltip("Components that only the owning player runs: controller, aim assist, catcher, hunger.")]
        [SerializeField] private Behaviour[] ownerOnly;
        [Tooltip("The aim-assist lead marker. The owner detaches it into the world; other copies hide it.")]
        [SerializeField] private Transform leadMarker;
        [Tooltip("Sideways gap between players at spawn so they do not start inside each other.")]
        [SerializeField] private float spawnSpacing = 3f;

        private DragonflyController controller;
        private Rigidbody body;
        private Collider[] colliders;
        private bool markerDetached;

        private void Awake()
        {
            controller = GetComponent<DragonflyController>();
            body = GetComponent<Rigidbody>();
            colliders = GetComponentsInChildren<Collider>(true);
        }

        public override void OnNetworkSpawn()
        {
            if (IsOwner) BecomeLocalPlayer();
            else BecomePuppet();
        }

        private void BecomeLocalPlayer()
        {
            // Client ids count up from the host's 0, so each player starts a little further along.
            transform.position += Vector3.right * (spawnSpacing * OwnerClientId);

            if (leadMarker != null)
            {
                leadMarker.SetParent(null, true);
                markerDetached = true;
            }

            for (int i = 0; i < ownerOnly.Length; i++)
            {
                if (ownerOnly[i] != null) ownerOnly[i].enabled = true;
            }

            LocalDragonflyBinder.Bind(controller);
        }

        private void BecomePuppet()
        {
            if (body != null)
            {
                body.isKinematic = true;
                body.interpolation = RigidbodyInterpolation.None;
            }
            for (int i = 0; i < colliders.Length; i++) colliders[i].enabled = false;
            if (leadMarker != null) leadMarker.gameObject.SetActive(false);
        }

        public override void OnDestroy()
        {
            if (markerDetached && leadMarker != null) Destroy(leadMarker.gameObject);
            base.OnDestroy();
        }
    }
}
