# Dragonfly Hunter

An insect survival game made in Unity with C#. Dragonflies are among the most successful hunters alive: they catch about 98% of the prey they go after, in midair, by flying to where it will be. This game is built on that strike. Hatch as a dragonfly or a praying mantis, grow up, hunt, hold a territory as an Apex Elder, and lose it all if you die.

**Status:** one playable marsh for 1 to 12 players, with a separate PvP Arena. Still a greybox. The checked-in editor in `ProjectSettings/ProjectVersion.txt` is Unity `6000.6.6f1`. What the latest pass changed, which switches it left off, and what still needs a playtest is in [SESSION_REPORT.md](SESSION_REPORT.md). The removed build-your-own-bug sandbox is kept on the `archive/creature-sandbox-focus` branch.

## Requirements

- Unity 6 LTS (the scripts use `Rigidbody.linearVelocity`, which needs Unity 6)
- Universal Render Pipeline (URP)
- Input System package (`com.unity.inputsystem`)

## First-time setup

The repo holds `Assets/` and Git config only. Unity makes `ProjectSettings/` and `Packages/` for you:

1. In Unity Hub, create a new project from the **Universal 3D** template, named `DragonflyHunter`.
2. Close Unity. In a terminal, inside the new project folder:
   ```
   git init
   git lfs install
   git remote add origin https://github.com/<you>/dragonfly-hunter.git
   git fetch origin
   git checkout -f -B main origin/main
   ```
3. Reopen the project. If Unity asks to enable the new Input System backends, say yes.
4. Commit `ProjectSettings/` and `Packages/` once so future clones open straight away.

## Play a life

A whole life happens in one live scene, `MarshRun`. Nothing loads between stages, so an online marsh carries on through molts, deaths and hatches. Open `MarshRun` and press Play.

1. **Hatch.** Pick Dragonfly or Praying Mantis, then a colour morph, and press Hatch. Morphs are unlocked by your bloodline and are only for looks. Your first morph also opens one Instinct, a small bonus for dragonflies.
2. **Juvenile (about 40 seconds).** A dragonfly nymph hunts in the sunken pond and hides from the fish; a mantis nymph hunts in the reeds. Fill the growth bar, then molt with **E** (or **Y**).
3. **Adult.** You grow by living, eating and winning fights: Young Adult, Prime, then Apex Elder. Each stage is visibly bigger.
4. **Apex Elder.** Claim the territory in the middle of the marsh and defend it for a minute, or lay eggs: a dragonfly at the better pond, a mantis that holds the territory on the reed inside it. Each life adds to your bloodline once. Eggs end the life; defending does not. While someone holds the territory, extra flies and moths come to it.
5. **Death ends the life.** The recap shows how far you got. Press **R** (or **Start**) and hatch again.

The day loops every 9 minutes. Birds hunt harder at dusk and at night.

### Dragonfly

You hunt in the air. Hold right click (**B** / **Circle**) to focus on prey: a marker shows where the two of you would meet. Gold and pulsing means a strike would land in reach. Let go and you dash to that point in a straight line that cannot be steered, so prey that turns early escapes. Each strike costs stamina, which comes back fast on a perch and very slowly in the air. Perching is also when birds, mantises and other players can take you, and the edge of the screen points at the danger.

Food is always running out. Easy flies hold a straight line; moths and the horsefly weave on a steady beat; rival dragonflies sidestep a dash. Bigger prey feeds you more growth.

### Praying Mantis

You hunt from the ground and win by not being seen. Keep still, or stalk with **Ctrl** / **C** (**LB**), to build camouflage; reeds help. Pounce with **Space**, grab with right click or **Q**. A dragonfly grabbed off its perch from an ambush dies at once. Press grab again to let go of what you hold, or pounce to let go and leap away. Your wind-up can be seen and heard, and a quick dash slips it. Birds hunt a mantis in the open: freeze or reach cover when one calls.

### Other bugs

The marsh is stocked with NPC dragonflies, moths, mantises and birds, run by the host (`MarshNpcSpawner`, `NpcAiBrain`). Moths are prey, not playable. The 12 player slots are shared: as players join, NPCs make room.

`NymphTest` and `FlightTest` stay as sandboxes for one stage each.

## What is switched off

| Switch | Default | What it brings back |
| --- | --- | --- |
| `MarshRunClock.ExtractionRunEnabled` | off | The timed 15-minute marsh run with a one-way nightfall |
| `HatchQuirk.Enabled` | off | A random stat quirk on each hatch |

`BirdMantisRules.Enabled` is on. Turn it off to stop birds hunting player mantises.

All three are static properties set from code, and they reset at each Play. Eco-Points are gone; old saves that have them still load.

## Pacing log

In the Editor and in development builds, the console gets a `[Pacing]` line every 60 seconds of play and one when a life ends: catches, strikes and kills per minute, the time each growth stage was reached, and how the life ended. Release builds do not contain it (`PlaytestPacingLog`).

## Quick Test Mode

For fast playtesting, tick **Dragonfly Hunter > Quick Test Mode** in the editor. It is off by default, saved per machine, and always off in builds. While it is on, the nymph can molt after 3 tadpoles, the adult needs only 1 fly before it can lay eggs, the catch zone is twice as big, and the adult cannot starve. Turn it off to judge how hunting feels. A "QUICK TEST MODE" badge shows in the corner while it is on.

## Play the nymph prototype

1. Menu **Dragonfly Hunter > Build Nymph Test Scene**. This builds `Assets/Scenes/NymphTest.unity` with the pond, nymph, tadpoles, a fish, and reed beds.
2. Press Play.

| Action | Keyboard and mouse | Gamepad |
| --- | --- | --- |
| Swim forward / back | W / S | Left stick up / down |
| Turn | A / D | Left stick left / right |
| Jet dash | Left Shift | B / Circle |
| Strike (jaw) | Space or left click | A / Cross |
| Molt (grown, in reeds) | E | Y / Triangle |
| Restart after death | R | Start |

The nymph moves relative to the camera in both scenes. For tank controls, select the Nymph and change **Control Scheme**.

Catch tadpoles to grow. Hide in the reeds when the fish comes. Fill the growth bar to reach the molt prompt.

## Play the flight prototype

1. Menu **Dragonfly Hunter > Build Flight Test Scene**. This builds `Assets/Scenes/FlightTest.unity`: a pond at dragonfly scale with huge lily pads and reeds, the adult dragonfly, and flies.
2. Press Play and click the Game view to capture the mouse (Esc frees it).

| Action | Keyboard and mouse | Gamepad |
| --- | --- | --- |
| Aim | Mouse | Right stick |
| Fly forward/back, strafe | WASD | Left stick |
| Climb / drop | Space / Ctrl or C | RB / LB |
| Dash (Double Dash: 2 charges, back one at a time) | Left Shift | A / Cross or RT |
| Bite | Left click / F | X / Square |
| Lay eggs (dragonfly in the better pond, mantis at the territory's reed) | Hold E | Hold Y / Triangle |
| Next generation / restart | R | Start |
| Focus (hold), intercept (release) | Right click | B / Circle |

The marker shows where to meet the targeted fly, not where it is now. A fly that enters the "leg basket" in front of your head is caught.

## Play online

Up to 12 players share one marsh over Unity Gaming Services. The host is a player, and Relay carries the traffic, so nobody opens ports.

**One-time setup (per Unity Cloud project):**

1. **Edit > Project Settings > Services**: link the project to a Unity Cloud project.
2. In the [Unity Dashboard](https://cloud.unity.com), turn on **Authentication** (anonymous sign-in), **Lobby**, **Relay** and **Vivox** for that project.
3. Packages: `com.unity.services.multiplayer` (sessions, Lobby, Relay) and `com.unity.services.vivox` (voice). Authentication and Core come with them.

No keys live in the repo: the cloud link is in `ProjectSettings/ProjectSettings.asset`, and the services read it at runtime.

**Playing:** open **MarshRun** and use the marsh panel at the top right. **Quick Play** joins an open marsh or hosts one. **Browse** lists public marshes, **Host public / private** starts one (private ones show a join code), and **Join code** joins a friend's. You only meet players on the same game version (`Application.version`) and the same `NetworkBuild.ProtocolRevision`. Raise the revision whenever a network message, RPC, NetworkVariable or networked prefab changes. Each player raises their own juvenile; others can see it but not touch it. After the molt, the adult joins the shared marsh.

**Voice:** each marsh has a 3D voice channel. Voices are full volume within 6 m and gone by 40 m. Hold **V** (gamepad View) to talk, or tick **Open mic**. **Mute other players** silences everyone.

**Testing on one PC:** **Window > Multiplayer > Multiplayer Play Mode**, turn on Player 2, press Play, host in one window and join in the other. Each window signs in as its own player. Use headphones: both windows share one mic and speaker.

**When the host leaves,** the marsh ends for everyone and players return to single-player. A player whose connection drops gets **Rejoin last marsh**. All limits and voice distances are in `Assets/Scripts/Networking/MarshSessionConfig.cs`.

## Code layout

| Folder | What lives there |
| --- | --- |
| `Assets/Scripts/Core` | The rules, as plain C# with tests: growth (`LifeGrowth` rules, `GrowthStage`), prestige (`Prestige/`), interception (`InterceptSolver`, `InterceptDash`), mantis (`Mantis/`), prey and NPC minds (`NpcAi/`, `Marsh/`), the day loop, saves (`SaveSystem`), plus `GameSession` and `RunState` |
| `Assets/Scripts/Adult` | Dragonfly flight, chase camera, fly prey and spawner, intercept prediction and aim assist, catch and feedback, hunger, diving birds, the better pond |
| `Assets/Scripts/Networking` | Online marshes: UGS sign-in, sessions (Quick Play, browser, host, join, leave), connection approval and per-species spawning, `MarshBugs` (players and NPC bugs that predators and prey look up), networked dragonfly, proximity voice, the marsh panel |
| `Assets/Scripts/Nymph` | Nymph movement, jaw strike, prey, prey spawner, fish predator, cover, camera |
| `Assets/Scripts/UI` | HUDs, menus, Species Select and Hatch, the life recap (all IMGUI, no scene wiring), `ThreatFeedback` (vignette, rumble, impact punches) |
| `Assets/Scripts/Editor` | Scene builders that wire up the greybox test scenes from code |

## Threat and game feel

Predator pressure, starvation, and hits share `RunState`: `ThreatIntensity` (0 to 1) and the `Feedback` event (`ThreatBeat`: lock, dive, shield, husk burst, jaw strike, catches, reed ambush, kill). `ThreatFeedback` on RunSystems turns that into a red edge, camera rumble, and short punches. It drives a URP Volume when one is present (vignette, color, chromatic aberration, and hunger desaturation) and always draws a screen-edge overlay from a texture it builds once, so greybox scenes read before that volume is tuned.

Playing a scene that already has a fish, bird, or hunger bar shows the effect without a rebuild: the presenter adds itself on load. Rebuild so the presenter and the global volume sit in the hierarchy, where you can tune them:

- **Dragonfly Hunter > Build Nymph Test Scene** — swim in front of the fish. The edge pulses faster as it closes; hide in reeds or break away and it eases off. Strike near a tadpole for the jaw and catch ticks.
- **Dragonfly Hunter > Build Marsh Run Scene** — fly low until a bird locks, then dives (red flash and a fov kick). Turn Quick Test Mode off and skip flies to watch the edge close in and the picture desaturate as food runs out.

Colors, pulse speed, rumble, fov kicks, and the hunger threshold are serialized on `ThreatFeedback`. How hard a chase or dive reports is serialized on the Fish and the Bird.

## Tuning

Every gameplay number is a serialized field. Select the Nymph, Fish, Bird, or `ThreatFeedback` and adjust in the Inspector while playing to find the feel, then copy good values back into the defaults.

Adult fighting numbers live in two assets, `Assets/Resources/Combat/DragonflyCombatProfile` and `MothCombatProfile` (menu **Dragonfly Hunter > Build Species Combat Profiles** makes them if missing): adult vitality, bite damage, range and cooldown, dash charges, recharge, distance, speed, ease and carry, and the moth's Dust Burst cooldown, radius, lifetime, slow, linger and dim. Dash and dust edits apply live; bite and vitality edits apply from the next Play.
