#!/bin/bash
# 依頼L 回帰: bash qa.sh <出力先> -qaXxx <その他の引数>(QaSweep を -fileSave で。出力先は QaSweep の dir にも使う)
OUT=$(realpath -m "$1"); shift; cd /c/GameProject/2ndAction; W() { cygpath -w "$1"; }
MODE=$1; shift; mkdir -p $OUT; EXE=${EXE:-$PWD/Unity/2ndAction/Builds/WindowsDevSandboxC/OneMoreMile.exe}
"$EXE" -screen-fullscreen 0 -screen-width 960 -screen-height 540 -titleScreen 0 -fileSave "$(W $OUT/save.json)" $MODE "$(W $OUT)" "$@" -logFile "$(W $OUT/run.log)" >/dev/null 2>&1 & p=$!
t=0; LIM=${LIM:-5400}
while kill -0 $p 2>/dev/null && [ $t -lt $LIM ]; do sleep 10; t=$((t+10)); done
kill $p 2>/dev/null
echo "qa done $MODE (${t}s) exc=$(grep -a 'Exception: ' $OUT/run.log | grep -vc LastException) ok=$(grep -ac '\[OK\]' $OUT/run.log) fail=$(grep -ac '\[FAIL\]' $OUT/run.log)"
