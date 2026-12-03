#!/bin/bash
# Part1: C1/C2/C3/C5(直した後 after / 直す前 beforeH)
. /c/GameProject/2ndAction/Docs/Multi_2026-12-03/I/ifix/run.sh
PAT="ICHOICE\|ICARDS\|IEV\|IBKILL\|BossReward\]\|\[NET\]\[CHOICE\]\|Reward Recipient\|BossRewardOffer\|boss reward offer"
for v in ${VARS:-after beforeH}; do var $v
  # C1 HOST が DOWN の間に JOIN がボスを倒す(18秒目に P2 のラストヒット)→ JOIN が報酬を選んで走り続ける
  [ -z "$ONLY" -o "$ONLY" = c1 ] && RS=50 PAT="$PAT" pair c1_$v "-netAutoIFix watch -netAutoBossAt 12 -netAutoBossHp 400000 -netAutoIEvents 10:downhost,18:bkill:2" "-netAutoIFix watch"
  # C2 選択の画面を放っておく(30 秒の自動選択でちょうど1枚)
  [ -z "$ONLY" -o "$ONLY" = c2 ] && RS=60 PAT="$PAT" pair c2_$v "-netAutoIFix watch" "-netAutoIFix watch -netAutoChoiceAt 10 -netAutoChoiceHold 48"
  # C3 JOIN のレベルアップを開いたまま(13〜39秒)、18秒目に JOIN のラストヒットでボス撃破 → 12 秒を超えても両方とれる
  [ -z "$ONLY" -o "$ONLY" = c3 ] && RS=70 PAT="$PAT" pair c3_$v "-netAutoIFix watch -netAutoBossAt 12 -netAutoBossHp 400000 -netAutoIEvents 18:bkill:2" "-netAutoIFix watch -netAutoChoiceAt 13 -netAutoChoiceHold 26"
  # C3h 同じく HOST 側(HOST のレベルアップを開いたまま HOST のラストヒット)
  [ -z "$ONLY" -o "$ONLY" = c3h ] && RS=70 PAT="$PAT" pair c3h_$v "-netAutoIFix watch -netAutoBossAt 12 -netAutoBossHp 400000 -netAutoChoiceAt 13 -netAutoChoiceHold 26 -netAutoIEvents 18:bkill:1" "-netAutoIFix watch"
  # C5 JOIN が DOWN → HOST との通信が切れる → 止まらずに終わる
  [ -z "$ONLY" -o "$ONLY" = c5 ] && RS=70 pairCut c5_$v "-netAutoIFix watch -netAutoIEvents 10:rhp:1,10.6:jdown" "-netAutoIFix watch -netAutoIEvents 10:rhp:1,10.6:jdown" ${CUTAT:-32}
  [ -z "$ONLY" -o "$ONLY" = c5v ] && MODE=versus RS=70 pairCut c5v_$v "-netAutoIFix watch -netAutoIEvents 10:rhp:1,10.6:jdown" "-netAutoIFix watch -netAutoIEvents 10:rhp:1,10.6:jdown" ${CUTAT:-32}
done
