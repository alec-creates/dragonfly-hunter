using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Totals across session JSONL files, for reading after a playtest rather than during one.
    /// Kills are the <see cref="SessionEventKind.Kill"/> lines, grouped by victim species.
    /// Life length is the mean of <see cref="SessionEventKind.LifeEnd"/> durations.
    /// <see cref="DeathCause.None"/> is left out of the death list: that is how a life that laid eggs is closed, not a death.
    /// Eco-Points are the sum of <c>recapTotal</c>, which <see cref="SessionLog"/> copied from <see cref="LifeScoreRules"/>.
    /// </summary>
    public sealed class PlaytestStats
    {
        public const long MaxReadableFileBytes = 8L * 1024L * 1024L;

        private PlaytestStats(
            bool foundDirectory,
            int sessionCount,
            int lifeCount,
            double averageLifeSeconds,
            long totalRecapEcoPoints,
            bool hasFps,
            double averageFps,
            long fpsFrames,
            int skippedLines,
            int unreadableFiles,
            SpeciesKillCount[] kills,
            DeathCauseCount[] deaths)
        {
            FoundDirectory = foundDirectory;
            SessionCount = sessionCount;
            LifeCount = lifeCount;
            AverageLifeSeconds = averageLifeSeconds;
            TotalRecapEcoPoints = totalRecapEcoPoints;
            HasFps = hasFps;
            AverageFps = averageFps;
            FpsFrames = fpsFrames;
            SkippedLines = skippedLines;
            UnreadableFiles = unreadableFiles;
            KillsBySpecies = kills;
            DeathCauses = deaths;
        }

        public bool FoundDirectory { get; }
        public int SessionCount { get; }
        public int LifeCount { get; }
        public double AverageLifeSeconds { get; }
        public long TotalRecapEcoPoints { get; }
        public bool HasFps { get; }
        public double AverageFps { get; }
        public long FpsFrames { get; }
        public int SkippedLines { get; }
        public int UnreadableFiles { get; }
        public IReadOnlyList<SpeciesKillCount> KillsBySpecies { get; }
        public IReadOnlyList<DeathCauseCount> DeathCauses { get; }

        public static PlaytestStats Summarize(string sessionsDirectory)
        {
            if (string.IsNullOrWhiteSpace(sessionsDirectory))
                throw new ArgumentException("A sessions directory is required.", nameof(sessionsDirectory));
            if (!Directory.Exists(sessionsDirectory))
                return Empty(false);

            var totals = new Totals();
            string[] files;
            try
            {
                files = Directory.GetFiles(sessionsDirectory, "*.jsonl");
            }
            catch (Exception)
            {
                return Empty(true);
            }

            for (int i = 0; i < files.Length; i++) ReadFile(files[i], totals);
            totals.Kills.Sort(CompareKills);
            totals.Deaths.Sort(CompareDeaths);
            double averageLife = totals.Lives == 0 ? 0d : totals.LifeSeconds / totals.Lives;
            bool hasFps = totals.FpsFrames > 0;
            double averageFps = hasFps ? totals.FpsWeighted / totals.FpsFrames : 0d;
            return new PlaytestStats(
                true,
                totals.Sessions,
                totals.Lives,
                averageLife,
                totals.Recap,
                hasFps,
                averageFps,
                totals.FpsFrames,
                totals.Skipped,
                totals.Unreadable,
                totals.Kills.ToArray(),
                totals.Deaths.ToArray());
        }

        public string Format()
        {
            var text = new StringBuilder(256);
            Line(text, "Sessions", SessionCount.ToString(CultureInfo.InvariantCulture));
            Line(text, "Lives", LifeCount.ToString(CultureInfo.InvariantCulture));
            if (LifeCount == 0) Line(text, "Average life", "n/a");
            else Line(text, "Average life", AverageLifeSeconds.ToString("0.###", CultureInfo.InvariantCulture) + "s");
            Line(text, "Eco-Points (recap)", TotalRecapEcoPoints.ToString(CultureInfo.InvariantCulture));
            if (!HasFps) Line(text, "Average FPS", "n/a");
            else
            {
                Line(text, "Average FPS", AverageFps.ToString("0.#", CultureInfo.InvariantCulture)
                    + " (" + FpsFrames.ToString(CultureInfo.InvariantCulture) + " frames)");
            }
            text.Append("Kills:\n");
            if (KillsBySpecies.Count == 0) text.Append("  none\n");
            for (int i = 0; i < KillsBySpecies.Count; i++)
            {
                SpeciesKillCount row = KillsBySpecies[i];
                text.Append("  ").Append(row.Species).Append(": ").Append(row.Kills.ToString(CultureInfo.InvariantCulture)).Append('\n');
            }
            text.Append("Deaths:\n");
            if (DeathCauses.Count == 0) text.Append("  none\n");
            for (int i = 0; i < DeathCauses.Count; i++)
            {
                DeathCauseCount row = DeathCauses[i];
                text.Append("  ").Append(row.Cause).Append(": ").Append(row.Count.ToString(CultureInfo.InvariantCulture)).Append('\n');
            }
            if (SkippedLines > 0 || UnreadableFiles > 0)
            {
                Line(text, "Skipped lines", SkippedLines.ToString(CultureInfo.InvariantCulture));
                Line(text, "Unreadable files", UnreadableFiles.ToString(CultureInfo.InvariantCulture));
            }
            return text.ToString();
        }

        private static PlaytestStats Empty(bool foundDirectory)
        {
            return new PlaytestStats(
                foundDirectory,
                0,
                0,
                0d,
                0L,
                false,
                0d,
                0L,
                0,
                0,
                Array.Empty<SpeciesKillCount>(),
                Array.Empty<DeathCauseCount>());
        }

        private static void ReadFile(string path, Totals totals)
        {
            try
            {
                if (new FileInfo(path).Length > MaxReadableFileBytes)
                {
                    totals.Unreadable++;
                    return;
                }
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(stream, Encoding.UTF8, true))
                {
                    string line;
                    bool tooLong;
                    while (DiagnosticFiles.TryReadBoundedLine(reader, DiagnosticJson.MaxChars, out line, out tooLong))
                    {
                        if (tooLong || line == null)
                        {
                            totals.Skipped++;
                            continue;
                        }
                        if (line.Length == 0) continue;
                        if (!DiagnosticJson.TryParse(line, out DiagnosticJson.Document document))
                        {
                            totals.Skipped++;
                            continue;
                        }
                        Apply(document, totals);
                    }
                }
            }
            catch (Exception)
            {
                totals.Unreadable++;
            }
        }

        private static void Apply(DiagnosticJson.Document document, Totals totals)
        {
            if (!document.TryGetString(SessionEventFields.Kind, out string kind)) return;
            switch (kind)
            {
                case SessionEventKind.SessionStart:
                    totals.Sessions++;
                    return;
                case SessionEventKind.Kill:
                    SpeciesId species;
                    if (document.TryGetString(SessionEventFields.VictimSpecies, out string victim) && TrySpecies(victim, out species))
                        AddKill(totals.Kills, species);
                    return;
                case SessionEventKind.LifeEnd:
                    double seconds;
                    if (document.TryGetDouble(SessionEventFields.SecondsAlive, out seconds)
                        && !double.IsNaN(seconds) && !double.IsInfinity(seconds) && seconds >= 0d)
                    {
                        totals.Lives++;
                        totals.LifeSeconds += seconds;
                    }
                    DeathCause cause;
                    if (document.TryGetString(SessionEventFields.Cause, out string causeName)
                        && TryCause(causeName, out cause)
                        && cause != DeathCause.None)
                        AddDeath(totals.Deaths, cause);
                    int recap;
                    if (document.TryGetInt(SessionEventFields.RecapTotal, out recap) && recap > 0)
                        totals.Recap += recap;
                    return;
                case SessionEventKind.Fps:
                    double fps;
                    int samples;
                    if (document.TryGetDouble(SessionEventFields.AverageFps, out fps)
                        && document.TryGetInt(SessionEventFields.FpsSamples, out samples)
                        && samples > 0
                        && !double.IsNaN(fps) && !double.IsInfinity(fps)
                        && fps >= 0d && fps <= 10000d)
                    {
                        totals.FpsWeighted += fps * samples;
                        totals.FpsFrames += samples;
                    }
                    return;
            }
        }

        private static void AddKill(List<SpeciesKillCount> kills, SpeciesId species)
        {
            for (int i = 0; i < kills.Count; i++)
            {
                if (kills[i].Species != species) continue;
                int count = kills[i].Kills;
                if (count < int.MaxValue) count++;
                kills[i] = new SpeciesKillCount(species, count);
                return;
            }
            kills.Add(new SpeciesKillCount(species, 1));
        }

        private static void AddDeath(List<DeathCauseCount> deaths, DeathCause cause)
        {
            for (int i = 0; i < deaths.Count; i++)
            {
                if (deaths[i].Cause != cause) continue;
                int count = deaths[i].Count;
                if (count < int.MaxValue) count++;
                deaths[i] = new DeathCauseCount(cause, count);
                return;
            }
            deaths.Add(new DeathCauseCount(cause, 1));
        }

        private static int CompareKills(SpeciesKillCount a, SpeciesKillCount b)
        {
            int byCount = b.Kills.CompareTo(a.Kills);
            if (byCount != 0) return byCount;
            return string.CompareOrdinal(a.Species.ToString(), b.Species.ToString());
        }

        private static int CompareDeaths(DeathCauseCount a, DeathCauseCount b)
        {
            int byCount = b.Count.CompareTo(a.Count);
            if (byCount != 0) return byCount;
            return string.CompareOrdinal(a.Cause.ToString(), b.Cause.ToString());
        }

        private static bool TrySpecies(string text, out SpeciesId species)
        {
            species = default;
            if (string.IsNullOrEmpty(text)) return false;
            if (!Enum.TryParse(text, false, out species)) return false;
            return Enum.IsDefined(typeof(SpeciesId), species);
        }

        private static bool TryCause(string text, out DeathCause cause)
        {
            cause = default;
            if (string.IsNullOrEmpty(text)) return false;
            if (!Enum.TryParse(text, false, out cause)) return false;
            return Enum.IsDefined(typeof(DeathCause), cause);
        }

        private static void Line(StringBuilder text, string label, string value)
        {
            text.Append(label).Append(": ").Append(value).Append('\n');
        }

        private sealed class Totals
        {
            public int Sessions;
            public int Lives;
            public double LifeSeconds;
            public long Recap;
            public double FpsWeighted;
            public long FpsFrames;
            public int Skipped;
            public int Unreadable;
            public readonly List<SpeciesKillCount> Kills = new List<SpeciesKillCount>();
            public readonly List<DeathCauseCount> Deaths = new List<DeathCauseCount>();
        }
    }
}
