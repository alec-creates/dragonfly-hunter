namespace DragonflyHunter.Adult
{
    /// <summary>One fly a dragonfly really got: what its hunger and growth need to know about it.</summary>
    public readonly struct FlyCatch
    {
        public FlyCatch(bool onIntercept, bool isRare)
        {
            OnIntercept = onIntercept;
            IsRare = isRare;
        }

        /// <summary>Taken by an intercept dash, not drifted into. Noted at the catch, since a host's answer comes later.</summary>
        public bool OnIntercept { get; }
        public bool IsRare { get; }
    }
}
