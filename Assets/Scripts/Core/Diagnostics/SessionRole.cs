namespace DragonflyHunter.Core
{
    /// <summary>
    /// Who this machine was when the play session started.
    /// Map <c>NetSession.Role</c> at the call site: Offline to Solo, Authority to Host, Remote to Client.
    /// </summary>
    public enum SessionRole
    {
        Solo = 0,
        Host = 1,
        Client = 2,
    }
}
