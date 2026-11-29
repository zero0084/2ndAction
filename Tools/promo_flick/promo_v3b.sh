#!/bin/bash
# 2026-11-29 宣伝動画の作り直し 第2回: 後ろフリックの相手の置き方・ボスの手順・上下2段の画面の外の判定を直して、縦の3つを撮り直す(横は前の撮影のまま)
ROOT=$(cd "$(dirname "$0")/../.." && pwd)
D=$ROOT/Docs/PromoFlick_2026-11-28
C=$D/capture3
U="/c/Program Files/Unity/Hub/Editor/6000.6.10f1/Editor/Unity.exe"
P=$ROOT/Unity/2ndAction
W() { cygpath -w "$1"; }
FFM=$(command -v ffmpeg)
PYX=${PYX:-C:/Users/0084k/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe}
step() { echo "######## $1 $(date +%H:%M:%S)"; }
if [ "${SKIPBUILD:-0}" != 1 ]; then
  step "build capture"
  "$U" -batchmode -quit -projectPath "$(W $P)" -executeMethod BuildStoreCapture.Build -logFile "$(W $D/build_capture_v3b.log)"
  grep -a "result=\|error CS\|Build succeeded\|Build Finished" "$D/build_capture_v3b.log" | sort -u | head -5
  grep -aq "error CS" "$D/build_capture_v3b.log" && { echo "CAPTURE BUILD FAILED"; exit 1; }
fi
mkdir -p "$C"
CEXE=$P/Builds/StoreCapture/OneMoreMile.exe
cap() { # name view w h shots super
  local dir=$C/$1; rm -rf "$dir"; mkdir -p "$dir"
  timeout 1200 "$CEXE" -screen-fullscreen 0 -screen-width $3 -screen-height $4 -fileSave "$(W $dir/save.json)" -storeCapture "$(W $dir)" -scShots $5 \
    -scLang ja -scNoBonus 1 -scVideoSuper ${6:-1} -caps android -pview $2 -scFfmpeg "$(W $FFM)" -logFile "$(W $dir/log.txt)" > /dev/null 2>&1
  echo "  $1: $(ls $dir/raw 2>/dev/null | tr '\n' ' ')"; grep -a "\[pf\]\|FAIL" "$dir/log.txt" | sed 's/.*\[QaSweep\] //' | grep -v "flick " | cut -c1-140 | head -30
}
step "capture side"; cap side side 608 1080 pf_launch,pf_combo,pf_boss 2
step "capture fold"; cap fold fold 608 1080 pf_launch 2
step "capture oblique"; cap oblique oblique 608 1080 pf_launch 2
# 横(land)は前の撮影(capture3/land)を使う(画面の外の判定が1台のカメラで正しかった)
step "edl"
cd "$ROOT/Tools/promo_flick"
"$PYX" -X utf8 make_edl3.py "$(W $C)" "$(W $D/edl_ja_v3b.json)"
step "edit"
"$PYX" -X utf8 edit.py "$(W $D/edl_ja_v3b.json)" "$(W $D/omm_howto_ja_v3b_1080x1920_60.mp4)" "$(W $D/_work3v3b)" 2>&1 | tail -5
step "all done"
