using DragonflyHunter.Core;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// How other players see a mantis nymph in an online marsh. The nymph itself is the owner's local juvenile body (the
    /// live marsh moves and hunts with it, as with every juvenile); this networked copy, spawned by the host as the
    /// owner's player object while the nymph stage lasts, follows that body through an owner-authoritative
    /// NetworkTransform. The owner hides its own copy, since it already sees the real one. Others see it only while the
    /// owner's nymph is in play. It is not a marsh bug: NPCs hunt and flee adults, and a nymph is beneath their notice.
    /// Molting asks the host for the adult, which replaces this as the player object.
    /// </summary>
    public class NetworkMantisNymph : NetworkBehaviour
    {
        private readonly NetworkVariable<bool> sharedVisible =
            new NetworkVariable<bool>(true, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        private LiveMarsh liveMarsh;

        public override void OnNetworkSpawn()
        {
            // Copies never bump anything; the owner's local body is the one that walks.
            Collider[] colliders = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++) colliders[i].enabled = false;

            if (IsOwner)
            {
                SetVisible(false);
                Follow();
                return;
            }
            sharedVisible.OnValueChanged += OnVisibleChanged;
            SetVisible(sharedVisible.Value);
        }

        public override void OnNetworkDespawn()
        {
            sharedVisible.OnValueChanged -= OnVisibleChanged;
        }

        private void OnVisibleChanged(bool previous, bool current) => SetVisible(current);

        private void SetVisible(bool visible)
        {
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++) renderers[i].enabled = visible;
        }

        private void LateUpdate()
        {
            if (IsSpawned && IsOwner) Follow();
        }

        /// <summary>Owner: stand where the local nymph is, and tell everyone whether it is in play.</summary>
        private void Follow()
        {
            if (liveMarsh == null) liveMarsh = FindAnyObjectByType<LiveMarsh>();
            GameObject body = liveMarsh != null && !liveMarsh.IsAdult && liveMarsh.CurrentSpecies == SpeciesId.PrayingMantis
                ? liveMarsh.ActiveJuvenileBody : null;
            bool inPlay = body != null && body.activeInHierarchy && !GameSession.GameplayPaused
                && !(RunState.Instance != null && RunState.Instance.IsDead);
            if (sharedVisible.Value != inPlay) sharedVisible.Value = inPlay;
            if (body != null) transform.SetPositionAndRotation(body.transform.position, body.transform.rotation);
        }
    }
}
