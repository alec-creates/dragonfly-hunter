namespace DragonflyHunter.Core
{
    /// <summary>
    /// The Unity log kinds worth keeping for a playtest. Warnings and ordinary logs are left out
    /// so the file stays a list of failures. Map <c>LogType</c> at the MonoBehaviour that subscribes
    /// to <c>Application.logMessageReceived</c>.
    /// </summary>
    public enum DiagnosticLogSeverity
    {
        Error = 0,
        Exception = 1,
        Assert = 2,
    }
}
