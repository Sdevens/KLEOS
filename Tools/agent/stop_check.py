"""Claude Code Stop hook: the minimum check before an agent may finish a turn.

If any C# script changed since the last passing check, it asks the open Unity Editor (through the Unity CLI and the
com.unity.pipeline package) to recompile, then runs QaMenu.SmokeCheck (menu text keys, placeholder registry, sound
ids). A compile error or a failed smoke check blocks the stop (exit 2, reason on stderr) so the agent fixes it first.
If no Editor is reachable it warns and lets the stop through (it can't check). This hook must stay this small: it never runs the QA suite. Related
checks are chosen per change (CLAUDE.md "How to verify").
"""
import hashlib
import json
import os
import subprocess
import sys
import time

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
STAMP = os.path.join(ROOT, "Library", "agent_stop_check.json")


def unity(*args, timeout=120):
    cmd = ["unity", "command", *args, "--project-path", ROOT, "--format", "json", "--no-banner",
           "--caller", "plugin", "--skill", "unity-pipeline"]
    try:
        out = subprocess.run(cmd, capture_output=True, text=True, timeout=timeout, shell=(os.name == "nt"))
    except (subprocess.TimeoutExpired, FileNotFoundError) as error:
        return None, str(error)
    text = (out.stdout or "").strip()
    try:
        return json.loads(text), text
    except ValueError:
        return None, text + (out.stderr or "")


def scripts_hash():
    out = subprocess.run(["git", "status", "--porcelain", "--", "*.cs"], cwd=ROOT, capture_output=True, text=True)
    files = sorted(line[3:].strip().strip('"') for line in out.stdout.splitlines())
    digest = hashlib.sha1()
    for name in files:
        path = os.path.join(ROOT, name)
        digest.update(name.encode())
        if os.path.isfile(path):
            with open(path, "rb") as handle:
                digest.update(handle.read())
    return digest.hexdigest(), len(files)


def load_stamp():
    try:
        with open(STAMP, encoding="utf-8") as handle:
            return json.load(handle)
    except (OSError, ValueError):
        return {}


def save_stamp(data):
    os.makedirs(os.path.dirname(STAMP), exist_ok=True)
    with open(STAMP, "w", encoding="utf-8") as handle:
        json.dump(data, handle)


def block(reason, state, current):
    state.update({"failed": current})
    save_stamp(state)
    sys.stderr.write("Stop check failed (Tools/agent/stop_check.py): " + reason + "\n")
    sys.exit(2)


def main():
    try:
        hook = json.load(sys.stdin)
    except ValueError:
        hook = {}
    current, changed = scripts_hash()
    state = load_stamp()
    if state.get("passed") == current:
        # Same scripts as the last pass, but the Editor may still hold a failed compile from an in-between state
        # (a file added and removed again): check that too.
        last, _ = unity("script", "recompile_status", timeout=30)
        if not (isinstance(last, dict) and last.get("compilationFailed")):
            return
    # Already blocked once for exactly this state: let the agent stop and report instead of looping.
    if hook.get("stop_hook_active") and state.get("failed") == current:
        sys.stderr.write("Stop check still failing for the same changes; stopping anyway (report it).\n")
        return

    status, raw = unity("editor", "status", timeout=30)
    if status is None:
        sys.stderr.write("Stop check skipped: no Unity Editor reachable (" + raw[:200] + ").\n")
        return

    unity("script", "recompile", timeout=60)
    result = None
    deadline = time.time() + 300
    while time.time() < deadline:
        time.sleep(3)
        result, _ = unity("script", "recompile_status", timeout=30)
        if result and result.get("status") in ("completed", "up_to_date", "failed", "idle") and not result.get("compiling"):
            if result.get("status") != "idle" or result.get("failed") or result.get("compilationFailed"):
                break
    if result is None:
        sys.stderr.write("Stop check: recompile status never answered; not checked.\n")
        return
    if result.get("failed") or result.get("compilationFailed"):
        errors = result.get("errors") or []
        text = "; ".join(str(e.get("message", e)) if isinstance(e, dict) else str(e) for e in errors[:8])
        block("compile errors: " + text, state, current)

    smoke, raw = unity("script", "eval", "return SurvivalGame.EditorTools.QaMenu.SmokeCheck();", timeout=120)
    text = smoke if isinstance(smoke, str) else (json.dumps(smoke) if smoke is not None else raw)
    if "FAIL|" in text or smoke is None:
        block("smoke check: " + text[:1500], state, current)

    state = {"passed": current}
    save_stamp(state)


if __name__ == "__main__":
    main()
