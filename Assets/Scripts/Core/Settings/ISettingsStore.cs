namespace DragonflyHunter.Core
{
    /// <summary>
    /// Where player settings JSON lives. Implementations must not throw: a full disk or a
    /// missing file is a <see cref="SettingsRead"/> or a false save, so the menu can keep running.
    /// </summary>
    public interface ISettingsStore
    {
        /// <summary>Reads the stored document. <paramref name="json"/> is null unless the result is <see cref="SettingsRead.Found"/>.</summary>
        SettingsRead Read(out string json);

        /// <summary>Replaces the stored document. False when <paramref name="json"/> is null or empty, or the write failed.</summary>
        bool TrySave(string json);
    }
}
