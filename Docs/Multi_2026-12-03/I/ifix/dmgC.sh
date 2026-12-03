#!/bin/bash
# Part2-C: 守りのカード。HOST と JOIN が同じカードを持ち、通常/ボスの重い/HOST が決める攻撃/体当たり/弾 を受ける
. /c/GameProject/2ndAction/Docs/Multi_2026-12-03/I/ifix/run.sh
EV="3:max:10,4:full,6:band:10,10:full,11:band:20,15:full,16:rock:10,20:full,21:scythe:10,25:full,26:contact:0,30:full,31:fire:10,35:full,36:melee:0,40:full"
EVP="3:max:10,4:hp:1,6:band:20,12:full,13:hp:1,15:rock:10,21:full"
if [ -z "$SHB" ]; then
for v in ${VARS:-after before}; do var $v
  for c in ${CARDS:-shield:1 heavy_armor:1 revenge_armor:3 shot_ward:3 deflect_pact:3 vanguard_charm:3}; do n=${c%%:*}
    RS=44 pair dmgC_${n}_$v "-netAutoIFix dmg -netAutoCards $c -netAutoIEvents $EV" "-netAutoIFix dmg -netAutoCards $c -netAutoIEvents $EV"
  done
  RS=26 pair dmgC_phoenix_$v "-netAutoIFix dmg -netAutoCards phoenix:1 -netAutoIEvents $EVP" "-netAutoIFix dmg -netAutoCards phoenix:1 -netAutoIEvents $EVP"
done
fi
# B3: Shield を出来事の 1.5 秒前に 1 つ持たせて、HOST が決める被弾(落石/大鎌)・ボスの帯・体当たりで使われるかを HOST/JOIN で比べる
if [ -n "$SHB" ]; then
EVS="3:max:10,4:full,8.5:sh,10:rock:10,14:full,18.5:sh,20:scythe:10,24:full,28.5:sh,30:band:10,34:full,38.5:sh,40:contact:0,44:full"
for v in ${VARS:-after before beforeH}; do var $v
  RS=50 pair dmgC_shieldB_$v "-netAutoIFix dmg -netAutoCards shield:1 -netAutoIEvents $EVS" "-netAutoIFix dmg -netAutoCards shield:1 -netAutoIEvents $EVS"
done
fi
