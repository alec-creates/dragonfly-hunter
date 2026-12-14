using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Append-only JSONL for one play session. Each call writes one line and returns; none of these methods
    /// belong in a per-frame Update, because each one allocates the line it writes.
    /// Eco-Points on a life end come from <see cref="LifeScoreRules.Score"/>, the same call as the death screen.
    /// A disk error or a full file returns false and does not throw, so a logging failure cannot take down a life.
    /// </summary>
    public sealed class SessionLog : IDisposable
    {
        private const int MaxReasonChars = 240;

        private readonly SessionLogOptions options;
        private readonly IDiagnosticClock clock;
        private readonly object sync = new object();
        private readonly StringBuilder line = new StringBuilder(384);

        private StreamWriter writer;
        private HashSet<int> endedLives;
        private string sessionId = "";
        private string filePath = "";
        private bool started;
        private bool disposed;

        public SessionLog(SessionLogOptions options, IDiagnosticClock clock)
        {
            if (options == null) throw new ArgumentNullException(nameof(options));
            if (clock == null) throw new ArgumentNullException(nameof(clock));
            this.options = options;
            this.clock = clock;
        }

        public bool IsOpen
        {
            get { lock (sync) return writer != null; }
        }

        public string SessionId
        {
            get { lock (sync) return sessionId; }
        }

        public string FilePath
        {
            get { lock (sync) return filePath ?? ""; }
        }

        public bool Begin(SessionStart start)
        {
            if (start == null) throw new ArgumentNullException(nameof(start));
            lock (sync)
            {
                if (disposed || started) return false;
                try
                {
                    Directory.CreateDirectory(options.DirectoryPath);
                    PruneOldSessions(options);
                    sessionId = Guid.NewGuid().ToString("N").Substring(0, 8);
                    filePath = UniquePath(options.DirectoryPath, Now());
                    var stream = new FileStream(filePath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
                    writer = new StreamWriter(stream, DiagnosticFiles.Utf8)
                    {
                        NewLine = "\n",
                        AutoFlush = true,
                    };
                }
                catch (Exception)
                {
                    CloseWriter();
                    DiagnosticFiles.TryDelete(filePath);
                    filePath = "";
                    sessionId = "";
                    return false;
                }

                if (!WriteSessionStart(start))
                {
                    CloseWriter();
                    DiagnosticFiles.TryDelete(filePath);
                    filePath = "";
                    sessionId = "";
                    return false;
                }

                started = true;
                return true;
            }
        }

        /// <summary>How the save loaded this launch, so a bug report shows when a save was upgraded, reset, or backed up.</summary>
        public bool RecordSaveLoad(SaveLoadStatus status, int foundVersion, string detail)
        {
            lock (sync)
            {
                if (writer == null || !Defined(status)) return false;
                StartLine(SessionEventKind.SaveLoad);
                DiagnosticJson.AddString(line, SessionEventFields.SaveStatus, status.ToString());
                DiagnosticJson.AddInt(line, SessionEventFields.SaveVersion, foundVersion);
                DiagnosticJson.AddString(line, SessionEventFields.Detail, OneLine(detail, MaxReasonChars));
                return Append();
            }
        }

        public bool RecordSpecies(SpeciesId species)
        {
            lock (sync)
            {
                if (!OpenAndDefined(species)) return false;
                StartLine(SessionEventKind.SpeciesPicked);
                DiagnosticJson.AddString(line, SessionEventFields.Species, species.ToString());
                return Append();
            }
        }

        public bool BeginLife(int lifeId, SpeciesId species)
        {
            lock (sync)
            {
                if (!OpenAndDefined(species)) return false;
                StartLine(SessionEventKind.LifeStart);
                DiagnosticJson.AddInt(line, SessionEventFields.LifeId, lifeId);
                DiagnosticJson.AddString(line, SessionEventFields.Species, species.ToString());
                return Append();
            }
        }

        public bool RecordKill(int lifeId, SpeciesId victimSpecies, bool victimWasPlayer, int ecoPoints)
        {
            lock (sync)
            {
                if (!OpenAndDefined(victimSpecies)) return false;
                StartLine(SessionEventKind.Kill);
                DiagnosticJson.AddInt(line, SessionEventFields.LifeId, lifeId);
                DiagnosticJson.AddString(line, SessionEventFields.VictimSpecies, victimSpecies.ToString());
                DiagnosticJson.AddBool(line, SessionEventFields.VictimWasPlayer, victimWasPlayer);
                DiagnosticJson.AddInt(line, SessionEventFields.EcoPoints, ecoPoints > 0 ? ecoPoints : 0);
                return Append();
            }
        }

        public bool EndLife(LifeRecord life, LifeScoreConfig scoreConfig)
        {
            if (life == null) throw new ArgumentNullException(nameof(life));
            if (scoreConfig == null) throw new ArgumentNullException(nameof(scoreConfig));
            LifeScoreBreakdown score = LifeScoreRules.Score(life, scoreConfig);
            lock (sync)
            {
                if (writer == null) return false;
                if (endedLives != null && endedLives.Contains(life.BugId)) return false;
                if (endedLives == null) endedLives = new HashSet<int>();
                endedLives.Add(life.BugId);

                StartLine(SessionEventKind.LifeEnd);
                DiagnosticJson.AddInt(line, SessionEventFields.LifeId, life.BugId);
                DiagnosticJson.AddString(line, SessionEventFields.Species, Defined(life.Species) ? life.Species.ToString() : "");
                DiagnosticJson.AddBool(line, SessionEventFields.WasPlayer, life.WasPlayer);
                DiagnosticJson.AddBool(line, SessionEventFields.IsComplete, life.IsComplete);
                DiagnosticJson.AddDouble(line, SessionEventFields.SecondsAlive, FiniteSeconds(life.SecondsAlive));
                DiagnosticJson.AddString(line, SessionEventFields.Cause, Defined(life.Cause) ? life.Cause.ToString() : DeathCause.None.ToString());
                DiagnosticJson.AddBool(line, SessionEventFields.HasKiller, life.HasKiller);
                if (life.HasKiller && Defined(life.KillerSpecies))
                {
                    DiagnosticJson.AddString(line, SessionEventFields.KillerSpecies, life.KillerSpecies.ToString());
                    DiagnosticJson.AddBool(line, SessionEventFields.KillerWasPlayer, life.KillerWasPlayer);
                    DiagnosticJson.AddInt(line, SessionEventFields.KillerLineageId, life.KillerLineageId);
                }
                DiagnosticJson.AddInt(line, SessionEventFields.NpcPreyEaten, NonNegative(life.NpcPreyEaten));
                DiagnosticJson.AddInt(line, SessionEventFields.PlayerPreyEaten, NonNegative(life.PlayerPreyEaten));
                DiagnosticJson.AddInt(line, SessionEventFields.PvpKills, NonNegative(life.PvpKills));
                DiagnosticJson.AddInt(line, SessionEventFields.BankAtDeath, score.BankAtDeath);
                DiagnosticJson.AddInt(line, SessionEventFields.AlreadyBanked, score.AlreadyBanked);
                DiagnosticJson.AddInt(line, SessionEventFields.RecapTotal, score.RecapTotal);
                if (Append()) return true;
                endedLives.Remove(life.BugId);
                return false;
            }
        }

        public bool RecordDisconnect(string reason)
        {
            lock (sync)
            {
                if (writer == null) return false;
                StartLine(SessionEventKind.Disconnect);
                DiagnosticJson.AddString(line, SessionEventFields.Reason, OneLine(reason, MaxReasonChars));
                return Append();
            }
        }

        public bool RecordRejoin()
        {
            lock (sync)
            {
                if (writer == null) return false;
                StartLine(SessionEventKind.Rejoin);
                return Append();
            }
        }

        public bool RecordFps(float averageFps, int sampleCount)
        {
            lock (sync)
            {
                if (writer == null) return false;
                if (sampleCount < 1 || sampleCount > 1000000) return false;
                if (float.IsNaN(averageFps) || float.IsInfinity(averageFps) || averageFps < 0f || averageFps > 10000f)
                    return false;
                StartLine(SessionEventKind.Fps);
                DiagnosticJson.AddDouble(line, SessionEventFields.AverageFps, averageFps);
                DiagnosticJson.AddInt(line, SessionEventFields.FpsSamples, sampleCount);
                return Append();
            }
        }

        public bool End()
        {
            lock (sync) return EndUnlocked();
        }

        public void Dispose()
        {
            lock (sync)
            {
                if (disposed) return;
                disposed = true;
                EndUnlocked();
            }
        }

        private bool EndUnlocked()
        {
            if (writer == null) return false;
            StartLine(SessionEventKind.SessionEnd);
            bool wrote = Append();
            CloseWriter();
            return wrote;
        }

        private bool WriteSessionStart(SessionStart start)
        {
            string buildPath = DiagnosticsLayout.BuildInfoFile(start.StreamingAssetsDirectory);
            BuildStamp stamp = buildPath.Length == 0 ? BuildStamp.Missing : BuildStamp.ReadFile(buildPath);
            StartLine(SessionEventKind.SessionStart);
            DiagnosticJson.AddString(line, SessionEventFields.Role, start.Role.ToString());
            DiagnosticJson.AddBool(line, SessionEventFields.BuildFound, stamp.Found);
            DiagnosticJson.AddString(line, SessionEventFields.BuildVersion, stamp.PlaytestVersion);
            DiagnosticJson.AddString(line, SessionEventFields.BuildLabel, stamp.Label);
            DiagnosticJson.AddString(line, SessionEventFields.BuildCommit, stamp.Commit);
            DiagnosticJson.AddBool(line, SessionEventFields.Development, stamp.Development);
            return Append();
        }

        private void StartLine(string kind)
        {
            DiagnosticJson.Begin(line);
            DiagnosticJson.AddString(line, SessionEventFields.Time, Timestamp(Now()));
            DiagnosticJson.AddString(line, SessionEventFields.Kind, kind);
            DiagnosticJson.AddString(line, SessionEventFields.SessionId, sessionId);
        }

        private bool Append()
        {
            if (writer == null) return false;
            string text = DiagnosticJson.End(line);
            try
            {
                writer.Flush();
                int bytes = DiagnosticFiles.Utf8.GetByteCount(text) + 1;
                if (writer.BaseStream.Length > options.MaxSessionBytes - bytes) return false;
                writer.WriteLine(text);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private bool OpenAndDefined(SpeciesId species)
        {
            return writer != null && Defined(species);
        }

        private DateTime Now()
        {
            DateTime now = clock.UtcNow;
            if (now.Kind == DateTimeKind.Local) return now.ToUniversalTime();
            if (now.Kind == DateTimeKind.Unspecified) return DateTime.SpecifyKind(now, DateTimeKind.Utc);
            return now;
        }

        private string UniquePath(string directory, DateTime utc)
        {
            string stamp = utc.ToString("yyyyMMdd'T'HHmmssfff'Z'", CultureInfo.InvariantCulture);
            string path = Path.Combine(directory, stamp + "-" + sessionId + ".jsonl");
            int suffix = 2;
            while (File.Exists(path) && suffix < 1000)
            {
                path = Path.Combine(directory, stamp + "-" + sessionId + "-" + suffix.ToString(CultureInfo.InvariantCulture) + ".jsonl");
                suffix++;
            }
            return path;
        }

        private static void PruneOldSessions(SessionLogOptions options)
        {
            string[] files;
            try
            {
                files = Directory.GetFiles(options.DirectoryPath, "*.jsonl");
            }
            catch (Exception)
            {
                return;
            }
            Array.Sort(files, StringComparer.Ordinal);
            long bytesForOld = options.MaxTotalBytes - options.MaxSessionBytes;
            int slotsForOld = options.MaxSessions - 1;
            var keep = new bool[files.Length];
            int kept = 0;
            long bytes = 0;
            for (int i = files.Length - 1; i >= 0; i--)
            {
                long length;
                try { length = new FileInfo(files[i]).Length; }
                catch (Exception) { length = long.MaxValue; }
                if (kept >= slotsForOld || length > bytesForOld - bytes)
                {
                    keep[i] = false;
                    continue;
                }
                keep[i] = true;
                kept++;
                bytes += length;
            }
            for (int i = 0; i < files.Length; i++)
            {
                if (keep[i]) continue;
                try { File.Delete(files[i]); }
                catch (Exception) { }
            }
        }

        private void CloseWriter()
        {
            StreamWriter current = writer;
            writer = null;
            if (current == null) return;
            try { current.Dispose(); }
            catch (Exception) { }
        }

        private static string Timestamp(DateTime utc) =>
            utc.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

        private static double FiniteSeconds(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds <= 0f) return 0d;
            return seconds;
        }

        private static int NonNegative(int value) => value > 0 ? value : 0;

        private static bool Defined<T>(T value) where T : struct => Enum.IsDefined(typeof(T), value);

        private static string OneLine(string value, int max)
        {
            if (string.IsNullOrEmpty(value) || max < 1) return "";
            var builder = new StringBuilder(Math.Min(value.Length, max));
            for (int i = 0; i < value.Length && builder.Length < max; i++)
            {
                char c = value[i];
                if (c == '\n' || c == '\r' || c == '\t') builder.Append(' ');
                else if (!char.IsControl(c)) builder.Append(c);
            }
            return builder.ToString();
        }
    }
}
