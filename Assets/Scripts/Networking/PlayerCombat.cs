using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// A player's networked adult in combat, on the <c>NetworkDragonfly</c> and <c>NetworkMoth</c> prefabs.
    /// Host-authoritative: the owner only sends what it is doing (fleeing, a dodge, a shield up) and bite
    /// requests naming a target; the host keeps the <see cref="BugVitals"/>, measures the distance, rolls, and
    /// resolves the bite with <see cref="MarshStrikes"/>. Vitality, max vitality and spawn protection are synced to
    /// everyone; the outcome goes to the two owners by RPC, where <see cref="LocalCombat"/> shows it, pays the kill
    /// and ends the run when eaten. The vitals hatch (full vitality, spawn protection) the first time the bug is in
    /// play, so the emergence fade and perk card do not use up the protection.
    /// Dashes and Dust Burst are host-authoritative too: the owner's <see cref="FlightAbilities"/> spends a charge at once
    /// so the dash feels instant, and asks the host, which keeps its own <see cref="DashCharges"/>; a refused dash is
    /// stopped and the owner takes the host's charges. Only the host releases the dust: it keeps the clouds
    /// (<see cref="DustField"/>), dusts the bugs inside, and shows the cloud on every machine. A dusted player's slow
    /// and dimmed view follow the strength the host syncs here.
    /// Razor Wings: while the owner dashes, every bug it passes through is named to the host once per dash; the host
    /// cuts it with <see cref="MarshStrikes.DashCut"/> at the strength of the build it replicated for this bug, but only
    /// inside a dash it confirmed.
    /// Parts in combat, all decided by the host from the build it replicated: the mouth and forelegs scale the bite's
    /// damage and reach (<see cref="PartStrikeScale"/>), Snapping Jaws hit harder on the first bite after a confirmed dash,
    /// and Scale Dust Legs dust the attacker when this bug is hit (<see cref="ScaleDustTrigger"/>).
    /// A mantis's grab (<see cref="MantisGrabber"/>) holds this bug through here: the host marks who holds it and how close
    /// it is to breaking free, the owner pins its body in the forelegs (<see cref="GrabbedPin"/>) and sends each escape
    /// press, and a dash the host confirms counts toward escaping. The bug can still bite back while held. On a mantis,
    /// this also carries the camouflage's ambush flag into the bite rules and tells the grabber about its bites and hits.
    /// </summary>
    public class PlayerCombat : NetworkBehaviour, ICombatBug, IDustable
    {
        [Tooltip("How far, in metres, the owner looks for something to bite. The host still checks the species' strike range.")]
        [SerializeField] private float biteReach = 3.5f;
        [Tooltip("How far off the look direction a target may be and still be picked (dot product, -1 to 1).")]
        [SerializeField] private float biteCone = 0.2f;

        private readonly NetworkVariable<float> sharedVitality = new NetworkVariable<float>(0f);
        private readonly NetworkVariable<float> sharedMaxVitality = new NetworkVariable<float>(0f);
        private readonly NetworkVariable<float> sharedProtection = new NetworkVariable<float>(0f);
        private readonly NetworkVariable<bool> sharedFleeing =
            new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<bool> sharedAbsorbs =
            new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        // The owner's dash recharge multiplier from its stats (parts, perks, glide), which the host mirrors within limits.
        private readonly NetworkVariable<float> sharedRechargeScale =
            new NetworkVariable<float>(1f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        // How dusted this bug is, 0-255, decided by the host.
        private readonly NetworkVariable<byte> sharedDust = new NetworkVariable<byte>(0);
        // The mantis holding this bug (its network id), or NoHolder; and the escape so far, 0-255. Host-written.
        private readonly NetworkVariable<ulong> sharedHolder = new NetworkVariable<ulong>(NoHolder);
        private readonly NetworkVariable<byte> sharedEscape = new NetworkVariable<byte>(0);
        // Gene Samples in the owner's abdomen, so every machine can light up a loaded bug.
        private readonly NetworkVariable<byte> sharedSamples =
            new NetworkVariable<byte>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        // The owner wears the marsh's apex crown (MarshTerritory), so nobody else claims it meanwhile.
        private readonly NetworkVariable<bool> sharedCrown =
            new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        private const ulong NoHolder = ulong.MaxValue;

        /// <summary>The host trusts the owner's recharge multiplier only inside this range.</summary>
        private const float MinRechargeScale = 0.15f;
        private const float MaxRechargeScale = 5f;
        /// <summary>Seconds past the end of a confirmed dash that a Razor Wings cut still counts (the owner's report is late).</summary>
        private const float CutGraceSeconds = 0.4f;

        private readonly BugVitals vitals = new BugVitals();
        // Host only: the owner's hatch quirk vitality, sent with its spawn request.
        private float hatchVitalityScale = 1f;

        /// <summary>Host only, before spawning: the vitality scale of the owner's <see cref="HatchQuirk"/> for this life.</summary>
        public void SetHatchVitality(float scale) => hatchVitalityScale = scale > 0f ? scale : 1f;
        private IMarshBug bug;
        private IPartBuildCarrier wearer;
        private IChaseTarget mover;
        private IAbilityFlyer flyer;
        private DragonflyHunger hunger;
        private MantisGrabber grabber;
        private GrabbedPin pin;
        private LocalCombat local;
        private bool canBite;
        private bool wasDarting;
        private bool biteDashing;
        private readonly DashCuts cuts = new DashCuts();

        // Host only.
        private DashCharges hostDash;
        private DashCharges hostBurst;
        private float hostDashUntil = -1f;
        private readonly DustField dust = new DustField();
        private readonly DustExposure dusted = new DustExposure();
        private readonly AfterDartBite hostAfterDart = new AfterDartBite();
        private readonly ScaleDustTrigger scaleDust = new ScaleDustTrigger();

        public IMarshBug Bug => bug;
        public BugVitals Vitals => vitals;

        /// <summary>Gene Samples the owner carries, readable on every machine.</summary>
        public int CarriedSamples => sharedSamples.Value;

        /// <summary>True while the owner holds the apex territory, readable on every machine.</summary>
        public bool WearsApexCrown => sharedCrown.Value;

        /// <summary>Synced vitality, readable on every machine. Zero before the host hatches the vitals.</summary>
        public float Vitality => sharedVitality.Value;
        public float MaxVitality => sharedMaxVitality.Value;
        public float ProtectionRemaining => sharedProtection.Value;
        public bool InPlay => bug != null && bug.IsHuntable;

        /// <summary>Host: the owner said the bite being resolved was made mid-dart. Cosmetic only: it picks the hit effect.</summary>
        public bool IsDashing => biteDashing;

        /// <summary>0 to 1, how dusted this bug is, on every machine.</summary>
        public float DustStrength => sharedDust.Value / 255f;

        /// <summary>A mantis holds this bug, on every machine.</summary>
        public bool IsHeld => sharedHolder.Value != NoHolder;

        /// <summary>0 to 1 toward breaking free of the hold.</summary>
        public float EscapeProgress => sharedEscape.Value / 255f;

        /// <summary>This bug has a dash charge ready to escape with (always false for a bug without a dash).</summary>
        public bool CanDashFree => Abilities != null && Abilities.Dash.Charges > 0;

        /// <summary>This bug can release a Dust Burst now.</summary>
        public bool CanDustFree => Abilities != null && Abilities.Burst != null && Abilities.Burst.CanUse;

        private FlightAbilities Abilities => flyer != null ? flyer.Abilities : null;
        private SpeciesCombatProfile Profile => SpeciesCombatProfile.For(bug != null ? bug.Species : SpeciesId.Dragonfly);

        private void Awake()
        {
            bug = GetComponent<IMarshBug>();
            wearer = GetComponent<IPartBuildCarrier>();
            mover = GetComponent<IChaseTarget>();
            flyer = GetComponent<IAbilityFlyer>();
            hunger = GetComponent<DragonflyHunger>();
            grabber = GetComponent<MantisGrabber>();
        }

        public override void OnNetworkSpawn()
        {
            local = FindAnyObjectByType<LocalCombat>();
            if (local != null) local.AddPlayer(this);
            canBite = bug != null && MarshStrikes.AdultBites(bug.Species);
            if (IsServer)
            {
                SpeciesCombatProfile profile = Profile;
                hostDash = new DashCharges(profile.DashCharges, profile.DashRechargeSeconds);
                hostBurst = profile.HasDustBurst ? new DashCharges(1, profile.DustCooldown) : null;
            }
            if (IsOwner && Abilities != null)
            {
                Abilities.Reset();
                Abilities.DashStarted += OnOwnerDash;
                Abilities.BurstUsed += OnOwnerBurst;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (local != null) local.RemovePlayer(this);
            if (Abilities != null)
            {
                Abilities.DashStarted -= OnOwnerDash;
                Abilities.BurstUsed -= OnOwnerBurst;
                Abilities.DustStrength = 0f;
            }
            vitals.Clear();
            dust.Clear();
            dusted.Clear();
            hostAfterDart.Reset();
            scaleDust.Reset();
            if (pin != null) pin.Release();
        }

        private void Update()
        {
            if (!IsSpawned || bug == null) return;
            if (IsServer) ServerTick();
            if (IsOwner) OwnerTick();
        }

        // ---------- Gene Samples and Gene Pods ----------

        /// <summary>Owner: publishes how many samples this bug carries.</summary>
        public void SetCarriedSamples(int count)
        {
            if (!IsSpawned || !IsOwner) return;
            byte value = (byte)Mathf.Clamp(count, 0, byte.MaxValue);
            if (sharedSamples.Value != value) sharedSamples.Value = value;
        }

        /// <summary>Owner: shares whether this player holds the apex territory. Repeats cost nothing.</summary>
        public void SetApexCrown(bool worn)
        {
            if (!IsSpawned || !IsOwner) return;
            if (sharedCrown.Value != worn) sharedCrown.Value = worn;
        }

        /// <summary>Owner: asks the host to drop <paramref name="sample"/> as a Gene Pod at <paramref name="position"/>.</summary>
        public void RequestDropPod(in GeneSample sample, Vector3 position) =>
            DropPodRpc(new FixedString64Bytes(sample.MutationId), new FixedString64Bytes(sample.SpeciesName), sample.BonusEp, position);

        /// <summary>Owner: asks the host for pod <paramref name="podId"/>. Only the first claim on a pod wins.</summary>
        public void RequestClaimPod(int podId) => ClaimPodRpc(podId);

        [Rpc(SendTo.Server)]
        private void DropPodRpc(FixedString64Bytes mutationId, FixedString64Bytes species, int bonusEp, Vector3 position)
        {
            GenePodField field = GenePodField.Find();
            if (field == null || !GeneSample.TryCreate(mutationId.ToString(), species.ToString(), bonusEp, out GeneSample sample)) return;
            int podId = field.HostAdd(sample, position);
            if (podId > 0) PodSpawnedRpc(podId, mutationId, species, bonusEp, position);
        }

        [Rpc(SendTo.Everyone)]
        private void PodSpawnedRpc(int podId, FixedString64Bytes mutationId, FixedString64Bytes species, int bonusEp, Vector3 position)
        {
            GenePodField field = GenePodField.Find();
            if (field != null && GeneSample.TryCreate(mutationId.ToString(), species.ToString(), bonusEp, out GeneSample sample))
                field.MirrorPut(podId, sample, position);
        }

        [Rpc(SendTo.Server)]
        private void ClaimPodRpc(int podId)
        {
            GenePodField field = GenePodField.Find();
            if (field == null || !field.HostTake(podId, out GenePodRecord pod)) return;
            PodRemovedRpc(podId);
            PodGrantedRpc(new FixedString64Bytes(pod.Sample.MutationId), new FixedString64Bytes(pod.Sample.SpeciesName), pod.Sample.BonusEp);
        }

        [Rpc(SendTo.Everyone)]
        private void PodRemovedRpc(int podId) => GenePodField.Find()?.MirrorRemove(podId);

        [Rpc(SendTo.Owner)]
        private void PodGrantedRpc(FixedString64Bytes mutationId, FixedString64Bytes species, int bonusEp)
        {
            GenePodField field = GenePodField.Find();
            if (field != null && GeneSample.TryCreate(mutationId.ToString(), species.ToString(), bonusEp, out GeneSample sample))
                field.Granted(sample);
        }

        // ---------- Host ----------

        private void ServerTick()
        {
            if (!vitals.Hatched)
            {
                if (!bug.IsHuntable) return;
                vitals.Hatch(MarshStrikes.IdOf(transform), bug.LineageId, bug.Species, LifeStageId.Adult, true, hatchVitalityScale);
            }
            float dt = Time.deltaTime;
            vitals.Tick(dt, sharedFleeing.Value, sharedAbsorbs.Value);
            // A mantis's bite needs a full ambush: its camouflage decides that, here on the host.
            if (grabber != null) vitals.Set(vitals.State.WithAmbushReady(grabber.AmbushReady));
            TickHostAbilities(dt);
            Publish();
        }

        private void TickHostAbilities(float dt)
        {
            SpeciesCombatProfile profile = Profile;
            float scale = Mathf.Clamp(sharedRechargeScale.Value, MinRechargeScale, MaxRechargeScale);
            hostDash.Configure(profile.DashCharges, profile.DashRechargeSeconds * scale);
            hostDash.Tick(dt);
            hostAfterDart.Tick(dt, Time.time < hostDashUntil);
            scaleDust.Tick(dt);
            if (hostBurst != null)
            {
                hostBurst.Configure(1, profile.DustCooldown);
                hostBurst.Tick(dt);
            }
            if (dust.HasClouds) dust.Tick(dt, this, profile);
            dusted.Tick(dt);
            byte level = (byte)Mathf.RoundToInt(dusted.Strength * 20f);
            level = (byte)(level * 255 / 20);
            if (sharedDust.Value != level) sharedDust.Value = level;
        }

        /// <summary>Host: inside another moth's cloud this frame.</summary>
        public void Dust(float lingerSeconds) => dusted.Expose(lingerSeconds);

        private void Publish()
        {
            float vitality = vitals.Vitality;
            if (sharedVitality.Value != vitality) sharedVitality.Value = vitality;
            float max = vitals.MaxVitality;
            if (sharedMaxVitality.Value != max) sharedMaxVitality.Value = max;
            // Protection decays every frame: send a tenth-of-a-second step, and always the final zero.
            float protection = vitals.Hatched ? vitals.State.SpawnProtectionRemaining : 0f;
            float shown = sharedProtection.Value;
            if ((protection <= 0f && shown > 0f) || Mathf.Abs(protection - shown) >= 0.1f) sharedProtection.Value = protection;
        }

        [Rpc(SendTo.Server)]
        private void BiteRpc(ulong targetId, bool dashing, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            if (!NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(targetId, out NetworkObject target)) return;
            ICombatBug defender = target.GetComponent<ICombatBug>();
            if (defender == null) return;
            if (wearer != null && wearer.Build.HasDrawback(PartDrawback.NoBite)) return;
            biteDashing = dashing;
            // Snapping Jaws: only a dash the host confirmed counts, and a committed swing spends it.
            BugStrikeResult result = MarshStrikes.Strike(this, defender, hostAfterDart.Ready);
            if (result.Committed) hostAfterDart.Consume();
            biteDashing = false;
            Publish();
        }

        [Rpc(SendTo.Server)]
        private void DashCutRpc(ulong targetId, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId || wearer == null) return;
            if (Time.time > hostDashUntil + CutGraceSeconds) return;
            if (!NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(targetId, out NetworkObject target)) return;
            ICombatBug defender = target.GetComponent<ICombatBug>();
            if (defender == null) return;
            biteDashing = true;
            MarshStrikes.DashCut(this, defender, wearer.Build.AbilityStrength(PartAbility.DashDamage));
            biteDashing = false;
            Publish();
        }

        [Rpc(SendTo.Server)]
        private void DashRpc(RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId || hostDash == null) return;
            if (hostDash.TryUse(FlightAbilities.HostGraceSeconds))
            {
                hostDashUntil = Time.time + Profile.DashSeconds;
                MantisGrabber holder = Holder();
                if (holder != null) holder.RegisterDash();
                return;
            }
            RefusedRpc(true, hostDash.Charges, hostDash.Progress);
        }

        [Rpc(SendTo.Server)]
        private void BurstRpc(RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            if (hostBurst == null || !bug.IsHuntable || !hostBurst.TryUse(FlightAbilities.HostGraceSeconds))
            {
                RefusedRpc(false, hostBurst != null ? hostBurst.Charges : 0, hostBurst != null ? hostBurst.Progress : 0f);
                return;
            }
            SpeciesCombatProfile profile = Profile;
            Vector3 centre = transform.position;
            if (vitals.Hatched) dust.Release(centre, this, profile);
            ShowDustRpc(centre);
        }

        [Rpc(SendTo.Owner)]
        private void RefusedRpc(bool dash, int charges, float progress) => Abilities?.Refused(dash, charges, progress);

        [Rpc(SendTo.Everyone)]
        private void ShowDustRpc(Vector3 centre) => DustCloudFx.Play(centre, Profile);

        /// <summary>Host: Scale Dust Legs. The attacker is dusted (slowed, its view dimmed) for the part's seconds.</summary>
        private void DropScaleDust(ICombatBug attacker, float seconds)
        {
            IDustable target = attacker as IDustable ?? (attacker as Component)?.GetComponent<IDustable>();
            target?.Dust(seconds);
            ShowScaleDustRpc(transform.position);
        }

        /// <summary>Scale dust is moth dust, whatever body wears the legs.</summary>
        [Rpc(SendTo.Everyone)]
        private void ShowScaleDustRpc(Vector3 centre) => DustCloudFx.Play(centre, SpeciesCombatProfile.For(SpeciesId.Moth));

        [Rpc(SendTo.Server)]
        private void EscapeRpc(RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            MantisGrabber holder = Holder();
            if (holder != null) holder.RegisterMash();
        }

        /// <summary>The grabber holding this bug, on the host, or null.</summary>
        private MantisGrabber Holder()
        {
            if (!IsHeld || !NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(sharedHolder.Value, out NetworkObject holder))
                return null;
            return holder.TryGetComponent(out MantisGrabber grabbing) ? grabbing : null;
        }

        /// <summary>Host: a mantis grabbed this bug.</summary>
        public void HoldBy(ulong holderId)
        {
            sharedHolder.Value = holderId;
            sharedEscape.Value = 0;
        }

        /// <summary>Host: escape progress, 0 to 1, in twentieths so mashing sends a message per press at most.</summary>
        public void SetEscapeProgress(float progress)
        {
            byte level = (byte)(Mathf.RoundToInt(Mathf.Clamp01(progress) * 20f) * 255 / 20);
            if (sharedEscape.Value != level) sharedEscape.Value = level;
        }

        /// <summary>Host: the hold ended. The owner unpins and hears why.</summary>
        public void Free(MantisGrabRelease reason)
        {
            if (!IsHeld) return;
            sharedHolder.Value = NoHolder;
            sharedEscape.Value = 0;
            FreedRpc(reason);
        }

        [Rpc(SendTo.Owner)]
        private void FreedRpc(MantisGrabRelease reason)
        {
            if (pin != null) pin.Release();
            string line = MantisHudText.FreedLine(reason);
            if (local != null && line.Length > 0) local.Say(line, reason != MantisGrabRelease.Expired);
        }

        /// <summary>Host: a mantis's latch killed this bug on its perch. Its player sees that it was a punish, not a plain bite.</summary>
        public void NotifySnatchedOffPerch() => SnatchedOffPerchRpc();

        [Rpc(SendTo.Owner)]
        private void SnatchedOffPerchRpc()
        {
            if (local != null) local.Say("Snatched off your perch!", false);
            if (RunState.Instance != null) RunState.Instance.RaiseFeedback(ThreatBeat.PerchAmbush);
        }

        [Rpc(SendTo.Server)]
        private void DodgeRpc(RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            vitals.TryDodge();
        }

        public void OnStruck(in BugStrikeResult result, ICombatBug attacker)
        {
            if (IsServer && grabber != null && result.Outcome == StrikeOutcome.Hit) grabber.OnHit();
            if (IsServer && result.Outcome == StrikeOutcome.Hit && wearer != null && attacker != null
                && scaleDust.TryTrigger(wearer.Build, out float seconds))
                DropScaleDust(attacker, seconds);
            Publish();
            BugCombatant a = attacker.Vitals.State;
            BittenRpc(result.Outcome, result.Damage, a.Species, a.IsPlayer, a.LineageId, attacker.Bug.Body.position);
        }

        public void OnBiteResolved(in BugStrikeResult result, ICombatBug target)
        {
            if (IsServer && grabber != null && result.Committed) grabber.OnOwnBite();
            BugCombatant v = target.Vitals.State;
            KillReward reward = result.Reward;
            // Names the NPC bitten, so the biter's machine can put a health bar over it.
            ulong npcId = target is NpcBug npc && npc.IsSpawned ? npc.NetworkObjectId : 0;
            OwnBiteRpc(result.Outcome, result.Damage, result.DefenderVitality, reward.Granted, reward.HungerFraction,
                reward.EcoPoints, v.Id, v.LineageId, v.Species, v.IsPlayer, npcId, target.Vitals.MaxVitality);
        }

        // ---------- Owner ----------

        private void OwnerTick()
        {
            bool inPlay = bug.IsHuntable;
            bool fleeing = inPlay && FlightInput.FleeHeld;
            if (sharedFleeing.Value != fleeing) sharedFleeing.Value = fleeing;
            bool absorbs = LocalCombat.LocalAbsorbs;
            if (sharedAbsorbs.Value != absorbs) sharedAbsorbs.Value = absorbs;

            FlightAbilities abilities = Abilities;
            if (abilities != null)
            {
                float scale = abilities.RechargeScale;
                if (Mathf.Abs(sharedRechargeScale.Value - scale) > 0.02f) sharedRechargeScale.Value = scale;
                abilities.DustStrength = DustStrength;
            }

            // A dash or flutter starting is the dodge: the host opens the window if stamina allows.
            bool darting = mover != null && mover.IsDarting;
            if (darting && !wasDarting && inPlay) DodgeRpc();
            wasDarting = darting;
            bool dashing = abilities != null && abilities.IsDashing;
            if (inPlay && wearer != null && wearer.Build.HasAbility(PartAbility.DashDamage)) CutWhileDarting(dashing);

            PinWhileHeld(inPlay);

            bool bites = canBite && (wearer == null || !wearer.Build.HasDrawback(PartDrawback.NoBite));
            if (local != null && sharedMaxVitality.Value > 0f)
                local.ReportVitals(sharedVitality.Value, sharedMaxVitality.Value, sharedProtection.Value, bites);

            if (!bites || !inPlay || !FlightInput.BitePressed) return;
            if (TryPickTarget(out ulong targetId)) BiteRpc(targetId, darting);
            else if (local != null) local.Say("Nothing in reach to bite", false);
        }

        /// <summary>
        /// Owner: while a mantis holds this bug, keep the body in its forelegs and send each escape press. The pin also
        /// covers the hold's last moments if the holder has already gone from this machine's view.
        /// </summary>
        private void PinWhileHeld(bool inPlay)
        {
            if (!IsHeld)
            {
                if (pin != null && pin.IsHolding) pin.Release();
                return;
            }
            if (NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(sharedHolder.Value, out NetworkObject holder)
                && holder.TryGetComponent(out MantisGrabber holding))
            {
                if (pin == null) pin = GrabbedPin.On(gameObject);
                pin.Hold(holding.HoldPoint);
            }
            if (inPlay && FlightInput.EscapeMashPressed) EscapeRpc();
        }

        private void OnOwnerDash()
        {
            cuts.NewPass();
            DashRpc();
        }

        private void OnOwnerBurst() => BurstRpc();

        /// <summary>Names each bug the dash passes through to the host, once per dash. The host re-checks everything.</summary>
        private void CutWhileDarting(bool darting)
        {
            if (!cuts.Track(darting)) return;
            Vector3 here = transform.position;
            foreach (NetworkObject candidate in NetworkManager.SpawnManager.SpawnedObjectsList)
            {
                if (candidate == null || candidate == NetworkObject) continue;
                if ((candidate.transform.position - here).sqrMagnitude > MarshStrikes.DashCutReach * MarshStrikes.DashCutReach) continue;
                ICombatBug other = candidate.GetComponent<ICombatBug>();
                if (other == null || other.Bug == null || !other.Bug.IsHuntable) continue;
                if (cuts.TryAdd(candidate.NetworkObjectId)) DashCutRpc(candidate.NetworkObjectId);
            }
        }

        /// <summary>The nearest bug in reach and roughly ahead. The host re-measures; this only names it.</summary>
        private bool TryPickTarget(out ulong targetId)
        {
            targetId = 0;
            Vector3 here = transform.position;
            Vector3 forward = mover != null ? mover.LookRotation * Vector3.forward : transform.forward;
            float best = float.MaxValue;
            bool found = false;
            float reach = MarshStrikes.BiteReachFor(this, biteReach);
            foreach (NetworkObject candidate in NetworkManager.SpawnManager.SpawnedObjectsList)
            {
                if (candidate == null || candidate == NetworkObject) continue;
                ICombatBug other = candidate.GetComponent<ICombatBug>();
                if (other == null || other.Bug == null || !other.Bug.IsHuntable) continue;
                Vector3 to = candidate.transform.position - here;
                float distance = to.magnitude;
                if (distance > reach) continue;
                if (distance > 1f && Vector3.Dot(forward, to / distance) < biteCone) continue;
                if (distance < best)
                {
                    best = distance;
                    targetId = candidate.NetworkObjectId;
                    found = true;
                }
            }
            return found;
        }

        [Rpc(SendTo.Owner)]
        private void OwnBiteRpc(StrikeOutcome outcome, float damage, float targetVitality, bool rewardGranted,
            float hungerFraction, int ecoPoints, int victimId, int victimLineage, SpeciesId victimSpecies, bool victimIsPlayer,
            ulong npcId, float targetMaxVitality)
        {
            bool landed = outcome == StrikeOutcome.Hit || outcome == StrikeOutcome.Eaten;
            if (landed && npcId != 0)
            {
                NpcBug npc = NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(npcId, out NetworkObject found)
                    ? found.GetComponent<NpcBug>()
                    : null;
                NpcHitMarks.ReportNetwork(npcId, npc, targetVitality, targetMaxVitality, outcome == StrikeOutcome.Eaten);
            }
            if (local == null) return;
            var reward = new KillReward(rewardGranted, hungerFraction, ecoPoints, victimIsPlayer);
            var result = new BugStrikeResult(outcome, damage, targetVitality, 0f, false, landed, reward);
            var victim = new BugCombatant(victimId, victimLineage, victimSpecies, LifeStageId.Adult, 0, targetVitality,
                victimIsPlayer, outcome != StrikeOutcome.Eaten, false, false, false, 0f, 0f, 0f, 0f, 0f);
            local.HandleOwnBite(result, victim, hunger, bug != null ? bug.Species : SpeciesId.Dragonfly);
        }

        [Rpc(SendTo.Owner)]
        private void BittenRpc(StrikeOutcome outcome, float damage, SpeciesId attacker, bool attackerIsPlayer,
            int attackerLineage, Vector3 attackerPosition)
        {
            if (local != null)
                local.HandleBitten(outcome, damage, attacker, attackerIsPlayer, attackerLineage, attackerPosition, transform.position);
        }
    }
}
