# Dragonfly Hunter

A dragonfly life-cycle roguelike made in Unity with C#. You start each generation as a nymph hunting underwater, molt into an adult dragonfly, fly off to find a better pond, and evolve your lineage over many generations.

**Status:** Milestone 1, the nymph hunt loop (greybox).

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

## Code layout

| Folder | What lives there |
| --- | --- |
| `Assets/Scripts/Core` | `RunState`: EP, growth, death and restart for the current run |
| `Assets/Scripts/Nymph` | Nymph movement, jaw strike, prey, prey spawner, fish predator, cover, camera |
| `Assets/Scripts/UI` | Placeholder HUD (IMGUI, swapped for real UI in Milestone 6) |
| `Assets/Scripts/Editor` | Scene builder that wires up the greybox test scene from code |

## Tuning

Every gameplay number is a serialized field. Select the Nymph, Fish, or a Tadpole prefab and adjust in the Inspector while playing to find the feel, then copy good values back into the defaults.
