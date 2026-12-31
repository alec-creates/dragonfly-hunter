namespace DragonflyHunter.Core
{
    /// <summary>
    /// What the local player has made of the life in progress: how grown it is, its hunting highlights and its hold on the
    /// apex territory. Owned by
    /// <see cref="GameSession"/> rather than by the body, because an online adult is spawned and removed under the player
    /// and the recap is written after it has gone. Only an adult earns anything.
    /// </summary>
    public sealed class LifeProgress
    {
        public GrowthLifecycle Growth { get; } = new GrowthLifecycle();
        public LifeRecapTracker Highlights { get; } = new LifeRecapTracker();
        public ApexTerritory Territory { get; } = new ApexTerritory();

        /// <summary>True once this life has counted toward the bloodline: one life counts once, however it earned it.</summary>
        public bool BloodlineEarned { get; private set; }

        /// <summary>A new life hatched: nothing carries over.</summary>
        public void Reset()
        {
            Growth.Reset();
            Highlights.Reset();
            Territory.Reset();
            BloodlineEarned = false;
        }

        public void MarkBloodlineEarned() => BloodlineEarned = true;

        public void BecomeAdult() => Growth.BecomeAdult();

        /// <summary>Time in play as an adult. Do not call while paused.</summary>
        public void Tick(float deltaTime)
        {
            Growth.Survive(deltaTime);
            Highlights.Tick(deltaTime);
        }

        public void RecordCatch(bool intercepted, bool rare = false)
        {
            if (!Growth.IsAdult) return;
            Growth.RecordCatch(intercepted, rare);
            Highlights.RecordCatch(intercepted);
        }

        public void RecordKill()
        {
            if (!Growth.IsAdult) return;
            Growth.RecordKill();
            Highlights.RecordKill();
        }

        /// <summary>Copies this life into its recap. Stages only go up, so the current one is the peak.</summary>
        public void WriteTo(LifeRecap recap, SpeciesId species)
        {
            SpeciesDefinition definition = SpeciesCatalog.Get(species);
            recap.Species = definition != null ? definition.Name : species.ToString();
            recap.PeakStage = GrowthLifecycle.NameOf(Growth.Stage);
            recap.InterceptKills = Highlights.InterceptKills;
            recap.LongestStreak = Highlights.LongestStreak;
            recap.TerritoryHeld = Territory.IsDefended;
            recap.BloodlineEarned = BloodlineEarned;
        }
    }
}
