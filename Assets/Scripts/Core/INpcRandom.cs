namespace DragonflyHunter.Core
{
    /// <summary>
    /// Randomness for NPC decisions. Tests inject a scripted fake.
    /// <see cref="SeededNpcRandom"/> is the deterministic source used in play.
    /// </summary>
    public interface INpcRandom
    {
        /// <summary>Uniform value in the half-open range [0, 1).</summary>
        float NextUnitFloat();
    }
}
