#!/bin/bash
# 2026-12-13 30 秒の公式宣伝動画の撮影(1 人用の場面)。撮影用ビルド(Builds/StoreCapture: 開発版の透かし無し)で、場面を 60fps・劣化なしで録る
#  使い方: bash Tools/promo30/cap.sh <出力フォルダ> <land|port> <ja|en> <play|cards> [場面,...]
#   land = 1920x1080 の窓を 2 倍(3840x2160)で録る(編集で寄せても粗くならない) / port = 608x1080 の窓を 2 倍(1216x2160)
#   play = ラン中の場面 / cards = デッキ編集・3択・カードの能力(遊び込んだ人の保存 -memSave)
#  本物のセーブには触れない(-fileSave / -memSave)。窓の大きさ等のレジストリは撮影前に書き出し、終わったら読み戻す
OUT=${1:?out}; VIEW=${2:-land}; LANG_=${3:-ja}; SET=${4:-play}
ROOT=$(cd "$(dirname "$0")/../.." && pwd)
EXE=$ROOT/Unity/2ndAction/Builds/StoreCapture/OneMoreMile.exe
W() { cygpath -w "$1"; }
mkdir -p "$OUT"; OUT=$(cd "$OUT" && pwd)
PLAY="t30_rush,pf_combo,aerial,t30s-gunslinger-wasteland_road-6150,t30s-ninja-natural_cave-6150,t30s-mage-sky_corridor-6150,t30s-dragon_lancer-wasteland_road-4150,t30s-noble_lady-natural_cave-4150,t30s-miko-sky_corridor-4150,t30s-archer-wasteland_road-7150,t30_boss,pv_boss_demon,pv_boss_hydra,pv_road"
CARDS="cp_deck,cp_choice,cp_battle"
SHOTS=${5:-$([ "$SET" = cards ] && echo $CARDS || echo $PLAY)}
if [ "$VIEW" = port ]; then SZ="-screen-width 608 -screen-height 1080"; else SZ="-screen-width 1920 -screen-height 1080"; fi
if [ "$SET" = cards ]; then SAVE="-memSave"; else SAVE="-fileSave $(W $OUT/save.json)"; fi
REGKEY='HKCU\Software\MIXGame\One More Mile'
MSYS_NO_PATHCONV=1 reg export "$REGKEY" "$(W $OUT/reg_before.reg)" /y > /dev/null 2>&1
timeout ${TMO:-3600} "$EXE" -screen-fullscreen 0 $SZ $SAVE -storeCapture "$(W $OUT)" -scShots "$SHOTS" -scLang $LANG_ -scNoBonus 1 -scVideoSuper 2 \
  -pvCharD swordsman -pvCharH swordsman -pvCharR swordsman -pvRoadAt 35000 -pvRoadSecs 9 -pfChar dual_blade ${XARGS:-} \
  -scFfmpeg "$(W $(command -v ffmpeg))" -logFile "$(W $OUT/log.txt)" > /dev/null 2>&1
echo "exit=$?"
MSYS_NO_PATHCONV=1 reg delete "$REGKEY" /f > /dev/null 2>&1; MSYS_NO_PATHCONV=1 reg import "$(W $OUT/reg_before.reg)" > /dev/null 2>&1
MSYS_NO_PATHCONV=1 reg export "$REGKEY" "$(W $OUT/reg_after.reg)" /y > /dev/null 2>&1
cmp -s "$OUT/reg_before.reg" "$OUT/reg_after.reg" && echo "registry restored" || echo "REGISTRY DIFFERS"
ls "$OUT/raw" | grep mkv | tr '\n' ' '; echo
grep -a "FAIL\|unknown shot\|Exception" "$OUT/log.txt" | head -5
