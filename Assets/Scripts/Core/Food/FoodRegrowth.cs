using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The regrowth timers and area caps for marsh food, kept where the world is decided (offline, or on the host).
    /// Each food item is added once with where it stands. Eating it starts a random delay from its kind's
    /// <see cref="FoodRegrowthTuning"/>; when the delay is up it grows back within the kind's jitter of its anchor, unless
    /// that area already holds the cap of its kind, in which case it waits and tries again (after a few tries a roaming
    /// item, such as a fly, falls back to where it first appeared). Fixed food (flowers, leaves) keeps its first spot as
    /// its anchor, so it never drifts; a fly is re-anchored where it was caught. Plain C#: no allocation per tick.
    /// </summary>
    public sealed class FoodRegrowth
    {
        /// <summary>Capped retries before a re-anchored item falls back to its first spot.</summary>
        public const int DeferralsBeforeOrigin = 3;

        private struct Item
        {
            public FoodKind Kind;
            public Vector3 Origin;
            public Vector3 Anchor;
            public Vector3 Position;
            public bool Alive;
            public float RegrowAt;
            public int Deferrals;
        }

        private readonly List<Item> items = new List<Item>();
        private readonly FoodRegrowthTuning nectar;
        private readonly FoodRegrowthTuning leaf;
        private readonly FoodRegrowthTuning fly;
        private readonly INpcRandom random;
        private float nectarRate = 1f;
        private float lastTick = float.NaN;

        public FoodRegrowth(FoodRegrowthTuning nectar, FoodRegrowthTuning leaf, FoodRegrowthTuning fly, INpcRandom random)
        {
            this.nectar = nectar;
            this.leaf = leaf;
            this.fly = fly;
            this.random = random ?? new SeededNpcRandom(1);
        }

        public static FoodRegrowth From(FoodRegrowthSettings settings, INpcRandom random) =>
            new FoodRegrowth(settings.TuningFor(FoodKind.Nectar), settings.TuningFor(FoodKind.Leaf),
                settings.TuningFor(FoodKind.Fly), random);

        public int Count => items.Count;

        /// <summary>
        /// How many times faster eaten nectar counts down from the next <see cref="Tick"/> on, such as while it rains
        /// (<see cref="WeatherEffects.NectarRefillMultiplier"/>). At least 1: weather only ever hurries regrowth.
        /// </summary>
        public float NectarRegrowRate
        {
            get => nectarRate;
            set => nectarRate = value > 1f ? value : 1f;
        }

        public FoodRegrowthTuning TuningFor(FoodKind kind) =>
            kind == FoodKind.Leaf ? leaf : kind == FoodKind.Fly ? fly : nectar;

        /// <summary>Adds an item standing (alive) at <paramref name="position"/>. Returns its id.</summary>
        public int Add(FoodKind kind, Vector3 position)
        {
            items.Add(new Item { Kind = kind, Origin = position, Anchor = position, Position = position, Alive = true });
            return items.Count - 1;
        }

        public bool IsValid(int id) => id >= 0 && id < items.Count;
        public bool IsAlive(int id) => IsValid(id) && items[id].Alive;
        public FoodKind KindOf(int id) => items[id].Kind;
        public Vector3 PositionOf(int id) => items[id].Position;
        public Vector3 AnchorOf(int id) => items[id].Anchor;

        /// <summary>Seconds until an eaten item next tries to grow back (0 when alive or due).</summary>
        public float SecondsUntilRegrow(int id, float now)
        {
            if (!IsValid(id) || items[id].Alive) return 0f;
            float left = items[id].RegrowAt - now;
            return left > 0f ? left : 0f;
        }

        /// <summary>Where a living item is now: a fly that flew off counts in the area it is in, not where it appeared.</summary>
        public void SetPosition(int id, Vector3 position)
        {
            if (!IsAlive(id)) return;
            Item item = items[id];
            item.Position = position;
            items[id] = item;
        }

        /// <summary>Eats a fixed item: it will grow back near its anchor. False if it was already eaten.</summary>
        public bool Eat(int id, float now) => IsValid(id) && EatAt(id, now, items[id].Anchor);

        /// <summary>Eats a roaming item where it was caught: it will grow back near there. False if it was already eaten.</summary>
        public bool Eat(int id, float now, Vector3 near) => IsValid(id) && EatAt(id, now, near);

        private bool EatAt(int id, float now, Vector3 anchor)
        {
            Item item = items[id];
            if (!item.Alive) return false;
            item.Alive = false;
            item.Anchor = anchor;
            item.Deferrals = 0;
            item.RegrowAt = now + TuningFor(item.Kind).DelayFor(random.NextUnitFloat());
            items[id] = item;
            return true;
        }

        /// <summary>
        /// Grows back every item whose delay is up and whose area has room. Their ids go into <paramref name="regrown"/>
        /// (cleared first); <see cref="PositionOf"/> then says where each one stands. Returns how many grew back.
        /// </summary>
        public int Tick(float now, List<int> regrown)
        {
            regrown?.Clear();
            // Faster nectar pulls its due time in by the extra seconds that passed since the last tick.
            float elapsed = float.IsNaN(lastTick) || now < lastTick ? 0f : now - lastTick;
            float nectarHurry = (nectarRate - 1f) * elapsed;
            lastTick = now;
            int count = 0;
            for (int id = 0; id < items.Count; id++)
            {
                Item item = items[id];
                if (item.Alive) continue;
                if (nectarHurry > 0f && item.Kind == FoodKind.Nectar)
                {
                    item.RegrowAt -= nectarHurry;
                    items[id] = item;
                }
                if (now < item.RegrowAt) continue;

                FoodRegrowthTuning tuning = TuningFor(item.Kind);
                Vector3 spot = Jittered(item.Anchor, tuning.Jitter);
                if (LiveInArea(item.Kind, spot) >= tuning.AreaCap)
                {
                    item.Deferrals++;
                    if (item.Deferrals >= DeferralsBeforeOrigin) item.Anchor = item.Origin;
                    item.RegrowAt = now + tuning.CapRetrySeconds;
                    items[id] = item;
                    continue;
                }

                item.Alive = true;
                item.Position = spot;
                item.Deferrals = 0;
                items[id] = item;
                regrown?.Add(id);
                count++;
            }
            return count;
        }

        /// <summary>How many living items of <paramref name="kind"/> stand in the area that holds <paramref name="point"/>.</summary>
        public int LiveInArea(FoodKind kind, Vector3 point)
        {
            float size = TuningFor(kind).AreaSize;
            long cell = CellOf(point, size);
            int live = 0;
            for (int i = 0; i < items.Count; i++)
            {
                Item other = items[i];
                if (other.Alive && other.Kind == kind && CellOf(other.Position, size) == cell) live++;
            }
            return live;
        }

        /// <summary>The square area, <paramref name="size"/> metres a side on the ground plane, that holds a point.</summary>
        public static long CellOf(Vector3 point, float size)
        {
            long x = (long)Mathf.FloorToInt(point.x / size);
            long z = (long)Mathf.FloorToInt(point.z / size);
            return (x << 32) ^ (z & 0xffffffffL);
        }

        private Vector3 Jittered(Vector3 anchor, float radius)
        {
            if (radius <= 0f) return anchor;
            // Uniform over the disc: square root of the roll for the distance.
            float angle = random.NextUnitFloat() * Mathf.PI * 2f;
            float distance = Mathf.Sqrt(random.NextUnitFloat()) * radius;
            return new Vector3(anchor.x + Mathf.Cos(angle) * distance, anchor.y, anchor.z + Mathf.Sin(angle) * distance);
        }
    }
}
