namespace DragonflyHunter.Core
{
    /// <summary>
    /// What each instinct is called and how much it does. Every effect is one small multiplier on something the dragonfly
    /// already has, and 1 for every other instinct, so callers apply them without asking which one is active.
    /// </summary>
    public static class InstinctCatalog
    {
        /// <summary>Share of the normal spotting range left on a perch. An open perch stays a little riskier than flying.</summary>
        public const float SilentPerchDetect = 0.75f;
        public const float SunWarmUpRegen = 1.35f;
        public const float WiderFocusCone = 1.25f;

        /// <summary>Every choice in display order, starting with none.</summary>
        public static readonly InstinctId[] All = { InstinctId.None, InstinctId.SilentPerch, InstinctId.SunWarmUp, InstinctId.WiderFocus };

        public static string NameOf(InstinctId instinct)
        {
            switch (instinct)
            {
                case InstinctId.SilentPerch: return "Silent Perch";
                case InstinctId.SunWarmUp: return "Sun Warm-Up";
                case InstinctId.WiderFocus: return "Wider Focus";
                default: return "None";
            }
        }

        public static string DescriptionOf(InstinctId instinct)
        {
            switch (instinct)
            {
                case InstinctId.SilentPerch: return "Dragonfly: birds spot you from closer while you are perched.";
                case InstinctId.SunWarmUp: return "Dragonfly: flight stamina returns faster while you are perched.";
                case InstinctId.WiderFocus: return "Dragonfly: compound focus locks targets further off your aim.";
                default: return "Pick one instinct for the bloodline.";
            }
        }

        public static float PerchDetectScale(InstinctId instinct) => instinct == InstinctId.SilentPerch ? SilentPerchDetect : 1f;

        public static float PerchRegenScale(InstinctId instinct) => instinct == InstinctId.SunWarmUp ? SunWarmUpRegen : 1f;

        public static float FocusConeScale(InstinctId instinct) => instinct == InstinctId.WiderFocus ? WiderFocusCone : 1f;
    }
}
