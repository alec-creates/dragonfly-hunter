using System;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityEngine;
#if UNITY_EDITOR
using Unity.Multiplayer.PlayMode;
#endif

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Starts Unity Gaming Services and signs the player in anonymously, which Lobby, Relay and Vivox
    /// all need. Plain C#: the connect panel owns one and draws its <see cref="Status"/>. Services and the
    /// sign-in are process-wide, so returning to the marsh reuses them instead of signing in again.
    /// Offline play never waits on this.
    /// </summary>
    public sealed class UgsSignIn
    {
        public enum SignInState { NotStarted, SigningIn, SignedIn, Failed }

        // Authentication profile names allow letters, digits, '-' and '_', up to 30 characters.
        private const int MaxProfileLength = 30;

        public SignInState State { get; private set; } = SignInState.NotStarted;
        public string PlayerId { get; private set; } = "";
        public string Error { get; private set; } = "";
        public bool IsSignedIn => State == SignInState.SignedIn;
        public bool IsBusy => State == SignInState.SigningIn;

        /// <summary>Raised on the main thread whenever <see cref="State"/> changes.</summary>
        public event Action<SignInState> StateChanged;

        public string Status => State switch
        {
            SignInState.SigningIn => "Signing in...",
            SignInState.SignedIn => "Signed in as " + ShortId(PlayerId),
            SignInState.Failed => "Sign-in failed: " + Error,
            _ => "Not signed in",
        };

        /// <summary>Initializes services if needed and signs in. Safe to call again after a failure (Retry).</summary>
        public async Task SignInAsync()
        {
            if (IsBusy || IsSignedIn) return;
            SetState(SignInState.SigningIn);

            try
            {
                if (UnityServices.State == ServicesInitializationState.Uninitialized)
                {
                    var options = new InitializationOptions();
                    string profile = LocalProfile();
                    if (!string.IsNullOrEmpty(profile)) options.SetProfile(profile);
                    await UnityServices.InitializeAsync(options);
                }
                else
                {
                    while (UnityServices.State == ServicesInitializationState.Initializing) await Task.Yield();
                }

                IAuthenticationService auth = AuthenticationService.Instance;
                if (!auth.IsSignedIn) await auth.SignInAnonymouslyAsync();

                PlayerId = auth.PlayerId;
                Error = "";
                SetState(SignInState.SignedIn);
            }
            catch (Exception e)
            {
                // Network down, project not linked, or services disabled in the dashboard: offline still plays.
                Error = e.Message;
                Debug.LogWarning("Unity Gaming Services sign-in failed: " + e.Message);
                SetState(SignInState.Failed);
            }
        }

        private void SetState(SignInState next)
        {
            State = next;
            StateChanged?.Invoke(next);
        }

        /// <summary>
        /// Multiplayer Play Mode's virtual players share the main Editor's cached sign-in, which would give
        /// every window the same PlayerId. Each virtual player runs from its own Library/VP folder, so that
        /// folder name becomes its profile. The main Editor and builds use the default profile.
        /// </summary>
        private static string LocalProfile()
        {
#if UNITY_EDITOR
            if (CurrentPlayer.IsMainEditor) return null;
            string folder = System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(Application.dataPath));
            return SanitizeProfile("vp_" + folder);
#else
            return null;
#endif
        }

        private static string SanitizeProfile(string raw)
        {
            var chars = new System.Text.StringBuilder(MaxProfileLength);
            for (int i = 0; i < raw.Length && chars.Length < MaxProfileLength; i++)
            {
                char c = raw[i];
                if (char.IsLetterOrDigit(c) || c == '-' || c == '_') chars.Append(c);
            }
            return chars.ToString();
        }

        /// <summary>The first 8 characters of a player id, as players see it in the menus.</summary>
        public static string ShortId(string id) => string.IsNullOrEmpty(id) || id.Length <= 8 ? id : id.Substring(0, 8);
    }
}
