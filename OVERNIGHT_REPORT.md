# Overnight report (2026-12-11)

Queue: 1 workflow, 2 performance/loading/bugs, 3 UI art, 4 effects, 5 characters and mobs, 6 final check.
Judgment calls are also appended to `DEV_NOTES.md`.

## Step 1: workflow upgrade (done)
- Installed the official Unity plugin for Claude Code (`unity@claude-plugins-official`, project scope, 33 skills) and
  updated the Unity CLI (1.0.1 -> 1.3.0). Added the `com.unity.pipeline` package (1.1.0) so the CLI drives the open
  Editor: compile, console, C# eval, play mode, screenshots. This is now the main way the agent works with Unity.
- MCP for Unity: it was never registered in Claude Code (I had been calling it through a scratch script), so the
  agent simply stopped using it. The editor package is still installed; remove it if no other tool needs it.
- CLAUDE.md restructured: 441 -> 130 lines. It now holds how to verify (exact commands), gotchas, decisions not in
  the code, mistakes corrected more than once, and an index. Every subsystem section was moved word for word into
  `.claude/rules/*.md` (11 path-scoped files, loaded automatically when matching files are touched); a script
  checked that no line was lost.
- Stop hook (`Tools/agent/stop_check.py`, registered in `.claude/settings.json`): when any `.cs` file changed it
  recompiles in the open Editor and runs `QaMenu.SmokeCheck()` (menu text keys, placeholder registry, every sound id
  in the bank). Tested: a deliberate compile error blocked the stop with the error message; clean code passes in
  about 12 s. It blocks once per failing state so it can't loop forever, and skips with a warning if Unity is closed.

## Open issues
(none yet)

## Decisions skipped that need you
(none yet)

## Judgment calls
- Rule files live in `.claude/rules/` (path-scoped) rather than separate docs plus an index of links: one copy, and
  they load automatically for the files they describe.

## Placeholders added
(none yet)

## Performance numbers
See Step 2.

## Test these first (top 10)
(filled in at the end)
