namespace DragonflyHunter.Core
{
    /// <summary>
    /// Stateless integer hash of (seed, index, salt) to [0, 1). The weather needs any moment reachable without replaying
    /// a sequence, and <see cref="System.Random"/> is not stable across runtimes, so every roll is a pure function of its
    /// inputs (SplitMix / murmur3 finalizer style, like <see cref="SeededNpcRandom"/>).
    /// </summary>
    internal static class WeatherHash
    {
        public static float Unit(int seed, int index, int salt)
        {
            unchecked
            {
                uint h = Mix((uint)seed + 0x9E3779B9u);
                h = Mix(h + (uint)index * 0x9E3779B9u);
                h = Mix(h + (uint)salt * 0x85EBCA77u);
                // Top 24 bits: 2^-24 is exact in float, so the result stays inside [0, 1).
                return (h >> 8) * (1f / 16777216f);
            }
        }

        private static uint Mix(uint h)
        {
            unchecked
            {
                h ^= h >> 16;
                h *= 0x85EBCA6Bu;
                h ^= h >> 13;
                h *= 0xC2B2AE35u;
                h ^= h >> 16;
                return h;
            }
        }
    }
}
