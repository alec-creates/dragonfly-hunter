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
    /// <para>
    /// Senses: each contact's <see cref="NpcAiContact.Visibility"/> (see <see cref="BugVisibility"/>) scales the range it is
    /// first noticed from, as prey, threat or intruder; a target already being chased is tracked at its real distance. A
    /// threat closing fast is noticed farther out, by up to <see cref="PredationRules.ClosingLift"/> at
    /// <see cref="PredationRules.ClosingSpeedForFullThreat"/>.
    /// </para>
    /// <para>
    /// Cannibal hunt: when the species allows it (<see cref="NpcRivalRules"/>), a same-kind bug with a known combat profile
    /// can become prey instead of an intruder. A clearly weaker rival is always taken; a merely not-larger one only when
    /// the tick's <c>rivalRoll</c> lands under hunger times <see cref="NpcRivalRules.HungerWeight"/>. The roll is an input,
    /// never drawn here, so the RNG rule above still holds; NaN declines every borderline rival.
    /// </para>
    /// <para>
    /// Prey tiers (<see cref="PreyTiers"/>): an erratic bug swings its patrol and flee course on the <see cref="JukeRhythm"/>;
    /// an evasive one answers a dash by a rival or threat with a <see cref="DodgeReflex"/> sidestep, which overrides the
    /// tick's decision without changing state, so it goes straight back to what it was doing.
    /// </para>
    /// An ambusher stalks: prey inside the hunt radius but outside <see cref="NpcAiTuning.AmbushRadius"/> is crept toward at
    /// hunt urgency, and inside the ambush radius the bug holds still until its lunge is ready. Prey that rests there
    /// (<see cref="NpcAiContact.IsStill"/>) will not come to it, so it creeps on until well inside its strike radius.
    /// </summary>
    public sealed class NpcAiBrain
    {
        private const float TwoPi = MathF.PI * 2f;
        // An ambusher drops prey once it slips past this multiple of its ambush radius.
        private const float AmbushDropScale = 1.5f;
        // Creeping up on resting prey stops at this share of the strike radius. The radius is measured across the ground, so
        // stopping at its edge would leave prey up on a log or a stem out of the forelegs' real reach.
        private const float StillPreyApproach = 0.6f;
        // Return ends at this share of the territory radius, so the bug is clearly inside before it resumes work.
        private const float ReturnHomeFraction = 0.5f;

        private readonly NpcAiTuning tuning;
        private readonly INpcRandom random;
        private readonly NpcPlanePoint[] patrolPoints;
        private readonly NpcRivalRules rivals;
        private readonly bool jukes;
        private readonly DodgeReflex dodge;

        private NpcPlanePoint home;
        private int patrolIndex;
        private float timeInState;
        private float jukeClock;
        private float idleDuration;
        private NpcDirection lastFleeDirection;
        private bool hasTarget;
        private int targetId;
        private NpcAiTargetReason targetReason;
        private bool targetIsRival;

        public NpcAiBrain(NpcAiTuning tuning, NpcPlanePoint home, INpcRandom random)
            : this(tuning, home, random, null)
        {
        }

        /// <summary>
        /// <paramref name="combatConfig"/> supplies the cannibal rules for this kind's species (null uses the code
        /// defaults). Kinds with no species, or a species that does not allow cannibalism, never hunt their own kind.
        /// </summary>
        public NpcAiBrain(NpcAiTuning tuning, NpcPlanePoint home, INpcRandom random, PvpCombatConfig combatConfig)
        {
            this.tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
            this.random = random ?? throw new ArgumentNullException(nameof(random));
            if (!home.IsFinite) throw new ArgumentException("Home must be a finite point.", nameof(home));

            if (tuning.HasPrey && NpcFoodWeb.TryGetSpecies(tuning.Kind, out SpeciesId species))
            {
                var rules = new NpcRivalRules(species, combatConfig);
                rivals = rules.AllowsCannibalism ? rules : null;
            }

            PreyTier tier = PreyTiers.For(tuning.Kind);
            jukes = tier == PreyTier.Erratic;
            dodge = tier == PreyTier.Evasive ? new DodgeReflex() : null;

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
        /// <summary>True during a sidestep: nothing else should steer the bug until it is over.</summary>
        public bool IsDodging => dodge != null && dodge.IsDodging;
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

        /// <summary>True when this brain can open a hunt on its own kind.</summary>
        public bool HuntsRivals => rivals != null;

        /// <param name="rivalRoll">
        /// 0..1, compared with hunger times <see cref="NpcRivalRules.HungerWeight"/> for a borderline same-kind rival. NaN
        /// or a value outside 0..1 declines every borderline rival; a clearly weaker one does not need the roll.
        /// </param>
        public NpcAiDecision Tick(float deltaTime, in NpcAiSelf self, ReadOnlySpan<NpcAiContact> contacts, float rivalRoll = float.NaN)
        {
            if (self.Kind != tuning.Kind)
                throw new InvalidOperationException("Brain tuned for " + tuning.Kind + " was ticked with a " + self.Kind + ".");
            if (!self.IsAlive || !self.Position.IsFinite) return Hold();

            float elapsed = SanitizeDelta(deltaTime);
            timeInState += elapsed;
            if (jukes) jukeClock += elapsed;
            dodge?.Tick(elapsed);
            HuntLimits limits = ComputeLimits(self.Hunger);
            Sense sense = Scan(self, contacts, limits, rivalRoll);

            if (TryDodge(self, sense)) return new NpcAiDecision(NpcAiState.Flee, false, 0, NpcAiTargetReason.None, dodge.Direction, 1f, false);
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
            /// <summary>Squared distance as the brain perceives it: the real one divided by the contact's visibility squared.</summary>
            public float SqrDistance;
            public float ActualSqrDistance;
            public NpcPlanePoint Position;
            public bool IsRival;
            public bool IsStill;

            public void Offer(int id, float perceivedSqr, float actualSqr, NpcPlanePoint position, bool isRival = false, bool isStill = false)
            {
                if (Found && (perceivedSqr > SqrDistance || (perceivedSqr == SqrDistance && id >= Id))) return;
                Found = true;
                Id = id;
                SqrDistance = perceivedSqr;
                ActualSqrDistance = actualSqr;
                Position = position;
                IsRival = isRival;
                IsStill = isStill;
            }
        }

        /// <summary>One pass over the contacts. Each slot holds the best candidate, so contact order never matters.</summary>
        private struct Sense
        {
            public Candidate Threat;
            public Candidate Prey;
            public Candidate Intruder;
            public Candidate Sticky;
            /// <summary>A rival or threat dashing at an evasive bug.</summary>
            public Candidate Rush;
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
            float acquire = NpcAiMath.Lerp(tuning.HuntRadiusSated, tuning.HuntRadiusStarving, aggression);
            float giveUp = NpcAiMath.Lerp(tuning.GiveUpDistanceSated, tuning.GiveUpDistanceStarving, aggression);
            if (tuning.IsAmbusher)
            {
                // The ambush radius is the floor: a hunt radius beyond it is the stalking band.
                acquire = MathF.Max(acquire, tuning.AmbushRadius);
                giveUp = MathF.Max(giveUp, acquire * AmbushDropScale);
            }

            float leash = tuning.HuntLeash(hunger);
            return new HuntLimits(tuning.WantsToHunt(hunger), aggression, acquire * acquire, giveUp * giveUp, leash * leash);
        }

        private Sense Scan(in NpcAiSelf self, ReadOnlySpan<NpcAiContact> contacts, in HuntLimits limits, float rivalRoll)
        {
            Sense sense = default;
            bool territorial = tuning.IsTerritorial;
            // A territorial bug that is already past its prey leash will be pulled home, so it does not take new prey.
            bool withinLeash = !territorial || home.SqrDistanceTo(self.Position) <= limits.LeashSqr;
            bool seekPrey = limits.Wants && withinLeash;
            bool seekRivals = rivals != null && withinLeash && self.Combat.IsKnown;
            float territorySqr = tuning.TerritoryRadius * tuning.TerritoryRadius;
            float noticeIntruder = tuning.TerritoryRadius + tuning.LeashRadius;
            float noticeIntruderSqr = noticeIntruder * noticeIntruder;

            for (int i = 0; i < contacts.Length; i++)
            {
                ref readonly NpcAiContact contact = ref contacts[i];
                if (!contact.IsAlive || contact.Id == self.Id || !contact.Position.IsFinite) continue;
                if (self.LineageId != 0 && contact.LineageId == self.LineageId) continue;

                float sqr = self.Position.SqrDistanceTo(contact.Position);
                if (float.IsInfinity(sqr)) continue;
                float visibility = contact.Visibility < BugVisibility.Floor ? BugVisibility.Floor : contact.Visibility;
                float perceived = sqr / (visibility * visibility);

                bool sticky = hasTarget && contact.Id == targetId;
                if (sticky) sense.Sticky.Offer(contact.Id, sqr, sqr, contact.Position, targetIsRival, contact.IsStill);

                bool isThreat = NpcFoodWeb.IsThreat(self.Kind, contact.Kind);
                if (dodge != null && (isThreat || contact.Kind == self.Kind) && DodgeReflex.IsRush(contact.ApproachSpeed, perceived))
                    sense.Rush.Offer(contact.Id, perceived, sqr, contact.Position);

                if (isThreat)
                {
                    float lift = 1f + PredationRules.ClosingLift * Closing01(contact.ClosingSpeed);
                    sense.Threat.Offer(contact.Id, perceived / (lift * lift), sqr, contact.Position);
                }
                else if (NpcFoodWeb.CanHunt(self.Kind, contact.Kind))
                {
                    if (seekPrey && perceived <= limits.AcquireSqr && InsideHuntLeash(contact.Position, limits))
                        sense.Prey.Offer(contact.Id, perceived, sqr, contact.Position, false, contact.IsStill);
                }
                else if (contact.Kind == self.Kind && seekRivals && perceived <= limits.AcquireSqr
                    && InsideHuntLeash(contact.Position, limits) && IsHuntableRival(self, contact, sticky, rivalRoll))
                {
                    sense.Prey.Offer(contact.Id, perceived, sqr, contact.Position, true);
                }
                else if (territorial && (contact.Kind == self.Kind || tuning.ChasesOtherKinds)
                    && home.SqrDistanceTo(contact.Position) <= territorySqr && perceived <= noticeIntruderSqr)
                {
                    sense.Intruder.Offer(contact.Id, perceived, sqr, contact.Position);
                }
            }

            return sense;
        }

        private bool InsideHuntLeash(NpcPlanePoint position, in HuntLimits limits)
        {
            return !tuning.IsTerritorial || home.SqrDistanceTo(position) <= limits.LeashSqr;
        }

        /// <summary>A rival this brain already chases stays huntable, so a new roll cannot drop the chase mid-way.</summary>
        private bool IsHuntableRival(in NpcAiSelf self, in NpcAiContact contact, bool chasing, float rivalRoll)
        {
            float willingness = rivals.Willingness(self.Combat, contact.Combat, self.Hunger, out bool clearlyWeaker);
            if (!(willingness > 0f)) return false;
            if (clearlyWeaker || (chasing && targetIsRival)) return true;
            if (float.IsNaN(rivalRoll) || rivalRoll < 0f || rivalRoll > 1f) return false;
            return rivalRoll < willingness;
        }

        private static float Closing01(float closing)
        {
            if (!(closing > 0f)) return 0f;
            float full = PredationRules.ClosingSpeedForFullThreat;
            return closing >= full ? 1f : closing / full;
        }

        // ---- transitions ---------------------------------------------------------------------------------------

        /// <summary>True while a dodge is under way, or when a dash at this bug starts one.</summary>
        private bool TryDodge(in NpcAiSelf self, in Sense sense)
        {
            if (dodge == null) return false;
            if (dodge.IsDodging) return true;
            if (!sense.Rush.Found || !self.Position.DirectionTo(sense.Rush.Position, out NpcDirection toAttacker)) return false;
            return dodge.TryStart(toAttacker, DirectionOrZero(self.Position, home));
        }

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
                if ((limits.Wants || targetIsRival) && sense.Sticky.Found && sense.Sticky.ActualSqrDistance <= limits.GiveUpSqr)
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

            // Food prey is only offered when hungry; a rival is offered by the cannibal rules, hungry or not.
            if (sense.Prey.Found)
            {
                EnterHunt(sense.Prey.Id, NpcAiTargetReason.Prey, sense.Prey.IsRival);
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
                EnterHunt(sense.Intruder.Id, NpcAiTargetReason.Intruder, false);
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

            return Decide(NpcAiState.Patrol, Juked(DirectionOrZero(self.Position, point)), tuning.PatrolUrgency, false);
        }

        // ---- state entry ---------------------------------------------------------------------------------------

        private void EnterState(NpcAiState next)
        {
            if (State != next) timeInState = 0f;
            State = next;
            hasTarget = false;
            targetId = 0;
            targetReason = NpcAiTargetReason.None;
            targetIsRival = false;
        }

        private void EnterHunt(int id, NpcAiTargetReason reason, bool isRival)
        {
            if (State != NpcAiState.Hunt || !hasTarget || targetId != id) timeInState = 0f;
            State = NpcAiState.Hunt;
            hasTarget = true;
            targetId = id;
            targetReason = reason;
            targetIsRival = isRival;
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
                targetIsRival = false;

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
                targetIsRival = false;
            }

            return Decide(NpcAiState.Flee, Juked(lastFleeDirection), urgency, false);
        }

        private NpcAiDecision HuntDecision(in NpcAiSelf self, in Candidate target, in HuntLimits limits)
        {
            if (!self.Position.DirectionTo(target.Position, out NpcDirection toward))
                toward = NpcDirection.FromIds(self.Id, target.Id);

            if (targetReason != NpcAiTargetReason.Prey)
                return Decide(NpcAiState.Hunt, toward, tuning.EvictUrgency, false);

            float strikeSqr = tuning.StrikeRadius * tuning.StrikeRadius;
            bool wantsStrike = target.ActualSqrDistance <= strikeSqr
                && (!NpcFoodWeb.RequiresAmbush(self.Kind) || self.IsAmbushReady);
            float urgency = NpcAiMath.Lerp(tuning.HuntUrgencySated, tuning.HuntUrgencyStarving, limits.Aggression);

            if (tuning.IsAmbusher)
            {
                // Outside the ambush radius the ambusher stalks; inside it, it freezes and lets the prey come, unless the
                // prey is resting.
                float hold = target.IsStill ? tuning.StrikeRadius * StillPreyApproach : tuning.AmbushRadius;
                if (target.ActualSqrDistance > hold * hold) return Decide(NpcAiState.Hunt, toward, urgency, wantsStrike);
                return Decide(NpcAiState.Hunt, NpcDirection.Zero, 0f, wantsStrike);
            }

            return Decide(NpcAiState.Hunt, toward, urgency, wantsStrike);
        }

        // ---- helpers -------------------------------------------------------------------------------------------

        private NpcDirection Juked(NpcDirection course) => jukes ? JukeRhythm.Turn(course, jukeClock) : course;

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

            float roll = NpcAiMath.Clamp01(random.NextUnitFloat());
            // The patrol roll also starts the juke beat, so bugs that spawn together do not swing together.
            jukeClock = roll * 2f * JukeRhythm.HoldSeconds;
            float phase = roll * TwoPi;
            float radius = tuning.TerritoryRadius * tuning.PatrolRadiusFraction;
            for (int i = 0; i < count; i++)
            {
                float angle = phase + TwoPi * i / count;
                patrolPoints[i] = new NpcPlanePoint(home.X + radius * MathF.Cos(angle), home.Z + radius * MathF.Sin(angle));
            }
        }
    }
}
