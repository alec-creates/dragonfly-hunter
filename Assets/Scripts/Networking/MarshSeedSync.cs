using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Carries the host's marsh seed to every client. The host spawns one when its session starts, with the seed it is
    /// playing and that marsh's <see cref="Core.MarshLayout.ComputeHash"/>; both arrive with the spawn, so a client (late
    /// joiners too) builds the same marsh from the seed alone before it plays in it, then checks its own hash against the
    /// host's and warns if they differ (another settings asset, or float drift on an unusual platform). Lives on the
    /// MarshSeedSync network prefab, made by Dragonfly Hunter > Build Marsh Generation Assets.
    /// </summary>
    public sealed class MarshSeedSync : NetworkBehaviour
    {
        private readonly NetworkVariable<int> seed = new NetworkVariable<int>();
        private readonly NetworkVariable<ulong> layoutHash = new NetworkVariable<ulong>();

        public int Seed => seed.Value;
        public ulong LayoutHash => layoutHash.Value;

        /// <summary>Host, before spawning: the seed and hash of the marsh it is playing.</summary>
        public void Set(int marshSeed, ulong hash)
        {
            seed.Value = marshSeed;
            layoutHash.Value = hash;
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) return;
            seed.OnValueChanged += OnSeedChanged;
            Apply();
        }

        public override void OnNetworkDespawn()
        {
            seed.OnValueChanged -= OnSeedChanged;
        }

        private void OnSeedChanged(int previous, int current) => Apply();

        private void Apply()
        {
            MarshSpawner marsh = FindAnyObjectByType<MarshSpawner>();
            if (marsh != null) marsh.ApplyHostSeed(seed.Value, layoutHash.Value);
        }
    }
}
