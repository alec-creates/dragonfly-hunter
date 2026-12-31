# AGENTS.md — Shared Engineering Playbook

Single source of truth for every coding agent working on this repository:
**Claude Code** (local Lead + subagents), **Grok Build** (cloud agents), and **Cursor**.
`CLAUDE.md` points here; Cursor users can reference this file from `.cursor/rules/`.

## 1. Project target

- **Game:** Dragonfly Hunter, an Isle-style insect survival game built on the dragonfly's midair hunting success: hatch as a dragonfly or praying mantis, grow to Apex Elder, and die for good. There is no build-your-own-bug sandbox; do not reintroduce parts, perks, loadouts, genes or extraction.
- **Engine target for this agent kit:** Unity 6, editor `6000.6.7f1`.
- **Checked-in editor:** `ProjectSettings/ProjectVersion.txt` is `6000.6.6f1` (`d20c9ac777da`). That file is the source of truth for which Editor opens the project. Report the difference; do not edit `ProjectVersion.txt` to match `6000.6.7f1`.
- **Language:** C# (Unity 6 runtime).
- **Project root:** this repository root. `Assets/`, `Packages/`, and `ProjectSettings/` sit next to this file. There is no Unity subfolder and no `Assets/_Project/` tree.
- **Packages in use:** Universal Render Pipeline (`com.unity.render-pipelines.universal`), Input System (`com.unity.inputsystem`), uGUI (`com.unity.ugui`), Netcode for GameObjects (`com.unity.netcode.gameobjects` 2.x; 3.x needs Unity 6000.7), and Multiplayer Play Mode (`com.unity.multiplayer.playmode`) for Host + Client tests in one Editor. Check `Packages/manifest.json` before relying on any other package. Unity Test Framework is not a direct dependency (it only appears transitively in `Packages/packages-lock.json`).
- **Assemblies:** `Assets/Scripts/Core/DragonflyHunter.Core.asmdef` is `DragonflyHunter.Core` (`autoReferenced: true`). Every script under `Assets/Scripts/Core/` compiles into it. Gameplay and editor scripts stay in `Assembly-CSharp` and `Assembly-CSharp-Editor` and still see Core. EditMode tests are `Assets/Tests/EditMode/DragonflyHunter.Tests.EditMode.asmdef` (`DragonflyHunter.Tests.EditMode`). That assembly is Editor-only and references `DragonflyHunter.Core`, not `Assembly-CSharp`. An asmdef cannot reference `Assembly-CSharp`. New Core scripts go in `Assets/Scripts/Core/` (they join `DragonflyHunter.Core`). New EditMode tests go in `Assets/Tests/EditMode/` (they join `DragonflyHunter.Tests.EditMode`). Do not add a second test asmdef, and do not add Nymph, Adult, UI, Networking, or Editor asmdefs unless a task asks.
- **Solution:** `dragonfly-hunter.slnx` lists the default `Assembly-CSharp` and `Assembly-CSharp-Editor` projects. Unity adds `DragonflyHunter.Core` and `DragonflyHunter.Tests.EditMode` when the Editor regenerates the solution. Do not hand-edit the slnx for that.

## 2. Where code and content live

Match the folders that already exist. Do not introduce `Assets/_Project/`.

| Area | Path | What belongs there | Namespace |
| :- | :- | :- | :- |
| **Shared rules and session** | `Assets/Scripts/Core/` | Lineage session, run state, evolution catalog, traits, save models, shared input, Quick Test Mode. `Evolution` and `SaveSystem` are plain C#. `GameSession` and `RunState` are `MonoBehaviour`s. | `DragonflyHunter.Core` |
| **Nymph gameplay** | `Assets/Scripts/Nymph/` | Underwater movement, strike, prey, fish, cover, top-down camera. | `DragonflyHunter.Nymph` |
| **Adult gameplay** | `Assets/Scripts/Adult/` | Flight, chase camera, flies, intercept assist, catch, hunger, birds, the better pond. | `DragonflyHunter.Adult` |
| **Networking** | `Assets/Scripts/Networking/` | Netcode for GameObjects glue: session queries (`NetSession`), the player prefab's owner gating (`NetworkDragonfly`), rebinding camera and HUD to the local player, and the IMGUI Host / Join panel (`NetworkConnectUI`). The host runs prey and predators; gameplay asks `NetSession` so single-player works with no session. | `DragonflyHunter.Networking` |
| **HUD** | `Assets/Scripts/UI/` | Placeholder HUDs and run screens drawn with IMGUI (`OnGUI`). Not UI Toolkit. | `DragonflyHunter.UI` |
| **Editor tools** | `Assets/Scripts/Editor/` | Scene builders (`Dragonfly Hunter > Build … Scene`) and save / Quick Test menus. | `DragonflyHunter.EditorTools` |
| **Scenes** | `Assets/Scenes/` | `NymphTest`, `FlightTest`, `MarshRun`, `SampleScene`. | — |
| **Prefabs** | `Assets/Prefabs/` | `Fly`, `Tadpole`, the rare prey `ArmoredBeetleLarva`, `SwiftMinnow`, `SpeedyHorsefly`, `GlowingMoth`, and the networked `NetworkDragonfly` (player) and `Bird`. Network prefabs are listed in `Assets/DefaultNetworkPrefabs.asset`. | — |
| **Art and rendering** | `Assets/Art/`, `Assets/Settings/` | Materials and URP pipeline assets. | — |
| **Input asset** | `Assets/InputSystem_Actions.inputactions` | Template Input System asset. Gameplay currently reads devices in `NymphInput`, `FlightInput`, and `CommonInput`. | — |

Rules:
- New nymph behaviour goes in `Assets/Scripts/Nymph/`, adult behaviour in `Assets/Scripts/Adult/`, HUD in `Assets/Scripts/UI/`, network glue in `Assets/Scripts/Networking/`, and shared session, evolution, or save logic in `Assets/Scripts/Core/`.
- Multiplayer (MarshRun only for now): shared prey and predators run only where `NetSession.HasWorldAuthority` is true and are spawned with `NetSession.SpawnIfAuthority`; per-player systems (input, camera, HUD, threat feedback) follow the local owner. `NymphTest` stays single-player.
- Prefer plain C# (constructed with `new`, no scene lookups) for new rules that do not need a `GameObject`, following `Evolution` and `SaveSystem`. Leave existing `MonoBehaviour` gameplay where it is unless a task asks to move it.
- A `MonoBehaviour` that only forwards input into a plain C# type should stay thin. Do not invent a parallel `Runtime/` or `Data/` tree.
- Prefer composition over deep inheritance. Prefer interfaces for dependencies so tests can use fakes.
- Communicate across systems with C# events (`event Action<T>`) or the existing session/run objects. Avoid new global static state. `RunState.Instance` and `GameSession.Instance` are the current exceptions; do not add more singletons.
- Namespaces follow the table above. Editor code uses `DragonflyHunter.EditorTools`, not `DragonflyHunter.Editor`.

## 3. Data and tuning

- Gameplay numbers on components are `[SerializeField] private` fields so they can be tuned in the Inspector. See the README section "Tuning".
- The evolution catalog in `Assets/Scripts/Core/Evolution.cs` is code, not a set of `ScriptableObject` assets. It holds the stats and the old upgrades that saved games may still carry. The sandbox is cut: do not add parts or mutations.
- When a task does add a `ScriptableObject`, mark it with `[CreateAssetMenu]`, keep the asset data-only, and copy per-instance runtime state (health, timers, current EP) into a runtime object. Never store that state in a shared asset.
- Expose Inspector values through read-only properties when other types need them: `public float Speed => swimSpeed;`

## 4. Serialization safety

- Use `[SerializeField] private` fields, not public fields, for Inspector values.
- Match existing field names: camelCase with **no** leading underscore (`swimSpeed`, `dashCooldown`), as in `NymphController`. Do not rename fields to `_camelCase`.
- Renaming a serialized field breaks existing scene and prefab data. Add `[FormerlySerializedAs("oldName")]` (namespace `UnityEngine.Serialization`) when renaming.
- Unity cannot serialize interfaces, dictionaries, or most generic collections of polymorphic types. Use `[SerializeField] private List<ConcreteType>`, or `[SerializeReference]` only when polymorphism is truly needed.
- Never hand-edit GUIDs in `.meta` files. Every asset must keep its `.meta` file next to it.

## 5. Performance rules

- **No allocations in `Update()`, `FixedUpdate()`, `LateUpdate()`, or frequently fired callbacks.** Avoid `new` of reference types, LINQ, string concatenation, closures, and boxing there.
- Cache component references in `Awake()`; do not call `GetComponent` every frame.
- Reuse collections and buffers (clear and refill) instead of reallocating.
- Use `CompareTag("...")` instead of `tag == "..."`.
- Read input through the existing Input System helpers (`NymphInput`, `FlightInput`, `CommonInput`) or cached `InputAction`s. Do not add legacy `Input.GetKey` calls.
- Use object pooling for frequently spawned and destroyed objects (prey, VFX) when a spawner runs continuously.

## 6. Naming conventions

| Item | Style | Example |
| :- | :- | :- |
| Classes, structs, enums, methods, properties, events | `PascalCase` | `NymphController`, `Molt()`, `IsHidden` |
| Interfaces | `I` + `PascalCase` | `IDamageable` |
| Private fields, including serialized | `camelCase` (no underscore) | `swimSpeed`, `body` |
| Local variables, parameters | `camelCase` | `deltaTime` |
| Constants, static readonly | `PascalCase` | `MaxLives` |
| Booleans | question form | `IsHidden`, `ReadyToMolt` |
| Files | Match the main type name | `NymphController.cs` |

- One public top-level type per file. `Evolution.cs` is the existing exception (catalog types live together); do not add further multi-type files.
- Comments explain **why**, not what. Keep public APIs self-explanatory.

## 7. Assembly definitions (`.asmdef`)

`DragonflyHunter.Core` and `DragonflyHunter.Tests.EditMode` are the only assembly definitions. Do not add another unless the task asks for it.

`DragonflyHunter.Core` references `Unity.InputSystem` because `CommonInput` and `GameSession` read the Input System. It does not reference Netcode, URP, or any gameplay assembly. `autoReferenced` is true, so `Assembly-CSharp` still compiles against it. Core must not use types from Nymph, Adult, UI, Networking, or Editor. `QuickTest` cannot call `UnityEditor`; the editor menu pushes the toggle in with `QuickTest.SetEditorEnabled`.

The EditMode asmdef is Editor-only (`includePlatforms`: Editor, `defineConstraints`: `UNITY_INCLUDE_TESTS`). Its references are `DragonflyHunter.Core`, `UnityEngine.TestRunner`, and `UnityEditor.TestRunner`, plus the precompiled `nunit.framework.dll`. It does not use a `DRAGONFLY_CORE_ASMDEF` constraint and it does not reference `Assembly-CSharp`.

The table is the map if a later task splits more assemblies. Do not create those files as a side effect.

| Assembly | Location | References |
| :- | :- | :- |
| `DragonflyHunter.Core` | `Assets/Scripts/Core/DragonflyHunter.Core.asmdef` | `Unity.InputSystem` (engine references stay on) |
| `DragonflyHunter.Tests.EditMode` | `Assets/Tests/EditMode/DragonflyHunter.Tests.EditMode.asmdef` | `DragonflyHunter.Core`, `UnityEngine.TestRunner`, `UnityEditor.TestRunner` |
| `DragonflyHunter.Nymph` | `Assets/Scripts/Nymph/` | Core |
| `DragonflyHunter.Adult` | `Assets/Scripts/Adult/` | Core |
| `DragonflyHunter.UI` | `Assets/Scripts/UI/` | Core, Nymph, Adult |
| `DragonflyHunter.Editor` | `Assets/Scripts/Editor/` | the runtime assemblies; `"includePlatforms": ["Editor"]` |

- Dependencies point inward (Nymph and Adult reference Core, never the reverse).
- Commit a new `.asmdef` and its `.meta` together. Keep an existing asmdef GUID; mint a new GUID only for a new asmdef.
- Do not add `com.unity.test-framework` to `Packages/manifest.json` unless a task asks. It is already in the lockfile transitively. PlayMode tests, if added later, belong in `Assets/Tests/PlayMode/` and need their own asmdef that also references `DragonflyHunter.Core`.

## 8. Branch and file ownership (hybrid team)

- **Cloud agents (Grok Build) and Cursor branch work:**
  - Work on separate branches named `agent/<short-task>` and open a pull request.
  - Edit C# under `Assets/Scripts/` and plain text docs (`AGENTS.md`, `CLAUDE.md`, `README.md`).
  - **Do not** edit `.unity`, `.prefab`, `.mat`, other scene or prefab `.asset` data, `.meta`, `ProjectSettings/`, or `Packages/` unless the task explicitly says so.
  - Scene builders in `Assets/Scripts/Editor/` are C# and may be edited. The scenes they write under `Assets/Scenes/` stay with local Editor work.
- **Local Claude Code (with Unity Editor open):**
  - Owns scenes, prefabs, materials, URP settings, Input Action assets, PlayMode testing, builds, and live Editor actions through Unity MCP or the Unity Claude Code plugin.
  - Merges cloud PRs and does the scene or prefab wiring they need.
- **Handoff:** When cloud work needs Editor wiring, the PR description lists the required steps (for example, "Run **Dragonfly Hunter > Build Nymph Test Scene**" or "Assign the fly prefab on `FlySpawner`").
- Rebase or merge `main` before opening a PR. Keep PRs small and focused on one task.

## 9. Quality bar

- Code compiles with **zero errors and no new warnings**.
- **Lean testing.** While you work, run only the tests that cover the code you changed (`-testFilter`, or `unity command test run --mode editor --filter <class>`). Run the `Smoke` category once before each merge (`--filter Smoke --filter-type Category`). Run the full EditMode suite once, at the end, before the branch merges to its target.
- Write 1 to 3 behaviour tests for a feature and one regression test for a bug, in `Assets/Tests/EditMode/`. Do not test visuals or tuning numbers. Keep `[Category("Smoke")]` to 20 to 40 fast tests.
- Rules that EditMode tests cannot reach: say how to verify them in the Editor (which scene, which menu, what to play).
- No dead code, commented-out blocks, debug `Debug.Log` spam, or TODO placeholders left behind.
- Keep changes minimal and consistent with existing patterns.
- Never commit `Library/`, `Temp/`, `Logs/`, `obj/`, `Build/`, `Builds/`, or `UserSettings/`. `.claude/agents/` and `.claude/settings.json` are tracked on purpose.
- Commit messages: imperative, concise, for example `Add coyote-time to the nymph dash`.
