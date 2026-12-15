using DragonflyHunter.Adult;
using DragonflyHunter.Core;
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
    /// Razor Wings: while the owner darts, every bug it passes through is named to the host once per dart; the host
    /// cuts it with <see cref="MarshStrikes.DashCut"/> at the strength of the build it replicated for this bug.
    /// </summary>
    public class PlayerCombat : NetworkBehaviour, ICombatBug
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

        private readonly BugVitals vitals = new BugVitals();
        private IMarshBug bug;
        private IPartBuildCarrier wearer;
        private IChaseTarget mover;
        private DragonflyHunger hunger;
        private LocalCombat local;
        private bool canBite;
        private bool wasDarting;
        private bool biteDashing;
        private readonly DashCuts cuts = new DashCuts();

        public IMarshBug Bug => bug;
        public BugVitals Vitals => vitals;

        /// <summary>Synced vitality, readable on every machine. Zero before the host hatches the vitals.</summary>
        public float Vitality => sharedVitality.Value;
        public float MaxVitality => sharedMaxVitality.Value;
        public float ProtectionRemaining => sharedProtection.Value;
        public bool InPlay => bug != null && bug.IsHuntable;

        /// <summary>Host: the owner said the bite being resolved was made mid-dart. Cosmetic only: it picks the hit effect.</summary>
        public bool IsDashing => biteDashing;

        private void Awake()
        {
            bug = GetComponent<IMarshBug>();
            wearer = GetComponent<IPartBuildCarrier>();
            mover = GetComponent<IChaseTarget>();
            hunger = GetComponent<DragonflyHunger>();
        }

        public override void OnNetworkSpawn()
        {
            local = FindAnyObjectByType<LocalCombat>();
            if (local != null) local.AddPlayer(this);
            canBite = bug != null && MarshStrikes.AdultBites(bug.Species);
        }

        public override void OnNetworkDespawn()
        {
            if (local != null) local.RemovePlayer(this);
            vitals.Clear();
        }

        private void Update()
        {
            if (!IsSpawned || bug == null) return;
            if (IsServer) ServerTick();
            if (IsOwner) OwnerTick();
        }

        // ---------- Host ----------

        private void ServerTick()
        {
            if (!vitals.Hatched)
            {
                if (!bug.IsHuntable) return;
                vitals.Hatch(MarshStrikes.IdOf(transform), bug.LineageId, bug.Species, LifeStageId.Adult, true);
            }
            vitals.Tick(Time.deltaTime, sharedFleeing.Value, sharedAbsorbs.Value);
            Publish();
        }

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
            biteDashing = dashing;
            MarshStrikes.Strike(this, defender);
            biteDashing = false;
            Publish();
        }

        [Rpc(SendTo.Server)]
        private void DashCutRpc(ulong targetId, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId || wearer == null) return;
            if (!NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(targetId, out NetworkObject target)) return;
            ICombatBug defender = target.GetComponent<ICombatBug>();
            if (defender == null) return;
            biteDashing = true;
            MarshStrikes.DashCut(this, defender, wearer.Build.AbilityStrength(PartAbility.DashDamage));
            biteDashing = false;
            Publish();
        }

        [Rpc(SendTo.Server)]
        private void DodgeRpc(RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            vitals.TryDodge();
        }

        public void OnStruck(in BugStrikeResult result, ICombatBug attacker)
        {
            Publish();
            BugCombatant a = attacker.Vitals.State;
            BittenRpc(result.Outcome, result.Damage, a.Species, a.IsPlayer, a.LineageId, attacker.Bug.Body.position);
        }

        public void OnBiteResolved(in BugStrikeResult result, ICombatBug target)
        {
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

            // The dart or flutter starting is the dodge: the host opens the window if stamina allows.
            bool darting = mover != null && mover.IsDarting;
            if (darting && !wasDarting && inPlay) DodgeRpc();
            wasDarting = darting;
            if (inPlay && wearer != null && wearer.Build.HasAbility(PartAbility.DashDamage)) CutWhileDarting(darting);

            if (local != null && sharedMaxVitality.Value > 0f)
                local.ReportVitals(sharedVitality.Value, sharedMaxVitality.Value, sharedProtection.Value, canBite);

            if (!canBite || !inPlay || !FlightInput.BitePressed) return;
            if (TryPickTarget(out ulong targetId)) BiteRpc(targetId, darting);
            else if (local != null) local.Say("Nothing in reach to bite", false);
        }

        /// <summary>Names each bug the dart passes through to the host, once per dart. The host re-checks everything.</summary>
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
            foreach (NetworkObject candidate in NetworkManager.SpawnManager.SpawnedObjectsList)
            {
                if (candidate == null || candidate == NetworkObject) continue;
                ICombatBug other = candidate.GetComponent<ICombatBug>();
                if (other == null || other.Bug == null || !other.Bug.IsHuntable) continue;
                Vector3 to = candidate.transform.position - here;
                float distance = to.magnitude;
                if (distance > biteReach) continue;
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
            local.HandleOwnBite(result, victim, hunger);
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
