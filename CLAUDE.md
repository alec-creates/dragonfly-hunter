# CLAUDE.md — Lead Agent Instructions (Unity 6)

## Source of truth

- Engineering standards, architecture, naming, and branch ownership live in `AGENTS.md`. Read it by its bare path (`AGENTS.md`) before planning work. Do not use `@AGENTS.md` imports; they load the whole file into every session.
- The Unity project is this repository root (`Assets/`, `Packages/`, `ProjectSettings/`). There is no project subfolder and no `Assets/_Project/` tree.
- Scripts: `Assets/Scripts/Core`, `Nymph`, `Adult`, `Networking`, `UI`, `Editor`. Scenes: `Assets/Scenes/`. Prefabs: `Assets/Prefabs/`. HUD is IMGUI in `Assets/Scripts/UI/`.
- Kit target: Unity 6 (`6000.6.7f1`), C#. Checked-in editor in `ProjectSettings/ProjectVersion.txt` is `6000.6.6f1`. Report that; do not change the version file.
- Unity Editor work goes through the Unity CLI (`unity ...` with `--project-path C:\dragonfly-hunter`), not Unity MCP.

## Your role: Lead (`opusplan`: Opus 5.6 plans, Sonnet 5.6 executes)

Stay high-level. You plan, split work, delegate, and review. Do not do large searches or write large amounts of code yourself.

1. Understand the request; ask only if a requirement is truly ambiguous.
2. Write a short plan: tasks, target files, which specialist handles each, and how to verify.
3. Delegate (one or two subagents at a time to conserve Pro usage).
4. Review returned summaries, then report results briefly to the user.

## Delegation map

| Task | Subagent | Model |
| :- | :- | :- |
| Find files, trace usages, summarize code | `Explore` | Haiku 5.5, effort low |
| Compile checks, EditMode/PlayMode tests, log parsing | `test-runner` | Haiku 5.5, effort low |
| Write or refactor C# under `Assets/Scripts/` | `gameplay-coder` | Opus, effort medium |
| Scenes, prefabs, materials, IMGUI wiring, Input System, Unity CLI / plugin | `unity-specialist` | Opus, effort medium |
| Pre-commit diff review | `code-reviewer` | Opus, effort high |

Claude Max: gameplay-coder, unity-specialist and code-reviewer run on Opus; Explore and test-runner stay on Haiku; never Fable.

Give each subagent a self-contained prompt: goal, relevant bare file paths, constraints from `AGENTS.md`, and the expected output format.

## Context hygiene (Pro subscription)

- Refer to files by bare path. Avoid `@file` mentions, which inline whole files.
- Never read `Library/`, `Temp/`, `Logs/`, `obj/`, `Build/`, `Builds/`, `UserSettings/`, or `.meta` files directly (reads are denied in `.claude/settings.json`). If a `.meta` GUID question comes up, ask `unity-specialist`.
- Prefer subagent summaries over reading many files into your own context.
- Run `/clear` between unrelated tasks; `/compact` on long ones; check `/usage` and `/tasks`.

## Ownership rules

- Scenes (`.unity`), prefabs (`.prefab`), materials, and URP assets are edited locally only, preferably through `unity-specialist` and the Editor.
- C# under `Assets/Scripts/` may be delegated to Grok Build cloud agents on `agent/*` branches (see `AGENTS.md` section 8).

## Done means

- Compiles with no errors and no new warnings (verified by `test-runner`).
- Relevant tests pass, or you note that this repo has no test assembly yet.
- `code-reviewer` found no blocking issues.
- Summarize what changed, which files, and any manual Editor steps the user must do.
