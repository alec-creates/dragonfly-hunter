namespace DragonflyHunter.Core
{
    /// <summary>
    /// Where a bug report landed. <see cref="FolderPath"/> is what a "Report a bug" button should open.
    /// <see cref="ZipPath"/> is the same bytes packed for someone to send. A failed zip still leaves the folder.
    /// </summary>
    public sealed class FeedbackResult
    {
        internal FeedbackResult(bool succeeded, string folderPath, string zipPath, string detail)
        {
            Succeeded = succeeded;
            FolderPath = folderPath ?? "";
            ZipPath = zipPath ?? "";
            Detail = detail ?? "";
        }

        public bool Succeeded { get; }
        public string FolderPath { get; }
        public string ZipPath { get; }
        public string Detail { get; }
    }
}
