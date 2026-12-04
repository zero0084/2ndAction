#!/bin/bash
# 依頼J 補助の証拠: 既存の -qaCardV3 / -qaMapCards を新しい開発版で取り直す。bash v3.sh <出力先> <-qaCardV3|-qaMapCards>(開発版 + -fileSave)
cd /c/GameProject/2ndAction; W() { cygpath -w "$1"; }
OUT=$1; MODE=$2; mkdir -p $OUT; EXE=${EXE:-$PWD/Unity/2ndAction/Builds/WindowsDevSandbox/OneMoreMile.exe}
"$EXE" -screen-fullscreen 0 -screen-width 960 -screen-height 540 -titleScreen 0 -fileSave "$(W $OUT/save.json)" $MODE "$(W $OUT)" -logFile "$(W $OUT/log.txt)" >/dev/null 2>&1 & p=$!
t=0; LIM=${LIM:-7200}
while kill -0 $p 2>/dev/null && [ $t -lt $LIM ]; do sleep 10; t=$((t+10)); done
kill $p 2>/dev/null
echo "v3 $MODE done (${t}s) exc=$(grep -a 'Exception: ' $OUT/log.txt | grep -vc LastException) fail=$(grep -ac 'FAIL' $OUT/log.txt)"
