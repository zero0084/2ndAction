#!/bin/bash
# 2026-12-13 30 秒の公式宣伝動画: マルチ(CO-OP / VERSUS)の撮影。同じ PC の 3 プロセス(LAN 127.0.0.1)で実際に接続して遊ぶ。
#  ・映すのは P2(JOIN)の画面 1 人分: 外部モニター(DISPLAY5、物理 1920..3840 x 0..1080)に置き、ffmpeg ddagrab で 60fps 録画
#    横 = 1920x1080 の枠なし窓 / 縦 = 608x1080 の枠なし窓(モニターの中央)
#  ・P1(HOST)・P3 は主モニターに 640x360 の小さな窓
#  ・操作は全員 -netAutoNatural 1(仮想のパッドで本物の入力の経路。無敵/ワープ/強制撃破なし)。死神は部屋のルール「なし」(製品の選択肢)
#  ・撮影用ビルド(Builds/StoreCapture: 開発版の透かし無し)。本物のセーブには触れない(-fileSave)。レジストリは撮影前の書き出しから戻す
#  使い方: bash Tools/promo30/mp.sh <出力フォルダ> <coop|versus> <land|port> <ja|en> [録画の秒(走り始めから) 110]
OUT=${1:?out}; MODE=${2:-coop}; VIEW=${3:-land}; LANG_=${4:-ja}; RECSEC=${5:-110}
ROOT=$(cd "$(dirname "$0")/../.." && pwd)
EXE=$ROOT/Unity/2ndAction/Builds/StoreCapture/OneMoreMile.exe
W() { cygpath -w "$1"; }
mkdir -p "$OUT"; OUT=$(cd "$OUT" && pwd)
for n in 1 2 3; do mkdir -p "$OUT/saves/p$n"; done
BF=$(W "$ROOT/Docs/PromoTrailer30_2026-12-13/decks.json")
DECK=(x mp_gun mp_sword mp_ninja); CHR=(x gunslinger swordsman ninja)
REGKEY='HKCU\Software\MIXGame\One More Mile'
MSYS_NO_PATHCONV=1 reg export "$REGKEY" "$(W $OUT/reg_before.reg)" /y > /dev/null 2>&1
if [ "$VIEW" = port ]; then FW=608; FH=1080; FX=$((1920+656)); else FW=1920; FH=1080; FX=1920; fi
SZ=(x 640 $FW 640); SZH=(x 360 $FH 360); PX=(x 0 $FX 0); PY=(x 0 0 420)
COMMON="-screen-fullscreen 0 -popupwindow -titleScreen 0 -scClean -netAutoLang $LANG_ \
 -netAutoMode $MODE -netAutoStage wasteland_road -netAutoWaitPlayers 150 -netAutoNatMaxMin 25 -netAutoNatSeed 3 -netAutoRunSeconds 99999 \
 -netAutoNatural 1 -netAutoNatPick 0 -netAutoNatHold 1,3 -netAutoNatHomeDelay 900 \
 -netAutoNatBuildFile $BF -netAutoNatGrowth 9 -netAutoNatMastery 0 ${XARGS:-}"
waitlog() { local i=0; while [ $i -lt $3 ]; do grep -aq "$2" "$1" 2>/dev/null && return 0; sleep 1; i=$((i+1)); done; return 1; }
posw() { local n=$1 m=p${1}_join.log; [ $1 -eq 1 ] && m=p1_host.log
  r=$(powershell -NoProfile -ExecutionPolicy Bypass -File "$(W $ROOT/Tools/promo_versus/winplace.ps1)" "$m" ${PX[$n]} ${PY[$n]} ${SZ[$n]} ${SZH[$n]} 60 2>/dev/null | tr -d '\r')
  wp[$n]=$(echo "$r" | awk '{print $1}'); echo "P$n ${CHR[$n]} rect=$r" | tee -a "$OUT/rects.txt"; }
pids=(); wp=(x)
"$EXE" $COMMON -screen-width ${SZ[1]} -screen-height ${SZH[1]} -fileSave "$(W $OUT/saves/p1/save.json)" -netAutoHost -netAutoPlayers 3 -netAutoStartDelay 40 -netAutoNatReaperMin 0 \
  -netAutoNatBuild ${DECK[1]} -netAutoNatChar ${CHR[1]} -logFile "$(W $OUT/p1_host.log)" > /dev/null 2>&1 &
pids+=($!); posw 1
waitlog "$OUT/p1_host.log" "NATSNAP tag=before" 90 || echo "WARN host not ready"
sleep 4
FF=""
for n in 2 3; do
  "$EXE" $COMMON -screen-width ${SZ[$n]} -screen-height ${SZH[$n]} -fileSave "$(W $OUT/saves/p$n/save.json)" -netAutoJoin 127.0.0.1 \
    -netAutoNatBuild ${DECK[$n]} -netAutoNatChar ${CHR[$n]} -logFile "$(W $OUT/p${n}_join.log)" > /dev/null 2>&1 &
  pids+=($!); posw $n
  waitlog "$OUT/p${n}_join.log" "players connected" 90 && echo "P$n connected" || echo "WARN P$n not connected"
  sleep 2
done
# 録画(外部モニター全体 = d3d11 のアダプター 1 の出力 0)。止めるのは $OUT/stop を置いた時
rm -f "$OUT/stop"
( while [ ! -f "$OUT/stop" ]; do sleep 1; done; echo q ) | ffmpeg -hide_banner -v error -y -init_hw_device d3d11va=dx:1 -filter_hw_device dx \
  -filter_complex "ddagrab=output_idx=0:framerate=60:draw_mouse=0,hwdownload,format=bgra" \
  -c:v libx264 -preset ultrafast -crf 12 -pix_fmt yuv444p "$OUT/p2_screen.mkv" > "$OUT/ffmpeg.log" 2>&1 &
FF=$!
date -u +%H:%M:%S.%N > "$OUT/rec_start_utc.txt"
echo "bash ${pids[*]} / windows ${wp[*]:1}" > "$OUT/pids.txt"
waitlog "$OUT/p2_join.log" "VDIST" 150 || waitlog "$OUT/p2_join.log" "NAT utc" 60
for n in 1 2 3; do f=$OUT/p1_host.log; [ $n -gt 1 ] && f=$OUT/p${n}_join.log
  echo "map P$n -> $(grep -a -m1 -o 'me=P[0-9]' "$f") char=$(grep -a -m1 -o "NATBUILD [a-z_]* char=[a-z_]*" "$f" | sed 's/.*char=//') (want ${CHR[$n]})" | tee -a "$OUT/rects.txt"; done
sleep $RECSEC
date -u +%H:%M:%S.%N > "$OUT/rec_stop_utc.txt"
touch "$OUT/stop"; wait $FF
for n in 1 2 3; do taskkill //F //PID ${wp[$n]} > /dev/null 2>&1; done
for p in "${pids[@]}"; do kill $p 2>/dev/null; done
sleep 2
MSYS_NO_PATHCONV=1 reg delete "$REGKEY" /f > /dev/null 2>&1
MSYS_NO_PATHCONV=1 reg import "$(W $OUT/reg_before.reg)" > /dev/null 2>&1
MSYS_NO_PATHCONV=1 reg export "$REGKEY" "$(W $OUT/reg_after.reg)" /y > /dev/null 2>&1
cmp -s "$OUT/reg_before.reg" "$OUT/reg_after.reg" && echo "registry restored" || echo "REGISTRY DIFFERS"
for f in "$OUT"/p*_*.log; do echo "$(basename $f): fps $(grep -a -o 'fps=[0-9.]*' $f | tail -1) | Exception $(grep -a -c Exception $f) | reaper $(grep -a -c -i 'reaper.*trigger\|REAPER APPEAR' $f)"; done
ffprobe -v error -show_entries format=duration -of csv=p=0 "$OUT/p2_screen.mkv"
