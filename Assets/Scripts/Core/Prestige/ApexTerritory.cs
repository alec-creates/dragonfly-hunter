using System;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// One player's hold on the marsh's apex territory: a circle around the centre of the playable marsh
    /// (<see cref="MarshLayout.PlayableBounds"/>; the layouts put no pond there reliably, and every player can find the
    /// middle). The rules, the same offline and online:
    /// an Apex Elder that stays inside for <see cref="ClaimSeconds"/> is crowned; every second it stays after that is
    /// defense time; <see cref="DefenseGoalSeconds"/> of it in one hold defends the territory, for the rest of the life.
    /// Dying, a rival wearing the crown, or leaving ends the hold and the claim starts from nothing. A crowned Elder may
    /// leave for up to <see cref="AwaySeconds"/> at a time to hunt; the defense waits for it meanwhile. There is one crown:
    /// nobody can claim while a rival wears it, and if two are crowned in the same moment <see cref="Yields"/> settles it.
    /// Height does not count, so a dragonfly may hold it from the air.
    /// </summary>
    public sealed class ApexTerritory
    {
        public const float ClaimSeconds = 8f;
        public const float DefenseGoalSeconds = 60f;
        /// <summary>
        /// Time for one hunt outside. The circle is kept stocked (<see cref="MarshHotspots.TerritoryFlies"/>), but a full stomach
        /// lasts a dragonfly under 40 seconds, and a chase after prey that leaves should not cost the crown.
        /// </summary>
        public const float AwaySeconds = 10f;
        /// <summary>The circle's radius as a share of the playable marsh's shorter side.</summary>
        public const float RadiusShare = 0.12f;

        private float claimed;
        private float away;

        public bool IsCrowned { get; private set; }

        /// <summary>Progress toward the crown, 0 to 1.</summary>
        public float Claim => IsCrowned ? 1f : claimed / ClaimSeconds;

        /// <summary>Seconds held since the crown was won. Zero without it.</summary>
        public float DefenseSeconds { get; private set; }

        /// <summary>True while the crown's wearer is outside; the crown falls when <see cref="AwayLeft"/> runs out.</summary>
        public bool IsAway => IsCrowned && away > 0f;

        /// <summary>Seconds a crowned Elder may still stay outside on this trip.</summary>
        public float AwayLeft => Mathf.Max(0f, AwaySeconds - away);

        /// <summary>True once this life held the crown to the goal, even if it is lost later.</summary>
        public bool IsDefended { get; private set; }

        public static Vector2 CenterOf(Rect playable) => playable.center;

        public static float RadiusOf(Rect playable) => Mathf.Min(playable.width, playable.height) * RadiusShare;

        /// <summary>Whether a bug at <paramref name="position"/> is over the territory of a marsh with these bounds.</summary>
        public static bool Contains(Rect playable, Vector3 position)
        {
            float radius = RadiusOf(playable);
            return (new Vector2(position.x, position.z) - CenterOf(playable)).sqrMagnitude <= radius * radius;
        }

        /// <summary>
        /// Whether a player gives way to a rival that wears the crown: always while uncrowned, and between two crowned
        /// players the one with the higher id.
        /// </summary>
        public static bool Yields(bool crowned, ulong id, ulong rivalId) => !crowned || rivalId < id;

        /// <summary>One frame of play. <paramref name="rivalHoldsCrown"/> is a rival this player <see cref="Yields"/> to.</summary>
        public void Tick(float deltaTime, GrowthStage stage, bool inside, bool rivalHoldsCrown)
        {
            if (stage != GrowthStage.ApexElder || rivalHoldsCrown || (!inside && !IsCrowned))
            {
                Release();
                return;
            }
            if (!(deltaTime > 0f) || float.IsInfinity(deltaTime)) return;
            if (!inside)
            {
                away += deltaTime;
                if (away > AwaySeconds) Release();
                return;
            }
            away = 0f;
            if (!IsCrowned)
            {
                claimed = Math.Min(ClaimSeconds, claimed + deltaTime);
                IsCrowned = claimed >= ClaimSeconds;
                return;
            }
            DefenseSeconds += deltaTime;
            if (DefenseSeconds >= DefenseGoalSeconds) IsDefended = true;
        }

        /// <summary>The hold ended. What was already defended stays on the life's record.</summary>
        public void Release()
        {
            claimed = 0f;
            away = 0f;
            IsCrowned = false;
            DefenseSeconds = 0f;
        }

        /// <summary>A new life hatched.</summary>
        public void Reset()
        {
            Release();
            IsDefended = false;
        }
    }
}
