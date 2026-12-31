using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// The player mantis's grab and camouflage, host-authoritative. The owner only asks to grab (<see cref="FlightInput.GrabPressed"/>);
    /// the host owns one <see cref="MantisGrab"/> and one <see cref="MantisCamouflage"/> built from the replicated parts,
    /// picks the target when the wind-up ends, resolves it, and deals the latch and the hold through
    /// <see cref="MarshStrikes.GrabDamage"/>, so a grab kill pays and announces like any bite and the Arena's referee
    /// still decides who may be hurt. A held player is pinned by its own machine (<see cref="PlayerCombat"/> follows
    /// <see cref="HoldPoint"/>), an NPC by the host. The victim escapes by mashing or a confirmed dash (sent through its
    /// <see cref="PlayerCombat"/>), the mantis lets go early by pressing the grab again or by a pounce that is ready, and any Dust Burst cloud reaching the mantis breaks the hold (<see cref="DustField"/>).
    /// The camouflage fills while the host sees the body still, fades slowly at a stalk, drops on any pounce, grab, bite or hit, and makes the mantis's
    /// bite legal (<see cref="FoodChain.RequiresAmbush"/>) once full. Phase, ring progress, camouflage and the hop
    /// cooldown, and how far a held bug is toward breaking free, are replicated for the HUD.
    /// </summary>
    [RequireComponent(typeof(NetworkMantis), typeof(PlayerCombat))]
    public class MantisGrabber : NetworkBehaviour
    {
        [Tooltip("How far off the facing a target may be and still be grabbed (dot product, -1 to 1).")]
        [SerializeField] private float grabCone = 0.25f;
        [Tooltip("Extra metres searched past the grab range, so a near miss says it fell short instead of finding nothing.")]
        [SerializeField] private float searchSlack = 0.6f;

        private readonly NetworkVariable<byte> sharedPhase = new NetworkVariable<byte>((byte)MantisGrabPhase.Ready);
        private readonly NetworkVariable<byte> sharedProgress = new NetworkVariable<byte>(255);
        private readonly NetworkVariable<byte> sharedCamouflage = new NetworkVariable<byte>(0);
        private readonly NetworkVariable<bool> sharedStill = new NetworkVariable<bool>(false);
        private readonly NetworkVariable<byte> sharedHopReady = new NetworkVariable<byte>(255);
        private readonly NetworkVariable<float> sharedVisibility = new NetworkVariable<float>(1f);
        private readonly NetworkVariable<byte> sharedStruggle = new NetworkVariable<byte>(0);

        private NetworkMantis mantis;
        private PlayerCombat combat;
        private MantisController controller;
        private MantisPounceWatch pounceWatch;
        private LocalCombat local;
        private MantisTuning tuning;
        private PartBuild build;
        private float reachScale = 1f;

        // Host only.
        private MantisGrab grab;
        private MantisCamouflage camouflage;
        private readonly MantisGrabMeter meter = new MantisGrabMeter();
        private HabitatZone reeds;
        private MarshSpawner marshSpawner;
        private ICombatBug victim;
        private PlayerCombat victimPlayer;
        private GrabbedPin npcPin;

        public MantisGrabPhase Phase => (MantisGrabPhase)sharedPhase.Value;
        /// <summary>0 to 1 through the current phase (wind-up, hold or recovery); full when ready.</summary>
        public float PhaseProgress => sharedProgress.Value / 255f;
        public float Camouflage => sharedCamouflage.Value / 255f;
        public bool IsStill => sharedStill.Value;
        public float HopReadiness => sharedHopReady.Value / 255f;
        /// <summary>0 to 1, how close the held bug is to mashing free. 0 while nothing is held, or when the hold is too short to mash out of.</summary>
        public float Struggle => sharedStruggle.Value / 255f;
        /// <summary>
        /// Multiplier on the range others spot this mantis from, the same number NPC senses use on the host: stillness,
        /// reeds and parts from the host, with the plants and rain every machine agrees on.
        /// </summary>
        public float Visibility => MarshSight.Of(mantis);
        /// <summary>The owner is creeping slowly enough to keep most of its cover.</summary>
        public bool IsStalking => controller.IsStalking;
        /// <summary>The worn forelegs can grab.</summary>
        public bool CanGrab => build != null && build.HasAbility(PartAbility.Grab);

        /// <summary>The camouflage's terms for <see cref="MarshSight"/>. A client has the host's result, already combined, as one term.</summary>
        public VisibilityFactors SightFactors =>
            camouflage != null ? camouflage.SightFactors : new VisibilityFactors(1f, sharedVisibility.Value, 0f, 0f);

        /// <summary>Host: full camouflage, which makes the mantis's bite legal.</summary>
        public bool AmbushReady => camouflage != null && camouflage.IsFullyCamouflaged;

        /// <summary>Host: standing among reeds.</summary>
        public bool IsInReeds { get; private set; }

        /// <summary>Where a held bug hangs, on every machine.</summary>
        public Vector3 HoldPoint => MantisBodyMotion.HoldPoint(transform.position, controller.Facing, reachScale);

        private void Awake()
        {
            mantis = GetComponent<NetworkMantis>();
            combat = GetComponent<PlayerCombat>();
            controller = GetComponent<MantisController>();
            tuning = MantisSettings.Load().Tuning;
        }

        /// <summary>The parts behind its stats arrived. The host rebuilds its rules; any hold in progress is dropped.</summary>
        public void SetBuild(PartBuild worn)
        {
            build = worn;
            reachScale = PartStrikeScale.For(worn, false).Reach;
            if (!IsServer) return;
            if (victim != null) Free(MantisGrabRelease.Cancelled);
            if (grab == null) grab = new MantisGrab(tuning.Grab, worn);
            else grab.SetBuild(worn);
            if (camouflage == null) camouflage = new MantisCamouflage(tuning.Camouflage, worn);
            else camouflage.SetBuild(worn);
            meter.Reset();
        }

        public override void OnNetworkSpawn()
        {
            local = FindAnyObjectByType<LocalCombat>();
            pounceWatch = default;
            if (!IsServer) return;
            controller.LetGoToPounce = LetGoToPounce;
            if (grab == null) SetBuild(mantis.Build);
            LiveMarsh marsh = FindAnyObjectByType<LiveMarsh>();
            reeds = marsh != null ? marsh.FindHabitat(SpeciesId.PrayingMantis, LifeStageId.Adult) : null;
            marshSpawner = FindAnyObjectByType<MarshSpawner>();
        }

        /// <summary>Host: standing in any reed bed of the generated marsh, or in the hand-made scene's mantis reeds.</summary>
        private bool InReeds(Vector3 position) =>
            MantisReeds.Hide(reeds, marshSpawner != null ? marshSpawner.Layout : null, position);

        public override void OnNetworkDespawn()
        {
            if (IsServer && victim != null) Free(MantisGrabRelease.Cancelled);
            controller.LetGoToPounce = null;
            controller.Rooted = false;
        }

        private void Update()
        {
            if (!IsSpawned) return;
            if (IsServer) ServerTick(Time.deltaTime);
            else if (pounceWatch.Observe(HopReadiness)) controller.ShowPounce();
            if (IsOwner && mantis.IsHuntable && CanGrab && FlightInput.GrabPressed) GrabRpc(Phase == MantisGrabPhase.Holding);
        }

        // ---------- Host ----------

        /// <summary>
        /// The owner pressed grab. <paramref name="letGo"/>: its screen already showed the hold, so it means to let go. Only
        /// the owner knows that; on a slow link a press meant to catch the prey can arrive during the hold.
        /// </summary>
        [Rpc(SendTo.Server)]
        private void GrabRpc(bool letGo, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId || grab == null) return;
            if (!mantis.IsHuntable || !combat.Vitals.IsAlive) return;
            if (letGo)
            {
                if (victim != null && grab.LetGoByGrabPress()) Free(grab.LastRelease);
                return;
            }
            // Read the ambush before the strike breaks cover: a hidden mantis strikes faster.
            if (!grab.TryBegin(camouflage.IsFullyCamouflaged)) return;
            camouflage.BreakCover();
            // Prey already in reach: snap the body toward it through the wind-up, so the strike closes on it.
            ICombatBug prey = FindTarget(out float distance);
            if (prey != null) controller.Lunge(prey.Bug.Body.position, distance, tuning.Grab.GrabRange * reachScale);
        }

        /// <summary>The player pounced while holding: free the prey at once, so the pounce does not drag it along.</summary>
        private bool LetGoToPounce()
        {
            if (victim == null || !grab.LetGo()) return false;
            Free(grab.LastRelease);
            return true;
        }

        private void ServerTick(float dt)
        {
            if (grab == null) return;
            if (!mantis.IsHuntable || !combat.Vitals.IsAlive)
            {
                grab.Cancel();
                if (victim != null) Free(MantisGrabRelease.Cancelled);
            }
            else if (victim != null)
            {
                if (VictimGone())
                {
                    grab.Cancel();
                }
                else if (victimPlayer != null && victimPlayer.Holder != this)
                {
                    // Already free, or in another mantis's grip: forget it first, so ending this hold cannot end that one.
                    victimPlayer = null;
                    grab.Cancel();
                }
                else
                {
                    grab.NotifyVictimVitality(victim.Vitals.Vitality);
                }
            }

            MantisGrabTick tick = grab.Tick(dt);
            if (tick.ResolveDue) Resolve();
            if (tick.Damage > 0f && victim != null) MarshStrikes.GrabDamage(combat, victim, tick.Damage, false);

            if (victim != null && !grab.IsHolding) Free(grab.LastRelease);
            else if (victim != null) KeepHolding();

            controller.Rooted = grab.IsBusy;
            // A pounce is loud and sudden: it gives the mantis away at once, like a strike.
            IsInReeds = InReeds(transform.position);
            camouflage.Tick(dt, controller.CoverSpeed, IsInReeds, grab.IsBusy || controller.Locomotion.IsPouncing);
            meter.Observe(grab);
            Publish();
        }

        private bool VictimGone() =>
            !(victim is UnityEngine.Object alive) || alive == null || victim.Bug == null || victim.Bug.Body == null
            || !victim.Bug.IsHuntable || !victim.Vitals.IsAlive;

        private void Resolve()
        {
            ICombatBug target = FindTarget(out float distance);
            if (target == null)
            {
                grab.ResolveNoTarget();
                MissRpc(MantisGrabMiss.NoTarget, SpeciesId.Dragonfly);
                return;
            }
            SpeciesId species = target.Vitals.State.Species;
            if (MarshStrikes.Referee != null && !MarshStrikes.Referee.MayStrike(combat, target, out _))
            {
                grab.ResolveNoTarget();
                MissRpc(MantisGrabMiss.Protected, species);
                return;
            }

            bool perched = MarshSight.PerchOf(target.Bug) != PerchExposure.None;
            MantisGrabResult result = grab.Resolve(combat.Vitals.State, target.Vitals.State, distance, MarshStrikes.Combat, perched);
            if (!result.Connected)
            {
                // A shield eats a grab like a bite: both sides hear it, and the defender's machine spends the charge.
                if (result.Miss == MantisGrabMiss.Absorbed)
                {
                    var absorbed = new BugStrikeResult(StrikeOutcome.Absorbed, 0f, target.Vitals.Vitality, 0f, true, false, default);
                    combat.OnBiteResolved(absorbed, target);
                    target.OnStruck(absorbed, combat);
                }
                else
                {
                    MissRpc(result.Miss, species);
                }
                return;
            }

            BugStrikeResult latch = MarshStrikes.GrabDamage(combat, target, result.LatchDamage, true);
            // After the kill's own messages, so this line is the one left on screen.
            if (perched && latch.Eaten) PerchSnatchRpc();
            if (result.VictimKilled || latch.Eaten || !grab.IsHolding) return;
            victim = target;
            victimPlayer = target as PlayerCombat;
            if (victimPlayer != null)
            {
                victimPlayer.HoldBy(NetworkObjectId);
            }
            else
            {
                npcPin = GrabbedPin.On(target.Bug.Body.gameObject);
                npcPin.Hold(HoldPoint);
            }
        }

        private void KeepHolding()
        {
            if (victimPlayer != null) victimPlayer.SetEscapeProgress(grab.EscapeProgress);
            else if (npcPin != null) npcPin.Hold(HoldPoint);
        }

        private void Free(MantisGrabRelease reason)
        {
            SpeciesId species = victim.Vitals.Hatched ? victim.Vitals.State.Species : SpeciesId.Dragonfly;
            if (victimPlayer != null) victimPlayer.Free(reason);
            if (npcPin != null) npcPin.Release();
            victim = null;
            victimPlayer = null;
            npcPin = null;
            if (MantisHudText.LostGripLine(reason, null).Length > 0) GripLostRpc(reason, species);
        }

        /// <summary>
        /// The nearest bug in play inside the search reach and roughly ahead of the mantis. <see cref="MantisGrab.Resolve"/>
        /// then decides whether it can be held. A bug already in another mantis's grip is passed over. Runs once per grab.
        /// </summary>
        private ICombatBug FindTarget(out float distance)
        {
            distance = 0f;
            float reach = tuning.Grab.GrabRange * reachScale + searchSlack;
            Vector3 here = transform.position;
            Vector3 forward = Quaternion.Euler(0f, controller.Facing, 0f) * Vector3.forward;
            ICombatBug best = null;
            float bestDistance = float.MaxValue;
            var bugs = MarshBugs.All;
            for (int i = 0; i < bugs.Count; i++)
            {
                IMarshBug bug = bugs[i];
                if (bug == null || ReferenceEquals(bug, mantis) || bug.Body == null || !bug.IsHuntable) continue;
                Vector3 to = bug.Body.position - here;
                float d = to.magnitude;
                if (d > reach || d >= bestDistance) continue;
                if (d > 1f && Vector3.Dot(forward, to / d) < grabCone) continue;
                if (!(bug is ICombatBug candidate) && !bug.Body.TryGetComponent(out candidate)) continue;
                if (!candidate.Vitals.Hatched || IsHeld(candidate)) continue;
                best = candidate;
                bestDistance = d;
            }
            if (best != null) distance = bestDistance;
            return best;
        }

        private static bool IsHeld(ICombatBug bug) =>
            bug is PlayerCombat player ? player.IsHeld : bug.Bug.Body.TryGetComponent(out GrabbedPin pin) && pin.IsHolding;

        /// <summary>Host: the held bug pressed its escape key.</summary>
        public void RegisterMash()
        {
            if (grab != null) grab.RegisterMash();
        }

        /// <summary>Host: the held bug made a dash the host confirmed.</summary>
        public void RegisterDash()
        {
            if (grab != null) grab.RegisterDash();
        }

        /// <summary>Host: a Dust Burst cloud is on the mantis. Breaks a hold at once.</summary>
        public void BreakByDust()
        {
            if (grab != null) grab.BreakByDust();
        }

        /// <summary>Host: this mantis bit something. A committed bite gives away its cover.</summary>
        public void OnOwnBite()
        {
            if (camouflage != null) camouflage.BreakCover();
        }

        /// <summary>Host: this mantis took a hit. Cover drops, and Grab-Breaks-On-Hit forelegs let go.</summary>
        public void OnHit()
        {
            if (grab != null) grab.NotifyMantisHit();
            if (camouflage != null) camouflage.BreakCover();
        }

        private void Publish()
        {
            byte phase = (byte)grab.Phase;
            if (sharedPhase.Value != phase) sharedPhase.Value = phase;
            SetByte(sharedProgress, meter.Progress);
            SetByte(sharedCamouflage, camouflage.Level);
            if (sharedStill.Value != camouflage.IsStill) sharedStill.Value = camouflage.IsStill;
            SetByte(sharedStruggle, grab.CanBeMashedOut ? grab.EscapeProgress : 0f);
            MantisLocomotion move = controller.Locomotion;
            float hop = tuning.Move.HopCooldown > 0f ? 1f - move.HopCooldownRemaining / tuning.Move.HopCooldown : 1f;
            SetByte(sharedHopReady, hop);
            if (Mathf.Abs(sharedVisibility.Value - camouflage.Visibility) > 0.02f) sharedVisibility.Value = camouflage.Visibility;
        }

        /// <summary>Sends a 0-1 value as one of 20 steps, so a filling ring is a handful of messages, not one a frame.</summary>
        private static void SetByte(NetworkVariable<byte> variable, float value)
        {
            int step = Mathf.RoundToInt(Mathf.Clamp01(value) * 20f);
            byte level = (byte)(step * 255 / 20);
            if (variable.Value != level) variable.Value = level;
        }

        // ---------- Owner ----------

        [Rpc(SendTo.Owner)]
        private void MissRpc(MantisGrabMiss miss, SpeciesId target)
        {
            string line = MantisHudText.MissLine(miss, MarshStrikes.Name(target));
            if (local != null && line.Length > 0) local.Say(line, false);
        }

        /// <summary>The grab took a dragonfly straight off its perch: the mantis's player is told so. The kill itself has its own beat.</summary>
        [Rpc(SendTo.Owner)]
        private void PerchSnatchRpc()
        {
            if (local != null) local.Say("Snatched off its perch!", true);
        }

        [Rpc(SendTo.Owner)]
        private void GripLostRpc(MantisGrabRelease reason, SpeciesId victimSpecies)
        {
            string line = MantisHudText.LostGripLine(reason, MarshStrikes.Name(victimSpecies));
            if (local != null && line.Length > 0) local.Say(line, false);
        }
    }
}
