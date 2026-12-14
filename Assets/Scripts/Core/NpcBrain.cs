using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Decides what one NPC bug does this tick. Construct with <c>new</c> when that NPC spawns
    /// and call <see cref="Tick"/> from its behaviour. There is no scene lookup and no Unity type.
    ///
    /// Flee beats every other state. Hunt, stalk, and ambush escalate as soon as the prey crosses
    /// the inner radius, and they drop only after the outer leash and a minimum dwell, so a bug
    /// wobbling on a boundary does not flicker. Prey and threats come from <see cref="FoodChain"/>
    /// and <see cref="PredationRules"/>. This type does not keep a second diet table.
    ///
    /// An adult whose species allows cannibalism can also open a hunt on its own species, using the
    /// same gates as <see cref="PvpStrikeRules"/>: hatch protection and a shared non-zero lineage refuse
    /// the fight. A clearly weaker rival (smaller instar, earlier stage, smaller size, or low vitality)
    /// is taken outright. A merely equal rival is taken only when hunger clears
    /// <see cref="NpcSpeciesDecisionTuning.CannibalHungerWeight"/> and the rival roll lands under that bar.
    /// The roll is an input. NaN draws one sample from <see cref="INpcRandom"/>, and only on a tick that
    /// actually judges a new borderline rival, so wander headings stay put until then.
    ///
    /// Lineage id 0 is unaffiliated, which is what NPC backfill uses, so those bugs still hunt
    /// each other. A shared non-zero lineage is an ally and is never a target. The deciding bug's
    /// own id is never a target either.
    ///
    /// The returned <see cref="NpcDecision"/> is the order for this tick. <see cref="State"/> and
    /// <see cref="HasTarget"/> are the memory the next tick uses for hysteresis. A dead tick
    /// orders a hold and does not erase that memory.
    /// Wander headings lie on the horizontal XZ plane and come from <see cref="INpcRandom"/>.
    /// </summary>
    public sealed class NpcBrain
    {
        private readonly NpcSpeciesDecisionTuning tuning;
        private readonly INpcRandom random;
        private NpcBehaviorState state;
        private float timeInState;
        private bool hasTarget;
        private int targetId;
        private NpcDirection wanderHeading;
        private float wanderHoldRemaining;
        private NpcDirection lastFleeDirection;
        private float lastFleeUrgency;
        private NpcDirection lastChaseDirection;
        private readonly SpeciesCombatTuning combat;
        private readonly float instarPower;
        /// <summary>Keeps a moth at the same distance ahead of a hunger-only rival.</summary>
        private const float RivalTieBreak = 0.02f;

        public NpcBrain(SpeciesId species, int seed)
            : this(species, NpcDecisionConfig.CreateDefault(), new SeededNpcRandom(seed))
        {
        }

        public NpcBrain(SpeciesId species, NpcDecisionConfig config, INpcRandom random)
            : this(species, config, random, null)
        {
        }

        /// <summary>
        /// <paramref name="combatConfig"/> supplies this species' cannibal flag and instar power.
        /// Null uses <see cref="SpeciesCombatTuning.CreateDefault"/> and <see cref="PvpCombatConfig.DefaultInstarPower"/>.
        /// </summary>
        public NpcBrain(SpeciesId species, NpcDecisionConfig config, INpcRandom random, PvpCombatConfig combatConfig)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (random == null) throw new ArgumentNullException(nameof(random));
            tuning = config.TuningFor(species);
            this.random = random;
            combat = CombatFor(tuning.Species, combatConfig, out instarPower);
            state = tuning.CalmState;
            RollHeading();
            wanderHoldRemaining = tuning.WanderHoldSeconds;
        }

        public NpcBrain(NpcSpeciesDecisionTuning tuning, INpcRandom random)
            : this(tuning, random, null)
        {
        }

        public NpcBrain(NpcSpeciesDecisionTuning tuning, INpcRandom random, PvpCombatConfig combatConfig)
        {
            if (tuning == null) throw new ArgumentNullException(nameof(tuning));
            if (random == null) throw new ArgumentNullException(nameof(random));
            this.tuning = tuning;
            this.random = random;
            combat = CombatFor(tuning.Species, combatConfig, out instarPower);
            state = tuning.CalmState;
            RollHeading();
            wanderHoldRemaining = tuning.WanderHoldSeconds;
        }

        public NpcSpeciesDecisionTuning Tuning => tuning;
        public NpcBehaviorState State => state;
        public bool HasTarget => hasTarget;
        public int TargetId => hasTarget ? targetId : 0;

        /// <summary>
        /// Senses <paramref name="nearby"/> and returns the order for this tick.
        /// A non-positive or non-finite <paramref name="deltaTime"/> still senses, and does not advance dwell or the wander hold.
        /// The frame that enters a state cannot leave it, but a positive delta on that frame still counts toward the dwell.
        /// <paramref name="rivalRoll"/> is in [0, 1]. It gates a borderline cannibal only; a clearly weaker rival does not use it.
        /// NaN draws one sample from the injected <see cref="INpcRandom"/> if that borderline choice comes up.
        /// A value outside [0, 1] declines the borderline choice and does not draw.
        /// </summary>
        public NpcDecision Tick(
            float deltaTime,
            in NpcSelfState self,
            ReadOnlySpan<NearbyBugSnapshot> nearby,
            float rivalRoll = float.NaN)
        {
            if (self.Species != tuning.Species)
                throw new InvalidOperationException(
                    "This brain is for " + tuning.Species + " and was ticked as " + self.Species + ".");

            float dt = deltaTime;
            if (float.IsNaN(dt) || dt < 0f) dt = 0f;
            if (!self.IsAlive)
                return new NpcDecision(state, NpcIntent.Hold, false, 0, NpcDirection.Zero, 0f);

            Sense sense = SenseWorld(self, nearby, rivalRoll);
            NpcBehaviorState next = Choose(sense);
            bool changed = next != state;
            if (changed)
            {
                state = next;
                timeInState = 0f;
            }

            NpcDecision decision = Build(self, sense, dt, changed);
            // Count this frame toward the dwell, including the frame that entered the state.
            // The exit check already ran against the previous total, so a state cannot start and stop on one tick.
            if (dt > 0f)
                timeInState += dt;
            return decision;
        }

        private NpcBehaviorState Choose(in Sense sense)
        {
            // De-escalation waits inside Want*. Escalation is the first match, top down.
            if (WantFlee(sense)) return NpcBehaviorState.Flee;
            if (WantAmbush(sense)) return NpcBehaviorState.Ambush;
            if (WantStalk(sense)) return NpcBehaviorState.Stalk;
            if (WantHunt(sense)) return NpcBehaviorState.Hunt;
            return tuning.CalmState;
        }

        private bool WantFlee(in Sense sense)
        {
            if (!tuning.CanFlee) return false;
            if (state != NpcBehaviorState.Flee)
                return sense.ThreatEnter;
            if (sense.ThreatInsideBand) return true;
            return timeInState < tuning.MinFleeSeconds;
        }

        private bool WantAmbush(in Sense sense)
        {
            if (!tuning.CanAmbush) return false;
            if (sense.PreyInAmbushEnter) return true;
            if (state != NpcBehaviorState.Ambush) return false;
            if (sense.PreyInAmbushLeash) return true;
            return timeInState < tuning.MinAmbushSeconds;
        }

        private bool WantStalk(in Sense sense)
        {
            if (!tuning.CanStalk) return false;
            if (state != NpcBehaviorState.Stalk)
                return sense.PreyInStalkEnter;
            if (sense.PreyInStalkLeash) return true;
            return timeInState < tuning.MinStalkSeconds;
        }

        private bool WantHunt(in Sense sense)
        {
            if (!tuning.CanHunt) return false;
            if (state != NpcBehaviorState.Hunt)
                return sense.PreyInHuntEnter;
            if (sense.PreyInHuntLeash) return true;
            return timeInState < tuning.MinHuntSeconds;
        }

        private NpcDecision Build(in NpcSelfState self, in Sense sense, float dt, bool changed)
        {
            switch (state)
            {
                case NpcBehaviorState.Flee:
                    return BuildFlee(sense);
                case NpcBehaviorState.Hunt:
                    return BuildHunt(sense);
                case NpcBehaviorState.Stalk:
                    return BuildStalk(sense);
                case NpcBehaviorState.Ambush:
                    return BuildAmbush(self, sense);
                default:
                    return BuildCalm(self, dt, changed);
            }
        }

        private NpcDecision BuildFlee(in Sense sense)
        {
            if (!sense.Threat.Found)
            {
                hasTarget = false;
                float coast = lastFleeUrgency > 0f ? lastFleeUrgency : tuning.FleeExitIntensity;
                NpcDirection direction = lastFleeDirection.SqrMagnitude > 0f ? lastFleeDirection : wanderHeading;
                return new NpcDecision(NpcBehaviorState.Flee, NpcIntent.Flee, false, 0, direction, coast);
            }

            Remember(sense.Threat);
            NpcDirection away = sense.Threat.Toward.Negated;
            float urgency = sense.Threat.Score;
            if (urgency <= 0f)
            {
                // Inside the flee leash but outside PredationRules' awareness the intensity is 0.
                // Keep a throttle or the body stops on the boundary it is supposed to be leaving.
                float leash = tuning.FleeLeashRadius;
                urgency = leash > 0f ? 1f - sense.Threat.Distance / leash : 1f;
            }

            lastFleeDirection = away;
            lastFleeUrgency = urgency;
            return new NpcDecision(NpcBehaviorState.Flee, NpcIntent.Flee, true, sense.Threat.Id, away, urgency);
        }

        private NpcDecision BuildHunt(in Sense sense)
        {
            if (!sense.Prey.Found)
                return CoastChase(NpcBehaviorState.Hunt);

            Remember(sense.Prey);
            lastChaseDirection = sense.Prey.Toward;
            if (sense.Prey.Distance <= tuning.StrikeRadius)
                return new NpcDecision(
                    NpcBehaviorState.Hunt, NpcIntent.Strike, true, sense.Prey.Id, sense.Prey.Toward, 1f, sense.Prey.IsRival);

            float urgency = Blend(
                sense.Prey.Distance,
                tuning.StrikeRadius,
                tuning.HuntAcquireRadius,
                NpcSpeciesDecisionTuning.HuntApproachMinUrgency,
                NpcSpeciesDecisionTuning.HuntApproachMaxUrgency);
            return new NpcDecision(
                NpcBehaviorState.Hunt, NpcIntent.Approach, true, sense.Prey.Id, sense.Prey.Toward, urgency, sense.Prey.IsRival);
        }

        private NpcDecision BuildStalk(in Sense sense)
        {
            if (!sense.Prey.Found)
                return CoastChase(NpcBehaviorState.Stalk);

            Remember(sense.Prey);
            lastChaseDirection = sense.Prey.Toward;
            float inner = tuning.CanAmbush ? tuning.AmbushEnterRadius : tuning.StrikeRadius;
            float urgency = Blend(
                sense.Prey.Distance,
                inner,
                tuning.StalkRadius,
                tuning.WanderUrgency,
                NpcSpeciesDecisionTuning.StalkApproachMaxUrgency);
            return new NpcDecision(NpcBehaviorState.Stalk, NpcIntent.Approach, true, sense.Prey.Id, sense.Prey.Toward, urgency);
        }

        private NpcDecision BuildAmbush(in NpcSelfState self, in Sense sense)
        {
            if (!sense.Prey.Found)
            {
                hasTarget = false;
                return new NpcDecision(NpcBehaviorState.Ambush, NpcIntent.Hold, false, 0, NpcDirection.Zero, 0f);
            }

            Remember(sense.Prey);
            // The lunge flag is the mantis tracker's. Aerial hunters never reach this state.
            if (self.IsLungeReady && sense.Prey.Distance <= tuning.StrikeRadius)
                return new NpcDecision(NpcBehaviorState.Ambush, NpcIntent.Strike, true, sense.Prey.Id, sense.Prey.Toward, 1f);

            return new NpcDecision(NpcBehaviorState.Ambush, NpcIntent.Hold, true, sense.Prey.Id, NpcDirection.Zero, 0f);
        }

        private NpcDecision BuildCalm(in NpcSelfState self, float dt, bool changed)
        {
            hasTarget = false;
            NpcIntent intent = state == NpcBehaviorState.Forage ? NpcIntent.Forage : NpcIntent.Wander;
            NpcDirection bearing = default;
            bool followBearing = state == NpcBehaviorState.Forage
                && self.HasForageBearing
                && NpcDirection.TryUnit(self.ForageX, self.ForageY, self.ForageZ, out bearing);
            if (followBearing)
                return new NpcDecision(state, intent, false, 0, bearing, tuning.ForageUrgency);

            // Freeze the hold while fleeing or feeding so a long chase does not burn the heading.
            if (!changed && dt > 0f)
            {
                wanderHoldRemaining -= dt;
                if (wanderHoldRemaining <= 0f)
                {
                    RollHeading();
                    wanderHoldRemaining = tuning.WanderHoldSeconds;
                }
            }

            float urgency = tuning.WanderUrgency;
            return new NpcDecision(state, intent, false, 0, wanderHeading, urgency);
        }

        private NpcDecision CoastChase(NpcBehaviorState engaged)
        {
            hasTarget = false;
            NpcDirection direction = lastChaseDirection.SqrMagnitude > 0f ? lastChaseDirection : wanderHeading;
            return new NpcDecision(engaged, NpcIntent.Approach, false, 0, direction, tuning.WanderUrgency);
        }

        private void Remember(in Pick pick)
        {
            hasTarget = true;
            targetId = pick.Id;
        }

        private Sense SenseWorld(in NpcSelfState self, ReadOnlySpan<NearbyBugSnapshot> nearby, float rivalRoll)
        {
            bool preySticky = hasTarget && (state == NpcBehaviorState.Hunt || state == NpcBehaviorState.Stalk || state == NpcBehaviorState.Ambush);
            bool threatSticky = hasTarget && state == NpcBehaviorState.Flee;
            float preyLeash = WidestPreyLeash();
            float threatLeash = tuning.CanFlee ? tuning.FleeLeashRadius : 0f;
            bool rollReady = !float.IsNaN(rivalRoll);
            float roll = rollReady ? ClampRivalRoll(rivalRoll) : 1f;

            Sense sense = default;
            Pick preyBest = default;
            Pick preyCurrent = default;
            Pick threatBest = default;
            Pick threatCurrent = default;

            for (int i = 0; i < nearby.Length; i++)
            {
                NearbyBugSnapshot bug = nearby[i];
                if (!TryGetDistance(bug.Distance, out float distance)) continue;
                if (!bug.IsAlive || bug.Id == self.Id || IsAlly(self, bug)) continue;
                if (OccupiedEarlier(self, nearby, i, bug.Id)) continue;

                if (threatLeash > 0f && distance <= threatLeash && FoodChain.CanPreyOn(bug.Species, self.Species))
                    ConsiderThreat(self, bug, distance, threatSticky, ref sense, ref threatBest, ref threatCurrent);

                if (preyLeash <= 0f || distance > preyLeash) continue;
                if (FoodChain.CanPreyOn(self.Species, bug.Species))
                {
                    ConsiderPrey(self, bug, distance, preySticky, false, false, ref sense, ref preyBest, ref preyCurrent);
                    continue;
                }

                bool holding = preySticky && bug.Id == targetId;
                if (TryOpenRival(self, bug, holding, ref rollReady, ref roll, out bool clearlyWeaker))
                    ConsiderPrey(self, bug, distance, preySticky, true, clearlyWeaker, ref sense, ref preyBest, ref preyCurrent);
            }

            sense.Threat = Stick(threatCurrent, threatBest, tuning.RetargetMargin);
            sense.Prey = Stick(preyCurrent, preyBest, tuning.RetargetMargin);
            return sense;
        }

        private void ConsiderThreat(
            in NpcSelfState self,
            in NearbyBugSnapshot bug,
            float distance,
            bool sticky,
            ref Sense sense,
            ref Pick best,
            ref Pick current)
        {
            float intensity = ThreatIntensity(self.Species, bug.Species, distance, bug.ClosingSpeed, bug.AmbushReady);
            bool enter = intensity >= tuning.FleeEnterIntensity || distance <= tuning.FleeRadius;
            bool release = intensity <= tuning.FleeExitIntensity && distance >= tuning.FleeLeashRadius;
            if (enter) sense.ThreatEnter = true;
            if (!release) sense.ThreatInsideBand = true;

            Pick pick = MakePick(self, bug, distance, intensity, distance <= tuning.FleeRadius);
            if (sticky && bug.Id == targetId)
                current = pick;
            if (Outranks(pick, best))
                best = pick;
        }

        private void ConsiderPrey(
            in NpcSelfState self,
            in NearbyBugSnapshot bug,
            float distance,
            bool sticky,
            bool isRival,
            bool clearlyWeaker,
            ref Sense sense,
            ref Pick best,
            ref Pick current)
        {
            if (tuning.CanAmbush && distance <= tuning.AmbushEnterRadius) sense.PreyInAmbushEnter = true;
            if (tuning.CanAmbush && distance <= tuning.AmbushLeashRadius) sense.PreyInAmbushLeash = true;
            if (tuning.CanStalk && distance <= tuning.StalkRadius) sense.PreyInStalkEnter = true;
            if (tuning.CanStalk && distance <= tuning.StalkLeashRadius) sense.PreyInStalkLeash = true;
            if (tuning.CanHunt && distance <= tuning.HuntAcquireRadius) sense.PreyInHuntEnter = true;
            if (tuning.CanHunt && distance <= tuning.HuntLeashRadius) sense.PreyInHuntLeash = true;

            float score = PreyScore(bug, distance);
            if (isRival)
                score += clearlyWeaker ? tuning.CannibalPreference : -RivalTieBreak;
            Pick pick = MakePick(self, bug, distance, score, distance <= tuning.StrikeRadius, isRival);
            if (sticky && bug.Id == targetId)
                current = pick;
            if (Outranks(pick, best))
                best = pick;
        }

        private float WidestPreyLeash()
        {
            float leash = 0f;
            if (tuning.CanHunt && tuning.HuntLeashRadius > leash) leash = tuning.HuntLeashRadius;
            if (tuning.CanStalk && tuning.StalkLeashRadius > leash) leash = tuning.StalkLeashRadius;
            if (tuning.CanAmbush && tuning.AmbushLeashRadius > leash) leash = tuning.AmbushLeashRadius;
            return leash;
        }

        private float PreyScore(in NearbyBugSnapshot bug, float distance)
        {
            float radius = tuning.CanStalk && tuning.StalkRadius > 0f
                ? tuning.StalkRadius
                : tuning.HuntAcquireRadius;
            float proximity = 0f;
            if (radius > 0f)
            {
                proximity = 1f - distance / radius;
                if (proximity < 0f) proximity = 0f;
            }

            float score = proximity + Closing01(bug.ClosingSpeed) * tuning.ClosingScoreWeight;
            if (bug.IsPlayer) score += tuning.PlayerHuntBias;
            return score;
        }

        private static float Closing01(float closing)
        {
            if (float.IsNaN(closing) || float.IsNegativeInfinity(closing)) return 0f;
            if (float.IsPositiveInfinity(closing) || closing >= PredationRules.ClosingSpeedForFullThreat) return 1f;
            if (closing <= -PredationRules.ClosingSpeedForFullThreat) return -1f;
            return closing / PredationRules.ClosingSpeedForFullThreat;
        }

        private static float ThreatIntensity(SpeciesId self, SpeciesId hunter, float distance, float closing, bool ambushReady)
        {
            Span<PredatorThreatSample> sample = stackalloc PredatorThreatSample[1];
            sample[0] = new PredatorThreatSample(hunter, distance, closing, ambushReady);
            return PredationRules.ComputePredatorThreatIntensity(self, sample, PredationRules.DefaultAwarenessRadius);
        }

        private static Pick MakePick(
            in NpcSelfState self,
            in NearbyBugSnapshot bug,
            float distance,
            float score,
            bool preferredTier,
            bool isRival = false)
        {
            NpcDirection toward;
            if (!NpcDirection.TryUnit(bug.DirectionX, bug.DirectionY, bug.DirectionZ, out toward))
                toward = NpcDirection.FromIds(self.Id, bug.Id);

            Pick pick;
            pick.Found = true;
            pick.Id = bug.Id;
            pick.Distance = distance;
            pick.Score = score;
            pick.PreferredTier = preferredTier;
            pick.IsRival = isRival;
            pick.Toward = toward;
            return pick;
        }

        /// <summary>
        /// Same-species prey the strike rules would allow. A clearly weaker rival is always accepted.
        /// Hunger only opens a not-larger rival, and only when the roll lands under the hunger bar.
        /// A rival this brain is already hunting stays accepted so a new roll cannot drop the chase.
        /// </summary>
        private bool TryOpenRival(
            in NpcSelfState self,
            in NearbyBugSnapshot bug,
            bool stickyHold,
            ref bool rollReady,
            ref float roll,
            out bool clearlyWeaker)
        {
            clearlyWeaker = false;
            if (!tuning.CanHunt || !combat.AllowsCannibalism) return false;
            if (self.Stage != LifeStageId.Adult || self.Instar < 0 || bug.Instar < 0) return false;
            if (bug.Species != self.Species) return false;
            if (IsSpawnProtected(self.SpawnProtectionRemaining) || IsSpawnProtected(bug.SpawnProtectionRemaining))
                return false;
            if (!TryVitalityFraction(bug, out float vitalityFraction)) return false;

            int selfStage = StageIndex(self.Species, self.Stage);
            int bugStage = StageIndex(bug.Species, bug.Stage);
            if (selfStage < 0 || bugStage < 0 || bugStage > selfStage) return false;

            float selfPower = SizePower(self.Stage, self.Instar);
            float bugPower = SizePower(bug.Stage, bug.Instar);
            if (!(selfPower > 0f) || !(bugPower > 0f)) return false;
            float sizeRatio = bugPower / selfPower;

            bool lowerInstar = bug.Instar <= self.Instar - tuning.CannibalMinInstarAdvantage;
            bool earlierStage = bugStage < selfStage;
            bool notLarger = sizeRatio <= 1f;
            clearlyWeaker = ((earlierStage || lowerInstar) && notLarger)
                || sizeRatio <= tuning.CannibalMaxSizeRatio
                || (vitalityFraction <= tuning.CannibalWeakVitalityFraction
                    && bug.Instar <= self.Instar
                    && bugStage <= selfStage);

            float willingness = 0f;
            if (clearlyWeaker)
                willingness = 1f;
            else if (sizeRatio <= tuning.CannibalHungerSizeRatio && bug.Instar <= self.Instar && bugStage <= selfStage)
                willingness = Hunger01(self.FoodFraction) * tuning.CannibalHungerWeight;

            if (!(willingness > 0f)) return false;
            // The certain meal does not spend the generator. Hunger is the only roll.
            if (stickyHold || willingness >= 1f) return true;
            if (!rollReady)
            {
                roll = DrawRivalRoll();
                rollReady = true;
            }

            return roll < willingness;
        }

        private float DrawRivalRoll()
        {
            float drawn = random.NextUnitFloat();
            return ClampRivalRoll(drawn);
        }

        private static float ClampRivalRoll(float roll)
        {
            if (float.IsNaN(roll) || float.IsInfinity(roll) || roll < 0f || roll > 1f) return 1f;
            return roll;
        }

        private static bool IsSpawnProtected(float remaining)
        {
            if (float.IsNaN(remaining) || float.IsInfinity(remaining)) return true;
            return remaining > 0f;
        }

        private static float Hunger01(float foodFraction)
        {
            if (float.IsNaN(foodFraction) || float.IsInfinity(foodFraction)) return 0f;
            if (foodFraction < 0f) return 1f;
            if (foodFraction > 1f) return 0f;
            return 1f - foodFraction;
        }

        private bool TryVitalityFraction(in NearbyBugSnapshot bug, out float fraction)
        {
            fraction = 0f;
            if (float.IsNaN(bug.Vitality) || float.IsInfinity(bug.Vitality) || !(bug.Vitality > 0f)) return false;
            if (!combat.TryGetStage(bug.Stage, out StageCombatTuning row) || !(row.MaxVitality > 0f)) return false;
            fraction = bug.Vitality / row.MaxVitality;
            if (fraction > 1f) fraction = 1f;
            return true;
        }

        private float SizePower(LifeStageId stage, int instar)
        {
            if (instar < 0) return 0f;
            if (!combat.TryGetStage(stage, out StageCombatTuning row)) return 0f;
            float power = row.SizePower + instar * instarPower;
            if (float.IsNaN(power) || float.IsInfinity(power) || power <= 0f) return 0f;
            return power;
        }

        private static int StageIndex(SpeciesId species, LifeStageId stage)
        {
            SpeciesDefinition definition = SpeciesCatalog.Get(species);
            if (definition == null || definition.LifeStages == null) return -1;
            for (int i = 0; i < definition.LifeStages.Length; i++)
                if (definition.LifeStages[i] == stage) return i;
            return -1;
        }

        private static SpeciesCombatTuning CombatFor(SpeciesId species, PvpCombatConfig combatConfig, out float power)
        {
            if (combatConfig == null)
            {
                power = PvpCombatConfig.DefaultInstarPower;
                return SpeciesCombatTuning.CreateDefault(species);
            }

            if (!combatConfig.TryGetTuning(species, out SpeciesCombatTuning speciesCombat))
                throw new ArgumentException("Combat config has no row for " + species + ".", nameof(combatConfig));
            power = combatConfig.InstarPower;
            return speciesCombat;
        }

        /// <summary>
        /// A bug already inside the strike or flee radius outranks a higher score outside it.
        /// The hit that can land this tick matters more than a slightly better target one body-length out.
        /// </summary>
        private static bool Outranks(in Pick candidate, in Pick incumbent)
        {
            if (!incumbent.Found) return true;
            if (candidate.PreferredTier != incumbent.PreferredTier)
                return candidate.PreferredTier;
            if (candidate.Score > incumbent.Score) return true;
            if (candidate.Score < incumbent.Score) return false;
            return candidate.Id < incumbent.Id;
        }

        private static Pick Stick(in Pick current, in Pick best, float margin)
        {
            if (!best.Found) return default;
            if (!current.Found) return best;
            if (current.PreferredTier != best.PreferredTier) return best;
            if (best.Id != current.Id && best.Score > current.Score + margin) return best;
            return current;
        }

        private static bool IsAlly(in NpcSelfState self, in NearbyBugSnapshot bug)
        {
            // Zero is unaffiliated. Treating it as one family would stop NPC backfill from hunting.
            return self.LineageId != 0 && bug.LineageId == self.LineageId;
        }

        private static bool OccupiedEarlier(in NpcSelfState self, ReadOnlySpan<NearbyBugSnapshot> nearby, int index, int id)
        {
            for (int i = 0; i < index; i++)
            {
                NearbyBugSnapshot prior = nearby[i];
                if (prior.Id != id || prior.Id == self.Id || !prior.IsAlive || IsAlly(self, prior)) continue;
                if (TryGetDistance(prior.Distance, out _)) return true;
            }
            return false;
        }

        private static bool TryGetDistance(float raw, out float distance)
        {
            if (float.IsNaN(raw) || float.IsInfinity(raw))
            {
                distance = 0f;
                return false;
            }

            distance = raw < 0f ? 0f : raw;
            return true;
        }

        private static float Blend(float distance, float inner, float outer, float atOuter, float atInner)
        {
            float span = outer - inner;
            float t = span <= 0.0001f ? 1f : (outer - distance) / span;
            if (t < 0f) t = 0f;
            if (t > 1f) t = 1f;
            return atOuter + (atInner - atOuter) * t;
        }

        private void RollHeading()
        {
            float unit = random.NextUnitFloat();
            if (float.IsNaN(unit) || unit < 0f) unit = 0f;
            else if (unit >= 1f) unit = 0.999999f;
            float angle = unit * (MathF.PI * 2f);
            wanderHeading = new NpcDirection(MathF.Cos(angle), 0f, MathF.Sin(angle));
        }

        private struct Pick
        {
            public bool Found;
            public int Id;
            public float Distance;
            public float Score;
            public bool PreferredTier;
            public bool IsRival;
            public NpcDirection Toward;
        }

        private struct Sense
        {
            public Pick Threat;
            public Pick Prey;
            public bool ThreatEnter;
            public bool ThreatInsideBand;
            public bool PreyInAmbushEnter;
            public bool PreyInAmbushLeash;
            public bool PreyInStalkEnter;
            public bool PreyInStalkLeash;
            public bool PreyInHuntEnter;
            public bool PreyInHuntLeash;
        }
    }
}
