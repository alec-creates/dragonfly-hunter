namespace DragonflyHunter.Core
{
    /// <summary>
    /// Abandon Run from the pause menu, as plain rules. It is offered only in the live marsh (not the Arena or a
    /// sandbox) while a life is under way, and it ends that life the way a death does (<see cref="LineageEnd"/>): the
    /// recap opens, then Species Select and the loadout page. The one difference is the abdomen: unbanked Gene Samples
    /// are dropped outright rather than left in the marsh as Gene Pods for rivals. Banked genes and saved blueprints stay.
    /// </summary>
    public static class RunAbandon
    {
        /// <summary>The death cause the recap shows.</summary>
        public const string Cause = "Abandoned";

        /// <summary>True where the pause menu lists Abandon Run: the marsh scene, outside the Arena.</summary>
        public static bool IsOffered(string activeScene, bool inArena) => !inArena && activeScene == GameSession.AdultScene;

        /// <summary>True when Abandon Run would end something: offered here, and the life is not already over.</summary>
        public static bool CanAbandon(string activeScene, bool inArena, bool isDead, bool generationComplete) =>
            IsOffered(activeScene, inArena) && !isDead && !generationComplete;

        /// <summary>Empties the abdomen without dropping pods. Returns how many unbanked samples were lost.</summary>
        public static int DropUnbankedSamples(AbdomenLoot abdomen)
        {
            if (abdomen == null) return 0;
            int dropped = abdomen.Count;
            abdomen.Clear();
            return dropped;
        }
    }
}
