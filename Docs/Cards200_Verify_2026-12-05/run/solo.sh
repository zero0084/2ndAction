#!/bin/bash
# 依頼J ソロの実測: bash solo.sh <出力先> [-cjOnly SPF] [-cjIds a,b] [-cjFrom id] ...(開発版 + -fileSave。本物の保存は使わない)
cd /c/GameProject/2ndAction; W() { cygpath -w "$1"; }
OUT=$1; shift; mkdir -p $OUT; EXE=${EXE:-$PWD/Unity/2ndAction/Builds/WindowsDevSandbox/OneMoreMile.exe}
"$EXE" -screen-fullscreen 0 -screen-width 960 -screen-height 540 -titleScreen 0 -fileSave "$(W $OUT/save.json)" -qaCardJ "$(W $OUT)" "$@" -logFile "$(W $OUT/run.log)" >/dev/null 2>&1 & p=$!
sleep 6; w=$(cat /proc/$p/winpid 2>/dev/null); t=0; LIM=${LIM:-14400}
while kill -0 $p 2>/dev/null && [ $t -lt $LIM ]; do sleep 10; t=$((t+10)); done
kill $p 2>/dev/null; [ -n "$w" ] && kill -0 $p 2>/dev/null && taskkill //F //PID $w >/dev/null 2>&1
echo "solo done (${t}s) exc=$(grep -a 'Exception: ' $OUT/run.log | grep -vc LastException) rows probe=$(($(wc -l < $OUT/cj_probe.tsv 2>/dev/null || echo 1)-1)) fe=$(($(wc -l < $OUT/cj_fe.tsv 2>/dev/null || echo 1)-1))"
