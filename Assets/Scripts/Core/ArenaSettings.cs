using System;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Knobs for one arena. Defaults are a short test match: first to 10, five minutes,
    /// three seconds down, two seconds of spawn protection.
    /// <see cref="ArenaMatch"/> copies these at construction, so a later edit does not retune a live fight.
    /// Unity deserialization does not run the checking constructor; the match calls <see cref="Validate"/>.
    /// This shield is shorter than <see cref="PvpCombatConfig.DefaultSpawnProtectionSeconds"/> on purpose:
    /// that constant is a marsh hatch, and the arena respawn shield is its own duration.
    /// </summary>
    [Serializable]
    public sealed class ArenaSettings
    {
        public const int DefaultKillTarget = 10;
        public const float DefaultTimeLimitSeconds = 300f;
        public const float DefaultRespawnDelaySeconds = 3f;
        public const float DefaultSpawnProtectionSeconds = 2f;

        [SerializeField] private int killTarget = DefaultKillTarget;
        [SerializeField] private float timeLimitSeconds = DefaultTimeLimitSeconds;
        [SerializeField] private float respawnDelaySeconds = DefaultRespawnDelaySeconds;
        [SerializeField] private float spawnProtectionSeconds = DefaultSpawnProtectionSeconds;

        /// <summary>Unity serialization. Field initializers are the defaults.</summary>
        public ArenaSettings()
        {
        }

        public ArenaSettings(
            int killTarget,
            float timeLimitSeconds,
            float respawnDelaySeconds,
            float spawnProtectionSeconds)
        {
            this.killTarget = killTarget;
            this.timeLimitSeconds = timeLimitSeconds;
            this.respawnDelaySeconds = respawnDelaySeconds;
            this.spawnProtectionSeconds = spawnProtectionSeconds;
            Validate();
        }

        public int KillTarget => killTarget;
        public float TimeLimitSeconds => timeLimitSeconds;
        public float RespawnDelaySeconds => respawnDelaySeconds;
        public float SpawnProtectionSeconds => spawnProtectionSeconds;

        public void Validate()
        {
            if (killTarget < 1)
                throw new ArgumentOutOfRangeException(nameof(killTarget), "Kill target must be at least 1.");
            RequirePositive(nameof(timeLimitSeconds), timeLimitSeconds);
            RequireNonNegative(nameof(respawnDelaySeconds), respawnDelaySeconds);
            RequireNonNegative(nameof(spawnProtectionSeconds), spawnProtectionSeconds);
        }

        private static void RequirePositive(string name, float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0f)
                throw new ArgumentOutOfRangeException(name, "Value must be a positive finite number.");
        }

        private static void RequireNonNegative(string name, float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value < 0f)
                throw new ArgumentOutOfRangeException(name, "Value must be a non-negative finite number.");
        }
    }
}
