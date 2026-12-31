namespace DragonflyHunter.Core
{
    /// <summary>Which <see cref="PreyTier"/> each kind of bug hunts like.</summary>
    public static class PreyTiers
    {
        public static PreyTier For(NpcBugKind kind)
        {
            switch (kind)
            {
                case NpcBugKind.Fly: return PreyTier.Easy;
                case NpcBugKind.Moth: return PreyTier.Erratic;
                case NpcBugKind.Dragonfly: return PreyTier.Evasive;
                default: return PreyTier.None;
            }
        }
    }
}
