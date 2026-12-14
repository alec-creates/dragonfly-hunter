namespace DragonflyHunter.Core
{
    /// <summary>
    /// What the attacker banks the moment a bite kills. Hunger is a fraction of a full stomach
    /// (the host multiplies by that bug's max food). Eco-Points are already awarded:
    /// the end-of-life score must not add them again.
    /// A default value is not a reward.
    /// </summary>
    public readonly struct KillReward
    {
        public readonly bool Granted;
        public readonly float HungerFraction;
        public readonly int EcoPoints;
        public readonly bool VictimWasPlayer;

        public KillReward(bool granted, float hungerFraction, int ecoPoints, bool victimWasPlayer)
        {
            Granted = granted;
            HungerFraction = hungerFraction;
            EcoPoints = ecoPoints;
            VictimWasPlayer = victimWasPlayer;
        }
    }
}
