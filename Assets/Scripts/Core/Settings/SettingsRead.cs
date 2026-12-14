namespace DragonflyHunter.Core
{
    /// <summary>Result of asking a <see cref="ISettingsStore"/> for its document. Never thrown.</summary>
    public enum SettingsRead
    {
        /// <summary>Nothing has been stored yet.</summary>
        Missing = 0,

        /// <summary>A document was read. It may still be corrupt; the repository decides.</summary>
        Found = 1,

        /// <summary>The store could not be read. Callers must not treat this as an empty file.</summary>
        Failed = 2,
    }
}
