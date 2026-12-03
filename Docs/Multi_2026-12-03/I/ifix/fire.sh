#!/bin/bash
# 弾(火球): 当たると消える弾。HOST 自身と JOIN、遅延なし/あり、ARROW WARD / DEFLECT PACT
. /c/GameProject/2ndAction/Docs/Multi_2026-12-03/I/ifix/run.sh
EV="3:max:10,4:full,8:fire:10,12:full,16:fire:20,20:full,24:fire:10,28:full"
for v in ${VARS:-after before}; do var $v
  RS=34 pair fire_$v "-netAutoIFix dmg -netAutoIEvents $EV" "-netAutoIFix dmg -netAutoIEvents $EV"
  X="$X -netLatency 250 -netJitter 40" RS=34 pair firelat_$v "-netAutoIFix dmg -netAutoIEvents $EV" "-netAutoIFix dmg -netAutoIEvents $EV"
  for c in shot_ward:3 deflect_pact:3; do RS=34 pair fire_${c%%:*}_$v "-netAutoIFix dmg -netAutoCards $c -netAutoIEvents $EV" "-netAutoIFix dmg -netAutoCards $c -netAutoIEvents $EV"; done
done
