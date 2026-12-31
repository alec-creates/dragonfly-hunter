# Playtest checklist

Do this on the build you are about to send. The editor in `ProjectSettings/ProjectVersion.txt` is Unity `6000.6.6f1`. Build with that editor. Leave `ProjectVersion.txt` alone.

Friends play `dragonfly-hunter.exe`. An Editor Play session uses **Project Settings > Player > Version**, which the release script does not change, so the Editor will not meet a bumped player until you set that yourself. The second-PC check uses two built players.

## Before you upload

- [ ] **File > Build Settings.** MainMenu is the first enabled scene and MarshRun the second. That is the checked-in order.
- [ ] `tools/version.txt` is the number you want (`MAJOR.MINOR.PATCH`, no `v`). Bump it when this build should not meet the previous one:

  ```powershell
  cd C:\dragonfly-hunter
  powershell -ExecutionPolicy Bypass -File .\tools\release.ps1 -Bump Patch
  ```

  Patch for a bugfix on the same playtest (`0.1.0` to `0.1.1`). Minor when people will notice (`0.1.1` to `0.2.0`). Major when the old build must not connect. Close the Unity editor first. The script builds, zips, and pushes. Details and the one-time butler setup are in `RELEASING.md`.
- [ ] Gameplay changes are committed. A dirty tree is labeled `-dirty` and the script will not upload it unless you pass `-AllowDirty`.
- [ ] Open `dragonfly-hunter_Data\StreamingAssets\build-info.json` in the player you are about to push. `playerVersion` matches `tools/version.txt`. `label` is the line you will paste into `#announcements`. A development build ends in `-dev` and will not meet a release marsh.
- [ ] The itch project is **Restricted**, not Draft or Public. Each friend has their own download key (`RELEASING.md`).
- [ ] The Unity project is linked to a cloud project, and Authentication, Lobby, Relay, and Vivox are enabled. This release process does not add keys.
- [ ] **Console.** Open MarshRun and press Play. The Console should have no errors. "Unity Gaming Services sign-in failed" means the dashboard services are off or the machine is offline. Online play needs that warning gone. Play a few minutes as a dragonfly and as a mantis, including one catch each, and confirm no new errors.
- [ ] **EditMode tests.** **Window > General > Test Runner**, EditMode tab, **Run All** once for the build you send. (The `Smoke` category is the quick check for every merge.) The assembly is `DragonflyHunter.Tests.EditMode`. It references `DragonflyHunter.Core`. Fix failures before you push.
- [ ] Page copy from `itch-page.md` is on the Restricted page, and the pins in `discord-setup.md` name this `playerVersion`.

## Second PC

Multiplayer Play Mode on one computer shares a microphone and a speaker. It does not prove Relay or voice. Install this same folder on two machines.

- [ ] Host on one, join with Quick Play or a join code on the other. Both adults move.
- [ ] One dragonfly bites the other. Vitality drops on both screens. A fresh emerge shows hatch protection and blocks bites both ways.
- [ ] Work through the host-and-client list at the end of [SESSION_REPORT.md](../../SESSION_REPORT.md).
- [ ] Each PC: **Settings > Privacy & security > Microphone**, Microphone access on, and desktop apps allowed. Hold V and hear the other player. Headphones if the PCs are in one room. Voices are full within 6 metres and gone by 40.
- [ ] Allow the exe on Private networks if Windows asks. Do not set up port forwarding.
- [ ] Host closes the marsh. The other PC says "The host closed the marsh." and is back in single-player.
- [ ] You did this on the folder you are about to push, and you saw the other player and heard them.

## Session day

### Goal

Friends can install, get into one marsh, hear each other, finish a life (or die and read the recap), and tell you what felt good. One private marsh is enough. You host, so you can close it cleanly.

### Before they arrive

- Post the version and the key reminder in `#announcements`.
- Be in `#playtest-chat` while people hit SmartScreen and the firewall prompt.
- Host **private** and put the join code in `#lfg`, with the `playerVersion`.

### While they play

Watch for these. They are the failures this build actually produces.

- Sign-in stuck on failed. Services, internet, or a firewall. **Retry sign-in** after the firewall allow.
- "This marsh runs game version X and you have Y." They have the zip from last time, or a `-dev` build.
- Someone who cannot bite or be bitten. They are still a juvenile.
- A dragonfly killed in one hit on its perch. That is a mantis ambush, not a bug. Ask whether they saw or heard it coming.
- A strike that missed. Ask whether they knew why.
- Text that is cut off or on top of other text. Ask for a screenshot and the screen size. The layout is meant to work from 1280x720 to 3840x2160.
- A mantis that dropped its prey by accident. Pressing grab again lets go on purpose.
- Voice failed, or they cannot hear you because they are more than 40 metres apart, or Windows blocked the mic.
- Stutters, a red Console if you are watching a development player, and any crash. Ask for `Player.log` then, while the file is fresh.

Have at least one person play a mantis and one play a dragonfly long enough to emerge. If there is time, let one dragonfly bite a wild dragonfly and notice the short chase back.

### After

- Ask everyone to answer the questions in `discord-setup.md` (channel or Google Form) before they close the game.
- Collect `Player.log` and `build-info.json` `label` from anyone who crashed or could not join.
- Close the marsh yourself so nobody is left in it.
- Write down, the same day: who got in, who could hear, whether a bite landed on both screens, and the one fix people repeated.
