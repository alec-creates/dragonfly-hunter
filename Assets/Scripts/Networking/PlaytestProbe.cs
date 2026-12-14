using System;
using DragonflyHunter.Core;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Playtest diagnostics for this process: one <see cref="SessionLog"/> (species, lives, kills, FPS, disconnects)
    /// and one <see cref="ErrorLogCapture"/> fed from <see cref="Application.logMessageReceived"/>, both under
    /// <c>{persistentDataPath}/DragonflyHunter/Diagnostics/</c>. Created automatically and kept across scene loads.
    /// <see cref="LocalCombat"/> calls in at life start, on the local player's own kills, and at life end; the pause
    /// menu's Report a bug calls <see cref="CreateReport"/>. The probe owns the files; callers never touch them.
    /// A process starts solo. The first time it goes online the solo file is closed and a Host or Client file begins
    /// (the life in progress is re-announced there); later drops and reconnects in the same process are
    /// disconnect / rejoin lines in that file.
    /// </summary>
    public sealed class PlaytestProbe : MonoBehaviour
    {
        public const float FpsSampleSeconds = 10f;

        private static PlaytestProbe instance;
        private static int nextLifeId;

        /// <summary>Opens the report folder in the OS file browser. Play-mode checks turn this off.</summary>
        public static bool OpenFolders = true;

        private string root;
        private SessionLog sessions;
        private ErrorLogCapture errors;
        private SessionRole role;
        private bool wentOnline;
        private bool wasListening;
        private bool disconnected;

        private int lifeId;
        private SpeciesId lifeSpecies;
        private bool lifeOpen;

        private float fpsSeconds;
        private int fpsFrames;
        private bool recording;

        public static PlaytestProbe Instance => instance;
        /// <summary>The diagnostics root folder (sessions, errors.jsonl, feedback).</summary>
        public string LogsRoot => root;
        public string SessionFile => sessions != null ? sessions.FilePath : "";
        public SessionRole Role => role;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (instance != null) return;
            var go = new GameObject("PlaytestProbe");
            DontDestroyOnLoad(go);
            go.AddComponent<PlaytestProbe>();
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            root = DiagnosticsLayout.LogsRoot(Application.persistentDataPath);
            errors = new ErrorLogCapture(new ErrorLogOptions(DiagnosticsLayout.ErrorsFile(root)), new UtcClock());
            OpenSession(CurrentRole());
        }

        private void OnEnable() => Application.logMessageReceived += OnLog;

        private void OnDisable()
        {
            Application.logMessageReceived -= OnLog;
            if (instance != this) return;
            errors?.Flush();
            sessions?.Dispose(); // writes session_end
            sessions = null;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        // ---------- Calls from LocalCombat ----------

        /// <summary>A life starts (or Species Select changed the juvenile's species). Returns a life id unique in this process.</summary>
        public static int BeginLife(SpeciesId species)
        {
            int id = ++nextLifeId;
            if (instance != null) instance.OnBeginLife(id, species);
            return id;
        }

        /// <summary>The local player's own bite ate something. Only the biter's machine calls this.</summary>
        public static void RecordKill(int lifeId, SpeciesId victim, bool victimWasPlayer, int ecoPoints)
        {
            if (instance == null || instance.sessions == null) return;
            instance.sessions.RecordKill(lifeId, victim, victimWasPlayer, ecoPoints);
        }

        /// <summary>The life ended and was scored with <see cref="MarshStrikes.Score"/>; the log stores the same totals.</summary>
        public static void EndLife(LifeRecord record)
        {
            if (instance == null || record == null) return;
            if (instance.lifeOpen && instance.lifeId == record.BugId) instance.lifeOpen = false;
            if (instance.sessions != null) instance.sessions.EndLife(record, MarshStrikes.Score);
        }

        // ---------- Report a bug ----------

        /// <summary>
        /// Bundles the session logs, errors, build info and a system summary into a new feedback folder and zip,
        /// and opens the folder. Returns null if the probe is not running.
        /// </summary>
        public static FeedbackResult CreateReport(string playerNote)
        {
            if (instance == null) return null;
            instance.errors?.Flush();
            string summary = SystemInfo.operatingSystem + " / " + SystemInfo.graphicsDeviceName
                + " / " + SystemInfo.systemMemorySize + " MB / " + Application.version + " / " + instance.role;
            FeedbackResult report = FeedbackBundle.Create(new FeedbackRequest(
                instance.root, Application.streamingAssetsPath, summary, playerNote, DateTime.UtcNow));
            if (report != null && OpenFolders && !string.IsNullOrEmpty(report.FolderPath)) OpenFolder(report.FolderPath);
            return report;
        }

        /// <summary>Shows a folder in the OS file browser. No EditorUtility, so it works in a player build.</summary>
        public static void OpenFolder(string path)
        {
            try
            {
                if (Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor)
                    System.Diagnostics.Process.Start("explorer.exe", "\"" + path.Replace('/', '\\') + "\"");
                else
                    Application.OpenURL(new Uri(path).AbsoluteUri);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Dragonfly Hunter: couldn't open " + path + ": " + e.Message);
            }
        }

        // ---------- Internals ----------

        private void OnBeginLife(int id, SpeciesId species)
        {
            lifeId = id;
            lifeSpecies = species;
            lifeOpen = true;
            if (sessions == null) return;
            sessions.RecordSpecies(species);
            sessions.BeginLife(id, species);
        }

        private void Update()
        {
            TrackNetwork();

            // Frame time without allocation; one line every ten seconds.
            fpsSeconds += Time.unscaledDeltaTime;
            fpsFrames++;
            if (fpsSeconds >= FpsSampleSeconds)
            {
                if (sessions != null && fpsFrames > 0) sessions.RecordFps(fpsFrames / fpsSeconds, fpsFrames);
                fpsSeconds = 0f;
                fpsFrames = 0;
            }
        }

        private void TrackNetwork()
        {
            NetworkManager manager = NetworkManager.Singleton;
            bool listening = manager != null && manager.IsListening;
            if (listening == wasListening) return;
            wasListening = listening;

            if (listening)
            {
                if (!wentOnline)
                {
                    // The first time online: the solo file closes and this play session becomes a Host or Client one.
                    wentOnline = true;
                    OpenSession(CurrentRole());
                }
                else if (disconnected)
                {
                    sessions?.RecordRejoin();
                }
                disconnected = false;
                return;
            }

            if (!wentOnline) return;
            disconnected = true;
            string reason = manager != null && !string.IsNullOrEmpty(manager.DisconnectReason) ? manager.DisconnectReason : "Left the marsh";
            sessions?.RecordDisconnect(reason);
        }

        private void OpenSession(SessionRole next)
        {
            sessions?.Dispose();
            role = next;
            sessions = new SessionLog(new SessionLogOptions(DiagnosticsLayout.SessionsFolder(root)), new UtcClock());
            if (!sessions.Begin(new SessionStart(next, Application.streamingAssetsPath)))
            {
                Debug.LogWarning("Dragonfly Hunter: playtest session log could not start in " + root);
                return;
            }
            SaveLoadResult load = GameSession.Exists ? GameSession.Instance.LastLoad : null;
            if (load != null) sessions.RecordSaveLoad(load.Status, load.FoundVersion, load.Detail);
            if (!lifeOpen) return;
            sessions.RecordSpecies(lifeSpecies);
            sessions.BeginLife(lifeId, lifeSpecies);
        }

        private static SessionRole CurrentRole()
        {
            switch (NetSession.Role)
            {
                case WorldRole.Authority: return SessionRole.Host;
                case WorldRole.Remote: return SessionRole.Client;
                default: return SessionRole.Solo;
            }
        }

        private void OnLog(string message, string stackTrace, LogType type)
        {
            if (recording || errors == null) return;
            DiagnosticLogSeverity severity;
            switch (type)
            {
                case LogType.Error: severity = DiagnosticLogSeverity.Error; break;
                case LogType.Exception: severity = DiagnosticLogSeverity.Exception; break;
                case LogType.Assert: severity = DiagnosticLogSeverity.Assert; break;
                default: return;
            }
            recording = true; // a failure inside the sink must not log back into it
            try { errors.Record(severity, message, stackTrace); }
            finally { recording = false; }
        }
    }
}
