using System.Collections.Generic;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// The NPC bugs this machine's player has bitten recently, for the small health bars over them
    /// (<c>NpcHealthBars</c> in UI). Local only: each player sees bars over the bugs they hit, not other players'
    /// hits. Fed when the local player's bite lands, offline straight from <see cref="LocalPlayerBug"/> and online
    /// from the host's result (<see cref="PlayerCombat"/>). Where the world is decided the bar reads the NPC's live
    /// vitality; on a client it shows the vitality from the last hit.
    /// </summary>
    public static class NpcHitMarks
    {
        public sealed class Mark
        {
            public NpcBug Npc;
            public ulong NetworkId;
            public Vector3 LastPosition;
            public float Vitality;
            public float MaxVitality;
            public float LastHitTime;
            public bool Eaten;
            public float Chip = 1f;

            public float SinceHit => Time.time - LastHitTime;

            /// <summary>The NPC's vitality now, as far as this machine knows.</summary>
            public float CurrentVitality
            {
                get
                {
                    if (Eaten) return 0f;
                    if (Npc != null && NetSession.HasWorldAuthority && Npc.Vitals.Hatched) return Npc.Vitals.Vitality;
                    return Vitality;
                }
            }

            public float Fill => HitBarRules.Fill(CurrentVitality, MaxVitality);
        }

        private static readonly List<Mark> marks = new List<Mark>();

        public static IReadOnlyList<Mark> All => marks;

        /// <summary>The local player's bite landed on <paramref name="target"/>. Ignored unless it is an NPC.</summary>
        public static void Report(ICombatBug target, float vitality, float maxVitality, bool eaten)
        {
            if (!(target is NpcBug npc) || npc == null) return;
            ulong id = npc.IsSpawned ? npc.NetworkObjectId : 0;
            Mark mark = Find(npc, id) ?? Add(npc, id);
            Hit(mark, npc.transform.position, vitality, maxVitality, eaten);
        }

        /// <summary>
        /// Online: the host says the local player's bite landed on the NPC with this network id. If the NPC was eaten
        /// it may already be gone here, so an existing bar is matched by id and drained.
        /// </summary>
        public static void ReportNetwork(ulong networkId, NpcBug npc, float vitality, float maxVitality, bool eaten)
        {
            if (networkId == 0) return;
            Mark mark = Find(npc, networkId);
            if (mark == null)
            {
                if (npc == null) return;
                mark = Add(npc, networkId);
            }
            Hit(mark, npc != null ? npc.transform.position : mark.LastPosition, vitality, maxVitality, eaten);
        }

        /// <summary>Follows the NPCs and forgets bars that have faded out. Call once a frame.</summary>
        public static void Tick(float deltaTime)
        {
            for (int i = marks.Count - 1; i >= 0; i--)
            {
                Mark mark = marks[i];
                bool gone = mark.Npc == null || !mark.Npc.isActiveAndEnabled;
                if (gone && !mark.Eaten)
                {
                    // Removed without a bite of ours (culled, or eaten by someone else): fade it out quickly.
                    mark.Eaten = true;
                    mark.LastHitTime = Mathf.Min(mark.LastHitTime, Time.time - HitBarRules.EatenHoldSeconds);
                }
                if (!gone)
                {
                    mark.LastPosition = mark.Npc.transform.position;
                    if (!mark.Npc.IsHuntable) mark.Eaten = true;
                }
                mark.Chip = HitBarRules.Chip(mark.Chip, mark.Fill, mark.SinceHit, deltaTime);
                if (HitBarRules.Expired(mark.SinceHit, mark.Eaten)) marks.RemoveAt(i);
            }
        }

        public static void Clear() => marks.Clear();

        private static void Hit(Mark mark, Vector3 position, float vitality, float maxVitality, bool eaten)
        {
            mark.LastPosition = position;
            mark.Vitality = eaten ? 0f : vitality;
            if (maxVitality > 0f) mark.MaxVitality = maxVitality;
            if (mark.MaxVitality <= 0f) mark.MaxVitality = Mathf.Max(1f, vitality);
            mark.Eaten = eaten;
            mark.LastHitTime = Time.time;
        }

        private static Mark Find(NpcBug npc, ulong networkId)
        {
            for (int i = 0; i < marks.Count; i++)
            {
                Mark mark = marks[i];
                if (npc != null && mark.Npc == npc) return mark;
                if (networkId != 0 && mark.NetworkId == networkId) return mark;
            }
            return null;
        }

        private static Mark Add(NpcBug npc, ulong networkId)
        {
            var mark = new Mark { Npc = npc, NetworkId = networkId, Chip = 1f };
            marks.Add(mark);
            return mark;
        }
    }
}
