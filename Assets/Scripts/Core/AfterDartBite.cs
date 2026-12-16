namespace DragonflyHunter.Core
{
    /// <summary>
    /// Knows whether the next bite is "the first bite after a dart" (<see cref="PartCondition.AfterDart"/>, Snapping Jaws):
    /// a bite made during a dart or within <see cref="PartsEvolutionRules.AfterDartWindowSeconds"/> of its end, once
    /// per dart. Tick it every frame with whether the bug is darting; ask <see cref="Consume"/> when it bites.
    /// </summary>
    public sealed class AfterDartBite
    {
        private bool armed;
        private float sinceDart;

        /// <summary>True while a bite now would count as the first after a dart.</summary>
        public bool Ready => armed && sinceDart <= PartsEvolutionRules.AfterDartWindowSeconds;

        public void Tick(float deltaTime, bool darting)
        {
            if (darting)
            {
                armed = true;
                sinceDart = 0f;
                return;
            }
            if (deltaTime > 0f) sinceDart += deltaTime;
            if (sinceDart > PartsEvolutionRules.AfterDartWindowSeconds) armed = false;
        }

        /// <summary>A bite goes out: true if it is the first after a dart. Either way the dart's bonus is spent.</summary>
        public bool Consume()
        {
            bool ready = Ready;
            armed = false;
            return ready;
        }

        public void Reset()
        {
            armed = false;
            sinceDart = 0f;
        }
    }
}
