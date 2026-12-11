#!/bin/sh
# usage: fixshots.sh <label> ; restarts play mode, starts practice, shoots idle + run from front/side/back
L=$1
C="--caller plugin --skill unity-pipeline"
R="unity command script run $C --file Tools/agent/Body.cs --timeout 40"
unity command script eval "UnityEditor.EditorApplication.isPlaying=false; return 1;" $C >/dev/null 2>&1
sleep 5
unity command script eval "UnityEditor.SceneManagement.EditorSceneManager.OpenScene(\"Assets/_Project/Scenes/TestMap.unity\"); UnityEditor.EditorApplication.isPlaying=true; return 1;" $C >/dev/null 2>&1
sleep 14
$R --entry Body.Practice 2>&1 | grep -i "result\|error"
TOD=${2:-}
if [ -n "$TOD" ]; then unity command script eval "SurvivalGame.DevTools.Dev.SetTimeOfDay($TOD); return 1;" $C >/dev/null 2>&1; sleep 3; fi
D="F:/DESKTOP/Survival Game/SurvivalGame/Logs/Fix"
for y in 0 90 180; do
 $R --entry Body.Look --args "[\"$D/${L}_idle_$y.png\",$y,3.0,1.3]" 2>&1 | grep -i "error"
done
for y in 0 90 180; do
 $R --entry BodyMove.Run --args "[\"$D/${L}_run_$y.png\",false,false,$y]" 2>&1 | grep -i "error"
done
ls "$D" | grep "^$L"
