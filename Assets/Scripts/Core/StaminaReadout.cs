namespace DragonflyHunter.Core
{
    /// <summary>
    /// Turns stamina into the few things a hunter needs to know: how many strikes are left, and whether to go and rest.
    /// </summary>
    public static class StaminaReadout
    {
        public static StaminaMood Mood(FlightStamina stamina, bool perched)
        {
            if (perched) return stamina.Level < 1f ? StaminaMood.Resting : StaminaMood.Rested;
            int strikes = stamina.InterceptsLeft;
            return strikes <= 0 ? StaminaMood.Spent : strikes == 1 ? StaminaMood.LastStrike : StaminaMood.Fresh;
        }

        /// <summary>The line under the bar, or empty when the bar says enough.</summary>
        public static string Line(StaminaMood mood)
        {
            switch (mood)
            {
                case StaminaMood.LastStrike: return "One strike left";
                case StaminaMood.Spent: return "Tired: find a perch";
                case StaminaMood.Resting: return "Perched: resting";
                case StaminaMood.Rested: return "Perched: rested";
                default: return "";
            }
        }
    }
}
