namespace DragonflyHunter.Core
{
    /// <summary>One other bug the brain can see this tick. Rows the brain cannot use are skipped, not rejected.</summary>
    public readonly struct NpcAiContact
    {
        public readonly int Id;
        public readonly int LineageId;
        public readonly NpcBugKind Kind;
        public readonly NpcPlanePoint Position;
        /// <summary>Only a flag: players are treated like any other bug of their kind.</summary>
        public readonly bool IsPlayer;
        public readonly bool IsAlive;

        public NpcAiContact(int id, int lineageId, NpcBugKind kind, NpcPlanePoint position, bool isPlayer, bool isAlive)
        {
            Id = id;
            LineageId = lineageId;
            Kind = kind;
            Position = position;
            IsPlayer = isPlayer;
            IsAlive = isAlive;
        }
    }
}
