namespace DragonflyHunter.Core
{
    /// <summary>
    /// Quick Test Mode: shortcuts for playtesting the whole loop fast. Off by default.
    /// Toggle it in the editor with Dragonfly Hunter > Quick Test Mode (saved per machine).
    /// Always off in player builds.
    ///
    /// While on: the nymph molts after 3 tadpoles, the adult needs 1 fly (not 3) before it can
    /// lay eggs, the catch zone is twice as big, and the adult can't starve.
    /// </summary>
    public static class QuickTest
    {
        public const string PrefsKey = "DragonflyHunter.QuickTestMode";

        public const int TadpolesToMolt = 3;
        public const int FliesToLayEggs = 1;
        public const float CatchRadiusMultiplier = 2f;

        public static bool Enabled
        {
            get
            {
#if UNITY_EDITOR
                return UnityEditor.EditorPrefs.GetBool(PrefsKey, false);
#else
                return false;
#endif
            }
        }
    }
}
