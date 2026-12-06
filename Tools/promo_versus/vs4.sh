#!/bin/bash
# 2026-12-06 X 宣伝動画「4つの戦術、勝つのは誰だ!?」の撮影(4人 VERSUS、同じ PC の 4 プロセス、LAN 127.0.0.1)。
#  ・撮影用ビルド(Builds/StoreCapture: 開発版の透かし無し。自動操作 NetAutoTest は開発用の記号でだけ入る)
#  ・操作は全員 -netAutoNatural 1(仮想のパッドで本物の入力の経路。無敵/HP補充/速度/ワープ/強制撃破なし)、同じ反応・同じカードの選び方(左端)
#  ・キャラは CHARS(既定は全員 黒剣士、v2 は 4 人とも別)、キャラカードなし、デッキは Docs/PromoVersus_2026-12-06/decks.json(Lv9 で所持=育成段階 9、熟練なし)
#  ・窓は枠なし 960x540 を外部モニター(DISPLAY5、物理 1920..3840 x 0..1080)に 2x2 で並べ、モニター全体を ffmpeg ddagrab で 60fps 録画
#    → 4 人の画面は同じ時計で 1 本の映像になる(元録画はここから 4 つに切り出す)
#  ・音は録らない(ループバックの録音装置が無い・4 人分が混ざる)
#  使い方: bash Tools/promo_versus/vs4.sh <出力フォルダ> [rehearsal]
#   rehearsal: 試合時間 120 秒(-netVersusLimitSeconds)・死神 60 秒(-netReaperSeconds)で流れだけ確かめる
#  止めるのは自分が起動した PID だけ。終わったら本物のレジストリ(MIXGame\One More Mile)を撮影前の書き出しから読み戻す
OUT=${1:?out}; MODE=${2:-real}
ROOT=$(cd "$(dirname "$0")/../.." && pwd)
EXE=${EXE:-$ROOT/Unity/2ndAction/Builds/StoreCapture/OneMoreMile.exe}
# デッキの設定(DECKS=で変更。v2 = 4 人とも別のキャラ: 2026-12-06 マスターの要望)
BF=$(cygpath -w "${DECKS:-$ROOT/Docs/PromoVersus_2026-12-06/decks.json}")
# キャラ(番号ごと。デッキの設定の character と同じにする。v1 は全員 swordsman)
read -r -a CHR <<< "x ${CHARS:-swordsman swordsman swordsman swordsman}"
mkdir -p "$OUT"; OUT=$(cd "$OUT" && pwd)
for n in 1 2 3 4; do mkdir -p "$OUT/saves/p$n"; done
W() { cygpath -w "$1"; }
REGKEY='HKCU\Software\MIXGame\One More Mile'
MSYS_NO_PATHCONV=1 reg export "$REGKEY" "$(W $OUT/reg_before.reg)" /y > /dev/null 2>&1

EXTRA=""
if [ "$MODE" = rehearsal ]; then EXTRA="-netVersusLimitSeconds 120 -netReaperSeconds 60"; fi
read -r -a DECK <<< "x ${ORDER:-vs_speed vs_attack vs_defense vs_world}"  # 2026-12-06 v3: 番号ごとのデッキの並びを ORDER= で変更
POSX=(0 1920 2880 1920 2880); POSY=(0 0 0 540 540)
COMMON="-screen-fullscreen 0 -popupwindow -screen-width 960 -screen-height 540 -monitor 2 -titleScreen 0 -scClean \
 -netAutoMode versus -netAutoStage wasteland_road -netAutoWaitPlayers 150 -netAutoNatMaxMin 25 -netAutoNatSeed 1 -netAutoRunSeconds 99999 \
 -netAutoNatural 1 -netAutoNatPick 0 -netAutoNatHold 1,3 -netAutoNatHomeDelay 900 \
 -netAutoNatBuildFile $BF -netAutoNatGrowth 9 -netAutoNatMastery 0 ${XARGS:-}"

pids=(); wp=(x)
waitlog() { # $1=ファイル $2=文字列 $3=秒
  local i=0; while [ $i -lt $3 ]; do grep -aq "$2" "$1" 2>/dev/null && return 0; sleep 1; i=$((i+1)); done; return 1; }
# 窓を 2x2 の自分の場所へ(描画の範囲 960x540、混在 DPI のため Per-Monitor V2 の winrect2)。窓ができるまで待つ
posw() { local n=$1 r m=p${1}_join.log
  [ $1 -eq 1 ] && m=p1_host.log
  # 本物の PID はコマンドラインの -logFile のファイル名で探す(/proc/<pid>/winpid は exec 前の仮の PID のことがある)
  r=$(powershell -NoProfile -ExecutionPolicy Bypass -File "$(W $ROOT/Tools/promo_versus/winplace.ps1)" "$m" ${POSX[$n]} ${POSY[$n]} 960 540 60 2>/dev/null | tr -d '\r')
  wp[$n]=$(echo "$r" | awk '{print $1}')
  echo "P$n ${DECK[$n]} rect=$r" | tee -a "$OUT/rects.txt"; }
"$EXE" $COMMON -fileSave "$(W $OUT/saves/p1/save.json)" -netAutoHost -netAutoPlayers 4 -netAutoStartDelay 40 -netAutoNatReaperMin ${REAPER_MIN:-5} $EXTRA \
  -netAutoNatBuild ${DECK[1]} -netAutoNatChar ${CHR[1]} -logFile "$(W $OUT/p1_host.log)" > /dev/null 2>&1 &
pids+=($!); posw 1
# 番号(P1〜P4)は接続の順 → HOST の準備ができてから、1 人ずつ「つながった」を確かめて次を起動する
waitlog "$OUT/p1_host.log" "NATSNAP tag=before" 90 || echo "WARN host not ready"
sleep 4
FF=""
for n in 2 3 4; do
  "$EXE" $COMMON -fileSave "$(W $OUT/saves/p$n/save.json)" -netAutoJoin 127.0.0.1 $EXTRA \
    -netAutoNatBuild ${DECK[$n]} -netAutoNatChar ${CHR[$n]} -logFile "$(W $OUT/p${n}_join.log)" > /dev/null 2>&1 &
  pids+=($!); posw $n
  if [ $n -eq 4 ]; then
    # 録画は 4 人目の窓を置いた直後から(4 人目がつながると約 5 秒でカウントダウン → 開始の瞬間を撮り逃さない)
    # 外部モニター = d3d11 のアダプター 1 の出力 0。止めるのは $OUT/stop を置いた時。符号化は x264 ultrafast(QSV は負荷時に約28コマ/秒まで落ちた: real1)
    rm -f "$OUT/stop"
    date -u +%H:%M:%S.%N > "$OUT/rec_start_utc.txt"
    ( while [ ! -f "$OUT/stop" ]; do sleep 1; done; echo q ) | ffmpeg -hide_banner -v error -y -init_hw_device d3d11va=dx:1 -filter_hw_device dx \
      -filter_complex "ddagrab=output_idx=0:framerate=60:draw_mouse=0,hwdownload,format=bgra" \
      -c:v ${VENC:-libx264 -preset ultrafast -crf 14 -pix_fmt yuv420p} "$OUT/quad_raw.mkv" > "$OUT/ffmpeg.log" 2>&1 &
    FF=$!
    date -u +%H:%M:%S.%N >> "$OUT/rec_start_utc.txt"
  fi
  waitlog "$OUT/p${n}_join.log" "players connected" 90 && echo "P$n connected" || echo "WARN P$n not connected"
  sleep 2
done
echo "bash ${pids[*]} / windows ${wp[*]:1}" > "$OUT/pids.txt"
# 番号の確認(ログの me=P# がデッキの番号と同じか。ランの開始前の VDIST で分かる)
for n in 2 3 4; do waitlog "$OUT/p${n}_join.log" "VDIST" 120; done
MAPOK=1
for n in 1 2 3 4; do f=$OUT/p1_host.log; [ $n -gt 1 ] && f=$OUT/p${n}_join.log
  me=$(grep -a -m1 -o "VDIST ev=[a-z]* t=[0-9.]* me=P[0-9]" "$f" | grep -o "P[0-9]$")
  ch=$(grep -a -m1 -o "NATBUILD [a-z_]* char=[a-z_]*" "$f" | sed 's/.*char=//')
  echo "map P$n ${DECK[$n]} -> $me char=$ch (want ${CHR[$n]})" | tee -a "$OUT/rects.txt"; [ "$me" = "P$n" ] || MAPOK=0; [ "$ch" = "${CHR[$n]}" ] || MAPOK=0
done
if [ $MAPOK -ne 1 ]; then
  echo "ABORT player number mismatch"; touch "$OUT/stop"; wait $FF
  for n in 1 2 3 4; do taskkill //F //PID ${wp[$n]} > /dev/null 2>&1; done
  sleep 2; MSYS_NO_PATHCONV=1 reg import "$(W $OUT/reg_before.reg)" > /dev/null 2>&1; exit 3
fi

# 終わりの見張り: 全員の RESULT(NATRESULT)が出てから 15 秒、または上限
LIMIT=${LIMIT:-1500}; t=0
while [ $t -lt $LIMIT ]; do
  done_n=0; for f in "$OUT"/p1_host.log "$OUT"/p2_join.log "$OUT"/p3_join.log "$OUT"/p4_join.log; do grep -aq "NATRESULT" "$f" 2>/dev/null && done_n=$((done_n+1)); done
  [ $done_n -ge 4 ] && { echo "all results at t=$t"; sleep 15; break; }
  alive=0; for p in "${pids[@]}"; do kill -0 $p 2>/dev/null && alive=1; done
  [ $alive -eq 0 ] && { echo "all processes ended at t=$t"; break; }
  if [ $((t % 60)) -eq 0 ]; then echo "t=$t results=$done_n $(grep -a 'NAT utc' $OUT/p1_host.log 2>/dev/null | tail -1 | grep -o 't=[0-9.]* \|own=[0-9.]*\|rank=.[^\x27]*' | tr '\n' ' ')"; fi
  sleep 5; t=$((t+5))
done
date -u +%H:%M:%S.%N > "$OUT/rec_stop_utc.txt"
touch "$OUT/stop"; wait $FF
for n in 1 2 3 4; do taskkill //F //PID ${wp[$n]} > /dev/null 2>&1; done
for p in "${pids[@]}"; do kill $p 2>/dev/null; done
sleep 2
# 本物のレジストリの Screenmanager の値を戻す(撮影用ビルドは本物と同じ製品名)
MSYS_NO_PATHCONV=1 reg export "$REGKEY" "$(W $OUT/reg_after.reg)" /y > /dev/null 2>&1
MSYS_NO_PATHCONV=1 reg import "$(W $OUT/reg_before.reg)" > /dev/null 2>&1
MSYS_NO_PATHCONV=1 reg export "$REGKEY" "$(W $OUT/reg_restored.reg)" /y > /dev/null 2>&1
echo "registry restored: $(diff <(iconv -f utf-16 -t utf-8 $OUT/reg_before.reg) <(iconv -f utf-16 -t utf-8 $OUT/reg_restored.reg) | grep -c '^[<>]') differing lines vs before"
for f in "$OUT"/p*_*.log; do echo "$(basename $f): $(grep -a NATRESULT $f | tail -1 | sed 's/.*NATRESULT/NATRESULT/' | cut -c1-260) | Exception $(grep -a -c Exception $f)"; done
ffprobe -v error -show_entries format=duration -of csv=p=0 "$OUT/quad_raw.mkv"
