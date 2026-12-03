#!/bin/bash
# Part1: 依頼H の修正の実動作(直した後 after / 直す前 beforeH = -qaLegacyH)
. /c/GameProject/2ndAction/Docs/Multi_2026-12-03/I/ifix/run.sh
for v in ${VARS:-after beforeH}; do var $v
  # B5 ノックバック(止まった雑魚を HOST/JOIN が同じ攻撃で叩く。倍率 1 / 0.3 / 押さない)
  [ -z "$ONLY" -o "$ONLY" = kb ] && RS=30 pair kb_$v "-netAutoIFix kb -netAutoNoBot" "-netAutoIFix kb -netAutoNoBot"
  # B6 属性の BREAK(HOST と JOIN が同じ 0.12 をボスへ)
  [ -z "$ONLY" -o "$ONLY" = elem ] && RS=46 pair elem_$v "-netAutoIFix elem -netAutoNoBot -netAutoAssistOff -netAutoBossAt 14 -netAutoBossHp 400000" "-netAutoIFix elem -netAutoNoBot -netAutoAssistOff"
  # B7 被弾の後のカード(HOST 自身と JOIN が同じカード・同じ被弾)
  C="revenge_armor:3,last_bastion:3,second_wind:3,second_rise:3,last_chance:3"
  EV="3:max:10,4:full,6:band:20,10:full,12:hp:4,13:band:10,28:full,30:hp:3,31:band:10,40:hp:2,41:band:10,47:full"
  [ -z "$ONLY" -o "$ONLY" = after ] && RS=50 pair after_$v "-netAutoIFix after -netAutoCards $C -netAutoIEvents $EV" "-netAutoIFix after -netAutoCards $C -netAutoIEvents $EV"
  # B8 HERD SPLITTER(主攻撃で倒す / カードの弾で倒す)
  [ -z "$ONLY" -o "$ONLY" = herd ] && RS=30 pair herd_$v "-netAutoIFix herd -netAutoNoBot -netAutoCards herd_splitter:9" "-netAutoIFix herd -netAutoNoBot -netAutoCards herd_splitter:9"
done
