#!/bin/sh
# Builds the development player and runs the automatic perf run: perf_build.sh <label>
# Writes Logs/QA/perf_build_<label>.txt. Run from the project folder with the Editor open.
U="unity command --project-path . --no-banner --caller plugin --skill unity-pipeline"
$U editor.playmode stop >/dev/null 2>&1
$U script recompile >/dev/null 2>&1; sleep 20
$U script recompile_status 2>&1 | grep -E "^failed"
$U script run --file Tools/agent/Build.cs --entry Build.Dev --timeout 3600 2>&1 | grep -E "^result|error"
OUT="$(pwd)/Logs/QA/perf_build_$1.txt"
(cd Builds/Dev && timeout 400 ./KLEOS.exe -kleosPerfRun -kleosPerfOut "$OUT" -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile "$(dirname "$OUT")/build_player_$1.log" >/dev/null 2>&1)
cat "$OUT"
