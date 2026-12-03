#!/bin/bash
# Part2-B: 高速の事故(障害物/壁/落下)。速さの段ごとに HOST 自身と JOIN の減りを比べる(-accidentFromKm 0 で最初の 15km の 1 ハート固定を外す)
. /c/GameProject/2ndAction/Docs/Multi_2026-12-03/I/ifix/run.sh
EV="3:max:10,4:full,5:kmh:60,8:obst:0,11:full,12:wall:0,15:full,16:fall:0,19:full,20:kmh:110,24:obst:0,27:full,28:fall:0,31:full,32:kmh:140,36:obst:0,39:full,40:fall:0,43:full,44:kmh:300,48:obst:0,51:full,52:fall:0,55:full"
for v in ${VARS:-after before}; do var $v; X="$X -accidentFromKm 0"
  RS=60 pair dmgB_$v "-netAutoIFix dmg -netAutoIEvents $EV" "-netAutoIFix dmg -netAutoIEvents $EV"
done
