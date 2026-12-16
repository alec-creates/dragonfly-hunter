# Dragonfly Hunter

A dragonfly life-cycle roguelike made in Unity with C#. You start each generation as a nymph hunting underwater, molt into an adult dragonfly, fly off to find a better pond, and evolve your lineage over many generations.

**Status:** Milestones 1 to 5 are in code (nymph hunt, adult flight, a full generation, evolution, threat and game feel). Milestone 6 adds mid-run instar and emergence perks, a push-your-luck clutch, mechanical mutations, and mutation rerolls. Still greybox. The checked-in editor in `ProjectSettings/ProjectVersion.txt` is Unity `6000.6.6f1`. Rebuild the test scenes so the threat presenter and volume are in the hierarchy.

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

## Play a full generation

A whole life happens in one live scene, `MarshRun`: the nymph pond lies under the birth pond at the south end, and molting brings the adult out right above it. Nothing loads between stages, so an online marsh carries on through molts, deaths and hatches.

1. Run all three builders once: **Dragonfly Hunter > Build Nymph Test Scene**, **Build Flight Test Scene** and **Build Marsh Run Scene**. Each adds its scene to the build list.
2. Open `MarshRun` and press Play. A new lineage picks its species first (only the dragonfly has a body so far).
3. Hunt as a nymph. At halfway on the growth bar an **Instar molt** card pauses the pond: pick 1 of 3 temporary perks (click, or keys **1** / **2** / **3**). The white tick on the growth bar is that halfway mark. It also fires in Quick Test Mode, usually on the second tadpole.
4. Fill the growth bar, swim into a reed bed and press **E** (or **Y**) to climb out and molt.
5. The adult appears above the reed bed you climbed, among the emergence reeds. After the molt fade, an **Emergence** card offers 1 of 3 temporary perks for that flight. Same controls.
6. As an adult, keep your food bar up by catching flies, dart away from diving birds, and follow the light column to the better pond.
7. Once you have enough flies (3 normally, 1 in Quick Test Mode), hover in the pond and hold **E** (or **Y**) to lay eggs safely. Or keep hunting: each extra fly builds a **clutch bonus** (EP banked when you lay, and every second extra fly earns a mutation reroll) while birds hunt harder.
8. On the evolution screen, spend a free reroll or 8 EP to roll a fresh mutation offer. Press **R** (or **Start**) to hatch the next generation, back in the pond as a nymph.

Temporary perks are not lineage mutations. They end when the next generation hatches. Laying eggs at the quota, with no extra flies, works exactly as before.

Dying at any point ends the lineage; press **R** to start a new one in the pond. Species Select then offers the species you just played first (**Keep**, or **R** again), or another. Evolution points carry over from nymph to adult and between generations.

`NymphTest` and `FlightTest` stay as sandboxes for one stage each. Molting in `NymphTest` loads `MarshRun` and starts there as the adult.

Habitat zones (`HabitatZone`, under **LiveMarsh**) say where each species' juvenile starts: the sunken pond for dragonfly nymphs, the meadow grass for moth larvae, and a placeholder reed zone for mantis nymphs, still to come. `EcosystemDirector` runs the ecosystem planner offline and on the host, and `MarshNpcSpawner` keeps the marsh stocked with NPC bugs to match: orange-red NPC dragonflies over the whole marsh, moths over the meadow, and mantises in the reed thicket (moth and mantis bodies are placeholders). The 12 player slots are shared: as players join, NPC backfill leaves. Each NPC runs its own `NpcAiBrain` (through `NpcAiDriver`) on the host, holding a territory around its spawn zone; clients only see its synced position. Rain, hiding plants, parts and holding still all change how far bugs are spotted (`BugVisibility`, `MarshSight`), and birds will now and then take a moth in plain sight, so a Broad Fern is worth ducking into. Catch moths in your basket for EP like flies. NPC dragonflies hunt moths, and a mantis that has held still in the reeds can snatch a dragonfly, you included, so don't hover low in the thicket. A dead NPC is replaced after its species' respawn cooldown.

### Play as the Moth

Pick **Moth** in Species Select. You start as a caterpillar in the meadow grass west of the route (W/S crawl, A/D turn, Shift scurries). Crawl over leaves to eat and grow; the first leaf is the *Larva fed* milestone. Once grown, press **E** (or **Y**) to spin a cocoon and emerge in place as the adult moth.

The adult flies with the dragonfly's controls but is slower and floatier: it eases into speed, drifts down when you stop climbing, and turns tightly, so it can weave between the meadow's grass stems. Shift is a single short, floaty dash (one charge, about 6 s to come back), right click is the evasive flutter (a quick sideways jink that opens a dodge), and Q releases **Dust Burst**: a small cloud of scale dust that slows and dims the view of enemies inside it (about 8 s cooldown). Hover inside a yellow flower to sip nectar (it closes and refills after a while); four sips fill the nectar bar. The glowing purple **rare bloom** is a milestone of its own, and getting clear of a dragonfly that came close counts as *Evaded a predator*. With full nectar, fly to the dark green **host plant** in the meadow's north-west corner and hold **E** to lay your eggs and finish the generation. The moth HUD tracks nectar and the four milestones, which the account banks through `MothLifeTracker`.

You are prey: NPC dragonflies hunt you, and online a dragonfly player can catch you in their basket like a fly. Birds leave moths alone for now.

## Evolution between generations

After laying eggs, the evolution screen opens (mouse or trackpad):

- **Body parts:** spend EP to raise Eyes, Wings, Jaws or Legs, up to tier III (10 / 20 / 35 EP). Each tier stacks its bonus again.
- **Mutation:** pick 1 of 3 random mutations you do not already own. Rare genes stay out of that offer until you eat the prey that carries them. You must pick one to hatch, unless every available mutation is already in the lineage.
- **Reroll:** spend a clutch reroll, or 8 EP, to replace that offer. The button stays off when the offer already contains every mutation you do not own.
- Mechanical mutations sit alongside the stat bumps: **Reed Ambush** (bonus EP and a fresh jet dash from the reeds), **Molt Husk** (one shield per life stage, then a stun and a burst away), **Hyper Metabolism** (faster flight and dart, hungrier), **Thermal Glide** (hovering or gliding slowly eases hunger and recharges the dart).
- **Family tree:** every generation's mutation and upgrades are listed.

Death ends the lineage and earns **genetic memory** (5 per generation completed, plus 1 per 10 EP). New lineages start with bonus EP equal to your genetic memory, up to 50.

Progress saves automatically to `lineage.json` in Unity's persistent data folder. **Dragonfly Hunter > Diagnostics > Clear Save Data** wipes it, including discovered genes. All parts and mutations are defined in `Assets/Scripts/Core/Evolution.cs`.

## Rare genes

Four mutations are discovered by eating a rare prey, then stay unlocked for every lineage after that:

| Prey | Stage | Gene | Id |
| --- | --- | --- | --- |
| Armored Beetle Larva | Nymph | Chitin Plating | `chitin_plating` |
| Swift Minnow | Nymph | Jet Fin | `jet_fin` |
| Speedy Horsefly | Adult | Turbo Wings | `turbo_wings` |
| Glowing Moth | Adult | Luminous Sight | `luminous_sight` |

The first catch shows a banner and adds the gene to the evolution pool. Later catches of the same prey still grant bonus EP and a smaller callout. The evolution screen and the lineage-over screen list `Genes Discovered (X / 4)`, with `???` for genes you have not eaten yet.

NymphTest has one Armored Beetle Larva (slow, sticks to the reed beds) and one Swift Minnow (darts away when you get close). MarshRun has one Speedy Horsefly (fast, zig-zags) and one Glowing Moth (slow glowing loops). Each comes back 25 seconds after you eat it. The scene builders add these spawners, and **Dragonfly Hunter > Build Rare Prey Prefabs** rebuilds just the prefabs in `Assets/Prefabs/`. To make another rare prey, add `RarePreyGene` to a prey or fly (same object as `Prey` or `FlyPrey`), set **Mutation Id** to the id above, and optionally **Species Name**. Turn on **Use Custom Movement** when another script moves that creature; flies should call `SetExternalVelocity` so the lead marker stays honest. Discovered ids live in `lineage.json` and survive death.

## Quick Test Mode

For fast playtesting, tick **Dragonfly Hunter > Quick Test Mode** in the editor. It is off by default, saved per machine, and always off in builds. While it is on:

- the nymph is ready to molt after 3 tadpoles, and the instar card still opens once growth passes halfway (the second tadpole)
- the adult only needs 1 fly before it can lay eggs; the next flies are clutch bonus
- the fly catch zone is twice as big
- the adult can't starve, so Hyper Metabolism's hunger cost and Thermal Glide's hunger relief do not show. Turn Quick Test Mode off to feel those. Speed, dart, and the rest of the mutations still apply.

A "QUICK TEST MODE" badge shows in the corner while it is on.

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

The nymph uses tank controls by default. To switch back to screen-direction controls, select the Nymph and set **Control Scheme** to Camera Relative.

Catch tadpoles to earn evolution points and grow. Hide in the reeds when the fish comes. Fill the growth bar to reach the molt prompt.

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
| Flutter (moth) | Right click | B / Circle |
| Dust Burst (moth) | Q | LT |
| Lay eggs (in the better pond) | Hold E | Hold Y / Triangle |
| Next generation / restart | R | Start |

The gold marker shows where to meet the targeted fly, not where it is now. Fly or dart into that point; a fly that enters the green "leg basket" in front of your head is caught. Light aim assist pulls your aim toward the marker when you're already close.

## Play online

Up to 12 players share one marsh over Unity Gaming Services. The host is a player, and Relay carries the traffic, so nobody opens ports.

**One-time setup (per Unity Cloud project):**

1. **Edit > Project Settings > Services**: link the project to a Unity Cloud project.
2. In the [Unity Dashboard](https://cloud.unity.com), turn on **Authentication** (anonymous sign-in), **Lobby**, **Relay** and **Vivox** for that project.
3. Packages: `com.unity.services.multiplayer` (sessions, Lobby, Relay) and `com.unity.services.vivox` (voice). Authentication and Core come with them.

No keys live in the repo: the cloud link is in `ProjectSettings/ProjectSettings.asset`, and the services read it at runtime.

**Playing:** open **MarshRun** and use the marsh panel at the top right. **Quick Play** joins an open marsh or hosts one. **Browse** lists public marshes, **Host public / private** starts one (private ones show a join code), and **Join code** joins a friend's. You only meet players on the same game version (`Application.version`). Every player's life starts as a nymph in their own copy of the pond (other players can't see it yet); once it molts, the adult joins the shared marsh above and everyone sees it. A new lineage picks its species in the pond.

**Voice:** each marsh has a 3D voice channel. Voices are full volume within 6 m and gone by 40 m. Hold **V** (gamepad View) to talk, or tick **Open mic**. **Mute other players** silences everyone.

**Testing on one PC:** **Window > Multiplayer > Multiplayer Play Mode**, turn on Player 2, press Play, host in one window and join in the other. Each window signs in as its own player. Use headphones: both windows share one mic and speaker.

**When the host leaves,** the marsh ends for everyone and players return to single-player. A player whose connection drops gets **Rejoin last marsh**. All limits and voice distances are in `Assets/Scripts/Networking/MarshSessionConfig.cs`.

## Code layout

| Folder | What lives there |
| --- | --- |
| `Assets/Scripts/Core` | `GameSession` (lineage, phase changes, evolution, rare-gene unlocks, mid-run perk cards, rerolls, saving), `RunState` (per-scene EP, growth, death, shields, husk burst, threat intensity and feedback beats), `Evolution` (body parts, mutations, `Traits.Get`), `RarePreyGene`, `MidRunPerks`, `ClutchBonus`, `SaveSystem` (JSON save; new fields default safely on old `lineage.json` files), shared input, Quick Test Mode |
| `Assets/Scripts/Adult` | Dragonfly flight, chase camera, fly prey and spawner, intercept prediction and aim assist, catch and feedback, hunger, diving birds, the better pond |
| `Assets/Scripts/Networking` | Online marshes: UGS sign-in, sessions (Quick Play, browser, host, join, leave), connection approval and per-species spawning, `MarshBugs` (players and NPC bugs that predators and prey look up), networked dragonfly, proximity voice, the marsh panel |
| `Assets/Scripts/Nymph` | Nymph movement, jaw strike, prey, prey spawner, fish predator, cover, camera |
| `Assets/Scripts/UI` | Placeholder HUDs, instar and emergence cards, clutch readout, evolution screen with reroll and gene codex, discovery toast, lineage-over screen (IMGUI, no scene wiring), `ThreatFeedback` (vignette, rumble, impact punches) |
| `Assets/Scripts/Editor` | Scene builders that wire up the greybox test scenes from code |

## Threat and game feel

Predator pressure, starvation, and hits share `RunState`: `ThreatIntensity` (0 to 1) and the `Feedback` event (`ThreatBeat`: lock, dive, shield, husk burst, jaw strike, catches, reed ambush, clutch heat). `ThreatFeedback` on RunSystems turns that into a red edge, camera rumble, and short punches. Hunting past the egg quota raises the bird's threat floor, so the edge creeps in before the next dive. It drives a URP Volume when one is present (vignette, color, chromatic aberration, and hunger desaturation) and always draws a screen-edge overlay from a texture it builds once, so greybox scenes read before that volume is tuned.

Playing a scene that already has a fish, bird, or hunger bar shows the effect without a rebuild: the presenter adds itself on load. Rebuild so the presenter and the global volume sit in the hierarchy, where you can tune them:

- **Dragonfly Hunter > Build Nymph Test Scene** — swim in front of the fish. The edge pulses faster as it closes; hide in reeds or break away and it eases off. Strike near a tadpole for the jaw and catch ticks.
- **Dragonfly Hunter > Build Marsh Run Scene** — fly low until a bird locks, then dives (red flash and a fov kick). Turn Quick Test Mode off and skip flies to watch the edge close in and the picture desaturate as food runs out.
- Thick Exoskeleton: finish a generation, pick that mutation, hatch, and take a predator hit. The shield punch is cyan, and the run continues.

Colors, pulse speed, rumble, fov kicks, and the hunger threshold are serialized on `ThreatFeedback`. How hard a chase or dive reports is serialized on the Fish and the Bird.

## Tuning

Every gameplay number is a serialized field. Select the Nymph, Fish, Bird, or `ThreatFeedback` and adjust in the Inspector while playing to find the feel, then copy good values back into the defaults.

Adult fighting numbers live in two assets, `Assets/Resources/Combat/DragonflyCombatProfile` and `MothCombatProfile` (menu **Dragonfly Hunter > Build Species Combat Profiles** makes them if missing): adult vitality, bite damage, range and cooldown, dash charges, recharge, distance, speed, ease and carry, and the moth's Dust Burst cooldown, radius, lifetime, slow, linger and dim. Dash and dust edits apply live; bite and vitality edits apply from the next Play.
