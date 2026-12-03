#!/bin/bash
# 依頼I Part5: 通信の版の拒否。HOST = 部屋を作る(-lanRoomShots)/ JOIN = 一覧を見て、版違いでも無理に入る(-lanWatch + -lanForceJoin)
#  -lanProtocol 23 = APK466 と同じ版を名乗る(開発版だけ)。F463 = 本物の古いビルド
cd /c/GameProject/2ndAction
R=$PWD/Docs/Multi_2026-12-03/I/regress/proto
NEW=$PWD/Unity/2ndAction/Builds/WindowsDevSandbox/OneMoreMile.exe
OLD=$PWD/Unity/2ndAction/Builds/WindowsDevSandbox_F463/OneMoreMile.exe
W() { cygpath -w "$1"; }
one() { # name hostExe hostArgs joinExe joinArgs
  local d=$R/$1; rm -rf $d; mkdir -p $d/h $d/j
  "$2" -screen-fullscreen 0 -screen-width 640 -screen-height 360 -titleScreen 0 -fileSave "$(W $d/h/save.json)" -lanRoomShots "$(W $d/hs)" -lanRole host -lanMode versus $3 -logFile "$(W $d/host.log)" >/dev/null 2>&1 & local hp=$!
  sleep 6
  "$4" -screen-fullscreen 0 -screen-width 640 -screen-height 360 -titleScreen 0 -fileSave "$(W $d/j/save.json)" -lanWatch 30 -lanForceJoin 10 $5 -logFile "$(W $d/join.log)" >/dev/null 2>&1 & local jp=$!
  sleep 40
  local wh=$(cat /proc/$hp/winpid 2>/dev/null) wj=$(cat /proc/$jp/winpid 2>/dev/null)
  kill $hp $jp 2>/dev/null; sleep 2
  for w in $wh $wj; do tasklist //FI "PID eq $w" //NH 2>/dev/null | grep -q OneMoreMile && taskkill //F //PID $w >/dev/null 2>&1; done
  echo "== $1"
  grep -ah "FOUND\|FORCE JOIN\|JOIN RESULT\|SUMMARY" $d/join.log | sed 's/.*utc=[^ ]* //' | cut -c1-160
  grep -ah "Rejected\|ROOM a player joined" $d/host.log | cut -c1-160
}
one new24_host__apk466_join "$NEW" "" "$NEW" "-lanProtocol 23"
one apk466_host__new24_join "$NEW" "-lanProtocol 23" "$NEW" ""
one new24_host__new24_join  "$NEW" "" "$NEW" ""
one new24_host__F463_join   "$NEW" "" "$OLD" ""
one F463_host__new24_join   "$OLD" "" "$NEW" ""
echo ALL DONE
