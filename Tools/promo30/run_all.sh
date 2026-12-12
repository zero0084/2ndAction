#!/bin/bash
# 2026-12-13 30 秒の宣伝動画: 撮影をまとめて(重い処理は 1 つずつ)。使い方: bash Tools/promo30/run_all.sh <撮影の親フォルダ>
C=${1:?dir}; ROOT=$(cd "$(dirname "$0")/../.." && pwd); cd "$ROOT"
step() { echo "######## $1 $(date +%H:%M:%S)"; }
[ -d "$C/land_ja_cards/raw" ] || { step land_ja_cards; TMO=1500 bash Tools/promo30/cap.sh $C/land_ja_cards land ja cards; }
step land_ja_play;  bash Tools/promo30/cap.sh $C/land_ja_play land ja play
step land_en_play;  bash Tools/promo30/cap.sh $C/land_en_play land en play
step land_en_cards; TMO=1500 bash Tools/promo30/cap.sh $C/land_en_cards land en cards
step port_ja_play;  bash Tools/promo30/cap.sh $C/port_ja_play port ja play
step port_ja_fold;  XARGS="-pview fold" bash Tools/promo30/cap.sh $C/port_ja_fold port ja play "t30_rush,t30s-ninja-natural_cave-6150,t30s-mage-sky_corridor-6150,t30_boss,pv_boss_demon"
step port_ja_cards; TMO=1500 bash Tools/promo30/cap.sh $C/port_ja_cards port ja cards
for v in "coop land ja" "versus land ja" "coop land en" "versus land en" "coop port ja" "versus port ja"; do
  set -- $v; step "mp $1 $2 $3"; timeout 900 bash Tools/promo30/mp.sh $C/mp_$1_$2_$3 $1 $2 $3 150
done
step "all done"
