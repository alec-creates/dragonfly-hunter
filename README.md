# Dragonfly Hunter

A dragonfly life-cycle roguelike made in Unity with C#. You start each generation as a nymph hunting underwater, molt into an adult dragonfly, fly off to find a better pond, and evolve your lineage over many generations.

**Status:** Milestone 1 (nymph hunt loop) done. Milestone 2 (adult flight and intercept catch) in progress, greybox.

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

## Play the nymph prototype

1. Menu **Dragonfly Hunter > Build Nymph Test Scene**. This builds `Assets/Scenes/NymphTest.unity` with the pond, nymph, tadpoles, a fish, and reed beds.
2. Press Play.

| Action | Keyboard and mouse | Gamepad |
| --- | --- | --- |
| Swim | WASD or arrows | Left stick |
| Jet dash | Left Shift | B / Circle |
| Strike (jaw) | Space or left click | A / Cross |
| Restart | R | Start |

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
| Restart | R | Start |

The gold marker shows where to meet the targeted fly, not where it is now. Fly or dart into that point; a fly that enters the green "leg basket" in front of your head is caught. Light aim assist pulls your aim toward the marker when you're already close.

## Code layout

| Folder | What lives there |
| --- | --- |
| `Assets/Scripts/Core` | `RunState`: EP, growth, death and restart for the current run |
| `Assets/Scripts/Adult` | Dragonfly flight, chase camera, fly prey and spawner, intercept prediction and aim assist, catch and feedback |
| `Assets/Scripts/Nymph` | Nymph movement, jaw strike, prey, prey spawner, fish predator, cover, camera |
| `Assets/Scripts/UI` | Placeholder HUD (IMGUI, swapped for real UI in Milestone 6) |
| `Assets/Scripts/Editor` | Scene builders that wire up the greybox test scenes from code |

## Tuning

Every gameplay number is a serialized field. Select the Nymph, Fish, or a Tadpole prefab and adjust in the Inspector while playing to find the feel, then copy good values back into the defaults.
