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
- [ ] Work through [Host and client](#host-and-client) below.
- [ ] Each PC: **Settings > Privacy & security > Microphone**, Microphone access on, and desktop apps allowed. Hold V and hear the other player. Headphones if the PCs are in one room. Voices are full within 6 metres and gone by 40.
- [ ] Allow the exe on Private networks if Windows asks. Do not set up port forwarding.
- [ ] Host closes the marsh. The other PC says "The host closed the marsh." and is back in single-player.
- [ ] You did this on the folder you are about to push, and you saw the other player and heard them.

## Single player in the Editor

Open `MarshRun`, press Play, and stay offline. About 20 minutes.

**Dragonfly**
- [ ] Hatch with a morph. The nymph and the adult both wear it.
- [ ] Molt within about a minute, then catch an easy fly with a strike. The launch, the catch and the sound feel like one hit.
- [ ] Miss on purpose. You can tell why: too early, too far, or no stamina.
- [ ] Empty the stamina bar, then rest on a perch. It fills fast, and the edge arrows point at real danger.
- [ ] Land near a wild mantis and stay. It rears up, then takes you, and you see "Snatched off your perch!".
- [ ] Do it again and dash when it rears up. You get away.
- [ ] Land right in front of a mantis that is already rearing up. You are bitten, not killed outright by the snatch.
- [ ] Reach Prime and Apex Elder. You are visibly bigger each time.
- [ ] Claim and defend the territory. The recap opens once, and the next life starts clean.

**Mantis**
- [ ] Stalk in the reeds. Cover holds while you stalk, and drops when you walk.
- [ ] Pounce and grab a moth, then a dragonfly on a perch.
- [ ] Stand and stalk on a steep pond bank. You do not slide or hop.

**Ends of a life**
- [ ] Die, press R, and hatch. Nothing from the last life is left on screen.
- [ ] Abandon a life from the pause menu. The recap opens once.
- [ ] Quit at the recap, start again, and press Continue. The next generation hatches.

## Host and client

Use two built players on two PCs, or **Window > Multiplayer > Multiplayer Play Mode**. Host in one, join in the other. Swap roles and repeat the first four.

- [ ] The client molts while wearing a morph. The host never sees a small or default-coloured body first.
- [ ] The client grows a stage. The host sees it get bigger.
- [ ] A client who is an Apex Elder disconnects and rejoins the same life. It appears at full size at once.
- [ ] Join late, with a grown player already in the marsh. Its size and colours are right from the start.
- [ ] A mantis player winds up near a dragonfly player. The dragonfly sees and hears it, and a dash slips it, in both directions.
- [ ] A mantis player grabs the other player. The GRABBED card offers mashing only when mashing can work.
- [ ] An orchid mantis and a green mantis in the same fern look equally dim.
- [ ] As the client, catch flies slowly, then with strikes. Food and growth rise once per fly, with no delay you notice. **Do this one first.**
- [ ] Both players go for the same fly, several times. Only one is fed, and the other sees "Missed".
- [ ] Kill, die and respawn on both machines. No frozen bodies, no leftover text.
- [ ] Each player kills a bug. The killer gets one gold flash; the victim gets none of it.
- [ ] Both see the same time of day and the same weather.
- [ ] Two Apex Elders contest the territory. Only one holds the crown, and both screens agree.
- [ ] Play one Arena round. Every bug is visible from the first frame.
- [ ] The host leaves. The client is told, and can play on alone.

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
- Someone is "missing" because they are still a nymph. They appear when they emerge.
- A dragonfly killed in one hit on its perch. That is a mantis ambush, not a bug. Ask whether they saw or heard it coming.
- A strike that missed. Ask whether they knew why.
- Voice failed, or they cannot hear you because they are more than 40 metres apart, or Windows blocked the mic.
- Stutters, a red Console if you are watching a development player, and any crash. Ask for `Player.log` then, while the file is fresh.

Have at least one person play a mantis and one play a dragonfly long enough to emerge. If there is time, let one dragonfly bite a wild dragonfly and notice the short chase back.

### After

- Ask everyone to answer the questions in `discord-setup.md` (channel or Google Form) before they close the game.
- Collect `Player.log` and `build-info.json` `label` from anyone who crashed or could not join.
- Close the marsh yourself so nobody is left in it.
- Write down, the same day: who got in, who could hear, whether a bite landed on both screens, and the one fix people repeated.
