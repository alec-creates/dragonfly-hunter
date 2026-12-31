using System.Collections.Generic;
using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using DragonflyHunter.UI;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Plays the marsh's <see cref="ApexTerritory"/> for the local player: finds the generated marsh and the local adult,
    /// ticks this life's hold, shows the ring (<see cref="TerritoryRing"/>) and the badge (<see cref="TerritoryHUD"/>), and
    /// counts a finished defense toward the bloodline. Each machine judges only its own player and shares one flag,
    /// <see cref="PlayerCombat.WearsApexCrown"/>, which is how the others know the crown is taken. A defense does not end
    /// the life. A dragonfly can go on to lay eggs at the pond; a crowned mantis can lay its egg case on the reed inside the
    /// circle (<see cref="OothecaReed"/>), which completes its life the way the pond does, or keep hunting. Like the pond's
    /// eggs, the case is decided by the machine whose player lays it.
    /// Nothing happens in the Arena. Created automatically and kept across scene loads.
    /// </summary>
    public sealed class MarshTerritory : MonoBehaviour
    {
        private const float SearchInterval = 1f;

        private MarshSpawner spawner;
        private LiveMarsh live;
        private LocalCombat combat;
        private float nextSearch;
        private MarshLayout planned;
        private TerritoryRing ring;
        private PlayerCombat owned;
        private OothecaReed reed;
        private readonly OothecaHold eggs = new OothecaHold();
        private float lastVitality;

        /// <summary>The local Apex Elder's hold, or null when the local player cannot claim (no marsh, not an Apex Elder, dead).</summary>
        public ApexTerritory Hold { get; private set; }

        /// <summary>True while another player wears the crown.</summary>
        public bool RivalCrowned { get; private set; }

        /// <summary>Metres from the local player to the territory's centre, along the ground.</summary>
        public float Distance { get; private set; }

        /// <summary>
        /// When the local player last finished a defense that grew the bloodline (unscaled time), and the morph that unlocked
        /// with it, if any was left.
        /// </summary>
        public float DefendedTime { get; private set; } = -100f;
        public MorphDefinition DefendedMorph { get; private set; }

        /// <summary>The local mantis may lay its egg case now, once it is at the reed.</summary>
        public bool CanLayEggs { get; private set; }

        /// <summary>It is at the reed: holding Interact lays the egg case.</summary>
        public bool IsAtReed { get; private set; }

        /// <summary>0 to 1 through that hold.</summary>
        public float EggProgress => eggs.Progress;

        /// <summary>World position of the tip of the egg case's reed. Meaningful while <see cref="CanLayEggs"/>.</summary>
        public Vector3 ReedTip => reed != null ? reed.Tip : Vector3.zero;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("MarshTerritory");
            DontDestroyOnLoad(go);
            go.AddComponent<MarshTerritory>();
        }

        private void Awake() => gameObject.AddComponent<TerritoryHUD>().Bind(this);

        private void Update()
        {
            Hold = null;
            RivalCrowned = false;
            CanLayEggs = false;
            IsAtReed = false;
            Search();
            MarshLayout layout = spawner != null && GameSession.Exists && !GameSession.Instance.InArena ? spawner.Layout : null;
            if (layout != planned) Plan(layout);
            if (layout == null)
            {
                if (spawner != null && spawner.Stock != null) spawner.Stock.IsHeld = false;
                return;
            }

            Transform body = LocalAdult();
            LifeProgress life = LifeGrowth.LocalAdultLife;
            bool playing = life != null && body != null && RunState.Instance != null && !RunState.Instance.IsDead
                           && !GameSession.Instance.GenerationComplete;
            bool yields = false;
            if (combat != null)
            {
                IReadOnlyList<PlayerCombat> players = combat.Players;
                for (int i = 0; i < players.Count; i++)
                {
                    PlayerCombat rival = players[i];
                    if (rival == null || rival == owned || !rival.IsSpawned || !rival.WearsApexCrown) continue;
                    RivalCrowned = true;
                    yields |= owned != null && playing && ApexTerritory.Yields(life.Territory.IsCrowned, owned.OwnerClientId, rival.OwnerClientId);
                }
            }

            if (playing) Play(life, layout, body.position, yields);
            else GameSession.Instance.Life.Territory.Release();
            // Read only where the world is decided; there every player's crown is known (PlayerCombat.WearsApexCrown).
            spawner.Stock.IsHeld = RivalCrowned || GameSession.Instance.Life.Territory.IsCrowned;
            TickEggs(playing, life, body);
            if (owned != null) owned.SetApexCrown(GameSession.Instance.Life.Territory.IsCrowned);
            ring.Show(Hold, RivalCrowned);
        }

        private void Play(LifeProgress life, MarshLayout layout, Vector3 position, bool yields)
        {
            GrowthStage stage = life.Growth.Stage;
            ApexTerritory territory = life.Territory;
            bool wasDefended = territory.IsDefended;
            if (!GameSession.GameplayPaused)
                territory.Tick(Time.deltaTime, stage, ApexTerritory.Contains(layout.PlayableBounds, position), yields);
            if (stage != GrowthStage.ApexElder) return;

            Hold = territory;
            Distance = Vector2.Distance(new Vector2(position.x, position.z), ApexTerritory.CenterOf(layout.PlayableBounds));
            if (wasDefended || !territory.IsDefended) return;
            if (!GameSession.Instance.TryEarnBloodline(out MorphDefinition unlocked)) return;
            DefendedMorph = unlocked;
            DefendedTime = Time.unscaledTime;
        }

        private void TickEggs(bool playing, LifeProgress life, Transform body)
        {
            NetworkMantis mantis = playing && owned != null ? owned.Bug as NetworkMantis : null;
            CanLayEggs = mantis != null && EggLayingRules.CanLayOotheca(life.Growth.Stage, QuickTest.Enabled, life.Territory.IsCrowned);
            IsAtReed = CanLayEggs && OothecaReedSpot.IsBeside(reed.Spot, body.position);
            float vitality = owned != null ? owned.Vitality : 0f;
            bool disturbed = vitality < lastVitality || (owned != null && owned.IsHeld) || (mantis != null && IsGrabbing(mantis.Grabber));
            lastVitality = vitality;
            // In a shared marsh the pause menu does not pause the game; it only holds back input.
            bool playable = !GameSession.GameplayPaused && !FlightInput.Suppressed;
            if (!eggs.Tick(Time.deltaTime, IsAtReed && playable, CommonInput.InteractHeld, disturbed)) return;
            reed.ShowEggCase();
            GameSession.Instance.CompleteGeneration();
        }

        private static bool IsGrabbing(MantisGrabber grabber) =>
            grabber != null && grabber.Phase != MantisGrabPhase.Ready && grabber.Phase != MantisGrabPhase.Recovering;

        private void Search()
        {
            if (Time.unscaledTime < nextSearch) return;
            nextSearch = Time.unscaledTime + SearchInterval;
            if (spawner == null) spawner = FindAnyObjectByType<MarshSpawner>();
            if (live == null) live = FindAnyObjectByType<LiveMarsh>();
            if (combat == null) combat = FindAnyObjectByType<LocalCombat>();
        }

        private void Plan(MarshLayout layout)
        {
            planned = layout;
            // A hold belongs to the marsh it was won in: joining another marsh or leaving for the menu ends it.
            if (GameSession.Exists) GameSession.Instance.Life.Territory.Release();
            if (owned != null) owned.SetApexCrown(false);
            if (ring != null) Destroy(ring.gameObject);
            ring = layout != null ? TerritoryRing.Build(transform, layout) : null;
            if (reed != null) Destroy(reed.gameObject);
            reed = layout != null ? OothecaReed.Build(transform, layout) : null;
        }

        // Online the spawned bug the player owns; offline the marsh's own adult.
        private Transform LocalAdult()
        {
            owned = null;
            if (NetSession.IsActive && combat != null)
            {
                IReadOnlyList<PlayerCombat> players = combat.Players;
                for (int i = 0; i < players.Count; i++)
                    if (players[i] != null && players[i].IsSpawned && players[i].IsOwner) owned = players[i];
            }
            if (owned != null) return owned.transform;
            GameObject adult = live != null && live.IsAdult ? live.ActiveAdultBody : null;
            return adult != null && adult.activeInHierarchy ? adult.transform : null;
        }
    }
}
