#!/bin/bash
# 依頼I: 実動作の確認(-netAutoIFix)。HOST と JOIN に同じ筋書きを渡し、HOST 自身(1人用と同じ経路)と JOIN(申告 → HOST の確定)を数で並べる
#  after = 直した後 / before = -qaLegacyI(依頼I の直す前)/ beforeH = -qaLegacyH(依頼H の直す前)
cd /c/GameProject/2ndAction
T=$PWD/Docs/Multi_2026-12-03/I/ifix
EXE=${EXE:-$PWD/Unity/2ndAction/Builds/WindowsDevSandbox/OneMoreMile.exe}
W() { cygpath -w "$1"; }
pair() { # name hostArgs joinArgs
  [ -n "$ONLY" ] && [[ "$1" != $ONLY* ]] && return
  local d=$T/$1; rm -rf "$d"; mkdir -p "$d"
  local B="-screen-fullscreen 0 -screen-width 480 -screen-height 270 -titleScreen 0 -netAutoMode ${MODE:-coop} -netAutoStage ${STAGE:-wasteland_road} -netAutoPlayers 2 -netAutoRunSeconds ${RS:-60} $X"
  "$EXE" $B -fileSave "$(W $d/h.json)" -netAutoHost $2 -logFile "$(W $d/p1_host.log)" >/dev/null 2>&1 & local hp=$!
  sleep 4
  "$EXE" $B -fileSave "$(W $d/j.json)" -netAutoJoin 127.0.0.1 $3 -logFile "$(W $d/p2_join.log)" >/dev/null 2>&1 & local jp=$!
  local t=0; while [ $t -lt 300 ] && { kill -0 $hp 2>/dev/null || kill -0 $jp 2>/dev/null; }; do sleep 3; t=$((t+3)); done
  kill $hp $jp 2>/dev/null
  echo "== $1 ($t s) exc=$(cat $d/p*.log | grep -a 'Exception: ' | grep -vc LastException)"
  grep -ah "${PAT:-IDMG ev=\|IFIX\|IKB \|IELEM\|IHERD}" $d/p1_host.log $d/p2_join.log | sed 's/.*\[NETTEST\] utc=[^ ]* //' | cut -c1-330
}
var() { X=""; [ "$1" = before ] && X="-qaLegacyI"; [ "$1" = beforeH ] && X="-qaLegacyH"; }
# pairCut name hostArgs joinArgs killAfterSec : HOST を途中で止める(この試験で起動した HOST の PID だけ)
pairCut() {
  [ -n "$ONLY" ] && [[ "$1" != $ONLY* ]] && return
  local d=$T/$1; rm -rf "$d"; mkdir -p "$d"
  local B="-screen-fullscreen 0 -screen-width 480 -screen-height 270 -titleScreen 0 -netAutoMode ${MODE:-coop} -netAutoStage ${STAGE:-wasteland_road} -netAutoPlayers 2 -netAutoRunSeconds ${RS:-60} $X"
  "$EXE" $B -fileSave "$(W $d/h.json)" -netAutoHost $2 -logFile "$(W $d/p1_host.log)" >/dev/null 2>&1 & local hp=$!
  sleep 4
  "$EXE" $B -fileSave "$(W $d/j.json)" -netAutoJoin 127.0.0.1 $3 -logFile "$(W $d/p2_join.log)" >/dev/null 2>&1 & local jp=$!
  sleep $4; kill $hp 2>/dev/null; echo "HOST pid $hp stopped at +$4s"
  local t=0; while [ $t -lt 200 ] && kill -0 $jp 2>/dev/null; do sleep 3; t=$((t+3)); done
  kill $jp 2>/dev/null
  echo "== $1 ($t s) exc=$(cat $d/p*.log | grep -a 'Exception: ' | grep -vc LastException)"
  grep -ah "${PAT:-ICUT\|IEV\|NET\] connection lost\|HostLostWhileDown}" $d/p2_join.log | sed 's/.*\[NETTEST\] utc=[^ ]* //' | cut -c1-260
}
