using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// Windows player for the itch.io playtest. Menus build and zip; <c>tools/release.ps1</c> calls the
    /// batch entry points and uploads the folder with butler. Version text lives in <c>tools/version.txt</c>.
    /// The player reads <c>StreamingAssets/build-info.json</c> (see RELEASING.md). This does not edit scenes.
    /// </summary>
    public static class ReleaseBuild
    {
        const string LogPrefix = "Dragonfly Hunter release:";
        const string ReleaseMenu = "Dragonfly Hunter/Build/Windows (Release)";
        const string DevelopmentMenu = "Dragonfly Hunter/Build/Windows (Development)";
        const string BumpPatchMenu = "Dragonfly Hunter/Build/Bump Patch Version";
        const string BumpMinorMenu = "Dragonfly Hunter/Build/Bump Minor Version";
        const string BumpMajorMenu = "Dragonfly Hunter/Build/Bump Major Version";

        public const string BuildInfoFileName = "build-info.json";

        public static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        public static string VersionFilePath => Path.Combine(RepoRoot, "tools", "version.txt");

        static string LastBuildPath => Path.Combine(RepoRoot, "Builds", "Windows", "last-build.json");

        [MenuItem(ReleaseMenu, priority = 200)]
        public static void BuildWindowsRelease() => Entry(development: false);

        [MenuItem(DevelopmentMenu, priority = 201)]
        public static void BuildWindowsDevelopment() => Entry(development: true);

        [MenuItem(BumpPatchMenu, priority = 220)]
        static void BumpPatch() => Bump(ReleaseVersion.Part.Patch);

        [MenuItem(BumpMinorMenu, priority = 221)]
        static void BumpMinor() => Bump(ReleaseVersion.Part.Minor);

        [MenuItem(BumpMajorMenu, priority = 222)]
        static void BumpMajor() => Bump(ReleaseVersion.Part.Major);

        [MenuItem(ReleaseMenu, true)]
        [MenuItem(DevelopmentMenu, true)]
        [MenuItem(BumpPatchMenu, true)]
        [MenuItem(BumpMinorMenu, true)]
        [MenuItem(BumpMajorMenu, true)]
        static bool ValidateMenus() => !EditorApplication.isPlayingOrWillChangePlaymode;

        static void Entry(bool development)
        {
            try
            {
                string summary = Run(development);
                Debug.Log(LogPrefix + "\n" + summary);
                if (Application.isBatchMode)
                    EditorApplication.Exit(0);
                else
                    EditorUtility.DisplayDialog("Windows build finished", summary, "OK");
            }
            catch (ReleaseStop stop)
            {
                if (stop.ShowDialog && !Application.isBatchMode)
                    EditorUtility.DisplayDialog("Dragonfly Hunter", stop.Message, "OK");
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
            }
            catch (Exception ex)
            {
                Debug.LogError(LogPrefix + " failed.\n" + ex);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                else
                    EditorUtility.DisplayDialog("Windows build failed", ex.Message, "OK");
            }
        }

        static string Run(bool development)
        {
            ReleaseVersion.Number version = ReleaseVersion.ReadFile(VersionFilePath);
            GitInfo git = ReadGit();
            string[] scenes = EnabledScenes();
            ConfirmStartupScene(scenes[0]);
            EnsureWindowsTarget();

            string playerVersion = ReleaseVersion.PlayerVersion(version, development);
            string folder = ReleaseVersion.FolderName(version, development, git.Commit, git.Dirty);
            string label = ReleaseVersion.Label(version, development, git.Commit, git.Dirty);
            string product = ProductFileName();
            string outputDir = Path.Combine(RepoRoot, "Builds", "Windows", folder);
            string zipPath = Path.Combine(RepoRoot, "Builds", "Windows", product + "-" + folder + ".zip");
            string exePath = Path.Combine(outputDir, product + ".exe");

            bool progress = !Application.isBatchMode;
            try
            {
                PrepareOutput(outputDir, zipPath);
                if (progress)
                    EditorUtility.DisplayProgressBar("Dragonfly Hunter", "Building " + label + "...", 0.4f);

                string buildInfoPath;
                using (var guard = new ProjectSettingsGuard())
                {
                    // Friends only meet on Application.version. Stamp the player, then put ProjectSettings back
                    // so this build does not leave a git change. tools/release.ps1 restores the file again after Unity quits.
                    guard.Stamp(playerVersion);
                    BuildPlayer(scenes, exePath, development);
                    buildInfoPath = WriteBuildInfo(outputDir, product, version, playerVersion, label, git, development);
                    ZipDirectory(outputDir, zipPath);
                    WriteLastBuild(outputDir, zipPath, version, playerVersion, label, git, development, buildInfoPath);
                }

                return Summary(label, playerVersion, outputDir, zipPath, buildInfoPath, scenes[0], git.Dirty);
            }
            catch (Exception ex)
            {
                // A failed Unity build should not leave a half player that push could upload.
                // If the exe exists, the player got far enough to keep for inspection.
                if (!File.Exists(exePath))
                {
                    TryDeleteFile(zipPath);
                    TryDeleteDirectory(outputDir);
                    ClearLastBuildIfPointsAt(outputDir);
                }
                else
                    Debug.LogWarning(LogPrefix + " player files remain at " + outputDir + " but the build did not finish (" + ex.Message + ").");
                throw;
            }
            finally
            {
                if (progress)
                    EditorUtility.ClearProgressBar();
            }
        }

        static void Bump(ReleaseVersion.Part part)
        {
            ReleaseVersion.Number current = ReleaseVersion.ReadFile(VersionFilePath);
            ReleaseVersion.Number next = ReleaseVersion.Bump(current, part);
            if (!EditorUtility.DisplayDialog(
                    "Bump version",
                    "Change tools/version.txt from " + current + " to " + next + "?\n\nThe next Windows build will use " +
                    next + ". Friends on the old number will not see that build in Quick Play.",
                    "Bump",
                    "Cancel"))
                return;

            ReleaseVersion.WriteFile(VersionFilePath, next);
            Debug.Log(LogPrefix + " version is now " + next + ".");
        }

        static void ConfirmStartupScene(string first)
        {
            if (IsStartupScene(first))
                return;

            string message = "The player will start in " + first +
                             " because it is the first enabled scene in File > Build Settings. For a friends playtest, put MainMenu first (Dragonfly Hunter > Build Main Menu Scene does that).";
            if (Application.isBatchMode)
            {
                Debug.LogWarning(LogPrefix + " startup scene is '" + first + "'. " + message);
                return;
            }

            if (!EditorUtility.DisplayDialog("Startup scene", message + " Build anyway?", "Build anyway", "Cancel"))
                throw new ReleaseStop("Build cancelled.", showDialog: false);
        }

        static void EnsureWindowsTarget()
        {
            if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.StandaloneWindows64)
                return;

            if (Application.isBatchMode)
            {
                throw new InvalidOperationException(
                    "The active build target is " + EditorUserBuildSettings.activeBuildTarget +
                    ", not Windows 64. Run Unity with -buildTarget Win64. tools/release.ps1 does this.");
            }

            // Switching reimports on the next editor tick, so this click cannot build yet.
            // Batch mode cannot switch at all; the command line has to select Win64 before scripts run.
            bool switched = EditorUserBuildSettings.SwitchActiveBuildTarget(NamedBuildTarget.Standalone, BuildTarget.StandaloneWindows64);
            if (!switched)
                throw new InvalidOperationException("Could not switch the build target to Windows 64.");

            throw new ReleaseStop(
                "The editor was on another platform, so the build target is now Windows 64. Unity needs to reimport. When that finishes, run Dragonfly Hunter > Build > Windows again.",
                showDialog: true);
        }

        static void BuildPlayer(string[] scenes, string exePath, bool development)
        {
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = development
                    ? BuildOptions.Development | BuildOptions.AllowDebugging
                    : BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report == null || report.summary.result != BuildResult.Succeeded)
            {
                string result = report == null ? "no report" : report.summary.result.ToString();
                int errors = report == null ? 0 : report.summary.totalErrors;
                throw new InvalidOperationException(
                    "Unity did not finish the Windows player (" + result + ", " + errors +
                    " errors). See the Console, or Builds/unity-editor.log when using tools/release.ps1.");
            }

            if (!File.Exists(exePath))
                throw new InvalidOperationException("Build reported success but did not write " + exePath + ".");
        }

        static string WriteBuildInfo(
            string outputDir,
            string product,
            ReleaseVersion.Number version,
            string playerVersion,
            string label,
            GitInfo git,
            bool development)
        {
            string dataDir = FindDataDirectory(outputDir, product);
            string streaming = Path.Combine(dataDir, "StreamingAssets");
            Directory.CreateDirectory(streaming);
            string path = Path.Combine(streaming, BuildInfoFileName);

            var stamp = new BuildInfoStamp
            {
                version = version.ToString(),
                playerVersion = playerVersion,
                commit = git.Commit ?? "",
                dirty = git.Dirty,
                label = label,
                platform = "StandaloneWindows64",
                development = development,
                builtAtUtc = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
            };
            // Public fields because JsonUtility ignores properties. RELEASING.md is the contract.
            File.WriteAllText(path, JsonUtility.ToJson(stamp, true) + "\n", new UTF8Encoding(false));
            return path;
        }

        static void WriteLastBuild(
            string outputDir,
            string zipPath,
            ReleaseVersion.Number version,
            string playerVersion,
            string label,
            GitInfo git,
            bool development,
            string buildInfoPath)
        {
            var pointer = new LastBuildStamp
            {
                outputDir = Forward(outputDir),
                zipPath = Forward(zipPath),
                version = version.ToString(),
                playerVersion = playerVersion,
                label = label,
                commit = git.Commit ?? "",
                dirty = git.Dirty,
                development = development,
                buildInfoPath = Forward(buildInfoPath),
            };
            string directory = Path.GetDirectoryName(LastBuildPath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);
            File.WriteAllText(LastBuildPath, JsonUtility.ToJson(pointer, true) + "\n", new UTF8Encoding(false));
        }

        static string Summary(string label, string playerVersion, string outputDir, string zipPath, string buildInfoPath, string startup, bool dirty)
        {
            var text = new StringBuilder();
            text.Append("Version ").Append(label).Append('\n');
            text.Append("Player version (Application.version): ").Append(playerVersion).Append('\n');
            text.Append("Folder: ").Append(outputDir).Append('\n');
            text.Append("Zip: ").Append(zipPath).Append('\n');
            text.Append("Stamp: ").Append(buildInfoPath).Append('\n');
            text.Append("Startup scene: ").Append(startup).Append('\n');
            text.Append("Project Settings were left on their previous version. Do not commit a ProjectSettings change from this build.");
            if (dirty)
                text.Append("\nGit had uncommitted changes. tools/release.ps1 will refuse to upload this folder until you commit and rebuild, or pass -AllowDirty.");
            return text.ToString();
        }

        static string[] EnabledScenes()
        {
            EditorBuildSettingsScene[] configured = EditorBuildSettings.scenes;
            var scenes = new List<string>();
            if (configured != null)
            {
                for (int i = 0; i < configured.Length; i++)
                {
                    EditorBuildSettingsScene scene = configured[i];
                    if (scene == null || !scene.enabled || string.IsNullOrEmpty(scene.path))
                        continue;
                    string absolute = Path.Combine(RepoRoot, scene.path);
                    if (!File.Exists(absolute))
                        throw new InvalidOperationException("Enabled scene is missing on disk: " + scene.path);
                    scenes.Add(scene.path);
                }
            }

            if (scenes.Count == 0)
                throw new InvalidOperationException(
                    "No enabled scenes in File > Build Settings. Enable MainMenu and MarshRun, with MainMenu first, before a friends build.");
            return scenes.ToArray();
        }

        /// <summary>The player should start on the main menu (or, before it existed, straight in MarshRun).</summary>
        static bool IsStartupScene(string scenePath)
        {
            string path = scenePath.Replace('\\', '/');
            return path.EndsWith("/MainMenu.unity", StringComparison.OrdinalIgnoreCase) ||
                   path.EndsWith("/MarshRun.unity", StringComparison.OrdinalIgnoreCase);
        }

        static void PrepareOutput(string outputDir, string zipPath)
        {
            string parent = Path.GetDirectoryName(outputDir);
            if (!string.IsNullOrEmpty(parent))
                Directory.CreateDirectory(parent);
            ClearLastBuildIfPointsAt(outputDir);
            if (Directory.Exists(outputDir))
            {
                try
                {
                    Directory.Delete(outputDir, true);
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException(
                        "Could not replace " + outputDir + ". Close the game if it is still running, then build again. " + ex.Message);
                }
            }

            if (File.Exists(zipPath))
                File.Delete(zipPath);
            Directory.CreateDirectory(outputDir);
        }

        static void ClearLastBuildIfPointsAt(string outputDir)
        {
            if (!File.Exists(LastBuildPath))
                return;
            string json = File.ReadAllText(LastBuildPath).Replace("\\\\", "/").Replace('\\', '/');
            if (json.IndexOf(Forward(outputDir), StringComparison.OrdinalIgnoreCase) >= 0)
                File.Delete(LastBuildPath);
        }

        static string FindDataDirectory(string outputDir, string product)
        {
            string expected = Path.Combine(outputDir, product + "_Data");
            if (Directory.Exists(expected))
                return expected;

            string[] dirs = Directory.GetDirectories(outputDir, "*_Data");
            if (dirs.Length == 1)
                return dirs[0];
            throw new InvalidOperationException("Could not find the player data folder in " + outputDir + ".");
        }

        static string ProductFileName()
        {
            string product = PlayerSettings.productName;
            if (string.IsNullOrWhiteSpace(product))
                product = "dragonfly-hunter";
            return SanitizeFileName(product.Trim());
        }

        static string SanitizeFileName(string name)
        {
            char[] invalid = Path.GetInvalidFileNameChars();
            var buffer = new StringBuilder(name.Length);
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                bool bad = false;
                for (int j = 0; j < invalid.Length; j++)
                {
                    if (invalid[j] == c)
                    {
                        bad = true;
                        break;
                    }
                }
                buffer.Append(bad ? '_' : c);
            }

            string result = buffer.ToString().Trim();
            return result.Length == 0 ? "dragonfly-hunter" : result;
        }

        static void ZipDirectory(string sourceDir, string zipPath)
        {
            if (File.Exists(zipPath))
                File.Delete(zipPath);

            string root = Path.GetFullPath(sourceDir);
            char sep = Path.DirectorySeparatorChar;
            if (root[root.Length - 1] != sep)
                root += sep;

            using (var stream = new FileStream(zipPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                string[] files = Directory.GetFiles(root, "*", SearchOption.AllDirectories);
                for (int i = 0; i < files.Length; i++)
                {
                    string full = Path.GetFullPath(files[i]);
                    if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                        continue;
                    string entryName = full.Substring(root.Length).Replace('\\', '/');
                    ZipArchiveEntry entry = archive.CreateEntry(entryName, System.IO.Compression.CompressionLevel.Optimal);
                    entry.LastWriteTime = File.GetLastWriteTime(full);
                    using (Stream entryStream = entry.Open())
                    using (var input = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    {
                        input.CopyTo(entryStream);
                    }
                }
            }
        }

        static GitInfo ReadGit()
        {
            var info = new GitInfo();
            if (!TryGit("rev-parse --short=7 HEAD", out string hash))
            {
                Debug.LogWarning(LogPrefix + " git is not available. The build label will not include a commit hash.");
                return info;
            }

            hash = hash.Trim();
            if (!ReleaseVersion.IsGitHash(hash))
            {
                Debug.LogWarning(LogPrefix + " unexpected git revision '" + hash + "'. The label will not include a commit hash.");
                return info;
            }

            info.Commit = hash;
            if (TryGit("status --porcelain", out string status))
                info.Dirty = status.Trim().Length > 0;
            if (info.Dirty)
                Debug.LogWarning(LogPrefix + " git working tree has uncommitted changes. The label marks this build dirty.");
            return info;
        }

        static bool TryGit(string arguments, out string stdout)
        {
            stdout = "";
            try
            {
                var start = new ProcessStartInfo
                {
                    FileName = "git",
                    Arguments = arguments,
                    WorkingDirectory = RepoRoot,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                };
                using (var process = new Process())
                {
                    process.StartInfo = start;
                    var output = new StringBuilder();
                    var error = new StringBuilder();
                    process.OutputDataReceived += (_, e) =>
                    {
                        if (e.Data != null)
                            output.AppendLine(e.Data);
                    };
                    process.ErrorDataReceived += (_, e) =>
                    {
                        if (e.Data != null)
                            error.AppendLine(e.Data);
                    };
                    if (!process.Start())
                        return false;
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();
                    if (!process.WaitForExit(15000))
                    {
                        try { process.Kill(); } catch (Exception) { }
                        return false;
                    }
                    process.WaitForExit();
                    stdout = output.ToString();
                    if (process.ExitCode != 0 && stdout.Trim().Length == 0)
                        stdout = error.ToString();
                    return process.ExitCode == 0;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        static void TryDeleteFile(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                    File.Delete(path);
            }
            catch (Exception ex)
            {
                Debug.LogWarning(LogPrefix + " could not delete " + path + ": " + ex.Message);
            }
        }

        static void TryDeleteDirectory(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && Directory.Exists(path))
                    Directory.Delete(path, true);
            }
            catch (Exception ex)
            {
                Debug.LogWarning(LogPrefix + " could not delete " + path + ": " + ex.Message);
            }
        }

        static string Forward(string path) => string.IsNullOrEmpty(path) ? "" : path.Replace('\\', '/');

        struct GitInfo
        {
            public string Commit;
            public bool Dirty;
        }

        // JsonUtility writes public fields only. Names match the runtime contract in RELEASING.md.
        [Serializable]
        class BuildInfoStamp
        {
            public string version;
            public string playerVersion;
            public string commit;
            public bool dirty;
            public string label;
            public string platform;
            public bool development;
            public string builtAtUtc;
        }

        [Serializable]
        class LastBuildStamp
        {
            public string outputDir;
            public string zipPath;
            public string version;
            public string playerVersion;
            public string label;
            public string commit;
            public bool dirty;
            public bool development;
            public string buildInfoPath;
        }

        /// <summary>Puts <c>ProjectSettings.asset</c> bytes back after the player has captured <c>bundleVersion</c>.</summary>
        sealed class ProjectSettingsGuard : IDisposable
        {
            readonly string path;
            readonly byte[] original;
            readonly string previousVersion;
            bool restored;

            public ProjectSettingsGuard()
            {
                path = Path.Combine(RepoRoot, "ProjectSettings", "ProjectSettings.asset");
                original = File.ReadAllBytes(path);
                previousVersion = PlayerSettings.bundleVersion;
            }

            public void Stamp(string playerVersion) => PlayerSettings.bundleVersion = playerVersion;

            public void Dispose()
            {
                if (restored)
                    return;
                restored = true;
                PlayerSettings.bundleVersion = previousVersion;
                try
                {
                    byte[] current = File.ReadAllBytes(path);
                    if (!SameBytes(current, original))
                        File.WriteAllBytes(path, original);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning(LogPrefix + " could not restore ProjectSettings.asset (" + ex.Message + "). Do not commit that file.");
                }
            }

            static bool SameBytes(byte[] left, byte[] right)
            {
                if (left == null || right == null || left.Length != right.Length)
                    return false;
                for (int i = 0; i < left.Length; i++)
                {
                    if (left[i] != right[i])
                        return false;
                }
                return true;
            }
        }

        sealed class ReleaseStop : Exception
        {
            public readonly bool ShowDialog;

            public ReleaseStop(string message, bool showDialog) : base(message)
            {
                ShowDialog = showDialog;
            }
        }
    }
}
