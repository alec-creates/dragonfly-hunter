namespace DragonflyHunter.Core
{
    /// <summary>
    /// Sink for Unity errors and exceptions. <see cref="ErrorLogCapture"/> is the file-backed implementation.
    /// A MonoBehaviour holds this and forwards <c>Application.logMessageReceived</c>; Core never subscribes itself.
    /// </summary>
    public interface IErrorLog
    {
        /// <summary>Returns false when the message was blank, the severity was unknown, or the cap refused a new line.</summary>
        bool Record(DiagnosticLogSeverity severity, string message, string stackTrace);
    }
}
