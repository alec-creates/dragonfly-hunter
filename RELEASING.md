# Releasing a First Edition playtest

Dragonfly Hunter goes to friends as a Windows build on a private itch.io page. You build on your PC (the checkout at `C:\dragonfly-hunter`), then [butler](https://itch.io/docs/butler/) uploads only what changed.

The editor for this repo is Unity **6000.6.6f1**, from `ProjectSettings/ProjectVersion.txt`. Install that version in Unity Hub. Do not edit `ProjectVersion.txt` to chase a newer editor.

After the one-time setup, this is the whole release:

```powershell
cd C:\dragonfly-hunter
powershell -ExecutionPolicy Bypass -File .\tools\release.ps1 -Bump Patch
```

That raises the patch number in `tools/version.txt`, builds a Windows player, zips it, and pushes the folder to itch.io.

## What gets built

| | |
| --- | --- |
| **Dragonfly Hunter > Build > Windows (Release)** | Player friends should download |
| **Dragonfly Hunter > Build > Windows (Development)** | Same player with script debugging. Version ends in `-dev` |
| **Dragonfly Hunter > Build > Bump Patch Version** | `0.1.0` becomes `0.1.1` |
| **Dragonfly Hunter > Build > Bump Minor Version** | `0.1.1` becomes `0.2.0` |
| **Dragonfly Hunter > Build > Bump Major Version** | `0.2.0` becomes `1.0.0` |

The menus build and zip. They do not upload. `tools/release.ps1` does both.

The player includes every scene enabled in **File > Build Settings**, in that order. The first enabled scene is the one the game starts in. **Dragonfly Hunter > Build Main Menu Scene** puts `MainMenu` first and `MarshRun` second; keep both enabled. The build warns when neither MainMenu nor MarshRun is first.

Output is gitignored:

```
Builds/Windows/<version>-<commit>/dragonfly-hunter.exe
Builds/Windows/<version>-<commit>/dragonfly-hunter_Data/StreamingAssets/build-info.json
Builds/Windows/dragonfly-hunter-<version>-<commit>.zip
```

Unzipping the zip puts `dragonfly-hunter.exe` at the top, not inside another folder. butler uploads the folder, not the zip, so later pushes only send what changed. The zip is there if the itch website asks you to upload a file by hand.

## Install once

### Unity

1. Install [Unity Hub](https://unity.com/download).
2. Install editor **6000.6.6f1** (the version named in `ProjectSettings/ProjectVersion.txt`).
3. Open `C:\dragonfly-hunter` and let the project import once.
4. The script looks for `C:\Program Files\Unity\Hub\Editor\6000.6.6f1\Editor\Unity.exe`. If Hub put the editor somewhere else, set `unityPath` in the config below.

### butler

1. Open <https://itch.io/docs/butler/installing.html> and download the Windows zip.
2. Unzip it to a folder you will keep, for example `C:\Tools\butler`.
3. Add that folder to your user PATH:
   - Start menu, search for "environment variables".
   - Choose **Edit environment variables for your account**.
   - Under User variables, edit `Path`, choose **New**, and paste `C:\Tools\butler`.
   - OK the dialogs, then close and reopen PowerShell.
4. Check the install and log in:

```powershell
butler version
butler login
butler status
```

`butler login` opens a browser. Log into itch.io, copy the API key it shows, and paste it into the PowerShell window. `butler status` should print your itch username.

### The itch.io page

A new project starts as a **Draft**. People with the draft link cannot download. Switch it to **Restricted** before you send anything.

1. Create a free account at <https://itch.io> if you need one.
2. On the dashboard, **Create new project**.
3. Set a title, for example `Dragonfly Hunter`.
4. The project URL is the slug in `you.itch.io/that-slug`. You will put that slug in the config as `itchGame`. Use lowercase.
5. Kind of project: **Downloadable**.
6. Pricing: no payments (`$0`).
7. Save, then on the edit page find **Visibility & access** and set it to **Restricted**.
   - Restricted pages do not show up in search, browse, or your public profile.
   - You can also turn on a page password. A download key still works without typing it.
8. Save.
9. Open the **Distribute** tab, then **Download keys**. Make one key per friend and label it with their name.
10. Send each friend their own key link in private. Ask them to open it while they are signed in, so the game sticks to their account. They can then download, and they can install the [itch.io app](https://itch.io/app) so later pushes update the game in place.
11. Revoke a key on that same tab when someone should lose access.

Do not leave the project Public, and do not send the draft secret link.

## Configure the script

```powershell
cd C:\dragonfly-hunter
copy tools\release.config.example.json tools\release.config.json
notepad tools\release.config.json
```

Set `itchUser` to your itch username and `itchGame` to the project URL slug. Leave the paths blank to use the defaults. `tools/release.config.json` is gitignored. Do not commit it.

A parameter wins over an environment variable, which wins over the config file.

| Config field | Environment variable | Parameter |
| --- | --- | --- |
| `unityPath` | `UNITY_PATH` | `-UnityPath` |
| `butlerPath` | `BUTLER_PATH` | `-ButlerPath` |
| `itchUser` | `ITCH_USER` | `-ItchUser` |
| `itchGame` | `ITCH_GAME` | `-ItchGame` |
| `channel` | `ITCH_CHANNEL` | `-Channel` |

## Version number

`tools/version.txt` is the only number you edit. It is one line, `MAJOR.MINOR.PATCH`, for example `0.1.0`. No `v` prefix and no leading zeros.

The Windows build copies it into the player:

- `Application.version` becomes that number. Quick Play, the marsh browser, and join codes only match people on the same `Application.version` and `NetworkBuild.ProtocolRevision` (see the README section "Play online").
- A development build is stamped `0.1.0-dev` instead, so it will not join a release marsh.
- `dragonfly-hunter_Data/StreamingAssets/build-info.json` records the number, the git commit, and a label. The contract is [below](#version-label).

Raise the number when friends on the old build should stop seeing your marsh:

| Change | Command | Example |
| --- | --- | --- |
| Bugfix on the same playtest | `-Bump Patch` | 0.1.0 to 0.1.1 |
| A change people will notice | `-Bump Minor` | 0.1.1 to 0.2.0 |
| The old build should not connect | `-Bump Major` | 0.2.0 to 1.0.0 |

The editor has the same three bump commands under **Dragonfly Hunter > Build**. They only edit `tools/version.txt`. The next build picks the new number up.

The editor **Play** button still uses **Project Settings > Player > Version** (currently `0.1.0`). The release build does not change that asset, so git stays clean. Friends play the built exe, which uses `tools/version.txt`. After you bump, an editor Play session will not meet the new player until you set Player Settings yourself. The second-PC check below uses two built players, not the editor.

itch lists uploads in the order you pushed them. `--userversion` is the label friends see, not a sort key.

## Build and push

Close the Unity editor first. A second Unity cannot open this project, and the script will stop if it is open.

```powershell
cd C:\dragonfly-hunter
powershell -ExecutionPolicy Bypass -File .\tools\release.ps1 -Bump Patch
```

The first Windows build can take a long time. Later ones are faster. When it finishes, the script prints the folder, the zip, and the itch page.

```powershell
# Build the current number and push it. Does not change tools/version.txt.
powershell -ExecutionPolicy Bypass -File .\tools\release.ps1

# Build and zip only.
powershell -ExecutionPolicy Bypass -File .\tools\release.ps1 -BuildOnly

# Push the last build again without rebuilding.
powershell -ExecutionPolicy Bypass -File .\tools\release.ps1 -PushOnly

# Development player. Uploads to windows-dev, not the friends' channel.
powershell -ExecutionPolicy Bypass -File .\tools\release.ps1 -Configuration Development -BuildOnly
```

If the editor is not already on the Windows 64 platform, the first menu click only switches the platform. Run **Dragonfly Hunter > Build > Windows (Release)** again after Unity finishes compiling. The script passes `-buildTarget Win64` for you.

A dirty git tree adds `-dirty` to the folder name. The script will not upload that folder unless you pass `-AllowDirty`. Commit the game changes first so the hash matches what friends are playing.

The first butler push to a new channel may ask you to confirm. Answer `y`. Pushing that same channel again replaces the download. Friends who installed with the itch app get the update. Friends who saved the zip from the browser have to download again.

### Command line without the script

`tools/release.ps1` is the path to use. The same build, if you need to run Unity yourself:

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.6.6f1\Editor\Unity.exe" `
  -batchmode -quit -buildTarget Win64 `
  -projectPath "C:\dragonfly-hunter" `
  -executeMethod DragonflyHunter.EditorTools.ReleaseBuild.BuildWindowsRelease `
  -logFile "C:\dragonfly-hunter\Builds\unity-editor.log"
```

Development build:

```powershell
-executeMethod DragonflyHunter.EditorTools.ReleaseBuild.BuildWindowsDevelopment
```

`-buildTarget Win64` has to be on that command. In batch mode Unity cannot switch platform from inside the script. The project must not be open in another editor. If the command fails, read `Builds\unity-editor.log`.

Upload that folder yourself (the folder, not the zip):

```powershell
butler push "C:\dragonfly-hunter\Builds\Windows\0.1.0-abcdef0" yourname/dragonfly-hunter:windows --userversion 0.1.0
```

`--userversion` is the `playerVersion` inside `build-info.json` (`0.1.0`, or `0.1.0-dev` for a development build).

## What friends do

1. Create a free itch.io account.
2. Open the download-key link you sent, while signed in, and claim it.
3. Install the [itch.io app](https://itch.io/app), sign in, and install Dragonfly Hunter from the library. The next push updates the game.
4. Or, on the project page, download the Windows file, unzip it, and run `dragonfly-hunter.exe`. A browser download does not update itself.
5. Windows SmartScreen may say the publisher is unknown, because the exe is not signed. Choose **More info**, then **Run anyway**.
6. If Windows Firewall asks, allow `dragonfly-hunter.exe` on private networks. The game uses Unity Relay, so nobody forwards a port.
7. Host or join a marsh from the panel. Everyone needs the same version number.

## Pre-release checklist

Do this on the build you are about to push.

- [ ] `tools/version.txt` is the number you want. Bump it if this build should not meet the previous one.
- [ ] The version label is in the player. Open `dragonfly-hunter_Data/StreamingAssets/build-info.json` and check `playerVersion` and `label`. When a HUD reads that file, `label` is the line to show. Until then, the file is the check. `playerVersion` is `Application.version`. Marsh matchmaking compares it together with `NetworkBuild.ProtocolRevision`, which must go up whenever a message, RPC, NetworkVariable or networked prefab changed since the last shared build. Two machines on different numbers will not see each other's marsh.
- [ ] **File > Build Settings**: MainMenu is the first enabled scene and MarshRun the second, so the player starts on the main menu.
- [ ] Gameplay changes are committed. The build log does not call the tree dirty, unless you meant to pass `-AllowDirty`.
- [ ] The itch project is **Restricted**, not Draft or Public. Each friend has their own download key.
- [ ] The Unity project is linked to a cloud project, and **Authentication**, **Lobby**, **Relay**, and **Vivox** are enabled there (README, "Play online"). This release process does not add keys.
- [ ] **Second PC.** Install this same build on two machines. Host on one, join with Quick Play or a join code on the other, and confirm both dragonflies move. Multiplayer Play Mode on one computer shares a single microphone and speaker, so it does not prove Relay or voice.
- [ ] **Voice.** On each PC: **Settings > Privacy & security > Microphone**. Turn **Microphone access** on, and turn **Let desktop apps access your microphone** on. In a marsh, hold **V** to talk (push to talk is the default) or tick **Open mic**. Use headphones when the PCs are in the same room. Voices are full volume within 6 m and gone by 40 m.
- [ ] **Firewall.** Allow the game if Windows asks. If join fails and no prompt appeared: **Windows Security > Firewall & network protection > Allow an app**, and enable `dragonfly-hunter.exe` for Private networks. If Windows marked the home network as Public, set it to Private. Do not set up port forwarding. Relay is outbound.
- [ ] You hosted, saw the other player, and heard them, on those two PCs, using the folder you are about to push.

## Version label

The build writes `build-info.json` into the player's StreamingAssets folder after the player exists. It is not a file in the git repo. At runtime the path is `Application.streamingAssetsPath + "/build-info.json"`. On this Windows player that is a normal file under `dragonfly-hunter_Data/StreamingAssets`. Editor Play Mode does not have the file. A missing file means there is no release stamp; fall back to `Application.version`.

```json
{
  "version": "0.1.0",
  "playerVersion": "0.1.0",
  "commit": "abc1234",
  "dirty": false,
  "label": "0.1.0+abc1234",
  "platform": "StandaloneWindows64",
  "development": false,
  "builtAtUtc": "2026-12-14T01:24:00Z"
}
```

| Field | Meaning |
| --- | --- |
| `version` | The line in `tools/version.txt` |
| `playerVersion` | Stamped into `Application.version`. Release builds use `version`. Development builds use `version` + `-dev` |
| `commit` | Short git hash, or `""` when git was not available |
| `dirty` | True when the git working tree had uncommitted changes |
| `label` | String to show players. `version`, then `+commit` when a hash exists. Development builds put `-dev` on the version. A dirty tree adds `.dirty` |
| `platform` | `StandaloneWindows64` |
| `development` | True for **Windows (Development)** |
| `builtAtUtc` | UTC time, `yyyy-MM-ddTHH:mm:ssZ` |

`JsonUtility` can read this when the field names match. The fields are public because `JsonUtility` does not write properties.

## When something fails

**Unity was not found.** Install the version named in `ProjectSettings/ProjectVersion.txt`, or set `unityPath` / `UNITY_PATH` / `-UnityPath` to `Unity.exe`.

**The project is already open.** Close the Unity editor and run the script again.

**butler was not found.** Install it, then open a new PowerShell so PATH reloads. Or set `butlerPath`.

**butler is not logged in.** Run `butler login`, then `butler status`.

**itch user or game is empty or still the example.** Fill in `tools/release.config.json`. The target looks like `yourname/dragonfly-hunter:windows`. Both parts are lowercase, from the page URL.

**The build failed.** The script prints the last lines of `Builds/unity-editor.log`. Fix the compile error and run again. If you used `-Bump` and the build failed, `tools/version.txt` has already changed. Set it back if you do not want to keep the new number.

**ProjectSettings looks modified.** The build stamps `bundleVersion` only for the player, then puts the file back. The script also restores the pre-build copy after Unity quits. If a diff remains, discard it. Do not commit `ProjectSettings` from a release.

**Friends cannot see the page.** The project is still Draft, the key was not claimed while signed in, or the key was revoked.

**Friends cannot see your marsh.** Compare `playerVersion`. Different numbers do not meet, a development build does not meet a release build, and two builds with the same number do not meet if their `NetworkBuild.ProtocolRevision` differs.

**They cannot hear you.** Check the microphone switches above, and the in-game line while **V** is held. Headphones if you are in one room. A firewall rule does not fix a muted microphone.
