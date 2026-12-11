#!/bin/sh
# usage: sh Tools/agent/run.sh Bean.Method '["arg1",2]'   (runs an entry point from Tools/agent/Bean.cs in the Editor)
entry="$1"; args="${2:-[]}"
unity command script run --file Tools/agent/Bean.cs --entry "$entry" --args "$args" --timeout 120 --caller plugin --skill unity-pipeline 2>&1 | grep -E "result|rror" | head -6
