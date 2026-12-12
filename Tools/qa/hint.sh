#!/bin/bash
# 2026-12-12 走行中の操作ヒント(469): 開発版(WindowsDevSandbox)で -qaHint。専用の保存(-fileSave)だけを使う(本物のセーブに触れない)。
# 使い方: bash Tools/qa/hint.sh <出力フォルダ> [試験名の絞り込み(正規表現)]
OUT=$(realpath -m "${1:?out dir}"); ONLY=${2:-.}
EXE=${EXE:-/c/GameProject/2ndAction/Unity/2ndAction/Builds/WindowsDevSandbox/OneMoreMile.exe}
mkdir -p "$OUT"; SUM="$OUT/summary.txt"; touch "$SUM"
W() { cygpath -w "$1"; }
one() { # name save w h timeout args...
  local n=$1 sk=$2 sw=$3 sh=$4 to=$5; shift 5
  echo "$n" | grep -Eq "$ONLY" || return 0
  local d="$OUT/$n"; rm -rf "$d"; mkdir -p "$d" "$OUT/saves/$sk"
  local t0=$(date +%s)
  timeout $to "$EXE" -screen-width $sw -screen-height $sh -screen-fullscreen 0 -fileSave "$(W "$OUT/saves/$sk/save.json")" -logFile "$(W "$d")\log.txt" -qaHint "$(W "$d")" "$@" >/dev/null 2>&1
  local rc=$? t=$(( $(date +%s) - t0 ))
  local q=$(ls "$d"/qa_*.txt 2>/dev/null | head -1); local res="NO RESULT"; [ -n "$q" ] && res=$(grep -a -E "ALL CHECKS PASSED|CHECK\(S\) FAILED" "$q" | tail -1)
  echo "$n | ${res:-?} | exit $rc | ${t}s | exceptions $(grep -a -c Exception "$d/log.txt" 2>/dev/null)" | tee -a "$SUM"
}
# 横(1280x720)・縦(450x800)・大きい横(1920x1080): main → 同じ保存で restart(OFF が残る)
one land_main    land 1280 720  900 -htPhase main
one land_restart land 1280 720  300 -htPhase restart
one port_main    port 450 800   900 -htPhase main
one port_restart port 450 800   300 -htPhase restart
one fhd_main     fhd  1920 1080 900 -htPhase main
# 30 言語(横・縦・小さい縦)
one fit_land     fitl 1280 720  900 -htPhase fit
one fit_port     fitp 450 800   900 -htPhase fit -htShotLangs ja,en,ar,my,de,ta
one fit_small    fits 360 640   1500 -htPhase fit -htShotLangs ja,de,ta
# 縦の3つの見せ方
one views_port   view 450 800   300 -htPhase views
