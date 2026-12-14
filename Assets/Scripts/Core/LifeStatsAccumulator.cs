using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Per-life counters the death screen and <see cref="LifeScoreRules"/> read.
    /// One instance per bug, constructed with <c>new</c>, dropped when the life ends.
    /// Not thread-safe: the server updates it on the simulation thread.
    /// <see cref="Begin"/> wipes the previous life. The first <see cref="TryFinish"/> wins, same as a run that ignores a second death.
    /// Call <see cref="ObserveOutgoing"/> and <see cref="ObserveIncoming"/> before <see cref="TryFinish"/>
    /// so the killing bite is on the record. Later calls do not move a finished life.
    /// Instar is the instar of the furthest stage, not the best instar of an earlier one:
    /// a nymph that molts to a fresh adult does not keep the nymph's instar on the score.
    /// </summary>
    public sealed class LifeStatsAccumulator
    {
        private bool begun;
        private bool complete;
        private int bugId;
        private int lineageId;
        private SpeciesId species;
        private bool wasPlayer;
        private float secondsAlive;
        private bool hasStage;
        private LifeStageId highestStage;
        private int highestInstar;
        private int npcPreyEaten;
        private int playerPreyEaten;
        private int pvpKills;
        private float damageDealt;
        private float damageTaken;
        private int eggsLaid;
        private int npcKillEcoPoints;
        private int playerKillEcoPoints;
        private int pvpKillEcoPoints;
        private int assistEcoPoints;
        private DeathCause cause;
        private bool hasKiller;
        private SpeciesId killerSpecies;
        private bool killerWasPlayer;
        private int killerLineageId;

        public bool IsActive => begun && !complete;
        public bool IsComplete => complete;

        public void Begin(int bugId, int lineageId, SpeciesId species, LifeStageId stage, int instar, bool wasPlayer)
        {
            begun = true;
            complete = false;
            this.bugId = bugId;
            this.lineageId = lineageId;
            this.species = species;
            this.wasPlayer = wasPlayer;
            secondsAlive = 0f;
            hasStage = false;
            highestStage = default;
            highestInstar = 0;
            npcPreyEaten = 0;
            playerPreyEaten = 0;
            pvpKills = 0;
            damageDealt = 0f;
            damageTaken = 0f;
            eggsLaid = 0;
            npcKillEcoPoints = 0;
            playerKillEcoPoints = 0;
            pvpKillEcoPoints = 0;
            assistEcoPoints = 0;
            cause = DeathCause.None;
            hasKiller = false;
            killerSpecies = default;
            killerWasPlayer = false;
            killerLineageId = 0;
            NoteGrowth(stage, instar);
        }

        public void Tick(float deltaTime)
        {
            if (!IsActive) return;
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime <= 0f) return;
            float next = secondsAlive + deltaTime;
            if (float.IsNaN(next) || float.IsInfinity(next)) return;
            secondsAlive = next;
        }

        public void NoteGrowth(LifeStageId stage, int instar)
        {
            if (!IsActive || instar < 0) return;
            int next = StageIndex(stage);
            if (next < 0) return;
            int current = hasStage ? StageIndex(highestStage) : -1;
            if (!hasStage || next > current)
            {
                highestStage = stage;
                highestInstar = instar;
                hasStage = true;
            }
            else if (next == current && instar > highestInstar)
            {
                highestInstar = instar;
            }
        }

        /// <summary>
        /// Killer's book. Same-species player victims count as <see cref="LifeRecord.PvpKills"/> only,
        /// so the score does not pay a player hunt and a rivalry on the same bite.
        /// An NPC of your own species stays in the NPC tally.
        /// </summary>
        public void ObserveOutgoing(in BugStrikeResult result, in BugCombatant victim)
        {
            if (!IsActive || victim.Id == bugId) return;
            AddDamage(ref damageDealt, result.Damage);
            if (!result.Eaten) return;

            int eco = result.Reward.Granted && result.Reward.EcoPoints > 0 ? result.Reward.EcoPoints : 0;
            if (!victim.IsPlayer)
            {
                npcPreyEaten = Increment(npcPreyEaten);
                npcKillEcoPoints = AddInt(npcKillEcoPoints, eco);
            }
            else if (victim.Species == species)
            {
                pvpKills = Increment(pvpKills);
                pvpKillEcoPoints = AddInt(pvpKillEcoPoints, eco);
            }
            else
            {
                playerPreyEaten = Increment(playerPreyEaten);
                playerKillEcoPoints = AddInt(playerKillEcoPoints, eco);
            }
        }

        public void ObserveIncoming(in BugStrikeResult result)
        {
            if (!IsActive) return;
            AddDamage(ref damageTaken, result.Damage);
        }

        public void AddEggs(int count)
        {
            if (!IsActive || count <= 0) return;
            eggsLaid = AddInt(eggsLaid, count);
        }

        public void AddAssistEcoPoints(int points)
        {
            if (!IsActive || points <= 0) return;
            assistEcoPoints = AddInt(assistEcoPoints, points);
        }

        /// <summary>
        /// Closes the life. A second call returns false and leaves the first cause in place.
        /// A killer species the catalog does not know is stored as no killer, so a bad id cannot display as Dragonfly.
        /// </summary>
        public bool TryFinish(
            DeathCause cause,
            bool hasKiller,
            SpeciesId killerSpecies,
            bool killerWasPlayer,
            int killerLineageId,
            out LifeRecord record)
        {
            if (!begun)
            {
                record = null;
                return false;
            }

            bool closedNow = !complete;
            if (closedNow)
            {
                complete = true;
                this.cause = cause;
                bool knownKiller = hasKiller
                    && killerLineageId >= 0
                    && SpeciesCatalog.Get(killerSpecies) != null;
                this.hasKiller = knownKiller;
                if (knownKiller)
                {
                    this.killerSpecies = killerSpecies;
                    this.killerWasPlayer = killerWasPlayer;
                    this.killerLineageId = killerLineageId;
                }
            }

            record = ToRecord();
            return closedNow;
        }

        public LifeRecord ToRecord()
        {
            LifeRecord record = new LifeRecord();
            record.BugId = bugId;
            record.LineageId = lineageId;
            record.Species = species;
            record.WasPlayer = wasPlayer;
            record.SecondsAlive = secondsAlive;
            record.HasStage = hasStage;
            record.HighestStage = highestStage;
            record.HighestInstar = highestInstar;
            record.NpcPreyEaten = npcPreyEaten;
            record.PlayerPreyEaten = playerPreyEaten;
            record.PvpKills = pvpKills;
            record.DamageDealt = damageDealt;
            record.DamageTaken = damageTaken;
            record.EggsLaid = eggsLaid;
            record.NpcKillEcoPoints = npcKillEcoPoints;
            record.PlayerKillEcoPoints = playerKillEcoPoints;
            record.PvpKillEcoPoints = pvpKillEcoPoints;
            record.AssistEcoPoints = assistEcoPoints;
            record.IsComplete = complete;
            record.Cause = cause;
            record.HasKiller = hasKiller;
            record.KillerSpecies = killerSpecies;
            record.KillerWasPlayer = killerWasPlayer;
            record.KillerLineageId = killerLineageId;
            return record;
        }

        private int StageIndex(LifeStageId stage)
        {
            SpeciesDefinition definition = SpeciesCatalog.Get(species);
            if (definition == null || definition.LifeStages == null) return -1;
            for (int i = 0; i < definition.LifeStages.Length; i++)
            {
                if (definition.LifeStages[i] == stage) return i;
            }
            return -1;
        }

        private static void AddDamage(ref float total, float damage)
        {
            if (float.IsNaN(damage) || float.IsInfinity(damage) || damage <= 0f) return;
            float next = total + damage;
            if (float.IsNaN(next) || float.IsInfinity(next) || next < 0f) return;
            total = next;
        }

        private static int Increment(int value)
        {
            return value == int.MaxValue ? value : value + 1;
        }

        private static int AddInt(int total, int add)
        {
            if (add <= 0) return total;
            long next = (long)total + add;
            if (next > int.MaxValue) return int.MaxValue;
            return (int)next;
        }
    }
}
