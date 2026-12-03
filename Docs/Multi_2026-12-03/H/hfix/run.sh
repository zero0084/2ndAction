#!/bin/bash
# 依頼H-B: 直したカードの発動を「数え」で確かめる(-netAutoHFix)。各筋書きを 直した後(after)/直す前(-qaLegacyH = before)で
cd /c/GameProject/2ndAction
T=$PWD/Docs/Multi_2026-12-03/H/hfix
EXE=${EXE:-$PWD/Unity/2ndAction/Builds/WindowsDevSandbox/OneMoreMile.exe}
W() { cygpath -w "$1"; }
pair() { # name hostArgs joinArgs
  [ -n "$ONLY" ] && [[ "$1" != $ONLY* ]] && return
  local d=$T/$1; rm -rf "$d"; mkdir -p "$d"
  local B="-screen-fullscreen 0 -screen-width 480 -screen-height 270 -titleScreen 0 -netAutoMode coop -netAutoStage wasteland_road -netAutoPlayers 2 -netAutoRunSeconds ${RS:-28} $X"
  "$EXE" $B -fileSave "$(W $d/h.json)" -netAutoHost $2 -logFile "$(W $d/p1_host.log)" >/dev/null 2>&1 & local hp=$!
  sleep 4
  "$EXE" $B -fileSave "$(W $d/j.json)" -netAutoJoin 127.0.0.1 $3 -logFile "$(W $d/p2_join.log)" >/dev/null 2>&1 & local jp=$!
  local t=0; while [ $t -lt 240 ] && { kill -0 $hp 2>/dev/null || kill -0 $jp 2>/dev/null; }; do sleep 3; t=$((t+3)); done
  kill $hp $jp 2>/dev/null
  echo "== $1 ($t s) exc=$(cat $d/p*.log | grep -a 'Exception: ' | grep -vc LastException)"
  grep -ah "HFIX \|HFIX_SUMMARY\|STG_SUMMARY\|STG start\|PHOENIX (JOIN\|SUMMARY reason" $d/p1_host.log $d/p2_join.log | sed 's/.*\[NETTEST\] utc=[^ ]* //;s/.*\[NET\]/[NET]/' | cut -c1-260
}
for v in ${VARS:-after before}; do
  X=""; [ $v = before ] && X="-qaLegacyH"
  pair heavy_$v   "-netAutoHFix heavy"   "-netAutoHFix heavy -netAutoCards heavy_armor:1"
  pair phoenix_$v "-netAutoHFix phoenix" "-netAutoHFix phoenix -netAutoCards phoenix:1"
  pair shield_$v  "-netAutoHFix shield"  "-netAutoHFix shield -netAutoCards shield:1"
  RS=45 pair stagger_$v "-netAutoHFix stagger -netAutoStaggerTest 8 -netAutoBossAt 14 -netAutoBossHp 400000 -netAutoBreakBonus 0.5" "-netAutoHFix stagger -netAutoStaggerTest 8 -netAutoBossAt 14 -netAutoBossHp 400000 -netAutoBreakBonus 0.5"
done
echo ALL DONE
