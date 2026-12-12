# Dragonfly Hunter

A dragonfly life-cycle roguelike made in Unity with C#. You start each generation as a nymph hunting underwater, molt into an adult dragonfly, fly off to find a better pond, and evolve your lineage over many generations.

**Status:** Milestones 1 to 3 done (nymph hunt, adult flight, one full generation). Milestone 4 (evolution and the generational roguelike loop) in progress, greybox. Milestone 5 (threat and game feel) is in code; rebuild the test scenes so the threat presenter and volume are in the hierarchy.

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

1. Run all three builders once: **Dragonfly Hunter > Build Nymph Test Scene**, **Build Flight Test Scene** and **Build Marsh Run Scene**. Each adds its scene to the build list.
2. Open `NymphTest` and press Play.
3. Hunt as a nymph until the growth bar is full, swim into a reed bed and press **E** (or **Y**) to climb out and molt.
4. As an adult in the marsh, keep your food bar up by catching flies, dart away from diving birds, and follow the light column to the better pond.
5. Hover in the pond and hold **E** (or **Y**) to lay eggs. Press **R** (or **Start**) to hatch the next generation.

Before laying eggs the adult must have eaten 3 flies this generation.

Dying at any point ends the lineage; press **R** to start a new one. Evolution points carry over from nymph to adult and between generations.

## Evolution between generations

After laying eggs, the evolution screen opens (mouse or trackpad):

- **Body parts:** spend EP to raise Eyes, Wings, Jaws or Legs, up to tier III (10 / 20 / 35 EP). Each tier stacks its bonus again.
- **Mutation:** pick 1 of 3 random mutations (for example Thick Exoskeleton survives one predator attack per life stage). You must pick one to hatch.
- **Family tree:** every generation's mutation and upgrades are listed.

Death ends the lineage and earns **genetic memory** (5 per generation completed, plus 1 per 10 EP). New lineages start with bonus EP equal to your genetic memory, up to 50.

Progress saves automatically to `lineage.json` in Unity's persistent data folder. **Dragonfly Hunter > Delete Save Data** wipes it. All parts and mutations are defined in `Assets/Scripts/Core/Evolution.cs`.

## Quick Test Mode

For fast playtesting, tick **Dragonfly Hunter > Quick Test Mode** in the editor. It is off by default, saved per machine, and always off in builds. While it is on:

- the nymph is ready to molt after 3 tadpoles
- the adult only needs 1 fly before it can lay eggs
- the fly catch zone is twice as big
- the adult can't starve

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
| Dart | Left Shift | A / Cross or RT |
| Lay eggs (in the better pond) | Hold E | Hold Y / Triangle |
| Next generation / restart | R | Start |

The gold marker shows where to meet the targeted fly, not where it is now. Fly or dart into that point; a fly that enters the green "leg basket" in front of your head is caught. Light aim assist pulls your aim toward the marker when you're already close.

## Code layout

| Folder | What lives there |
| --- | --- |
| `Assets/Scripts/Core` | `GameSession` (lineage, phase changes, evolution, saving; survives scene loads), `RunState` (per-scene EP, growth, death, shields, threat intensity and feedback beats), `Evolution` (body parts, mutations, `Traits.Get`), `SaveSystem` (JSON save), shared input, Quick Test Mode |
| `Assets/Scripts/Adult` | Dragonfly flight, chase camera, fly prey and spawner, intercept prediction and aim assist, catch and feedback, hunger, diving birds, the better pond |
| `Assets/Scripts/Nymph` | Nymph movement, jaw strike, prey, prey spawner, fish predator, cover, camera |
| `Assets/Scripts/UI` | Placeholder HUDs, evolution and lineage-over screens (IMGUI, swapped for real UI in Milestone 6), `ThreatFeedback` (vignette, rumble, impact punches) |
| `Assets/Scripts/Editor` | Scene builders that wire up the greybox test scenes from code |

## Threat and game feel

Predator pressure, starvation, and hits share `RunState`: `ThreatIntensity` (0 to 1) and the `Feedback` event (`ThreatBeat` — lock, dive, shield, jaw strike, prey catch, fly catch). `ThreatFeedback` on RunSystems turns that into a red edge, camera rumble, and short punches. It drives a URP Volume when one is present (vignette, color, chromatic aberration, and hunger desaturation) and always draws a screen-edge overlay from a texture it builds once, so greybox scenes read before that volume is tuned.

Playing a scene that already has a fish, bird, or hunger bar shows the effect without a rebuild: the presenter adds itself on load. Rebuild so the presenter and the global volume sit in the hierarchy, where you can tune them:

- **Dragonfly Hunter > Build Nymph Test Scene** — swim in front of the fish. The edge pulses faster as it closes; hide in reeds or break away and it eases off. Strike near a tadpole for the jaw and catch ticks.
- **Dragonfly Hunter > Build Marsh Run Scene** — fly low until a bird locks, then dives (red flash and a fov kick). Turn Quick Test Mode off and skip flies to watch the edge close in and the picture desaturate as food runs out.
- Thick Exoskeleton: finish a generation, pick that mutation, hatch, and take a predator hit. The shield punch is cyan, and the run continues.

Colors, pulse speed, rumble, fov kicks, and the hunger threshold are serialized on `ThreatFeedback`. How hard a chase or dive reports is serialized on the Fish and the Bird.

## Tuning

Every gameplay number is a serialized field. Select the Nymph, Fish, Bird, or `ThreatFeedback` and adjust in the Inspector while playing to find the feel, then copy good values back into the defaults.
