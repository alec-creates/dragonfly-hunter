namespace DragonflyHunter.Core
{
    /// <summary>
    /// Why a life ended. <see cref="None"/> means the record is still in progress.
    /// Birds, fish, and the dry bank all use <see cref="Environment"/>; the killer species is set only for <see cref="Eaten"/>.
    /// </summary>
    public enum DeathCause
    {
        None = 0,
        Eaten = 1,
        Starved = 2,
        Environment = 3,
    }
}
