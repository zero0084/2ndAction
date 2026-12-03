#!/bin/bash
# Part2-A: ボスの通常/重い/特殊、HOST が決める攻撃、雑魚の体当たり/近接。HOST 自身と JOIN の減りを比べる
. /c/GameProject/2ndAction/Docs/Multi_2026-12-03/I/ifix/run.sh
EV="3:max:10,4:full,6:band:10,10:full,11:band:20,15:full,16:band:30,20:full,21:fire:10,25:full,26:fire:20,30:full,31:rock:10,35:full,36:scythe:10,40:full,41:contact:0,45:full,46:melee:0,50:full"
for v in ${VARS:-after before}; do var $v
  RS=58 pair dmgA_$v "-netAutoIFix dmg -netAutoIEvents $EV" "-netAutoIFix dmg -netAutoIEvents $EV"
done
# 遅延あり(申告が届く頃には攻撃が消えている = 原因 a の条件)
for v in ${LVARS:-after before}; do var $v; X="$X -netLatency 250 -netJitter 40"
  RS=58 pair dmgAlat_$v "-netAutoIFix dmg -netAutoIEvents $EV" "-netAutoIFix dmg -netAutoIEvents $EV"
done
