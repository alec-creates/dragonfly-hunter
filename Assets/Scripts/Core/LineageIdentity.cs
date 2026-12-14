using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The positive int stored on <see cref="LineageData.LineageId"/>.
    /// Zero is unset, and it is also the unaffiliated id combat uses, so a player lineage is never zero.
    /// <see cref="Ensure"/> fills a missing id and leaves a real one alone: that is an old save, a fresh file,
    /// and every generation of the same lineage, including the Keep-species pick.
    /// <see cref="StartNew"/> always replaces the id. Call it when the lineage object itself is replaced.
    /// </summary>
    public static class LineageIdentity
    {
        public const int MaxDrawAttempts = 8;

        /// <summary>A positive id. Zero is never returned.</summary>
        public static int CreateId()
        {
            byte[] bytes = Guid.NewGuid().ToByteArray();
            int mixed = BitConverter.ToInt32(bytes, 0)
                ^ BitConverter.ToInt32(bytes, 4)
                ^ BitConverter.ToInt32(bytes, 8)
                ^ BitConverter.ToInt32(bytes, 12);
            mixed &= int.MaxValue;
            return mixed == 0 ? 1 : mixed;
        }

        /// <summary>Assigns an id when <paramref name="lineage"/> does not have one. Returns true if it wrote one.</summary>
        public static bool Ensure(LineageData lineage)
        {
            return Ensure(lineage, null);
        }

        /// <summary>Assigns an id when <paramref name="lineage"/> does not have one. Returns true if it wrote one.</summary>
        public static bool Ensure(LineageData lineage, ILineageIdSource source)
        {
            if (lineage == null) throw new ArgumentNullException(nameof(lineage));
            if (lineage.LineageId > 0) return false;
            lineage.LineageId = Draw(source, 0);
            return true;
        }

        /// <summary>Writes a new positive id, different from the one this lineage already has.</summary>
        public static int StartNew(LineageData lineage)
        {
            return StartNew(lineage, null);
        }

        /// <summary>Writes a new positive id, different from the one this lineage already has.</summary>
        public static int StartNew(LineageData lineage, ILineageIdSource source)
        {
            if (lineage == null) throw new ArgumentNullException(nameof(lineage));
            int next = Draw(source, lineage.LineageId);
            lineage.LineageId = next;
            return next;
        }

        private static int Draw(ILineageIdSource source, int avoid)
        {
            for (int attempt = 0; attempt < MaxDrawAttempts; attempt++)
            {
                int id = source == null ? CreateId() : source.NextId();
                if (id > 0 && id != avoid) return id;
            }

            throw new InvalidOperationException("Lineage id source did not produce a new positive id.");
        }
    }
}
