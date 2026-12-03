#!/bin/bash
# 依頼G(2通目): 版 21(F463)と 22(今回)を同じ部屋に入れないこと。HOST = 部屋を作る(-lanRoomShots)、JOIN = 部屋を探して無理に参加(-lanWatch/-lanForceJoin)
cd /c/GameProject/2ndAction; W() { cygpath -w "$1"; }
HE=$1; JE=$2; OUT=$3; mkdir -p $OUT/h $OUT/j $OUT/shots
"$HE" -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -titleScreen 0 -fileSave "$(W $OUT/h/save.json)" -lanRoomShots "$(W $OUT/shots)" -lanRole host -lanMode versus -lanTag host -logFile "$(W $OUT/host.log)" >/dev/null 2>&1 & hp=$!
sleep 12
"$JE" -screen-fullscreen 0 -screen-width 640 -screen-height 360 -titleScreen 0 -fileSave "$(W $OUT/j/save.json)" -lanWatch 30 -lanForceJoin 12 -logFile "$(W $OUT/join.log)" >/dev/null 2>&1 & jp=$!
t=0; while kill -0 $jp 2>/dev/null && [ $t -lt 60 ]; do sleep 3; t=$((t+3)); done
kill $jp $hp 2>/dev/null; sleep 2
for p in $hp $jp; do w=$(cat /proc/$p/winpid 2>/dev/null); [ -n "$w" ] && taskkill //F //PID $w >/dev/null 2>&1; done
grep -a -h "LANWATCH\|Join failed\|Rejected clientId\|OMM-NET" $OUT/join.log $OUT/host.log | sed 's/^\[NETTEST\] //' | cut -c1-200 > $OUT/summary.txt; cat $OUT/summary.txt
