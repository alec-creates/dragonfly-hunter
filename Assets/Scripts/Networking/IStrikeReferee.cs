using DragonflyHunter.Core;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// A game mode's say over bites, on the host: <see cref="MarshStrikes"/> asks it before resolving a bite or a Razor
    /// Wings cut and tells it when a bite eats its target. The Arena's match is the one referee today.
    /// </summary>
    public interface IStrikeReferee
    {
        /// <summary>True when <paramref name="attacker"/> may hurt <paramref name="defender"/> now; otherwise why not.</summary>
        bool MayStrike(ICombatBug attacker, ICombatBug defender, out StrikeOutcome refused);

        /// <summary>A bite from <paramref name="attacker"/> just ate <paramref name="defender"/>.</summary>
        void Eaten(ICombatBug attacker, ICombatBug defender);
    }
}
