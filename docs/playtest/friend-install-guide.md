# Playing Dragonfly Hunter with friends

You need a Windows PC (64-bit), a free itch.io account, and the private link Alec sent you. The game is an early greybox. It will look like colored blocks. That is the right build.

## Get the game

1. Create a free account at [itch.io](https://itch.io) if you do not have one.
2. Open the download-key link while you are signed in, and claim it. Claiming it while signed in sticks the game to your account.
3. Install the [itch.io app](https://itch.io/app), sign in, and install Dragonfly Hunter from your library. Later updates arrive in the app.
4. Or, on the project page, download the Windows file, unzip it, and run `dragonfly-hunter.exe`. The exe sits at the top of the unzipped folder. A browser download does not update itself. When Alec pushes a new build, download again.

Everyone in a marsh must be on the same version. If your copy is old, you will not see the new marsh.

## Windows may complain

The exe is not signed.

- SmartScreen: choose **More info**, then **Run anyway**.
- Firewall: if Windows asks, allow `dragonfly-hunter.exe` on private networks. The game connects outward. You do not forward a port and you do not enable it on Public.
- If you never got a firewall prompt and joining fails: **Windows Security > Firewall & network protection > Allow an app through firewall**, and enable `dragonfly-hunter.exe` for Private. If Windows marked your home network as Public, set it to Private.

## Sign in

Start the game. A panel in the top right signs you in by itself. There is no username and no password.

- "Signing in..." then "Signed in as" and a short id means you are in.
- "Sign-in failed" means the online services could not be reached. Check your internet and press **Retry sign-in**. You can still fly around alone.
- Online buttons stay off until that line says you are signed in.

## Host or join

The same panel is the whole multiplayer menu.

**Play alone.** Leave the panel on "Offline (single-player)." You still get the marsh, the wild bugs, and a full life.

**Quick Play.** Joins an open public marsh on your version, or starts one if none has room.

**Browse marshes.** Lists public marshes on your version. Each row is named like "Marsh 1234" with a player count. Press **Join**. **Refresh** if the list is empty. A private marsh is not in this list.

**Host public.** Starts a marsh other people can find with Quick Play or Browse.

**Host private.** Starts a marsh only a code can enter. Read **Join code** off the panel and send it to your friends.

**Join code.** Type the code and press **Join code**. The game accepts the code in any case.

**Leave.** Guests press **Leave marsh**. The host presses **Close marsh**. Closing the marsh ends it for everyone. The game does not hand the host role to someone else. Guests see "The host closed the marsh."

**Dropped connection.** If your link dies and the host is still there, the panel offers **Rejoin last marsh**. If the host already left, that marsh is gone.

A full marsh says so. A bad code says the code is not valid, or that the marsh is gone. A version mismatch says which version the marsh is on and which one you have. Update, then try again.

Up to 12 players. Friends can see you grow up, but you cannot hurt each other until you molt.

## Pick a bug and play

Pick a species, then a colour, and press **Hatch**. New colours unlock as your bloodline grows, and they are only for looks. Your first new colour also opens an Instinct, a small bonus for dragonflies.

- **Dragonfly.** Grow up in the pond, hide from the fish, and molt in the reeds. Then hunt in the air: hold right click to focus on prey, wait for the gold marker, and let go to strike. Strikes cost stamina. Rest on a perch to get it back, but watch the edge of the screen for danger.
- **Praying mantis.** Grow up in the reeds, then hunt from the ground. Keep still or stalk with Ctrl to hide, pounce with Space, and grab with right click. Take dragonflies off their perches.

Growing up takes about 40 seconds. After that you grow by eating, hunting and staying alive, up to Apex Elder. An Elder finishes its life by laying eggs: a dragonfly at the better pond, a mantis on the reed in the middle of the marsh once it holds the territory.

- Dash with a tap of Shift, and flee by holding it. A quick dash also slips a mantis that is about to grab.
- Bite with left click, F, or X / Square.
- For a few seconds after you emerge, nobody can bite, including you.
- Birds hunt dragonflies, and mantises in the open, more so at dusk and at night. A mantis is safe when it keeps still or hides.
- Death ends the life. The recap shows how far you got, then **R** (or Start) hatches the next one.

The full controls are in the game under **Controls**, on the main menu and the pause menu.

## Voice

Each marsh has its own proximity chat. People sound full-volume within about 6 metres and disappear by about 40. A small "talking" tag appears over someone you can hear.

1. On Windows: **Settings > Privacy & security > Microphone**. Turn **Microphone access** on, and turn **Let desktop apps access your microphone** on.
2. In the marsh panel, the voice line should say **Voice: hold V to talk**. Hold **V** (gamepad View / Share). Release it to stop.
3. Or tick **Open mic (no push-to-talk)** if you want the mic open the whole time.
4. **Mute other players** silences everyone. You can also mute one person by their short id.
5. Use headphones if you are in the same room, or you will hear each other twice.
6. If the line says voice failed, press **Retry voice**. A firewall rule does not fix a muted microphone.

There is no settings menu for volume or a different talk key. V is the key.

## Where logs and saves live

The log is always in your user folder, even if the itch app installed the game somewhere else.

Paste this into File Explorer's address bar:

```
%USERPROFILE%\AppData\LocalLow\DefaultCompany\dragonfly-hunter
```

| File | What it is |
| --- | --- |
| `Player.log` | This run. Attach it to a bug report. |
| `Player-prev.log` | The run before that, if the game closed. |
| `lineage.json`, `bloodline.json` | Your save and your bloodline, with the colours you unlocked. Deleting them starts you over. |

The build stamp sits next to the exe, not in that folder:

```
dragonfly-hunter_Data\StreamingAssets\build-info.json
```

Open it in a text editor. Copy the `label` and `playerVersion` lines. The game does not print the version on screen. In the itch app, open the game's install folder from the library page to find this file.

If Alec changes the company or product name before a build, the `LocalLow` folder name changes with it. Ask him which folder the current build uses if `DefaultCompany\dragonfly-hunter` is empty.

## Report a bug

Post in the Discord `#bug-reports` channel using the template in `discord-setup.md`. Include:

- `label` and `playerVersion` from `build-info.json`
- Whether you were hosting, joining, or alone, and about how many players were there
- Dragonfly or mantis, juvenile or adult
- What you expected, what happened, and whether you can do it again
- `Player.log` (the whole file, or the last page if Discord refuses the size)
- A screenshot of the marsh panel if it was an online or voice problem

A crash you cannot repeat is still worth the log.
