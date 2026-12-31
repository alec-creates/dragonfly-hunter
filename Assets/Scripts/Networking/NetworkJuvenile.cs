using System.Collections.Generic;
using DragonflyHunter.Core;
using DragonflyHunter.Nymph;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// How other players see a juvenile in an online marsh: the dragonfly nymph, the moth larva and the mantis nymph
    /// (every <see cref="JuvenileCatalog"/> row is <see cref="JuvenileDefinition.SharedOnline"/>), so everyone feeds
    /// side by side in the opening frenzy. The juvenile itself is the owner's local body (the live marsh moves and hunts
    /// with it, as always); this networked copy, spawned by the host as the owner's player object while the juvenile
    /// stage lasts, follows that body through an owner-authoritative NetworkTransform. The host stamps the species before
    /// spawning. The mantis wears the prefab's own nymph model; the other species copy the meshes of this machine's local
    /// juvenile body of that species, which every machine builds the same. The owner hides its
    /// own copy, since it already sees the real one. Others see it only while the owner's juvenile is in play. It is not
    /// a marsh bug: NPCs hunt and flee adults, and a juvenile is beneath their notice. Molting asks the host for the adult,
    /// which replaces this as the player object.
    /// </summary>
    public class NetworkJuvenile : NetworkBehaviour
    {
        private readonly NetworkVariable<bool> sharedVisible =
            new NetworkVariable<bool>(true, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<int> species =
            new NetworkVariable<int>((int)SpeciesId.PrayingMantis, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private readonly List<Renderer> shown = new List<Renderer>();
        private LiveMarsh liveMarsh;

        public SpeciesId Species => (SpeciesId)species.Value;

        /// <summary>Host only, before spawning: which juvenile this copy is.</summary>
        public void SetSpecies(SpeciesId id) => species.Value = (int)id;

        public override void OnNetworkSpawn()
        {
            // Copies never bump anything; the owner's local body is the one that moves.
            Collider[] colliders = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++) colliders[i].enabled = false;
            liveMarsh = FindAnyObjectByType<LiveMarsh>();
            BuildLook();

            if (IsOwner)
            {
                SetVisible(false);
                Follow();
                return;
            }
            sharedVisible.OnValueChanged += OnVisibleChanged;
            SetVisible(sharedVisible.Value);
        }

        public override void OnNetworkDespawn() => sharedVisible.OnValueChanged -= OnVisibleChanged;

        /// <summary>
        /// The mantis keeps the prefab's nymph model. Any other species switches that model off for good and copies its
        /// own local juvenile body; without one (a marsh missing that body) the nymph model stands in rather than nothing.
        /// </summary>
        private void BuildLook()
        {
            shown.Clear();
            Renderer[] own = GetComponentsInChildren<Renderer>(true);
            GameObject source = Species == SpeciesId.PrayingMantis || liveMarsh == null ? null : liveMarsh.JuvenileBodyFor(Species);
            if (source != null)
            {
                for (int i = 0; i < own.Length; i++) own[i].forceRenderingOff = true;
                Transform look = JuvenileLook.CopyMeshes(source, transform, shown);
                // The owner never sees its own copy.
                if (IsOwner) return;
                if (Species == SpeciesId.Moth) RigAnimator.Ensure<CrawlWave>(gameObject, look);
                else RigAnimator.Ensure<SwimWag>(gameObject, look);
            }
            else
            {
                shown.AddRange(own);
                if (!IsOwner) RigAnimator.Ensure<MantisNymphWalk>(gameObject, transform.Find(MantisPlaceholderShape.ModelName));
            }
        }

        private void OnVisibleChanged(bool previous, bool current) => SetVisible(current);

        private void SetVisible(bool visible)
        {
            for (int i = 0; i < shown.Count; i++)
                if (shown[i] != null) shown[i].enabled = visible;
        }

        private void LateUpdate()
        {
            if (IsSpawned && IsOwner) Follow();
        }

        /// <summary>Owner: stand where the local juvenile is, and tell everyone whether it is in play.</summary>
        private void Follow()
        {
            if (liveMarsh == null) liveMarsh = FindAnyObjectByType<LiveMarsh>();
            GameObject body = liveMarsh != null && !liveMarsh.IsAdult && liveMarsh.CurrentSpecies == Species
                ? liveMarsh.ActiveJuvenileBody : null;
            bool inPlay = body != null && body.activeInHierarchy && !GameSession.GameplayPaused
                && !(RunState.Instance != null && RunState.Instance.IsDead);
            if (sharedVisible.Value != inPlay) sharedVisible.Value = inPlay;
            if (body != null) transform.SetPositionAndRotation(body.transform.position, body.transform.rotation);
        }
    }
}
