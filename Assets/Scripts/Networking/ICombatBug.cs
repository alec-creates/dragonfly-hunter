using DragonflyHunter.Core;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// A bug that can bite or be bitten under <see cref="PvpStrikeRules"/>. Its <see cref="Vitals"/> are kept only
    /// where the world is decided (offline, or on the host); <see cref="MarshStrikes"/> resolves a bite there and
    /// then tells both sides what happened, so a player's machine can show the hit and end the run.
    /// </summary>
    public interface ICombatBug
    {
        /// <summary>The marsh bug this fights as: its body, species and whether it is in play.</summary>
        IMarshBug Bug { get; }

        /// <summary>The combat state. Only meaningful where the world is decided.</summary>
        BugVitals Vitals { get; }

        /// <summary>True when this bug's bite being resolved now comes out of a dart (a dash hit). Read where the world is decided.</summary>
        bool IsDashing { get; }

        /// <summary>This bug was the target of a resolved bite. Its vitals are already updated.</summary>
        void OnStruck(in BugStrikeResult result, ICombatBug attacker);

        /// <summary>This bug's bite was resolved, landed or not. The target's vitals are already updated.</summary>
        void OnBiteResolved(in BugStrikeResult result, ICombatBug target);
    }
}
