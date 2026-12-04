#!/bin/bash
# 依頼L ソロの実測: bash solo.sh <出力先> [-rpChars a,b] [-rpKmh ...] [-rpConds ABCTDEF] [-rpSecs 25] [-rpFps 60](開発版 + -fileSave)
cd /c/GameProject/2ndAction; W() { cygpath -w "$1"; }
OUT=$(realpath -m "$1"); shift; mkdir -p $OUT; EXE=${EXE:-$PWD/Unity/2ndAction/Builds/WindowsDevSandbox/OneMoreMile.exe}
"$EXE" -screen-fullscreen 0 -screen-width 960 -screen-height 540 -titleScreen 0 -fileSave "$(W $OUT/save.json)" -qaReaperChase "$(W $OUT)" "$@" -logFile "$(W $OUT/run.log)" >/dev/null 2>&1 & p=$!
t=0; LIM=${LIM:-14400}
while kill -0 $p 2>/dev/null && [ $t -lt $LIM ]; do sleep 10; t=$((t+10)); done
kill $p 2>/dev/null
echo "solo done (${t}s) exc=$(grep -a 'Exception: ' $OUT/run.log | grep -vc LastException) rows=$(($(wc -l < $OUT/reaper_chase.tsv 2>/dev/null || echo 1)-1)) fail=$(grep -ac '\[FAIL\]' $OUT/run.log)"
