using System;
using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Resolves one bite between two bugs where the world is decided (offline, or on the host), with the Core
    /// <see cref="PvpStrikeRules"/> and a roll drawn here, never by a client. Players and NPCs use the same call.
    /// The configs are the marsh's single, read-only tuning: the rule defaults from Core, with each adult's bite and
    /// vitality from its <see cref="SpeciesCombatProfile"/> (the moth bites back at what hunts it, weakly and up close),
    /// and the mantis rows from <see cref="MantisArenaRules"/>: the mantis's tuned adult bite, and the dragonfly and moth
    /// allowed to bite back at the mantis that hunts them. A mantis's grab lands through <see cref="GrabDamage"/>.
    /// </summary>
    public static class MarshStrikes
    {
        private static PvpCombatConfig combat;

        /// <summary>Built on first use each play session, so a profile tuned between sessions takes effect.</summary>
        public static PvpCombatConfig Combat => combat ??= BuildCombat();
        public static readonly LifeScoreConfig Score = LifeScoreConfig.CreateDefault();

        // Domain reload is off in this project, so statics outlive a play session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            combat = null;
            Referee = null;
        }

        private static PvpCombatConfig BuildCombat()
        {
            PvpCombatConfig config = PvpCombatConfig.CreateDefault();
            config = config.WithTuning(WithAdultProfile(config.TuningFor(SpeciesId.Dragonfly), SpeciesCombatProfile.For(SpeciesId.Dragonfly), false));
            config = config.WithTuning(WithAdultProfile(config.TuningFor(SpeciesId.Moth), SpeciesCombatProfile.For(SpeciesId.Moth), true));
            return MantisArenaRules.Apply(config, MantisSettings.Load().Tuning);
        }

        /// <summary>The species' default rows with the adult row's vitality and bite taken from its profile.</summary>
        private static SpeciesCombatTuning WithAdultProfile(SpeciesCombatTuning defaults, SpeciesCombatProfile profile, bool bitesBack)
        {
            LifeStageId[] path = SpeciesCatalog.Get(defaults.Species).LifeStages;
            var stages = new StageCombatTuning[path.Length];
            for (int i = 0; i < path.Length; i++)
            {
                defaults.TryGetStage(path[i], out StageCombatTuning row);
                stages[i] = path[i] != LifeStageId.Adult
                    ? row
                    : new StageCombatTuning(LifeStageId.Adult, profile.AdultVitality, profile.BiteDamage,
                        profile.BiteCooldown, profile.BiteRange, row.SizePower);
            }
            return new SpeciesCombatTuning(defaults.Species, defaults.AllowsCannibalism, stages, defaults.Counterplay, bitesBack);
        }

        /// <summary>
        /// A bite landed (hit or eaten), raised where it was decided with both bugs still in place, before either
        /// hears the outcome: the hook for hit feedback (<see cref="HitFeedback"/>). Arguments: attacker, defender, result.
        /// </summary>
        public static event Action<ICombatBug, ICombatBug, BugStrikeResult> Landed;

        /// <summary>
        /// The match rules that decide who may hurt whom, when a mode has them (the Arena), or null in the marsh. Asked
        /// before any damage, and told when a bite eats its target. Set by whoever owns the match, on the host only.
        /// </summary>
        public static IStrikeReferee Referee { get; set; }

        /// <summary>
        /// A bite from <paramref name="attacker"/> at <paramref name="defender"/>. Both vitals are updated, the
        /// target hears about it if the swing was committed, and the attacker always hears the outcome.
        /// The attacker's parts scale the bite's reach and damage (<see cref="PartStrikeScale"/>);
        /// <paramref name="afterDart"/> says this is its first bite after a dart (Snapping Jaws).
        /// </summary>
        public static BugStrikeResult Strike(ICombatBug attacker, ICombatBug defender, bool afterDart = false)
        {
            if (attacker == null || defender == null || ReferenceEquals(attacker, defender)
                || !attacker.Vitals.Hatched || !defender.Vitals.Hatched
                || attacker.Bug?.Body == null || defender.Bug?.Body == null)
                return default;

            // A bug out of play (dead, choosing a perk, respawning) cannot be bitten, whatever its vitals say.
            if (!defender.Bug.IsHuntable)
            {
                var gone = new BugStrikeResult(StrikeOutcome.DefenderDead, 0f, 0f, 0f, false, false, default);
                attacker.OnBiteResolved(gone, defender);
                return gone;
            }

            if (Referee != null && !Referee.MayStrike(attacker, defender, out StrikeOutcome refused))
            {
                var blocked = new BugStrikeResult(refused, 0f, defender.Vitals.Vitality, 0f, false, false, default);
                attacker.OnBiteResolved(blocked, defender);
                return blocked;
            }

            BugCombatant a = attacker.Vitals.State;
            BugCombatant d = defender.Vitals.State;
            float distance = Vector3.Distance(attacker.Bug.Body.position, defender.Bug.Body.position);
            float roll = UnityEngine.Random.value;
            PartStrikeScale parts = PartStrikeScale.For(BuildOf(attacker), afterDart);
            BugStrikeResult result = PvpStrikeRules.Resolve(a, d, distance, roll, Combat, parts);

            attacker.Vitals.Set(a.ApplyAttacker(result));
            defender.Vitals.Set(d.ApplyDefender(result));

            // Before the outcome goes out: an eaten NPC removes itself when it hears it.
            if (result.Landed) Landed?.Invoke(attacker, defender, result);

            // The attacker hears first, so a kill is on its record before a victim on the same machine dies.
            attacker.OnBiteResolved(result, defender);
            if (result.Committed) defender.OnStruck(result, attacker);
            if (result.Eaten) Referee?.Eaten(attacker, defender);
            return result;
        }

        /// <summary>
        /// A mantis grab's damage (its latch or one hold step, from <see cref="MantisGrab"/>) on <paramref name="defender"/>,
        /// as <see cref="MantisGrabStrikes.Damage"/> decides it. The defender's vitals always take it. With
        /// <paramref name="announce"/> (the latch), or when it kills, both bugs hear it like a landed bite, the hit feedback
        /// fires, and the referee hears a kill, so a grab kill pays and ends a life the same way a bite does. Hold steps
        /// that do not kill stay quiet: the victim's synced vitality shows them. The attacker's bite cooldown is untouched.
        /// The caller has already asked the referee whether the grab may start.
        /// </summary>
        public static BugStrikeResult GrabDamage(ICombatBug attacker, ICombatBug defender, float damage, bool announce)
        {
            if (attacker == null || defender == null || ReferenceEquals(attacker, defender) || !defender.Vitals.Hatched)
                return default;
            BugStrikeResult result = MantisGrabStrikes.Damage(defender.Vitals.State, damage, Combat);
            if (!result.UpdatesVitality) return result;
            defender.Vitals.Set(defender.Vitals.State.ApplyDefender(result));
            if (!announce && !result.Eaten) return result;

            Landed?.Invoke(attacker, defender, result);
            attacker.OnBiteResolved(result, defender);
            defender.OnStruck(result, attacker);
            if (result.Eaten) Referee?.Eaten(attacker, defender);
            return result;
        }

        /// <summary>Vitality one Razor Wings pass takes from a bug it dashes through, on the part's own species.</summary>
        public const float DashCutDamage = 10f;

        /// <summary>How close, in metres, a dashing bug must pass for its wings to cut.</summary>
        public const float DashCutReach = 1.6f;

        /// <summary>
        /// Razor Wings: <paramref name="attacker"/> dashed through <paramref name="defender"/>. A cut wounds but never kills
        /// (eating stays the bite's job) and skips a bug out of play, still under spawn protection, or of the attacker's own
        /// lineage. <paramref name="strength"/> is the part's <see cref="PartBuild.AbilityStrength"/> (less on a foreign body).
        /// Raises <see cref="Landed"/>, so it gets the dash hit feedback, and tells both bugs like a landed bite.
        /// </summary>
        public static BugStrikeResult DashCut(ICombatBug attacker, ICombatBug defender, float strength)
        {
            if (strength <= 0f || attacker == null || defender == null || ReferenceEquals(attacker, defender)
                || !attacker.Vitals.Hatched || !defender.Vitals.Hatched
                || attacker.Bug?.Body == null || defender.Bug?.Body == null || !defender.Bug.IsHuntable)
                return default;

            if (Referee != null && !Referee.MayStrike(attacker, defender, out _)) return default;

            BugCombatant a = attacker.Vitals.State;
            BugCombatant d = defender.Vitals.State;
            if (!d.IsAlive || d.Vitality <= 1f || d.SpawnProtectionRemaining > 0f) return default;
            if (a.LineageId > 0 && a.LineageId == d.LineageId) return default;
            if (Vector3.Distance(attacker.Bug.Body.position, defender.Bug.Body.position) > DashCutReach + 0.5f) return default;

            float vitality = Mathf.Max(1f, d.Vitality - DashCutDamage * strength);
            var result = new BugStrikeResult(StrikeOutcome.Hit, d.Vitality - vitality, vitality, 0f, true, true, default);
            defender.Vitals.Set(d.ApplyDefender(result));
            Landed?.Invoke(attacker, defender, result);
            attacker.OnBiteResolved(result, defender);
            defender.OnStruck(result, attacker);
            return result;
        }

        /// <summary>The parts <paramref name="bug"/> wears, or null for a bug without a build.</summary>
        public static PartBuild BuildOf(ICombatBug bug)
        {
            if (bug is IPartBuildCarrier carrier) return carrier.Build;
            return bug is Component component && component != null
                ? component.GetComponent<IPartBuildCarrier>()?.Build
                : null;
        }

        /// <summary>
        /// How far, in metres, <paramref name="bug"/> looks for something to bite: <paramref name="baseReach"/> stretched by
        /// its parts' strike reach, so a longer foreleg can pick a target the host will also accept.
        /// </summary>
        public static float BiteReachFor(ICombatBug bug, float baseReach) =>
            baseReach * PartStrikeScale.For(BuildOf(bug), false).Reach;

        /// <summary>True if an adult of this species has a bite at all.</summary>
        public static bool AdultBites(SpeciesId species) =>
            Combat.TryGetTuning(species, out SpeciesCombatTuning tuning)
            && tuning.TryGetStage(LifeStageId.Adult, out StageCombatTuning stage)
            && stage.AttackDamage > 0f;

        /// <summary>A short line for the HUD about a bite this player made.</summary>
        public static string DescribeOwnBite(in BugStrikeResult result, SpeciesId target, SpeciesId biter = SpeciesId.Dragonfly)
        {
            string name = Name(target);
            switch (result.Outcome)
            {
                case StrikeOutcome.Hit: return $"You bit the {name}  -{Mathf.RoundToInt(result.Damage)}";
                case StrikeOutcome.Eaten when biter != target && !FoodChain.CanPreyOn(biter, target):
                    return $"You brought down the {name}!  +{result.Reward.EcoPoints} Eco-Points";
                case StrikeOutcome.Eaten: return $"You ate the {name}!  +{result.Reward.EcoPoints} Eco-Points";
                case StrikeOutcome.Evaded: return $"The {name} dodged";
                case StrikeOutcome.Escaped: return $"The {name} slipped away";
                case StrikeOutcome.Absorbed: return $"The {name}'s shield took the bite";
                case StrikeOutcome.DefenderProtected: return $"The {name} just hatched: protected";
                case StrikeOutcome.AttackerProtected: return "You just emerged: you can't bite yet";
                case StrikeOutcome.LineageImmune: return "That is your own family";
                case StrikeOutcome.IllegalMatchup: return $"You can't hurt a {name}";
                case StrikeOutcome.OutOfRange: return "Too far to bite";
                case StrikeOutcome.OnCooldown: return "Jaws not ready";
                case StrikeOutcome.AmbushRequired: return "Charge your ambush first";
                case StrikeOutcome.DefenderDead: return $"The {name} is already gone";
                default: return "";
            }
        }

        /// <summary>A short line for the HUD about a bite this player took.</summary>
        public static string DescribeBiteTaken(StrikeOutcome outcome, float damage, SpeciesId attacker)
        {
            string name = Name(attacker);
            switch (outcome)
            {
                case StrikeOutcome.Hit: return $"A {name} bit you  -{Mathf.RoundToInt(damage)}";
                case StrikeOutcome.Eaten: return $"Eaten by a {name}";
                case StrikeOutcome.Evaded: return $"You dodged a {name}";
                case StrikeOutcome.Escaped: return $"You slipped a {name}'s bite";
                case StrikeOutcome.Absorbed: return $"Your shield took a {name}'s bite";
                default: return "";
            }
        }

        public static string Name(SpeciesId species)
        {
            SpeciesDefinition definition = SpeciesCatalog.Get(species);
            return definition != null ? definition.Name.ToLowerInvariant() : species.ToString().ToLowerInvariant();
        }

        /// <summary>A stable, non-negative combat id for a bug body this session (the same id NPC senses use).</summary>
        public static int IdOf(Transform body) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(body) & 0x7fffffff;
    }
}
