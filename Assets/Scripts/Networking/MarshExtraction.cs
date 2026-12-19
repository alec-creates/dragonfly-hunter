using System.Collections.Generic;
using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using DragonflyHunter.UI;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// The extraction loop of a marsh run, for this machine's player. Once a marsh is built it places the seed's
    /// extraction zones (<see cref="ExtractionSitePlanner"/>, the same on every machine), switches rare prey over to
    /// carried Gene Samples (<see cref="GameSession.CarriesGeneSamples"/>) and retires the better pond's egg-laying, so
    /// getting out alive is how a run is won. Each frame it finds the local bug, slows it by what it carries, lights up
    /// loaded bugs, picks up Gene Pods (<see cref="GenePodField"/>), and runs the hold-to-extract channel
    /// (<see cref="ExtractionChannel"/>), which a hit breaks. A finished channel banks the samples with
    /// <see cref="GameSession.Extract"/>; death drops them as pods for anyone to steal. Created at start-up like
    /// <see cref="MarshSpawner"/>, and idle in scenes without a marsh.
    /// </summary>
    public sealed class MarshExtraction : MonoBehaviour
    {
        private const float SearchInterval = 1f;
        private static readonly Color GlowColor = new Color(0.55f, 1f, 0.6f);

        private readonly List<ExtractionSite> sites = new List<ExtractionSite>();
        private readonly List<ExtractionZoneView> views = new List<ExtractionZoneView>();
        private readonly List<GeneSample> scratch = new List<GeneSample>(AbdomenLoot.Capacity);
        private readonly List<Transform> glowTargets = new List<Transform>();
        private readonly List<Light> glowLights = new List<Light>();
        private readonly List<bool> glowUsed = new List<bool>();

        private readonly ExtractionChannel channel = new ExtractionChannel();
        private GenePodField pods;
        private MarshSpawner spawner;
        private MarshLayout planned;
        private float nextSearch;
        private RunState run;
        private LocalCombat combat;
        private LiveMarsh live;
        private Transform flyerBody;
        private FlightAbilities flyerAbilities;
        private PlayerCombat owned;

        /// <summary>True while this marsh has extraction zones.</summary>
        public bool IsActive => planned != null;
        public IReadOnlyList<ExtractionSite> Sites => sites;
        public AbdomenLoot Abdomen => run != null ? run.Abdomen : null;
        public ExtractionChannel Channel => channel;

        public bool HasPlayer { get; private set; }
        public Vector3 PlayerPosition { get; private set; }

        /// <summary>The zone the local bug is in, or -1.</summary>
        public int ZoneIndex { get; private set; } = -1;
        /// <summary>True when the local bug may leave through the zone it is in.</summary>
        public bool ZoneAllowed { get; private set; }
        /// <summary>The nearest zone the local bug may use, or -1, and how far it is.</summary>
        public int NearestUsable { get; private set; } = -1;
        public float NearestUsableDistance { get; private set; }

        public float LastInterruptTime { get; private set; } = -100f;
        public GeneSample LastPickup { get; private set; }
        public float LastPickupTime { get; private set; } = -100f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("MarshExtraction");
            DontDestroyOnLoad(go);
            go.AddComponent<MarshExtraction>();
        }

        private void Awake()
        {
            pods = gameObject.AddComponent<GenePodField>();
            pods.PickedUp += OnPickedUp;
            gameObject.AddComponent<ExtractionHUD>().Bind(this);
        }

        private void OnDestroy()
        {
            Unhook();
            if (pods != null) pods.PickedUp -= OnPickedUp;
            Teardown();
        }

        private void Update()
        {
            MarshLayout layout = FindLayout();
            if (layout == null)
            {
                if (IsActive) Teardown();
                return;
            }
            if (layout != planned) Setup(layout);
            Hook();

            ResolvePlayer();
            AbdomenLoot abdomen = Abdomen;
            pods.Tick(HasPlayer, PlayerPosition, abdomen, owned);
            int carried = abdomen != null ? abdomen.Count : 0;
            if (flyerAbilities != null) flyerAbilities.LootSpeedScale = AbdomenLoot.SpeedFor(carried);
            if (owned != null) owned.SetCarriedSamples(carried);
            UpdateGlows(carried);
            TickChannel();
        }

        // ---------- Setup ----------

        private MarshLayout FindLayout()
        {
            if (spawner == null && Time.unscaledTime >= nextSearch)
            {
                nextSearch = Time.unscaledTime + SearchInterval;
                spawner = FindAnyObjectByType<MarshSpawner>();
            }
            return spawner != null ? spawner.Layout : null;
        }

        private void Setup(MarshLayout layout)
        {
            Teardown();
            planned = layout;
            sites.AddRange(ExtractionSitePlanner.Plan(layout));
            for (int i = 0; i < sites.Count; i++)
            {
                Vector3 p = sites[i].Position;
                float ground = MarshLayoutQueries.GroundAt(layout, new Vector2(p.x, p.z));
                views.Add(ExtractionZoneView.Build(transform, sites[i], ground));
            }
            pods.Layout = layout;
            if (GameSession.Exists) GameSession.Instance.CarriesGeneSamples = true;
            RetireGoalPonds();
        }

        private void Teardown()
        {
            planned = null;
            sites.Clear();
            for (int i = 0; i < views.Count; i++) if (views[i] != null) Destroy(views[i].gameObject);
            views.Clear();
            if (pods != null)
            {
                pods.Clear();
                pods.Layout = null;
            }
            for (int i = 0; i < glowLights.Count; i++) if (glowLights[i] != null) Destroy(glowLights[i].gameObject);
            glowLights.Clear();
            glowTargets.Clear();
            glowUsed.Clear();
            if (flyerAbilities != null) flyerAbilities.LootSpeedScale = 1f;
            flyerAbilities = null;
            flyerBody = null;
            channel.Reset();
            if (GameSession.Exists) GameSession.Instance.CarriesGeneSamples = false;
        }

        // Extraction replaces laying eggs in the better pond as the way a marsh run is won.
        private static void RetireGoalPonds()
        {
            GoalPond[] ponds = FindObjectsByType<GoalPond>(FindObjectsInactive.Include);
            for (int i = 0; i < ponds.Length; i++)
            {
                ponds[i].enabled = false;
                Transform beacon = ponds[i].transform.Find("Beacon");
                if (beacon != null) beacon.gameObject.SetActive(false);
            }
        }

        // ---------- Events ----------

        private void Hook()
        {
            if (run != RunState.Instance)
            {
                UnhookRun();
                run = RunState.Instance;
                if (run != null)
                {
                    run.Died += OnDied;
                    run.Respawned += OnRespawned;
                    run.Feedback += OnFeedback;
                    run.Abdomen.Overflowed += OnOverflow;
                }
            }
            if (combat == null)
            {
                combat = FindAnyObjectByType<LocalCombat>();
                if (combat != null) combat.Hurt += OnHurt;
            }
        }

        private void Unhook()
        {
            UnhookRun();
            if (combat != null) combat.Hurt -= OnHurt;
            combat = null;
        }

        private void UnhookRun()
        {
            if (run == null) return;
            run.Died -= OnDied;
            run.Respawned -= OnRespawned;
            run.Feedback -= OnFeedback;
            run.Abdomen.Overflowed -= OnOverflow;
            run = null;
        }

        private void OnDied()
        {
            if (!IsActive || run == null) return;
            ResolvePlayer();
            scratch.Clear();
            int count = run.Abdomen.TakeAll(scratch);
            for (int i = 0; i < count; i++) pods.Drop(scratch[i], PlayerPosition, i, count, owned);
            channel.Reset();
        }

        private void OnOverflow(GeneSample sample)
        {
            if (IsActive) pods.Drop(sample, PlayerPosition, 0, 1, owned);
        }

        private void OnRespawned() => channel.Reset();

        private void OnFeedback(ThreatBeat beat)
        {
            if (beat == ThreatBeat.ShieldAbsorb) OnHurt();
        }

        private void OnHurt()
        {
            if (!channel.IsChanneling) return;
            channel.NotifyDamaged();
            LastInterruptTime = Time.unscaledTime;
        }

        private void OnPickedUp(GeneSample sample)
        {
            LastPickup = sample;
            LastPickupTime = Time.unscaledTime;
        }

        // ---------- The local player ----------

        private void ResolvePlayer()
        {
            owned = null;
            if (NetSession.IsActive && combat != null)
            {
                IReadOnlyList<PlayerCombat> players = combat.Players;
                for (int i = 0; i < players.Count; i++)
                {
                    if (players[i] != null && players[i].IsSpawned && players[i].IsOwner)
                    {
                        owned = players[i];
                        break;
                    }
                }
            }

            if (live == null) live = FindAnyObjectByType<LiveMarsh>();
            Transform body = null;
            if (owned != null) body = owned.transform;
            else if (live != null)
            {
                GameObject active = live.IsAdult ? live.ActiveAdultBody : live.ActiveJuvenileBody;
                if (active != null && active.activeInHierarchy) body = active.transform;
            }

            HasPlayer = body != null;
            if (HasPlayer) PlayerPosition = body.position;
            if (body != flyerBody)
            {
                if (flyerAbilities != null) flyerAbilities.LootSpeedScale = 1f;
                flyerBody = body;
                flyerAbilities = body != null && body.TryGetComponent(out IAbilityFlyer flyer) ? flyer.Abilities : null;
            }
        }

        private void TickChannel()
        {
            ZoneIndex = -1;
            ZoneAllowed = false;
            NearestUsable = -1;
            NearestUsableDistance = 0f;
            SpeciesId species = GameSession.Exists ? GameSession.Instance.Lineage.SpeciesId : SpeciesId.Dragonfly;
            LifeStageId stage = live != null ? live.Stage : LifeStageId.Adult;
            float best = float.MaxValue;
            for (int i = 0; i < sites.Count; i++)
            {
                bool usable = ExtractionZoneRules.Allows(sites[i].Kind, species, stage);
                bool inside = HasPlayer && sites[i].Contains(PlayerPosition);
                if (inside && ZoneIndex < 0)
                {
                    ZoneIndex = i;
                    ZoneAllowed = usable;
                }
                if (usable && HasPlayer)
                {
                    float d = Vector3.Distance(PlayerPosition, sites[i].Position);
                    if (d < best)
                    {
                        best = d;
                        NearestUsable = i;
                        NearestUsableDistance = d;
                    }
                }
                if (i < views.Count && views[i] != null) views[i].UsableByLocal = usable;
            }

            bool canChannel = HasPlayer && run != null && !run.IsDead && GameSession.Exists && !GameSession.GameplayPaused;
            bool completed = channel.Tick(Time.deltaTime, ZoneIndex >= 0 && ZoneAllowed, canChannel);
            for (int i = 0; i < views.Count; i++)
                if (views[i] != null) views[i].Channeling = i == ZoneIndex && channel.IsChanneling;
            if (completed) Extract(sites[ZoneIndex].Kind);
        }

        private void Extract(ExtractionZoneKind kind)
        {
            scratch.Clear();
            if (run != null) run.Abdomen.TakeAll(scratch);
            GameSession.Instance.Extract(kind, scratch);
        }

        // ---------- Glow on loaded bugs ----------

        private void UpdateGlows(int localCarried)
        {
            for (int i = 0; i < glowUsed.Count; i++) glowUsed[i] = false;
            if (HasPlayer && flyerBody != null) SetGlow(flyerBody, AbdomenLoot.GlowFor(localCarried));
            if (combat != null)
            {
                IReadOnlyList<PlayerCombat> players = combat.Players;
                for (int i = 0; i < players.Count; i++)
                {
                    PlayerCombat p = players[i];
                    if (p == null || p == owned || !p.IsSpawned || p.CarriedSamples <= 0) continue;
                    SetGlow(p.transform, AbdomenLoot.GlowFor(p.CarriedSamples));
                }
            }
            for (int i = glowLights.Count - 1; i >= 0; i--)
            {
                if (glowUsed[i] && glowTargets[i] != null) continue;
                if (glowTargets[i] == null)
                {
                    if (glowLights[i] != null) Destroy(glowLights[i].gameObject);
                    glowLights.RemoveAt(i);
                    glowTargets.RemoveAt(i);
                    glowUsed.RemoveAt(i);
                }
                else if (glowLights[i] != null)
                {
                    glowLights[i].enabled = false;
                }
            }
        }

        private void SetGlow(Transform target, float glow)
        {
            int index = glowTargets.IndexOf(target);
            if (index < 0)
            {
                if (glow <= 0f) return;
                var light = new GameObject("SampleGlow").AddComponent<Light>();
                light.transform.SetParent(target, false);
                light.transform.localPosition = new Vector3(0f, 0f, -0.6f);
                light.type = LightType.Point;
                light.color = GlowColor;
                light.range = 3f;
                light.shadows = LightShadows.None;
                glowTargets.Add(target);
                glowLights.Add(light);
                glowUsed.Add(false);
                index = glowTargets.Count - 1;
            }
            glowUsed[index] = true;
            Light l = glowLights[index];
            if (l == null) return;
            l.enabled = glow > 0f;
            l.intensity = glow * (1.6f + Mathf.Sin(Time.time * 3f) * 0.2f);
        }
    }
}
