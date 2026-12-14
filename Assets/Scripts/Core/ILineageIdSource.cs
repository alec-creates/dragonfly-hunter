namespace DragonflyHunter.Core
{
    /// <summary>
    /// Mints candidate lineage ids. Tests inject a scripted source.
    /// <see cref="LineageIdentity.CreateId"/> is the source used when the caller does not pass one.
    /// Non-positive values are discarded.
    /// </summary>
    public interface ILineageIdSource
    {
        int NextId();
    }
}
