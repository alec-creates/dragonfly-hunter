using System.Collections.Generic;
using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// The marsh's hazard plants. Every machine grows the same plants, in the same order, from its generated marsh's
    /// <see cref="MarshLayout.Hazards"/> (<see cref="MarshSpawner"/> hands them over; the host shares only the seed),
    /// picking each plant's <see cref="HazardPlant"/> asset by its <see cref="HazardLook"/>, and draws them with
    /// <see cref="HazardPlantView"/>. Scenes without a generated marsh (the Arena, the nymph sandbox) get none. Where the world is
    /// decided (offline, or on the host) it checks every bug and fly against every plant with <see cref="HazardRules"/>:
    /// damage goes through the marsh's wound path (<see cref="HazardStrikeProxy"/>, never lethal, with the usual hit
    /// feedback), holds and slows are kept per bug in a <see cref="HazardStatus"/> and sent to the player's own machine,
    /// which applies them to its flight (<see cref="FlightAbilities.HazardSpeedScale"/>). NPCs and flies are moved by the
    /// host, so it applies theirs directly. A snapping plant's cycle and a sundew's grab are shown on every machine by a
    /// small message. Hiding needs no message: <see cref="HazardCover"/> works it out from synced positions, so each
    /// machine dims other players hidden in a fern and NPC hunters ignore them. Created once at start-up, like
    /// <see cref="HitFeedback"/>.
    /// </summary>
    public sealed class MarshHazards : MonoBehaviour
    {
        private const string TouchMessage = "hz-touch";
        private const string FxMessage = "hz-fx";
        private const byte FxOpen = (byte)SnapPhase.Open;
        private const byte FxTelegraph = (byte)SnapPhase.Telegraph;
        private const byte FxShut = (byte)SnapPhase.Shut;
        private const byte FxGrab = 3;
        private const byte FxShake = 4;
        private const float LookSeconds = 0.2f;
        private const float ForgetSeconds = 5f;

        private sealed class Planted
        {
            public HazardPlantTuning Tuning;
            public Vector3 Position;
            public HazardPlantView View;
            public readonly HazardHitClock Clock = new HazardHitClock();
            public readonly SnapTrapCycle Snap = new SnapTrapCycle();
            public bool Occupied;
        }

        private sealed class Dimmed
        {
            public Renderer[] Renderers;
            public MorphLook Look;
            public bool Seen;
        }

        private readonly List<Planted> plants = new List<Planted>();
        private readonly Dictionary<HazardLook, HazardPlant> plantTypes = new Dictionary<HazardLook, HazardPlant>();
        // Host: holds and slows of players and flies, by combat id. NPCs keep their own.
        private readonly Dictionary<int, HazardStatus> statuses = new Dictionary<int, HazardStatus>();
        private readonly List<int> forget = new List<int>();
        private readonly List<ulong> recipients = new List<ulong>();
        private readonly List<IMarshBug> seen = new List<IMarshBug>();
        private readonly Dictionary<Transform, Dimmed> dimmed = new Dictionary<Transform, Dimmed>();
        private readonly List<Transform> undim = new List<Transform>();
        private MaterialPropertyBlock block;
        private Transform root;
        private HazardStrikeProxy proxy;
        private CustomMessagingManager registeredWith;
        private bool registeredAsServer;
        private float lookTimer;
        private float forgetTimer;

        // This machine's own player: the status the host sent, applied to its flight.
        private readonly HazardStatus own = new HazardStatus();
        private FlightAbilities ownAbilities;
        private bool ownApplied;
        private LocalCombat local;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("MarshHazards");
            DontDestroyOnLoad(go);
            go.AddComponent<MarshHazards>();
        }

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            var proxyObject = new GameObject("HazardStrikeProxy");
            proxyObject.transform.SetParent(transform, false);
            proxy = proxyObject.AddComponent<HazardStrikeProxy>();
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            foreach (HazardPlant type in Resources.LoadAll<HazardPlant>(HazardPlant.ResourceFolder))
                if (type != null && !plantTypes.ContainsKey(type.Look)) plantTypes.Add(type.Look, type);
        }

        private void OnDestroy()
        {
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            Unregister();
            Clear();
        }

        private void OnSceneUnloaded(Scene scene)
        {
            if (root != null && root.gameObject.scene == scene) Clear();
        }

        // ---------- Growing the plants ----------

        /// <summary>
        /// Grows a generated marsh's plants in <paramref name="scene"/>, standing on its ground, replacing any grown
        /// before. A spot whose look has no plant asset is skipped on every machine alike, so indices still agree.
        /// </summary>
        public void Plant(MarshLayout layout, Scene scene)
        {
            Clear();
            if (layout == null || !scene.IsValid()) return;
            var holder = new GameObject("HazardPlants");
            SceneManager.MoveGameObjectToScene(holder, scene);
            root = holder.transform;

            IReadOnlyList<MarshHazardSpot> spots = layout.Hazards;
            for (int i = 0; i < spots.Count; i++)
            {
                MarshHazardSpot spot = spots[i];
                if (!plantTypes.TryGetValue(spot.Plant, out HazardPlant type)) continue;
                var position = new Vector3(spot.Position.x, MarshLayoutQueries.GroundAt(layout, spot.Position), spot.Position.y);
                HazardPlantTuning tuning = type.Tuning;
                var planted = new Planted
                {
                    Tuning = tuning,
                    Position = position,
                    View = HazardPlantView.Create(type, position, spot.Yaw, 1f, 7919 * (i + 1), root),
                };
                plants.Add(planted);
                HazardCover.Add(position, tuning);
            }
        }

        private void Clear()
        {
            RestoreAllDimmed();
            plants.Clear();
            statuses.Clear();
            HazardCover.Clear();
            if (root != null) Destroy(root.gameObject);
            root = null;
        }

        // ---------- Every frame ----------

        private void Update()
        {
            Listen();
            TickOwn(Time.deltaTime);
            if (plants.Count == 0) return;

            if (NetSession.HasWorldAuthority) Decide(Time.deltaTime);

            lookTimer -= Time.deltaTime;
            if (lookTimer <= 0f)
            {
                lookTimer = LookSeconds;
                LookForHidden();
            }
        }

        // ---------- Where the world is decided ----------

        private void Decide(float dt)
        {
            float now = Time.time;
            foreach (HazardStatus status in statuses.Values) status.Tick(dt);
            if (!NetSession.IsActive && GameSession.GameplayPaused) return;

            IReadOnlyList<IMarshBug> bugs = MarshBugs.All;
            IReadOnlyList<FlyPrey> flies = FlyPrey.Active;
            for (int p = 0; p < plants.Count; p++)
            {
                Planted plant = plants[p];
                HazardPlantTuning tuning = plant.Tuning;
                if (tuning.DamageTargets == HazardTargets.None && tuning.HoldTargets == HazardTargets.None
                    && tuning.SlowTargets == HazardTargets.None) continue;
                bool snaps = tuning.Trigger == HazardTrigger.Snap;
                bool setOff = false;

                for (int b = bugs.Count - 1; b >= 0; b--)
                {
                    IMarshBug bug = bugs[b];
                    if (bug == null || bug.Body == null || !bug.IsHuntable) continue;
                    if (!HazardRules.Inside(tuning, plant.Position, bug.Body.position)) continue;
                    HazardTargets who = HazardRules.TargetOf(bug.Species);
                    if (snaps) setOff |= HazardRules.SetsOff(tuning, who);
                    else TouchBug(p, bug, who, now);
                }
                for (int f = flies.Count - 1; f >= 0; f--)
                {
                    FlyPrey fly = flies[f];
                    if (fly == null || fly.IsGone || fly.UsesCustomMovement || fly.IsRemoteCopy) continue;
                    if (!HazardRules.Inside(tuning, plant.Position, fly.transform.position)) continue;
                    if (snaps) setOff |= HazardRules.SetsOff(tuning, HazardTargets.Fly);
                    else TouchFly(p, fly);
                }

                if (!snaps) continue;
                SnapPhase before = plant.Snap.Phase;
                bool snapped = plant.Snap.Tick(dt, setOff, tuning.TelegraphSeconds, tuning.RearmSeconds);
                if (plant.Snap.Phase != before) Fx(p, (byte)plant.Snap.Phase);
                if (snapped) SnapShut(p, now);
            }

            forgetTimer -= dt;
            if (forgetTimer <= 0f)
            {
                forgetTimer = ForgetSeconds;
                Forget(now);
            }
        }

        private void TouchBug(int index, IMarshBug bug, HazardTargets who, float now)
        {
            Planted plant = plants[index];
            HazardContact contact = HazardRules.Touch(plant.Tuning, who);
            if (contact.IsNothing) return;
            int id = MarshStrikes.IdOf(bug.Body);
            float damage = 0f;
            if (contact.Hurts && plant.Clock.TryHit(id, now, plant.Tuning.HitCooldown))
                damage = Hurt(index, bug, contact.Damage);
            bool changed = false;
            bool grabbed = false;
            if (contact.HasStatus)
            {
                if (bug is NpcBug npc)
                {
                    bool wasHeld = npc.Hazards.IsHeld;
                    npc.Hazards.Apply(contact);
                    grabbed = !wasHeld && npc.Hazards.IsHeld;
                }
                else
                {
                    HazardStatus status = StatusOf(id);
                    bool wasHeld = status.IsHeld;
                    changed = status.Apply(contact);
                    grabbed = !wasHeld && status.IsHeld;
                }
            }
            if (grabbed) Fx(index, FxGrab);
            if (bug.IsPlayerControlled && (damage > 0f || changed))
                TellPlayer(index, bug, damage, changed ? contact : default);
        }

        private void TouchFly(int index, FlyPrey fly)
        {
            HazardContact contact = HazardRules.Touch(plants[index].Tuning, HazardTargets.Fly);
            if (!contact.Holds) return;
            HazardStatus status = StatusOf(MarshStrikes.IdOf(fly.transform));
            bool wasHeld = status.IsHeld;
            status.Apply(contact);
            if (wasHeld || !status.IsHeld) return;
            fly.Hold(contact.HoldSeconds);
            Fx(index, FxGrab);
        }

        /// <summary>A snapping plant shut: everything it hurts that is still inside is hit; a fly inside is eaten.</summary>
        private void SnapShut(int index, float now)
        {
            Planted plant = plants[index];
            HazardPlantTuning tuning = plant.Tuning;
            IReadOnlyList<IMarshBug> bugs = MarshBugs.All;
            for (int b = bugs.Count - 1; b >= 0; b--)
            {
                IMarshBug bug = bugs[b];
                if (bug == null || bug.Body == null || !bug.IsHuntable) continue;
                if (!HazardRules.Inside(tuning, plant.Position, bug.Body.position)) continue;
                TouchBug(index, bug, HazardRules.TargetOf(bug.Species), now);
            }
            if (!HazardRules.Affects(tuning.DamageTargets, HazardTargets.Fly)) return;
            IReadOnlyList<FlyPrey> flies = FlyPrey.Active;
            for (int f = flies.Count - 1; f >= 0; f--)
            {
                FlyPrey fly = flies[f];
                if (fly == null || fly.IsGone || fly.UsesCustomMovement || fly.IsRemoteCopy) continue;
                if (HazardRules.Inside(tuning, plant.Position, fly.transform.position)) fly.TakeByPlant();
            }
        }

        private float Hurt(int index, IMarshBug bug, float damage)
        {
            ICombatBug combat = bug as ICombatBug ?? bug.Body.GetComponent<ICombatBug>();
            if (combat == null || combat.Vitals == null || !combat.Vitals.Hatched) return 0f;
            float taken = proxy.Hurt(combat, plants[index].Position, damage);
            if (taken > 0f) Fx(index, FxShake);
            return taken;
        }

        private HazardStatus StatusOf(int id)
        {
            if (!statuses.TryGetValue(id, out HazardStatus status))
            {
                status = new HazardStatus();
                statuses[id] = status;
            }
            return status;
        }

        private void Forget(float now)
        {
            forget.Clear();
            foreach (KeyValuePair<int, HazardStatus> entry in statuses)
                if (!entry.Value.IsActive && entry.Value.CanBeHeld) forget.Add(entry.Key);
            for (int i = 0; i < forget.Count; i++) statuses.Remove(forget[i]);
            for (int p = 0; p < plants.Count; p++) plants[p].Clock.Forget(now);
        }

        /// <summary>The player's own machine moves its bug: send it the hold or slow (and the hurt line), or apply it here.</summary>
        private void TellPlayer(int index, IMarshBug bug, float damage, in HazardContact contact)
        {
            if (!bug.Body.TryGetComponent(out NetworkObject networkObject) || !networkObject.IsSpawned || networkObject.IsOwner)
            {
                ApplyOwn(index, bug.Body, damage, contact.HoldSeconds, contact.SlowSeconds, contact.SlowScale);
                return;
            }
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || manager.CustomMessagingManager == null) return;
            using var writer = new FastBufferWriter(32, Allocator.Temp);
            writer.WriteValueSafe((ushort)index);
            writer.WriteValueSafe(networkObject.NetworkObjectId);
            writer.WriteValueSafe(damage);
            writer.WriteValueSafe(contact.HoldSeconds);
            writer.WriteValueSafe(contact.SlowSeconds);
            writer.WriteValueSafe(contact.SlowScale);
            // Sequenced after the hit's own "bitten" RPC, so this plant's line replaces its generic one.
            manager.CustomMessagingManager.SendNamedMessage(TouchMessage, networkObject.OwnerClientId, writer, NetworkDelivery.ReliableSequenced);
        }

        /// <summary>Shows a plant event here and, on the host, on every client.</summary>
        private void Fx(int index, byte kind)
        {
            Show(index, kind);
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsListening || !manager.IsServer || manager.CustomMessagingManager == null) return;
            recipients.Clear();
            IReadOnlyList<ulong> connected = manager.ConnectedClientsIds;
            for (int i = 0; i < connected.Count; i++)
                if (connected[i] != manager.LocalClientId) recipients.Add(connected[i]);
            if (recipients.Count == 0) return;
            using var writer = new FastBufferWriter(4, Allocator.Temp);
            writer.WriteValueSafe((ushort)index);
            writer.WriteValueSafe(kind);
            manager.CustomMessagingManager.SendNamedMessage(FxMessage, recipients, writer, NetworkDelivery.ReliableSequenced);
        }

        private void Show(int index, byte kind)
        {
            if (index < 0 || index >= plants.Count || plants[index].View == null) return;
            HazardPlantView view = plants[index].View;
            if (kind <= FxShut) view.SetSnapPhase((SnapPhase)kind);
            else if (kind == FxGrab) view.Grab();
            else if (kind == FxShake) view.Shake();
        }

        // ---------- This machine's own player ----------

        private void ApplyOwn(int index, Transform body, float damage, float hold, float slow, float slowScale)
        {
            if (body != null && body.TryGetComponent(out IAbilityFlyer flyer)) ownAbilities = flyer.Abilities;
            bool wasHeld = own.IsHeld;
            own.Mirror(hold, slow, slowScale);
            string name = index >= 0 && index < plants.Count ? plants[index].Tuning.Name : "plant";
            if (local == null) local = FindAnyObjectByType<LocalCombat>();
            if (local == null) return;
            if (damage > 0f)
                local.Say($"{name}  -{Mathf.RoundToInt(damage)}", false);
            else if (!wasHeld && own.IsHeld) local.Say($"Stuck in a {name.ToLowerInvariant()}", false);
        }

        private void TickOwn(float dt)
        {
            own.Tick(dt);
            if (ownAbilities == null) return;
            if (own.IsActive)
            {
                ownAbilities.HazardSpeedScale = own.SpeedScale;
                ownAbilities.HazardHeld = own.IsHeld;
                ownApplied = true;
                return;
            }
            if (!ownApplied) return;
            ownAbilities.HazardSpeedScale = 1f;
            ownAbilities.HazardHeld = false;
            ownApplied = false;
            ownAbilities = null;
        }

        // ---------- Hiding ----------

        /// <summary>Dims other players hidden in a fern and lets plants that care (fern, sundew) know something is inside.</summary>
        private void LookForHidden()
        {
            CollectBugs();
            for (int p = 0; p < plants.Count; p++) plants[p].Occupied = false;
            foreach (Dimmed d in dimmed.Values) d.Seen = false;

            for (int i = 0; i < seen.Count; i++)
            {
                IMarshBug bug = seen[i];
                Transform body = bug.Body;
                if (body == null) continue;
                Vector3 position = body.position;
                for (int p = 0; p < plants.Count; p++)
                    if (!plants[p].Occupied && HazardRules.Inside(plants[p].Tuning, plants[p].Position, position)) plants[p].Occupied = true;
                if (IsOwnBug(body) || !HazardCover.TryGetBrightness(bug.Species, position, out float brightness)) continue;
                Dim(body, brightness);
            }

            for (int p = 0; p < plants.Count; p++)
                if (plants[p].View != null) plants[p].View.SetOccupied(plants[p].Occupied);

            undim.Clear();
            foreach (KeyValuePair<Transform, Dimmed> entry in dimmed)
                if (!entry.Value.Seen) undim.Add(entry.Key);
            for (int i = 0; i < undim.Count; i++) Restore(undim[i]);
        }

        /// <summary>The bugs this machine can see: the world's list where it is decided, the spawned bugs on a client.</summary>
        private void CollectBugs()
        {
            seen.Clear();
            if (NetSession.HasWorldAuthority)
            {
                IReadOnlyList<IMarshBug> all = MarshBugs.All;
                for (int i = 0; i < all.Count; i++)
                    if (all[i] != null && all[i].IsHuntable) seen.Add(all[i]);
                return;
            }
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || manager.SpawnManager == null) return;
            foreach (NetworkObject spawned in manager.SpawnManager.SpawnedObjectsList)
            {
                if (spawned == null || !spawned.TryGetComponent(out IMarshBug bug) || !bug.IsHuntable) continue;
                seen.Add(bug);
            }
        }

        private static bool IsOwnBug(Transform body)
        {
            if (body.TryGetComponent(out NetworkObject networkObject) && networkObject.IsSpawned) return networkObject.IsOwner;
            return body.TryGetComponent(out LocalPlayerBug _);
        }

        private void Dim(Transform body, float brightness)
        {
            if (!dimmed.TryGetValue(body, out Dimmed d))
            {
                d = new Dimmed { Renderers = body.GetComponentsInChildren<Renderer>() };
                body.TryGetComponent(out d.Look);
                dimmed[body] = d;
            }
            d.Seen = true;
            // Reapplied every look: anything else that briefly set a property block (a hit flash) is dimmed again.
            for (int i = 0; i < d.Renderers.Length; i++)
            {
                Renderer renderer = d.Renderers[i];
                if (renderer == null || !(renderer is MeshRenderer || renderer is SkinnedMeshRenderer)) continue;
                Material material = renderer.sharedMaterial;
                if (material == null) continue;
                int id = material.HasProperty(BaseColorId) ? BaseColorId : material.HasProperty(ColorId) ? ColorId : -1;
                if (id < 0) continue;
                block.Clear();
                // A morph is a property block too, so this one has to carry its colours.
                if (d.Look == null || !d.Look.TryFill(renderer, block, out Color color)) color = material.GetColor(id);
                block.SetColor(id, new Color(color.r * brightness, color.g * brightness, color.b * brightness, color.a));
                // What glows dims as well, a morph's glow and the species' own alike, or one look would hide better than another.
                if (material.IsKeywordEnabled("_EMISSION") && material.HasProperty(EmissionId))
                    block.SetColor(EmissionId, (block.HasColor(EmissionId) ? block.GetColor(EmissionId) : material.GetColor(EmissionId)) * brightness);
                renderer.SetPropertyBlock(block);
            }
        }

        private void Restore(Transform body)
        {
            if (dimmed.TryGetValue(body, out Dimmed d))
            {
                for (int i = 0; i < d.Renderers.Length; i++)
                    if (d.Renderers[i] != null && (d.Renderers[i] is MeshRenderer || d.Renderers[i] is SkinnedMeshRenderer))
                        d.Renderers[i].SetPropertyBlock(null);
            }
            dimmed.Remove(body);
        }

        private void RestoreAllDimmed()
        {
            undim.Clear();
            foreach (Transform body in dimmed.Keys) undim.Add(body);
            for (int i = 0; i < undim.Count; i++) Restore(undim[i]);
        }

        // ---------- Messages ----------

        private void Listen()
        {
            NetworkManager manager = NetworkManager.Singleton;
            CustomMessagingManager current = manager != null && manager.IsListening ? manager.CustomMessagingManager : null;
            bool asServer = current != null && manager.IsServer;
            if (current == registeredWith && asServer == registeredAsServer) return;
            Unregister();
            if (current == null) return;
            registeredWith = current;
            registeredAsServer = asServer;
            if (asServer) return;
            current.RegisterNamedMessageHandler(TouchMessage, OnTouch);
            current.RegisterNamedMessageHandler(FxMessage, OnFx);
        }

        private void Unregister()
        {
            if (registeredWith == null) return;
            if (!registeredAsServer)
            {
                registeredWith.UnregisterNamedMessageHandler(TouchMessage);
                registeredWith.UnregisterNamedMessageHandler(FxMessage);
            }
            registeredWith = null;
        }

        /// <summary>Client: the host says a plant touched this machine's player.</summary>
        private void OnTouch(ulong senderId, FastBufferReader reader)
        {
            if (senderId != NetworkManager.ServerClientId) return;
            reader.ReadValueSafe(out ushort index);
            reader.ReadValueSafe(out ulong bugId);
            reader.ReadValueSafe(out float damage);
            reader.ReadValueSafe(out float hold);
            reader.ReadValueSafe(out float slow);
            reader.ReadValueSafe(out float slowScale);
            NetworkManager manager = NetworkManager.Singleton;
            Transform body = manager != null && manager.SpawnManager != null
                && manager.SpawnManager.SpawnedObjects.TryGetValue(bugId, out NetworkObject found) && found != null
                ? found.transform
                : null;
            ApplyOwn(index, body, damage, hold, slow, slowScale);
        }

        private void OnFx(ulong senderId, FastBufferReader reader)
        {
            if (senderId != NetworkManager.ServerClientId) return;
            reader.ReadValueSafe(out ushort index);
            reader.ReadValueSafe(out byte kind);
            Show(index, kind);
        }
    }
}
