namespace DragonflyHunter.Core
{
    /// <summary>
    /// Deterministic RNG for one NPC. The sequence is part of the contract: the same seed
    /// yields the same headings on every runtime. <see cref="System.Random"/> is not used,
    /// because its algorithm is not stable across framework versions.
    /// </summary>
    public sealed class SeededNpcRandom : INpcRandom
    {
        private uint state;

        public SeededNpcRandom(int seed)
        {
            // SplitMix32 so nearby seeds, and seed 0, do not collapse to a stuck xorshift state.
            uint mixed = (uint)seed + 0x9E3779B9u;
            mixed = (mixed ^ (mixed >> 16)) * 0x85EBCA6Bu;
            mixed = (mixed ^ (mixed >> 13)) * 0xC2B2AE35u;
            mixed ^= mixed >> 16;
            if (mixed == 0u) mixed = 0x6D2B79F5u;
            state = mixed;
        }

        public float NextUnitFloat()
        {
            uint x = state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            state = x;
            // Top 24 bits. 2^-24 is exact in float, so this stays inside [0, 1).
            return (x >> 8) * (1f / 16777216f);
        }
    }
}
