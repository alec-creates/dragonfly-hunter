namespace DragonflyHunter.Core
{
    /// <summary>
    /// The one full-screen state the player is in. <see cref="None"/> is live gameplay with no menu up.
    /// <see cref="ScreenFlow"/> holds the current value so two screens can never draw at once.
    /// </summary>
    public enum MenuScreen
    {
        None,
        MainMenu,
        Settings,
        Controls,
        Recap,
        SpeciesSelect,
        Pause,
    }
}
