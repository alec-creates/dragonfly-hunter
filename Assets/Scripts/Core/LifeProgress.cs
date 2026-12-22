namespace DragonflyHunter.Core
{
    /// <summary>
    /// What the local player has made of the life in progress: how grown it is and its hunting highlights. Owned by
    /// <see cref="GameSession"/> rather than by the body, because an online adult is spawned and removed under the player
    /// and the recap is written after it has gone. Only an adult earns anything.
    /// </summary>
    public sealed class LifeProgress
    {
        public GrowthLifecycle Growth { get; } = new GrowthLifecycle();
        public LifeRecapTracker Highlights { get; } = new LifeRecapTracker();

        /// <summary>A new life hatched: nothing carries over.</summary>
        public void Reset()
        {
            Growth.Reset();
            Highlights.Reset();
        }

        public void BecomeAdult() => Growth.BecomeAdult();

        /// <summary>Time in play as an adult. Do not call while paused.</summary>
        public void Tick(float deltaTime)
        {
            Growth.Survive(deltaTime);
            Highlights.Tick(deltaTime);
        }

        public void RecordCatch(bool intercepted)
        {
            if (!Growth.IsAdult) return;
            Growth.RecordCatch(intercepted);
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
        }
    }
}
