# Unity 6 + Claude Code Agent Starter Kit — Setup

A tiered agent setup for Unity 6 (`6000.6.7f1`) on a regular **Claude Pro** subscription:
a high-level Lead (Opus / `opusplan`) delegates to specialist subagents on Sonnet and Haiku,
with a shared `AGENTS.md` so Grok Build cloud agents and Cursor follow the same rules.

## Applied to dragonfly-hunter

This copy is checked in at the repository root. Paths below are adjusted for this project:

- The Unity project **is** the repository root (`Assets/`, `Packages/`, and `ProjectSettings/` sit next to `AGENTS.md`). `.claude/settings.json` therefore denies `Read(./Library/**)` and the other generated folders at the root. It does not prefix a project subfolder.
- Gameplay code is `Assets/Scripts/` (`Core`, `Nymph`, `Adult`, `UI`, `Editor`). Scenes are `Assets/Scenes/`. Prefabs are `Assets/Prefabs/`. There is no `Assets/_Project/` folder. `AGENTS.md` and the subagents use these paths.
- HUD scripts use IMGUI. There are no assembly definitions and no `Assets/Tests/` folder.
- `ProjectSettings/ProjectVersion.txt` is Unity **`6000.6.6f1`**. The kit's stated target remains `6000.6.7f1`. Do not change the version file to match the kit.
- `.gitignore` already ignores `Library/`, `Temp/`, `Logs/`, `obj/`, `Build/`, `Builds/`, and `UserSettings/` (the GitHub Unity template, case-insensitive). `.claude/agents/` and `.claude/settings.json` are tracked.

## Contents

```
./
├── AGENTS.md                     Shared playbook (Claude Code, Grok Build, Cursor)
├── CLAUDE.md                     Lean instructions for the Claude Code Lead
├── README-SETUP.md               This file
└── .claude/
    ├── settings.json             Denies reads of generated/engine folders and .meta files
    └── agents/
        ├── gameplay-coder.md     Sonnet  — C# gameplay under Assets/Scripts
        ├── unity-specialist.md   Sonnet  — Editor, scenes, prefabs, IMGUI, MCP/plugin
        ├── Explore.md            Haiku   — read-only code search (overrides built-in Explore)
        ├── test-runner.md        Haiku   — compile/test checks, log summaries
        └── code-reviewer.md      Sonnet  — read-only pre-commit diff review
```

## Before you start

- Install Claude Code and sign in with your **Pro** account.
- Make sure `ANTHROPIC_API_KEY` is **not** set in your environment, or Claude Code bills the API instead of Pro.
- Recommended version: Claude Code v2.1.277 or later. `omitClaudeMd` in `Explore.md` needs v2.1.271+; older versions simply ignore fields they don't know.
- Subagents are detected at startup: restart Claude Code after adding or editing agent files.

## Option A — Commit it into the Unity project (interview-visible)

This repository uses Option A. The files are already at the Unity project root.

1. Open a terminal in the repository root and run `claude`.
2. Run `/agents` to confirm `gameplay-coder`, `unity-specialist`, `Explore`, `test-runner`, and `code-reviewer` are listed.

A clean, documented multi-agent setup is a reasonable thing to show in an interview: it demonstrates architecture, delegation, and cost awareness.

## Option B — Keep it local / hidden from public GitHub

Use this if you would rather not show AI configuration on GitHub.

1. Copy the five files from `.claude/agents/` into `~/.claude/agents/` (Windows: `%USERPROFILE%\.claude\agents\`). User-level agents are available in all your projects; note that a project-level agent with the same name takes priority.
2. Copy `AGENTS.md` and `CLAUDE.md` into the project root, but keep them out of git (step 4). Or, to avoid project files entirely, put the Lead instructions in `~/.claude/CLAUDE.md` and the playbook in `~/.claude/AGENTS.md` and reference it from there.
3. Merge the `permissions.deny` list from `.claude/settings.json` into `~/.claude/settings.json` (user settings) or `.claude/settings.local.json`. In user settings, relative deny patterns behave differently, so use home-independent forms if a rule does not match as expected, e.g. `Read(**/Library/**)` or `Read(**/*.meta)`.
4. Exclude project files locally (this file is never committed):

   ```bash
   cat >> .git/info/exclude <<'EXCLUDE'
   /AGENTS.md
   /CLAUDE.md
   /.claude/
   EXCLUDE
   ```

## Running the Lead on Pro

- **`/model opusplan` (recommended for Pro):** Opus while planning (plan mode), Sonnet while executing. Best balance of quality and quota.
- **`/model opus`:** Opus the whole time. Strongest, but uses up the 5-hour and weekly limits faster.
- Every specialist sets `model:` explicitly, so they never inherit Opus from the Lead.
- Check remaining quota with `/usage`; see running and finished subagents with `/tasks`.
- Use `/clear` when switching to an unrelated task, and `/compact` on long sessions.
- Run one or two subagents at a time; avoid Agent Teams / swarms on Pro.
- Optional: make `opusplan` the default by setting `"model": "opusplan"` in `.claude/settings.json`.

## How AGENTS.md reaches Claude Code

By default, when a project has a `CLAUDE.md`, Claude Code loads `CLAUDE.md` and **not** `AGENTS.md`. `CLAUDE.md` therefore tells the Lead to read `AGENTS.md` by its bare path, and the coding subagents are told to read it too. If you want `AGENTS.md` loaded automatically every session, open `/config` and set **Project instructions** to `claude-md-and-agents-md`. (`@AGENTS.md` imports also work, but they inline the whole file into context.)

Grok Build and Cursor read `AGENTS.md` natively.

## `.claude/settings.json` notes

- Settings files are strict JSON: no comments and no trailing commas.
- The `Read(...)` deny rules block Claude's file tools (and best-effort Grep/Glob) from reading Unity's generated folders and `.meta` files, which saves context. They are not an OS-level block; a shell command that reads files without naming them can still reach them.
- Validate in VS Code/Cursor: the `"$schema"` line enables autocomplete against the published Claude Code settings schema.
- Because the Unity project is the repository root, the deny rules use `./Library/**`, `./Temp/**`, `./Logs/**`, `./obj/**`, `./Build/**`, `./Builds/**`, `./UserSettings/**`, and `./**/*.meta`.

### Optional: co-author attribution on commits and PRs

By default Claude Code adds a `Co-Authored-By: Claude ... <noreply@anthropic.com>` trailer to commits it makes and a "Generated with Claude Code" line to PR descriptions. For public or interview repos you may want to change or hide this. The current setting is **`attribution`** (the older `includeCoAuthoredBy` is deprecated):

```json
{
  "attribution": {
    "commit": "",
    "pr": ""
  }
}
```

Empty strings hide the commit trailer and the PR line. On Claude Code v2.1.281 or later you can instead set `"attribution": false`, which also drops the session link. Keep in mind an interviewer may ask about AI assistance either way; being open about your workflow is usually fine.

## Hooking up Unity 6

### Official Unity MCP server (`com.unity.ai.assistant`)

1. Requires Unity 6 (6000.0) or later. Install the **AI Assistant** package (`com.unity.ai.assistant`) in the project via Package Manager.
2. In Unity, open **Edit > Project Settings > AI > Unity MCP Server** and check that **Unity Bridge** shows **Running**.
3. Under **Integrations**, select Claude Code and choose **Configure**. Or configure manually: point the client at the relay binary with the `--mcp` argument, e.g. add to your MCP config:
   - Windows: `%USERPROFILE%\.unity\relay\relay_win.exe`
   - macOS (Apple Silicon): `~/.unity/relay/relay_mac_arm64.app/Contents/MacOS/relay_mac_arm64`
   - Linux: `~/.unity/relay/relay_linux`
4. The first time the client connects, approve it under **Pending Connections** on the same settings page.
5. Test by asking Claude to "read the Unity console messages and summarize any warnings or errors."

Docs: https://docs.unity3d.com/Packages/com.unity.ai.assistant@2.9/manual/integration/unity-mcp-get-started.html

### Official Unity Claude Code plugin

Inside a Claude Code terminal session:

```
/plugin marketplace add Unity-Technologies/unity-agent-plugin
/plugin install unity@unity-agent-plugin
```

Choose **local** or **user** scope to keep it personal. Verify with `/unity:` (lists the plugin skills) or `/plugin`. The plugin ships skills, not an MCP server; skills that drive the Editor use Unity CLI commands, which need the Unity CLI, the Pipeline package (`unity pipeline install`), and the Editor open (`unity status` checks the connection). In the VS Code extension, use `/plugins` to open the plugin manager.

Docs: https://docs.unity.com/en-us/ai/unity-plugin/claude-code

## Hybrid workflow with Grok Build / Cursor

- Cloud agents work on `agent/<task>` branches and touch C# under `Assets/Scripts/` plus plain text docs, then open a PR. They leave `.unity`, `.prefab`, `.mat`, `.meta`, `ProjectSettings/`, and `Packages/` alone unless the task says otherwise.
- Local Claude Code handles scenes, prefabs, materials, and live Editor actions, and merges cloud PRs.
- Everyone follows `AGENTS.md` (section 8 covers ownership).
