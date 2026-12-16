using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Territorial / food-chain state machine for one NPC bug. Plain C#: the owner reports <see cref="NpcAiSelf"/> and
    /// nearby <see cref="NpcAiContact"/> rows each tick and moves the body from the returned <see cref="NpcAiDecision"/>.
    /// <para>
    /// Host-authoritative determinism: the RNG is drawn only when patrol points are built (one phase angle) and when
    /// Idle is entered (one duration roll). Target choice never depends on contact order: the nearest candidate wins,
    /// an exact tie goes to the lower id, and a current target is kept while it stays valid so the bug does not flicker.
    /// </para>
    /// Priority each tick: Flee, then Return (until home), then hunt prey, then evict an intruder, then calm.
    /// </summary>
    public sealed class NpcAiBrain
    {
        private const float TwoPi = MathF.PI * 2f;
        // An ambusher drops prey once it slips past this multiple of its ambush radius.
        private const float AmbushDropScale = 1.5f;
        // Return ends at this share of the territory radius, so the bug is clearly inside before it resumes work.
        private const float ReturnHomeFraction = 0.5f;

        private readonly NpcAiTuning tuning;
        private readonly INpcRandom random;
        private readonly NpcPlanePoint[] patrolPoints;

        private NpcPlanePoint home;
        private int patrolIndex;
        private float timeInState;
        private float idleDuration;
        private NpcDirection lastFleeDirection;
        private bool hasTarget;
        private int targetId;
        private NpcAiTargetReason targetReason;

        public NpcAiBrain(NpcAiTuning tuning, NpcPlanePoint home, INpcRandom random)
        {
            this.tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
            this.random = random ?? throw new ArgumentNullException(nameof(random));
            if (!home.IsFinite) throw new ArgumentException("Home must be a finite point.", nameof(home));

            this.home = home;
            patrolPoints = tuning.PatrolPointCount == 0 ? Array.Empty<NpcPlanePoint>() : new NpcPlanePoint[tuning.PatrolPointCount];
            BuildPatrolPoints();
            EnterCalm();
        }

        public NpcAiBrain(NpcAiTuning tuning, NpcPlanePoint home, int seed)
            : this(tuning, home, new SeededNpcRandom(seed))
        {
        }

        public NpcAiTuning Tuning => tuning;
        public NpcPlanePoint Home => home;
        public NpcAiState State { get; private set; }
        public bool HasTarget => hasTarget;
        public int TargetId => hasTarget ? targetId : 0;
        public int PatrolPointCount => patrolPoints.Length;

        public NpcPlanePoint GetPatrolPoint(int index)
        {
            if ((uint)index >= (uint)patrolPoints.Length) throw new ArgumentOutOfRangeException(nameof(index));
            return patrolPoints[index];
        }

        /// <summary>Moves home (a new nest or reed), rebuilds the patrol ring and drops back to calm.</summary>
        public void ClaimTerritory(NpcPlanePoint newHome)
        {
            if (!newHome.IsFinite) throw new ArgumentException("Home must be a finite point.", nameof(newHome));
            home = newHome;
            patrolIndex = 0;
            lastFleeDirection = NpcDirection.Zero;
            BuildPatrolPoints();
            EnterCalm();
        }

        public NpcAiDecision Tick(float deltaTime, in NpcAiSelf self, ReadOnlySpan<NpcAiContact> contacts)
        {
            if (self.Kind != tuning.Kind)
                throw new InvalidOperationException("Brain tuned for " + tuning.Kind + " was ticked with a " + self.Kind + ".");
            if (!self.IsAlive || !self.Position.IsFinite) return Hold();

            timeInState += SanitizeDelta(deltaTime);
            HuntLimits limits = ComputeLimits(self.Hunger);
            Sense sense = Scan(self, contacts, limits);

            if (TryFlee(self, sense, out NpcAiDecision decision)) return decision;

            if (State == NpcAiState.Return)
            {
                if (!HasReturnedHome(self)) return ReturnDecision(self);
                EnterCalm();
            }

            if (TryHuntPrey(self, sense, limits, out decision)) return decision;
            if (TryEvictIntruder(self, sense, out decision)) return decision;
            return Calm(self);
        }

        // ---- sensing -------------------------------------------------------------------------------------------

        private struct Candidate
        {
            public bool Found;
            public int Id;
            public float SqrDistance;
            public NpcPlanePoint Position;

            public void Offer(int id, float sqrDistance, NpcPlanePoint position)
            {
                if (Found && (sqrDistance > SqrDistance || (sqrDistance == SqrDistance && id >= Id))) return;
                Found = true;
                Id = id;
                SqrDistance = sqrDistance;
                Position = position;
            }
        }

        /// <summary>One pass over the contacts. Each slot holds the best candidate, so contact order never matters.</summary>
        private struct Sense
        {
            public Candidate Threat;
            public Candidate Prey;
            public Candidate Intruder;
            public Candidate Sticky;
        }

        private readonly struct HuntLimits
        {
            public readonly bool Wants;
            public readonly float Aggression;
            public readonly float AcquireSqr;
            public readonly float GiveUpSqr;
            public readonly float LeashSqr;

            public HuntLimits(bool wants, float aggression, float acquireSqr, float giveUpSqr, float leashSqr)
            {
                Wants = wants;
                Aggression = aggression;
                AcquireSqr = acquireSqr;
                GiveUpSqr = giveUpSqr;
                LeashSqr = leashSqr;
            }
        }

        private HuntLimits ComputeLimits(float hunger)
        {
            float aggression = tuning.Aggression(hunger);
            float acquire;
            float giveUp;
            if (tuning.IsAmbusher)
            {
                acquire = tuning.AmbushRadius;
                giveUp = acquire * AmbushDropScale;
            }
            else
            {
                acquire = NpcAiMath.Lerp(tuning.HuntRadiusSated, tuning.HuntRadiusStarving, aggression);
                giveUp = NpcAiMath.Lerp(tuning.GiveUpDistanceSated, tuning.GiveUpDistanceStarving, aggression);
            }

            float leash = tuning.LeashRadius * (1f + tuning.StarvingLeashBonus * aggression);
            return new HuntLimits(tuning.WantsToHunt(hunger), aggression, acquire * acquire, giveUp * giveUp, leash * leash);
        }

        private Sense Scan(in NpcAiSelf self, ReadOnlySpan<NpcAiContact> contacts, in HuntLimits limits)
        {
            Sense sense = default;
            bool territorial = tuning.IsTerritorial;
            // A territorial bug that is already past its prey leash will be pulled home, so it does not take new prey.
            bool seekPrey = limits.Wants && (!territorial || home.SqrDistanceTo(self.Position) <= limits.LeashSqr);
            float territorySqr = tuning.TerritoryRadius * tuning.TerritoryRadius;

            for (int i = 0; i < contacts.Length; i++)
            {
                ref readonly NpcAiContact contact = ref contacts[i];
                if (!contact.IsAlive || contact.Id == self.Id || !contact.Position.IsFinite) continue;
                if (self.LineageId != 0 && contact.LineageId == self.LineageId) continue;

                float sqr = self.Position.SqrDistanceTo(contact.Position);
                if (float.IsInfinity(sqr)) continue;

                if (hasTarget && contact.Id == targetId) sense.Sticky.Offer(contact.Id, sqr, contact.Position);

                if (NpcFoodWeb.IsThreat(self.Kind, contact.Kind))
                {
                    sense.Threat.Offer(contact.Id, sqr, contact.Position);
                }
                else if (NpcFoodWeb.CanHunt(self.Kind, contact.Kind))
                {
                    if (seekPrey && sqr <= limits.AcquireSqr
                        && (!territorial || home.SqrDistanceTo(contact.Position) <= limits.LeashSqr))
                        sense.Prey.Offer(contact.Id, sqr, contact.Position);
                }
                else if (territorial && (contact.Kind == self.Kind || tuning.ChasesOtherKinds)
                    && home.SqrDistanceTo(contact.Position) <= territorySqr)
                {
                    sense.Intruder.Offer(contact.Id, sqr, contact.Position);
                }
            }

            return sense;
        }

        // ---- transitions ---------------------------------------------------------------------------------------

        private bool TryFlee(in NpcAiSelf self, in Sense sense, out NpcAiDecision decision)
        {
            float fleeSqr = tuning.FleeRadius * tuning.FleeRadius;
            if (sense.Threat.Found && sense.Threat.SqrDistance <= fleeSqr)
            {
                if (State != NpcAiState.Flee) EnterState(NpcAiState.Flee);
                decision = FleeDecision(self, sense);
                return true;
            }

            decision = default;
            if (State != NpcAiState.Flee) return false;

            float safeSqr = tuning.FleeSafeRadius * tuning.FleeSafeRadius;
            bool threatNearby = sense.Threat.Found && sense.Threat.SqrDistance <= safeSqr;
            if (threatNearby || timeInState < tuning.MinFleeSeconds)
            {
                decision = FleeDecision(self, sense);
                return true;
            }

            if (ShouldReturn(self))
            {
                EnterState(NpcAiState.Return);
                decision = ReturnDecision(self);
                return true;
            }

            EnterCalm();
            return false;
        }

        private bool TryHuntPrey(in NpcAiSelf self, in Sense sense, in HuntLimits limits, out NpcAiDecision decision)
        {
            if (State == NpcAiState.Hunt && targetReason == NpcAiTargetReason.Prey)
            {
                if (limits.Wants && sense.Sticky.Found && sense.Sticky.SqrDistance <= limits.GiveUpSqr)
                {
                    if (tuning.IsTerritorial && home.SqrDistanceTo(self.Position) > limits.LeashSqr)
                    {
                        EnterState(NpcAiState.Return);
                        decision = ReturnDecision(self);
                        return true;
                    }

                    decision = HuntDecision(self, sense.Sticky, limits);
                    return true;
                }

                if (EndEngagement(self, out decision)) return true;
            }

            if (limits.Wants && sense.Prey.Found)
            {
                EnterHunt(sense.Prey.Id, NpcAiTargetReason.Prey);
                decision = HuntDecision(self, sense.Prey, limits);
                return true;
            }

            decision = default;
            return false;
        }

        private bool TryEvictIntruder(in NpcAiSelf self, in Sense sense, out NpcAiDecision decision)
        {
            decision = default;
            if (!tuning.IsTerritorial) return false;

            float leashSqr = tuning.LeashRadius * tuning.LeashRadius;
            float selfHomeSqr = home.SqrDistanceTo(self.Position);

            if (State == NpcAiState.Hunt && targetReason == NpcAiTargetReason.Intruder)
            {
                if (selfHomeSqr > leashSqr)
                {
                    EnterState(NpcAiState.Return);
                    decision = ReturnDecision(self);
                    return true;
                }

                float goneRadius = tuning.TerritoryRadius + tuning.EvictMargin;
                if (sense.Sticky.Found && home.SqrDistanceTo(sense.Sticky.Position) <= goneRadius * goneRadius)
                {
                    decision = HuntDecision(self, sense.Sticky, default);
                    return true;
                }

                if (EndEngagement(self, out decision)) return true;
            }

            if (sense.Intruder.Found && selfHomeSqr <= leashSqr)
            {
                EnterHunt(sense.Intruder.Id, NpcAiTargetReason.Intruder);
                decision = HuntDecision(self, sense.Intruder, default);
                return true;
            }

            return false;
        }

        private NpcAiDecision Calm(in NpcAiSelf self)
        {
            if (ShouldReturn(self))
            {
                EnterState(NpcAiState.Return);
                return ReturnDecision(self);
            }

            if (patrolPoints.Length == 0)
            {
                if (State != NpcAiState.Idle) EnterIdle();
                return Decide(NpcAiState.Idle, NpcDirection.Zero, 0f, false);
            }

            if (State == NpcAiState.Idle)
            {
                if (timeInState < idleDuration) return Decide(NpcAiState.Idle, NpcDirection.Zero, 0f, false);
                patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
            }

            if (State != NpcAiState.Patrol) EnterState(NpcAiState.Patrol);

            NpcPlanePoint point = patrolPoints[patrolIndex];
            float arriveSqr = tuning.ArriveRadius * tuning.ArriveRadius;
            if (self.Position.SqrDistanceTo(point) <= arriveSqr)
            {
                EnterIdle();
                return Decide(NpcAiState.Idle, NpcDirection.Zero, 0f, false);
            }

            return Decide(NpcAiState.Patrol, DirectionOrZero(self.Position, point), tuning.PatrolUrgency, false);
        }

        // ---- state entry ---------------------------------------------------------------------------------------

        private void EnterState(NpcAiState next)
        {
            if (State != next) timeInState = 0f;
            State = next;
            hasTarget = false;
            targetId = 0;
            targetReason = NpcAiTargetReason.None;
        }

        private void EnterHunt(int id, NpcAiTargetReason reason)
        {
            if (State != NpcAiState.Hunt || !hasTarget || targetId != id) timeInState = 0f;
            State = NpcAiState.Hunt;
            hasTarget = true;
            targetId = id;
            targetReason = reason;
        }

        private void EnterCalm()
        {
            if (patrolPoints.Length > 0) EnterState(NpcAiState.Patrol);
            else EnterIdle();
        }

        private void EnterIdle()
        {
            EnterState(NpcAiState.Idle);
            timeInState = 0f;
            // With nowhere to patrol the bug holds still for good, so no roll is spent.
            idleDuration = patrolPoints.Length == 0
                ? float.PositiveInfinity
                : NpcAiMath.Lerp(tuning.IdleMinSeconds, tuning.IdleMaxSeconds, NpcAiMath.Clamp01(random.NextUnitFloat()));
        }

        /// <summary>Ends a hunt that is no longer valid. True when that sends the bug home, so the caller returns the decision.</summary>
        private bool EndEngagement(in NpcAiSelf self, out NpcAiDecision decision)
        {
            if (ShouldReturn(self))
            {
                EnterState(NpcAiState.Return);
                decision = ReturnDecision(self);
                return true;
            }

            EnterCalm();
            decision = default;
            return false;
        }

        // ---- decisions -----------------------------------------------------------------------------------------

        private NpcAiDecision Hold()
        {
            return Decide(State, NpcDirection.Zero, 0f, false);
        }

        private NpcAiDecision Decide(NpcAiState state, NpcDirection direction, float urgency, bool wantsStrike)
        {
            return new NpcAiDecision(state, hasTarget, targetId, targetReason, direction, urgency, wantsStrike);
        }

        private NpcAiDecision ReturnDecision(in NpcAiSelf self)
        {
            return Decide(NpcAiState.Return, DirectionOrZero(self.Position, home), tuning.ReturnUrgency, false);
        }

        private NpcAiDecision FleeDecision(in NpcAiSelf self, in Sense sense)
        {
            float urgency = tuning.FleeUrgencyMin;
            if (sense.Threat.Found)
            {
                if (!sense.Threat.Position.DirectionTo(self.Position, out NpcDirection away))
                    away = NpcDirection.FromIds(self.Id, sense.Threat.Id);
                lastFleeDirection = away;

                hasTarget = true;
                targetId = sense.Threat.Id;
                targetReason = NpcAiTargetReason.Threat;

                float safe = tuning.FleeSafeRadius;
                float closeness = safe > 0f ? NpcAiMath.Clamp01(MathF.Sqrt(sense.Threat.SqrDistance) / safe) : 1f;
                urgency = NpcAiMath.Lerp(1f, tuning.FleeUrgencyMin, closeness);
            }
            else
            {
                // No threat in view yet: finish the minimum flee time on the last heading rather than stopping dead.
                hasTarget = false;
                targetId = 0;
                targetReason = NpcAiTargetReason.None;
            }

            return Decide(NpcAiState.Flee, lastFleeDirection, urgency, false);
        }

        private NpcAiDecision HuntDecision(in NpcAiSelf self, in Candidate target, in HuntLimits limits)
        {
            if (!self.Position.DirectionTo(target.Position, out NpcDirection toward))
                toward = NpcDirection.FromIds(self.Id, target.Id);

            if (targetReason != NpcAiTargetReason.Prey)
                return Decide(NpcAiState.Hunt, toward, tuning.EvictUrgency, false);

            float strikeSqr = tuning.StrikeRadius * tuning.StrikeRadius;
            bool wantsStrike = target.SqrDistance <= strikeSqr
                && (!NpcFoodWeb.RequiresAmbush(self.Kind) || self.IsAmbushReady);

            if (tuning.IsAmbusher) return Decide(NpcAiState.Hunt, NpcDirection.Zero, 0f, wantsStrike);

            float urgency = NpcAiMath.Lerp(tuning.HuntUrgencySated, tuning.HuntUrgencyStarving, limits.Aggression);
            return Decide(NpcAiState.Hunt, toward, urgency, wantsStrike);
        }

        // ---- helpers -------------------------------------------------------------------------------------------

        private bool IsOutsideTerritory(in NpcAiSelf self)
        {
            return home.SqrDistanceTo(self.Position) > tuning.TerritoryRadius * tuning.TerritoryRadius;
        }

        // Grazers wander on their own ring and may drift; only bugs that hold ground (or have no patrol) are pulled back.
        private bool ShouldReturn(in NpcAiSelf self)
        {
            return (tuning.IsTerritorial || patrolPoints.Length == 0) && IsOutsideTerritory(self);
        }

        private bool HasReturnedHome(in NpcAiSelf self)
        {
            float radius = MathF.Max(tuning.ArriveRadius, tuning.TerritoryRadius * ReturnHomeFraction);
            return home.SqrDistanceTo(self.Position) <= radius * radius;
        }

        private static NpcDirection DirectionOrZero(NpcPlanePoint from, NpcPlanePoint to)
        {
            return from.DirectionTo(to, out NpcDirection direction) ? direction : NpcDirection.Zero;
        }

        private static float SanitizeDelta(float deltaTime)
        {
            return float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime < 0f ? 0f : deltaTime;
        }

        private void BuildPatrolPoints()
        {
            int count = patrolPoints.Length;
            if (count == 0) return;

            float phase = NpcAiMath.Clamp01(random.NextUnitFloat()) * TwoPi;
            float radius = tuning.TerritoryRadius * tuning.PatrolRadiusFraction;
            for (int i = 0; i < count; i++)
            {
                float angle = phase + TwoPi * i / count;
                patrolPoints[i] = new NpcPlanePoint(home.X + radius * MathF.Cos(angle), home.Z + radius * MathF.Sin(angle));
            }
        }
    }
}
