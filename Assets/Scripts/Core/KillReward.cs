namespace DragonflyHunter.Core
{
    /// <summary>
    /// What the attacker gets the moment a bite kills. Hunger is a fraction of a full stomach
    /// (the host multiplies by that bug's max food).
    /// A default value is not a reward.
    /// </summary>
    public readonly struct KillReward
    {
        public readonly bool Granted;
        public readonly float HungerFraction;
        public readonly bool VictimWasPlayer;

        public KillReward(bool granted, float hungerFraction, bool victimWasPlayer)
        {
            Granted = granted;
            HungerFraction = hungerFraction;
            VictimWasPlayer = victimWasPlayer;
        }
    }
}
