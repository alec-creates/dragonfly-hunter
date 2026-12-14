namespace DragonflyHunter.Core
{
    /// <summary>
    /// Eco-Points for a bug who hurt the victim and did not land the killing bite.
    /// Bank them when the kill happens. The end-of-life score counts them as already awarded.
    /// </summary>
    public readonly struct AssistReward
    {
        public readonly int AttackerId;
        public readonly SpeciesId Species;
        public readonly bool WasPlayer;
        public readonly int EcoPoints;
        public readonly float DamageShare;

        public AssistReward(int attackerId, SpeciesId species, bool wasPlayer, int ecoPoints, float damageShare)
        {
            AttackerId = attackerId;
            Species = species;
            WasPlayer = wasPlayer;
            EcoPoints = ecoPoints;
            DamageShare = damageShare;
        }
    }
}
