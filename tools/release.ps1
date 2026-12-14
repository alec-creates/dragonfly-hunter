<#
.SYNOPSIS
    Build the Windows playtest and upload it to a restricted itch.io page.

.DESCRIPTION
    Reads tools/version.txt, runs the Unity batch build, then butler-pushes the
    player folder. One-time setup, the checklist, and the build-info.json contract
    are in RELEASING.md.

    Run from anywhere:

        powershell -ExecutionPolicy Bypass -File .\tools\release.ps1 -Bump Patch

.PARAMETER Bump
    None, Patch, Minor, or Major. Patch turns 0.1.0 into 0.1.1 before the build.
    The same rules live in Assets/Scripts/Editor/ReleaseVersion.cs.

.PARAMETER Configuration
    Release or Development. Development stamps Application.version with a -dev
    suffix and uploads to the windows-dev channel so it does not replace the
    build friends already have.

.PARAMETER BuildOnly
    Build and zip, and do not call butler.

.PARAMETER PushOnly
    Upload the last successful build. Refuses if tools/version.txt no longer
    matches that build.

.PARAMETER AllowDirty
    Upload even when git had uncommitted changes at build time.

.PARAMETER AllowDevelopmentReleaseChannel
    Allow a development player to upload to the windows channel.

.PARAMETER SelfTest
    Check version parsing and bumping, then exit. Does not build or upload.
#>
[CmdletBinding()]
param(
    [string]$UnityPath,
    [string]$ButlerPath,
    [string]$ItchUser,
    [string]$ItchGame,
    [string]$Channel,
    [ValidateSet("Release", "Development")]
    [string]$Configuration = "Release",
    [ValidateSet("None", "Patch", "Minor", "Major")]
    [string]$Bump = "None",
    [string]$BuildDir,
    [switch]$BuildOnly,
    [switch]$PushOnly,
    [switch]$AllowDirty,
    [switch]$AllowDevelopmentReleaseChannel,
    [switch]$SelfTest
)

$ErrorActionPreference = "Stop"
# Windows PowerShell 5.1 does not have this. PowerShell 7 would otherwise turn a failed butler.exe into a terminating error before we can print a clear message.
if (Get-Variable -Name PSNativeCommandUseErrorActionPreference -Scope Global -ErrorAction SilentlyContinue) {
    $PSNativeCommandUseErrorActionPreference = $false
}
$RepoRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot ".."))
$VersionPath = Join-Path $RepoRoot "tools\version.txt"
$MaxPart = 999999999

function Fail([string]$Message) {
    Write-Host ""
    Write-Host "Release stopped: $Message" -ForegroundColor Red
    exit 1
}

function ConvertTo-ReleaseVersion([string]$text) {
    if ([string]::IsNullOrWhiteSpace($text)) { return $null }
    $trimmed = $text.Trim().TrimStart([char]0xFEFF).Trim()
    if ($trimmed -notmatch '^\d+\.\d+\.\d+$') { return $null }
    $bits = $trimmed.Split('.')
    foreach ($bit in $bits) {
        if ($bit.Length -gt 9) { return $null }
        if ($bit.Length -gt 1 -and $bit.StartsWith("0")) { return $null }
    }
    $major = [int]$bits[0]
    $minor = [int]$bits[1]
    $patch = [int]$bits[2]
    return [pscustomobject]@{
        Major = $major
        Minor = $minor
        Patch = $patch
        Text  = '{0}.{1}.{2}' -f $major, $minor, $patch
    }
}

function Step-ReleaseVersion($version, [string]$part) {
    $major = [int]$version.Major
    $minor = [int]$version.Minor
    $patch = [int]$version.Patch
    switch ($part) {
        "Major" {
            if ($major -ge $MaxPart) { return $null }
            $major++
            $minor = 0
            $patch = 0
        }
        "Minor" {
            if ($minor -ge $MaxPart) { return $null }
            $minor++
            $patch = 0
        }
        "Patch" {
            if ($patch -ge $MaxPart) { return $null }
            $patch++
        }
        default { return $null }
    }
    return [pscustomobject]@{
        Major = $major
        Minor = $minor
        Patch = $patch
        Text  = '{0}.{1}.{2}' -f $major, $minor, $patch
    }
}

function Read-VersionFile([string]$path) {
    if (-not (Test-Path -LiteralPath $path)) {
        Fail "Missing $path. It should contain one line, for example 0.1.0. See RELEASING.md."
    }
    $text = [System.IO.File]::ReadAllText($path)
    $version = ConvertTo-ReleaseVersion $text
    if ($null -eq $version) {
        Fail "tools/version.txt must be MAJOR.MINOR.PATCH with no leading zeros, for example 0.1.0. Found: '$($text.Trim())'."
    }
    return $version
}

function Write-VersionFile([string]$path, $version) {
    $utf8 = New-Object System.Text.UTF8Encoding $false
    [System.IO.File]::WriteAllText($path, ($version.Text + "`n"), $utf8)
}

function Invoke-ReleaseSelfTest {
    $parsed = ConvertTo-ReleaseVersion "  0.1.0`r`n"
    if ($null -eq $parsed -or $parsed.Text -ne "0.1.0") { Fail "SelfTest: 0.1.0 did not parse." }
    $bom = ConvertTo-ReleaseVersion ([char]0xFEFF + "1.2.3")
    if ($null -eq $bom -or $bom.Text -ne "1.2.3") { Fail "SelfTest: BOM version did not parse." }
    foreach ($bad in @("", "1.2", "1.2.3.4", "01.2.3", "0.01.0", "0.1.01", "1.2.3-dev", "v1.2.3", "1.2.3`n0.0.1")) {
        if ($null -ne (ConvertTo-ReleaseVersion $bad)) { Fail "SelfTest: '$bad' should have been rejected." }
    }
    $base = ConvertTo-ReleaseVersion "1.2.9"
    $patch = Step-ReleaseVersion $base "Patch"
    $minor = Step-ReleaseVersion $base "Minor"
    $major = Step-ReleaseVersion $base "Major"
    if ($patch.Text -ne "1.2.10" -or $minor.Text -ne "1.3.0" -or $major.Text -ne "2.0.0") {
        Fail "SelfTest: bump results were $($patch.Text), $($minor.Text), $($major.Text)."
    }
    if ($null -ne (Step-ReleaseVersion ([pscustomobject]@{ Major = 0; Minor = 0; Patch = $MaxPart }) "Patch")) {
        Fail "SelfTest: bump past 999999999 should fail."
    }
}

function Read-ReleaseConfig {
    $path = Join-Path $PSScriptRoot "release.config.json"
    if (-not (Test-Path -LiteralPath $path)) { return $null }
    try {
        return [System.IO.File]::ReadAllText($path) | ConvertFrom-Json
    } catch {
        Fail "Could not read tools/release.config.json. Copy tools/release.config.example.json and fill in itchUser and itchGame. $($_.Exception.Message)"
    }
}

function Get-ConfigValue($config, [string]$name) {
    if ($null -eq $config) { return "" }
    $prop = $config.PSObject.Properties[$name]
    if ($null -eq $prop -or $null -eq $prop.Value) { return "" }
    return ([string]$prop.Value).Trim()
}

function Resolve-Setting([string]$paramValue, [string]$envValue, [string]$configValue) {
    if (-not [string]::IsNullOrWhiteSpace($paramValue)) { return $paramValue.Trim() }
    if (-not [string]::IsNullOrWhiteSpace($envValue)) { return $envValue.Trim() }
    if (-not [string]::IsNullOrWhiteSpace($configValue)) { return $configValue.Trim() }
    return ""
}

function Get-CheckedInEditorVersion {
    $path = Join-Path $RepoRoot "ProjectSettings\ProjectVersion.txt"
    if (-not (Test-Path -LiteralPath $path)) { return "6000.6.6f1" }
    foreach ($line in [System.IO.File]::ReadAllLines($path)) {
        # m_EditorVersionWithRevision starts with the same words but not this exact key.
        if ($line.StartsWith("m_EditorVersion:")) {
            return $line.Substring("m_EditorVersion:".Length).Trim()
        }
    }
    return "6000.6.6f1"
}

function Resolve-UnityPath([string]$explicit) {
    if (-not [string]::IsNullOrWhiteSpace($explicit)) {
        if (-not (Test-Path -LiteralPath $explicit)) {
            Fail "Unity was not found at '$explicit'. Install the editor from ProjectSettings/ProjectVersion.txt with Unity Hub, or set -UnityPath / UNITY_PATH to Unity.exe. See RELEASING.md."
        }
        return $explicit
    }

    $editorVersion = Get-CheckedInEditorVersion
    $candidates = @()
    if (-not [string]::IsNullOrWhiteSpace($env:ProgramFiles)) {
        $candidates += (Join-Path $env:ProgramFiles "Unity\Hub\Editor\$editorVersion\Editor\Unity.exe")
    }
    $programFilesX86 = [Environment]::GetEnvironmentVariable("ProgramFiles(x86)")
    if (-not [string]::IsNullOrWhiteSpace($programFilesX86)) {
        $candidates += (Join-Path $programFilesX86 "Unity\Hub\Editor\$editorVersion\Editor\Unity.exe")
    }
    $candidates += "C:\Program Files\Unity\Hub\Editor\$editorVersion\Editor\Unity.exe"

    foreach ($candidate in $candidates) {
        if (-not [string]::IsNullOrWhiteSpace($candidate) -and (Test-Path -LiteralPath $candidate)) {
            return $candidate
        }
    }

    $listed = ($candidates | Select-Object -Unique) -join "`n  "
    Fail @"
Unity $editorVersion was not found. That is the editor in ProjectSettings/ProjectVersion.txt. Do not change that file to match a newer Hub install.

Looked for:
  $listed

Install $editorVersion in Unity Hub, or set unityPath in tools/release.config.json (or UNITY_PATH, or -UnityPath) to the full path of Unity.exe.
See RELEASING.md.
"@
}

function Resolve-Butler([string]$explicit) {
    if (-not [string]::IsNullOrWhiteSpace($explicit)) {
        if (-not (Test-Path -LiteralPath $explicit)) {
            Fail "butler was not found at '$explicit'. Install it from https://itch.io/docs/butler/installing.html and run 'butler login'. See RELEASING.md."
        }
        return $explicit
    }

    $cmd = Get-Command butler -ErrorAction SilentlyContinue
    if (-not $cmd) { $cmd = Get-Command butler.exe -ErrorAction SilentlyContinue }
    if ($cmd) { return $cmd.Source }

    Fail @"
butler was not found on PATH.

1. Download the Windows zip from https://itch.io/docs/butler/installing.html
2. Unzip it, for example to C:\Tools\butler
3. Add that folder to your user Path, then open a new PowerShell
4. Run: butler login

Or set butlerPath in tools/release.config.json. See RELEASING.md.
"@
}

function Test-ItchSlug([string]$value) {
    # Case-sensitive: itch URL slugs are lowercase. -match would accept YourName.
    return $value -cmatch '^[a-z0-9][a-z0-9-]*$'
}

function Resolve-ItchIdentity([string]$user, [string]$game) {
    if ([string]::IsNullOrWhiteSpace($user) -or $user -match 'your-itch' -or $user -match 'changeme' -or $user.Contains("<")) {
        Fail "Set your itch username. Copy tools/release.config.example.json to tools/release.config.json and set itchUser, or pass -ItchUser. It is the lowercase name in https://YOURNAME.itch.io. See RELEASING.md."
    }
    if ([string]::IsNullOrWhiteSpace($game) -or $game -match 'your-itch' -or $game.Contains("<")) {
        Fail "Set itchGame to the project URL slug (the part after itch.io/), for example dragonfly-hunter. See RELEASING.md."
    }
    if (-not (Test-ItchSlug $user) -or -not (Test-ItchSlug $game)) {
        Fail "itch user '$user' and game '$game' must be the lowercase URL, with no spaces, like yourname/dragonfly-hunter."
    }
}

function Show-LogTail([string]$path) {
    if (-not (Test-Path -LiteralPath $path)) {
        Write-Host "Unity did not write a log at $path"
        return
    }
    Write-Host ""
    Write-Host "---- last 80 lines of $path ----"
    Get-Content -LiteralPath $path -Tail 80 | ForEach-Object { Write-Host $_ }
    Write-Host "---- end of log ----"
}

function Restore-ProjectSettings([string]$path, [string]$backup) {
    if (-not (Test-Path -LiteralPath $backup)) { return }
    $changed = $true
    try {
        $changed = (Get-FileHash -LiteralPath $path).Hash -ne (Get-FileHash -LiteralPath $backup).Hash
    } catch {
        $changed = $true
    }
    if (-not $changed) { return }
    Copy-Item -LiteralPath $backup -Destination $path -Force
    Write-Host "Restored ProjectSettings.asset so this release does not leave a git change."
}

function Read-LastBuild {
    $path = Join-Path $RepoRoot "Builds\Windows\last-build.json"
    if (-not (Test-Path -LiteralPath $path)) {
        Fail "No Builds/Windows/last-build.json. Build a player first (Dragonfly Hunter > Build > Windows, or this script without -PushOnly)."
    }
    $written = (Get-Item -LiteralPath $path).LastWriteTime
    $json = [System.IO.File]::ReadAllText($path)
    try {
        $info = $json | ConvertFrom-Json
    } catch {
        Fail "Could not read $path. $($_.Exception.Message)"
    }
    return [pscustomobject]@{ Info = $info; Path = $path; Written = $written }
}

function Find-BuildInfo([string]$outputDir) {
    if (-not (Test-Path -LiteralPath $outputDir)) {
        Fail "Build folder not found: $outputDir"
    }
    $dataDirs = Get-ChildItem -LiteralPath $outputDir -Directory -Filter "*_Data" -ErrorAction SilentlyContinue
    foreach ($dir in $dataDirs) {
        $candidate = Join-Path $dir.FullName "StreamingAssets\build-info.json"
        if (Test-Path -LiteralPath $candidate) { return $candidate }
    }
    Fail "Could not find *_Data\StreamingAssets\build-info.json under '$outputDir'."
}

if ($SelfTest) {
    Invoke-ReleaseSelfTest
    Write-Host "release.ps1 self-test passed."
    exit 0
}

if ($BuildOnly -and $PushOnly) {
    Fail "Pass only one of -BuildOnly and -PushOnly."
}
if ($PushOnly -and $Bump -ne "None") {
    Fail "A bump changes tools/version.txt, so the previous folder is no longer the build to upload. Drop -PushOnly and let the script build the new number."
}
if (-not [string]::IsNullOrWhiteSpace($BuildDir) -and -not $PushOnly) {
    Fail "-BuildDir only applies with -PushOnly. A new build chooses its own folder under Builds/Windows."
}
if ($PSVersionTable.PSVersion.Major -ge 6 -and -not $IsWindows) {
    Fail "This script builds the Windows player. Run it on Windows in PowerShell. See RELEASING.md."
}

$willBuild = -not $PushOnly
$willPush = -not $BuildOnly
$config = Read-ReleaseConfig

$resolvedUnity = Resolve-Setting $UnityPath $env:UNITY_PATH (Get-ConfigValue $config "unityPath")
$resolvedButler = Resolve-Setting $ButlerPath $env:BUTLER_PATH (Get-ConfigValue $config "butlerPath")
$resolvedUser = Resolve-Setting $ItchUser $env:ITCH_USER (Get-ConfigValue $config "itchUser")
$resolvedGame = Resolve-Setting $ItchGame $env:ITCH_GAME (Get-ConfigValue $config "itchGame")
$resolvedChannel = Resolve-Setting $Channel $env:ITCH_CHANNEL (Get-ConfigValue $config "channel")
if ([string]::IsNullOrWhiteSpace($resolvedChannel)) { $resolvedChannel = "windows" }

$unityExe = $null
$butlerExe = $null
if ($willBuild) { $unityExe = Resolve-UnityPath $resolvedUnity }
if ($willPush) {
    Resolve-ItchIdentity $resolvedUser $resolvedGame
    $butlerExe = Resolve-Butler $resolvedButler
    Write-Host "Checking butler login..."
    & $butlerExe status
    if ($LASTEXITCODE -ne 0) {
        Fail "butler is not logged in. Run 'butler login', paste the API key from the browser, then run this script again. See RELEASING.md."
    }
}

$version = Read-VersionFile $VersionPath
if ($Bump -ne "None") {
    $next = Step-ReleaseVersion $version $Bump
    if ($null -eq $next) {
        Fail "Could not bump $Bump from $($version.Text). Components stop at $MaxPart."
    }
    Write-VersionFile $VersionPath $next
    Write-Host "Version bumped from $($version.Text) to $($next.Text)."
    Write-Host "If the build fails and you do not want to keep that number, set tools/version.txt back to $($version.Text)."
    $version = $next
}

$developmentRequested = $Configuration -eq "Development"
if ($willPush -and $willBuild -and $developmentRequested -and $resolvedChannel -eq "windows" -and -not $AllowDevelopmentReleaseChannel) {
    Write-Host "Development build: the upload will use the windows-dev channel so friends keep the release build."
}

$last = $null
if ($willBuild) {
    $logFile = Join-Path $RepoRoot "Builds\unity-editor.log"
    $buildsDir = Join-Path $RepoRoot "Builds"
    New-Item -ItemType Directory -Force -Path $buildsDir | Out-Null
    $method = "DragonflyHunter.EditorTools.ReleaseBuild.BuildWindowsRelease"
    if ($developmentRequested) {
        $method = "DragonflyHunter.EditorTools.ReleaseBuild.BuildWindowsDevelopment"
    }

    # -nographics is omitted on purpose: a URP player build on a home PC needs the graphics device.
    # -buildTarget runs before scripts. The editor method cannot switch platform in batch mode.
    $unityArgs = @(
        "-batchmode",
        "-quit",
        "-buildTarget", "Win64",
        "-projectPath", $RepoRoot,
        "-executeMethod", $method,
        "-logFile", $logFile
    )

    Write-Host ""
    Write-Host "Unity:   $unityExe"
    Write-Host "Project: $RepoRoot"
    Write-Host "Version: $($version.Text)"
    Write-Host "Method:  $method"
    Write-Host "Log:     $logFile"
    Write-Host ""
    Write-Host "Close the Unity editor first if this project is open. The first Windows build can take a long time."
    Write-Host ""

    $settingsPath = Join-Path $RepoRoot "ProjectSettings\ProjectSettings.asset"
    $settingsBackup = Join-Path ([System.IO.Path]::GetTempPath()) "dragonfly-hunter-ProjectSettings.asset"
    Copy-Item -LiteralPath $settingsPath -Destination $settingsBackup -Force
    $started = (Get-Date).AddSeconds(-2)
    $unityCode = 1
    try {
        & $unityExe @unityArgs
        $unityCode = $LASTEXITCODE
    } finally {
        Restore-ProjectSettings $settingsPath $settingsBackup
    }

    if ($unityCode -ne 0) {
        Show-LogTail $logFile
        if (Test-Path -LiteralPath $logFile) {
            $open = Select-String -LiteralPath $logFile -Pattern "another Unity instance|already open" -Quiet
            if ($open) {
                Fail "Unity says the project is already open (exit $unityCode). Close the editor, then run this script again. Log: $logFile"
            }
        }
        Fail "Unity exited with code $unityCode. Log: $logFile"
    }

    $last = Read-LastBuild
    if ($last.Written -lt $started) {
        Show-LogTail $logFile
        Fail "Unity exited 0 but did not update Builds/Windows/last-build.json. The build method may not have run. Log: $logFile"
    }

    $startup = Select-String -LiteralPath $logFile -Pattern "startup scene is" | Select-Object -Last 1
    if ($startup) {
        Write-Host $startup.Line -ForegroundColor Yellow
    }
}

if (-not $willPush) {
    if ($null -ne $last -and $last.Info.dirty) {
        Write-Host "Warning: git had uncommitted changes ($($last.Info.label)). A later push will refuse this folder unless you pass -AllowDirty." -ForegroundColor Yellow
    }
    Write-Host ""
    if ($null -ne $last) {
        Write-Host "Built $($last.Info.label)"
        Write-Host "Folder: $($last.Info.outputDir)"
        Write-Host "Zip:    $($last.Info.zipPath)"
    }
    Write-Host "Build finished. Nothing was uploaded (-BuildOnly)."
    exit 0
}

if ($null -eq $last) {
    if (-not [string]::IsNullOrWhiteSpace($BuildDir)) {
        $outputDir = [System.IO.Path]::GetFullPath($BuildDir)
        $infoPath = Find-BuildInfo $outputDir
        $info = [System.IO.File]::ReadAllText($infoPath) | ConvertFrom-Json
    } else {
        $last = Read-LastBuild
        $outputDir = [System.IO.Path]::GetFullPath(($last.Info.outputDir -replace '/','\'))
        $info = $last.Info
    }
} else {
    $outputDir = [System.IO.Path]::GetFullPath(($last.Info.outputDir -replace '/','\'))
    $info = $last.Info
}

if ([string]$info.version -ne $version.Text) {
    Fail "tools/version.txt is $($version.Text) but this player was built as $($info.version). Rebuild, or set the file back to the build you mean to upload."
}
if ($info.dirty -and -not $AllowDirty) {
    Fail "This player includes uncommitted git changes ($($info.label)). Commit them and rebuild, or pass -AllowDirty to upload this tree anyway."
}

$channel = $resolvedChannel
if ($info.development -and $channel -eq "windows" -and -not $AllowDevelopmentReleaseChannel) {
    $channel = "windows-dev"
    Write-Host "Development player: pushing to ${channel} so the friends' windows channel stays on the release build."
}
if ($channel -cnotmatch '^[a-z0-9][a-z0-9-]*$') {
    Fail "Channel '$channel' should be a lowercase itch channel name, for example windows."
}

$target = "{0}/{1}:{2}" -f $resolvedUser, $resolvedGame, $channel
Write-Host ""
Write-Host "Uploading $outputDir"
Write-Host "butler push ... $target --userversion $($info.playerVersion)"
Write-Host "The first push to a new channel may ask you to confirm. Answer y."
Write-Host ""

& $butlerExe push $outputDir $target --userversion "$($info.playerVersion)"
if ($LASTEXITCODE -ne 0) {
    Fail "butler push failed (exit $LASTEXITCODE). Target was $target. If this says you are not logged in, run 'butler login'. See RELEASING.md."
}

Write-Host ""
Write-Host "Uploaded $($info.label) to $target (userversion $($info.playerVersion))."
Write-Host "Page: https://$resolvedUser.itch.io/$resolvedGame"
Write-Host "Friends on the itch app will get the update. A browser zip download does not update itself."
if ($info.development) {
    Write-Host "This was a development player. Release builds are the ones friends should play."
}
exit 0
