using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Dodge window and flee burst for one species. Prey and predators share the shape
    /// so a moth is not a special case in the strike function; a mantis simply has an empty row.
    /// Stamina pays for both the dodge and the flee. It does not refill while the bug is still fleeing,
    /// so a burst has to end before the next one.
    /// </summary>
    public sealed class PreyCounterplayTuning
    {
        public const float MothDodgeWindow = 0.40f;
        public const float MothDodgeCooldown = 1.40f;
        public const float MothDodgeCost = 0.30f;
        public const float MothMaxStamina = 1f;
        public const float MothFleeDrain = 0.40f;
        public const float MothFleeRegen = 0.18f;
        public const float MothFleeDamageMultiplier = 0.35f;
        public const float MothFleeEscapeBonus = 0.28f;

        public const float DragonflyDodgeWindow = 0.22f;
        public const float DragonflyDodgeCooldown = 1.80f;
        public const float DragonflyDodgeCost = 0.45f;
        public const float DragonflyMaxStamina = 1f;
        public const float DragonflyFleeDrain = 0.55f;
        public const float DragonflyFleeRegen = 0.22f;
        public const float DragonflyFleeDamageMultiplier = 0.55f;
        public const float DragonflyFleeEscapeBonus = 0.12f;

        public PreyCounterplayTuning(
            float dodgeWindowSeconds,
            float dodgeCooldownSeconds,
            float dodgeStaminaCost,
            float maxFleeStamina,
            float fleeDrainPerSecond,
            float fleeRegenPerSecond,
            float fleeDamageMultiplier,
            float fleeEscapeBonus)
        {
            DodgeWindowSeconds = RequireNonNegative(nameof(dodgeWindowSeconds), dodgeWindowSeconds);
            DodgeCooldownSeconds = RequireNonNegative(nameof(dodgeCooldownSeconds), dodgeCooldownSeconds);
            DodgeStaminaCost = RequireNonNegative(nameof(dodgeStaminaCost), dodgeStaminaCost);
            MaxFleeStamina = RequireNonNegative(nameof(maxFleeStamina), maxFleeStamina);
            FleeDrainPerSecond = RequireNonNegative(nameof(fleeDrainPerSecond), fleeDrainPerSecond);
            FleeRegenPerSecond = RequireNonNegative(nameof(fleeRegenPerSecond), fleeRegenPerSecond);
            FleeDamageMultiplier = RequireRange(nameof(fleeDamageMultiplier), fleeDamageMultiplier, AboveZero, 1f);
            FleeEscapeBonus = RequireRange(nameof(fleeEscapeBonus), fleeEscapeBonus, 0f, 1f);

            if (DodgeWindowSeconds > 0f)
            {
                if (DodgeCooldownSeconds <= DodgeWindowSeconds)
                    throw new ArgumentException(
                        "Dodge cooldown must outlast the window so the frames cannot be chained.",
                        nameof(dodgeCooldownSeconds));
                if (DodgeStaminaCost <= 0f || DodgeStaminaCost > MaxFleeStamina)
                    throw new ArgumentException(
                        "A dodge spends stamina the bug actually has.",
                        nameof(dodgeStaminaCost));
            }

            // A reduction with a bar that never empties is immunity with extra steps.
            if (MaxFleeStamina > 0f && FleeDamageMultiplier < 1f && FleeDrainPerSecond <= 0f)
                throw new ArgumentException(
                    "Flee damage reduction needs a drain, or the burst never ends.",
                    nameof(fleeDrainPerSecond));
        }

        public float DodgeWindowSeconds { get; }
        public float DodgeCooldownSeconds { get; }
        public float DodgeStaminaCost { get; }
        public float MaxFleeStamina { get; }
        public float FleeDrainPerSecond { get; }
        public float FleeRegenPerSecond { get; }
        /// <summary>Incoming damage scale while fleeing with stamina left. 1 is a full hit.</summary>
        public float FleeDamageMultiplier { get; }
        public float FleeEscapeBonus { get; }

        public static PreyCounterplayTuning CreateDefault(SpeciesId species)
        {
            switch (species)
            {
                case SpeciesId.Moth:
                    return new PreyCounterplayTuning(
                        MothDodgeWindow, MothDodgeCooldown, MothDodgeCost, MothMaxStamina,
                        MothFleeDrain, MothFleeRegen, MothFleeDamageMultiplier, MothFleeEscapeBonus);
                case SpeciesId.Dragonfly:
                    return new PreyCounterplayTuning(
                        DragonflyDodgeWindow, DragonflyDodgeCooldown, DragonflyDodgeCost, DragonflyMaxStamina,
                        DragonflyFleeDrain, DragonflyFleeRegen, DragonflyFleeDamageMultiplier, DragonflyFleeEscapeBonus);
                case SpeciesId.PrayingMantis:
                    return None();
                default:
                    throw new ArgumentOutOfRangeException(nameof(species), "No counterplay defaults for " + species + ".");
            }
        }

        /// <summary>No dodge and no flee reduction. Used for the mantis, which wins by holding still.</summary>
        public static PreyCounterplayTuning None()
        {
            return new PreyCounterplayTuning(0f, 0f, 0f, 0f, 0f, 0f, 1f, 0f);
        }

        private const float AboveZero = 0.0001f;

        private static float RequireFinite(string name, float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                throw new ArgumentOutOfRangeException(name, "Value must be finite.");
            return value;
        }

        private static float RequireNonNegative(string name, float value)
        {
            value = RequireFinite(name, value);
            if (value < 0f)
                throw new ArgumentOutOfRangeException(name, "Value cannot be negative.");
            return value;
        }

        private static float RequireRange(string name, float value, float min, float max)
        {
            value = RequireFinite(name, value);
            if (value < min || value > max)
                throw new ArgumentOutOfRangeException(name, "Value must be between " + min + " and " + max + ".");
            return value;
        }
    }
}
