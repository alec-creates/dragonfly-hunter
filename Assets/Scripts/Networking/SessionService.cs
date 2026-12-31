using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using DragonflyHunter.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Online marshes over Multiplayer Services: Quick Play, hosting, the browser list, joining by id or
    /// code, and leaving. Every session runs over Relay, and Multiplayer Services starts the scene's
    /// NetworkManager as host or client, so gameplay keeps asking <see cref="NetSession"/> as before.
    /// Plain C#: the connect panel owns one. Needs a signed-in <see cref="UgsSignIn"/> first.
    /// One service serves one kind of session, marsh or arena: its type is stamped on every session it hosts as the
    /// public mode property and filtered on by Quick Play and the browser, so the two kinds never mix.
    /// </summary>
    public sealed class SessionService
    {
        private readonly List<ISessionInfo> browse = new List<ISessionInfo>();
        private readonly string sessionType;
        private readonly string namePrefix;
        private readonly int maxPlayers;
        private DateTime nextBrowseAllowed = DateTime.MinValue;

        /// <summary>Marsh sessions.</summary>
        public SessionService() : this(MarshSessionConfig.SessionType, "Marsh", MarshSessionConfig.MaxPlayers)
        {
        }

        /// <summary>Sessions of another kind, such as the Arena.</summary>
        public SessionService(string sessionType, string namePrefix, int maxPlayers)
        {
            this.sessionType = sessionType;
            this.namePrefix = namePrefix;
            this.maxPlayers = maxPlayers;
        }

        /// <summary>The marsh this machine is in, or null.</summary>
        public ISession Current { get; private set; }
        public bool InSession => Current != null;
        public bool IsBusy { get; private set; }
        /// <summary>Last outcome worth showing: an error, or why the marsh closed. Empty when all is well.</summary>
        public string Message { get; private set; } = "";
        public IReadOnlyList<ISessionInfo> BrowseResults => browse;
        public bool CanRefreshBrowse => !IsBusy && DateTime.UtcNow >= nextBrowseAllowed;
        /// <summary>Id of the last marsh joined as a client, so a dropped player can rejoin it. Null after hosting.</summary>
        public string LastJoinedId { get; private set; }
        /// <summary>True when the current marsh was deleted on the service side, which means the host closed it.</summary>
        public bool ClosedByHost { get; private set; }

        /// <summary>Raised on the main thread when the session, the browser list, or the message changes.</summary>
        public event Action Changed;

        /// <summary>Joins any open marsh on this build, or hosts a new public one when none has room.</summary>
        public Task<bool> QuickPlayAsync() => Run("Quick Play", () =>
        {
            var quickJoin = new QuickJoinOptions
            {
                Filters = MatchingBuildFilters(),
                Timeout = MarshSessionConfig.QuickPlayTimeout,
                CreateSession = true,
            };
            return MultiplayerService.Instance.MatchmakeSessionAsync(quickJoin, HostOptions(isPrivate: false));
        });

        /// <summary>Hosts a new marsh. A private one is left out of the browser and joined by its code.</summary>
        public Task<bool> HostAsync(bool isPrivate) => Run("Hosting", async () =>
            (ISession)await MultiplayerService.Instance.CreateSessionAsync(HostOptions(isPrivate)));

        public Task<bool> JoinByIdAsync(string sessionId) => Run("Joining", () =>
            MultiplayerService.Instance.JoinSessionByIdAsync(sessionId, JoinOptions()));

        public Task<bool> JoinByCodeAsync(string code) => Run("Joining by code", () =>
            MultiplayerService.Instance.JoinSessionByCodeAsync(code.Trim().ToUpperInvariant(), JoinOptions()));

        /// <summary>Lists public marshes on this build that still have room.</summary>
        public async Task RefreshBrowseAsync()
        {
            if (!CanRefreshBrowse) return;
            IsBusy = true;
            nextBrowseAllowed = DateTime.UtcNow + MarshSessionConfig.BrowseCooldown;
            Notify();
            try
            {
                var query = new QuerySessionsOptions
                {
                    Count = MarshSessionConfig.BrowseCount,
                    FilterOptions = MatchingBuildFilters(),
                };
                QuerySessionsResults results = await MultiplayerService.Instance.QuerySessionsAsync(query);
                browse.Clear();
                browse.AddRange(results.Sessions);
                Message = browse.Count == 0 ? "No open marshes. Host one!" : "";
            }
            catch (Exception e)
            {
                Message = "Could not list marshes: " + e.Message;
            }
            finally
            {
                IsBusy = false;
                Notify();
            }
        }

        /// <summary>Leaves the marsh; the host leaving closes it for everyone. Safe to call when not in one.</summary>
        public async Task LeaveAsync()
        {
            ISession session = Current;
            if (session == null) return;
            Detach(session);
            Notify();
            try
            {
                await session.LeaveAsync();
            }
            catch (Exception e)
            {
                // Already gone on the service side (host closed it, connection dropped): nothing left to undo.
                Debug.LogWarning("Leaving the marsh session failed: " + e.Message);
            }
        }

        /// <summary>Starts or joins a session. Returns false, with <see cref="Message"/> set, when it did not happen.</summary>
        private async Task<bool> Run(string action, Func<Task<ISession>> start)
        {
            if (IsBusy || InSession) return false;
            IsBusy = true;
            Message = "";
            Notify();
            try
            {
                Attach(await start());
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning(action + " failed: " + e);
                Message = Explain(action, e);
                return false;
            }
            finally
            {
                IsBusy = false;
                Notify();
            }
        }

        private SessionOptions HostOptions(bool isPrivate)
        {
            var options = new SessionOptions
            {
                Type = sessionType,
                Name = namePrefix + " " + UnityEngine.Random.Range(1000, 10000),
                MaxPlayers = maxPlayers,
                IsPrivate = isPrivate,
                SessionProperties = new Dictionary<string, SessionProperty>
                {
                    [MarshSessionConfig.BuildVersionKey] =
                        new SessionProperty(NetworkBuild.LocalTag, VisibilityPropertyOptions.Public, PropertyIndex.String1),
                    [MarshSessionConfig.ModeKey] =
                        new SessionProperty(sessionType, VisibilityPropertyOptions.Public, PropertyIndex.String2),
                },
            };
            return options.WithRelayNetwork();
        }

        private JoinSessionOptions JoinOptions() => new JoinSessionOptions { Type = sessionType };

        private List<FilterOption> MatchingBuildFilters() => new List<FilterOption>
        {
            new FilterOption(FilterField.StringIndex1, NetworkBuild.LocalTag, FilterOperation.Equal),
            new FilterOption(FilterField.StringIndex2, sessionType, FilterOperation.Equal),
            new FilterOption(FilterField.AvailableSlots, "0", FilterOperation.Greater),
        };

        /// <summary>Clears <see cref="Message"/> once the menu shows something newer.</summary>
        public void ClearMessage()
        {
            if (Message.Length == 0) return;
            Message = "";
            Notify();
        }

        /// <summary>Turns a Multiplayer Services failure into a line a player can act on.</summary>
        private static string Explain(string action, Exception e)
        {
            for (Exception inner = e; inner != null; inner = inner.InnerException)
            {
                string text = inner.Message;
                if (text.IndexOf("is full", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    text.IndexOf("LobbyFull", StringComparison.OrdinalIgnoreCase) >= 0) return "That marsh is full.";
            }
            if (e is SessionException session)
            {
                switch (session.Error)
                {
                    case SessionError.SessionNotFound:
                    case SessionError.SessionDeleted:
                        return "That marsh is gone. It closed, or the code is wrong.";
                    case SessionError.InvalidParameter:
                    case SessionError.InvalidSessionIdentifier:
                        return "That join code is not valid.";
                    case SessionError.RateLimitExceeded:
                        return "Too many tries at once. Wait a few seconds and try again.";
                    case SessionError.NotAuthorized:
                    case SessionError.Forbidden:
                        return "Not allowed into that marsh. Try signing in again.";
                    case SessionError.AllocationNotFound:
                    case SessionError.NetworkSetupFailed:
                    case SessionError.NetworkManagerStartFailed:
                        return "Could not connect to the marsh. Check your internet and try again.";
                }
            }
            return action + " failed: " + e.Message;
        }

        private void Attach(ISession session)
        {
            Current = session;
            ClosedByHost = false;
            LastJoinedId = session.IsHost ? null : session.Id;
            session.RemovedFromSession += OnSessionEnded;
            session.Deleted += OnSessionDeleted;
        }

        private void Detach(ISession session)
        {
            session.RemovedFromSession -= OnSessionEnded;
            session.Deleted -= OnSessionDeleted;
            if (Current == session) Current = null;
        }

        private void OnSessionDeleted()
        {
            ClosedByHost = true;
            OnSessionEnded();
        }

        private void OnSessionEnded()
        {
            if (Current == null) return;
            Detach(Current);
            Message = "The marsh closed";
            Notify();
        }

        private void Notify() => Changed?.Invoke();
    }
}
