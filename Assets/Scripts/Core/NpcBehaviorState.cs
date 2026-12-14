namespace DragonflyHunter.Core
{
    /// <summary>
    /// What an NPC bug is committed to. Escalation is immediate; dropping a state waits for a
    /// distance band and a short dwell so a bug sitting on a radius does not flicker.
    /// </summary>
    public enum NpcBehaviorState
    {
        Wander = 0,
        Forage = 1,
        Flee = 2,
        Hunt = 3,
        Stalk = 4,
        Ambush = 5,
    }
}
