using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Optional credit for bugs who damaged a victim and did not land the kill.
    /// The killer's rows count toward the share and never receive an assist.
    /// A shared non-zero lineage with the victim is skipped, matching strike immunity.
    /// Lineage 0 still counts: backfill NPCs are not one family.
    /// No heap traffic. Pass a buffer at least as long as the contribution list.
    /// A qualifying assist pays at least 1 Eco-Point when the kill itself paid and assists are on.
    /// Set <see cref="PvpCombatConfig.AssistFraction"/> to 0 to turn the whole pass off.
    /// </summary>
    public static class AssistRules
    {
        public static int Resolve(
            int killerId,
            int victimLineageId,
            int killEcoPoints,
            ReadOnlySpan<DamageContribution> recent,
            PvpCombatConfig config,
            Span<AssistReward> into)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (killEcoPoints <= 0 || config.AssistFraction <= 0f || recent.Length == 0)
                return 0;

            float window = config.AssistWindowSeconds;
            float total = 0f;
            for (int i = 0; i < recent.Length; i++)
            {
                if (!IsFirstCountingRow(recent, i, victimLineageId, window)) continue;
                total += DamageForId(recent, recent[i].AttackerId, victimLineageId, window);
            }

            if (!(total > 0f)) return 0;

            int payable = 0;
            for (int i = 0; i < recent.Length; i++)
            {
                if (recent[i].AttackerId == killerId) continue;
                if (!TryShare(recent, i, killerId, victimLineageId, window, total, config, out _)) continue;
                payable++;
            }

            if (payable > into.Length)
                throw new ArgumentException(
                    "Assist buffer is shorter than the number of assists.",
                    nameof(into));

            int written = 0;
            for (int i = 0; i < recent.Length; i++)
            {
                if (recent[i].AttackerId == killerId) continue;
                if (!TryShare(recent, i, killerId, victimLineageId, window, total, config, out float share))
                    continue;

                int points = PointsFor(killEcoPoints, config.AssistFraction, share);
                DamageContribution row = recent[i];
                into[written] = new AssistReward(row.AttackerId, row.Species, row.WasPlayer, points, share);
                written++;
            }

            return written;
        }

        private static bool TryShare(
            ReadOnlySpan<DamageContribution> recent,
            int index,
            int killerId,
            int victimLineageId,
            float window,
            float total,
            PvpCombatConfig config,
            out float share)
        {
            share = 0f;
            if (recent[index].AttackerId == killerId) return false;
            if (!IsFirstCountingRow(recent, index, victimLineageId, window)) return false;
            float damage = DamageForId(recent, recent[index].AttackerId, victimLineageId, window);
            if (!(damage > 0f) || !(total > 0f)) return false;
            share = damage / total;
            // Float dust on a 15% chip should not miss a 15% bar.
            if (share + 0.0001f < config.AssistMinShare) return false;
            return true;
        }

        private static int PointsFor(int killEcoPoints, float fraction, float share)
        {
            double raw = (double)killEcoPoints * fraction * share;
            if (double.IsNaN(raw) || double.IsInfinity(raw) || raw <= 0d) return 1;
            if (raw >= int.MaxValue) return int.MaxValue;
            int points = (int)Math.Round(raw, MidpointRounding.AwayFromZero);
            return points < 1 ? 1 : points;
        }

        private static bool IsFirstCountingRow(
            ReadOnlySpan<DamageContribution> recent,
            int index,
            int victimLineageId,
            float window)
        {
            if (!RowCounts(recent[index], victimLineageId, window)) return false;
            int id = recent[index].AttackerId;
            for (int i = 0; i < index; i++)
            {
                if (recent[i].AttackerId == id && RowCounts(recent[i], victimLineageId, window))
                    return false;
            }
            return true;
        }

        private static float DamageForId(
            ReadOnlySpan<DamageContribution> recent,
            int attackerId,
            int victimLineageId,
            float window)
        {
            float sum = 0f;
            for (int i = 0; i < recent.Length; i++)
            {
                if (recent[i].AttackerId != attackerId) continue;
                if (!RowCounts(recent[i], victimLineageId, window)) continue;
                sum += recent[i].Damage;
            }
            return sum;
        }

        private static bool RowCounts(in DamageContribution row, int victimLineageId, float window)
        {
            if (row.AttackerId < 0 || row.LineageId < 0) return false;
            if (float.IsNaN(row.Damage) || float.IsInfinity(row.Damage) || row.Damage <= 0f) return false;
            if (float.IsNaN(row.SecondsAgo) || float.IsInfinity(row.SecondsAgo) || row.SecondsAgo < 0f) return false;
            if (row.SecondsAgo > window) return false;
            if (victimLineageId != 0 && row.LineageId == victimLineageId) return false;
            return true;
        }
    }
}
