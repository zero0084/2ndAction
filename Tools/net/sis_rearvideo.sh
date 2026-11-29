#!/bin/bash
# 2026-11-29 依頼⑦の続き: 後ろの参加者(P4 = 双剣士、近接)の画面を録画する(4人マルチ・ローカル・CO-OP・十分に育ったデッキ)。
#  P4 だけ縦 432x768(画面の拡大 125% で約 540x960)(横から見る)。ワープ(t=20)の後、P4 の窓を左上へ動かして最前面にし、その描画の範囲を ffmpeg(gdigrab)で録る。
#  音は入れない(同じ PC で 4人分の音が混ざるため)。出力: Docs/Sisters_2026-11-29/video/raw_p4.mkv
ROOT=$(cd "$(dirname "$0")/../.." && pwd)
V=$ROOT/Docs/Sisters_2026-11-29/video; mkdir -p "$V"
R=$V/run; rm -rf "$R"
BF=$(cygpath -w "$ROOT/Docs/BuildLab/builds_v1.json")
B() { echo "-netAutoNatChar $1 -netAutoNatBuild ${1}_B -netAutoNatBuildFile $BF -netAutoNatGrowth 9 -netAutoNatMastery 5"; }
STAGE=last_corridor COMMON="-netAutoNatRuns 1 -netAutoCondWarpAt 20:99700 -netAutoCondDeckLv 15:9 $EXTRA" \
  P1="$(B gunslinger) -netAutoCondLdChoice no" P2="$(B swordsman) -pview side -netAutoCondLdChoice none" \
  P3="$(B archer) -pview fold -netAutoCondLdChoice none" P4="$(B dual_blade) -pview side -netAutoCondLdChoice none" \
  W1=640 H1=360 W2=360 H2=640 W3=360 H3=640 W4=432 H4=768 \
  bash "$ROOT/Tools/net/nat4.sh" "$R" local coop 10 > "$V/run.out" 2>&1 &
NAT=$!
for i in $(seq 1 240); do [ -f "$R/pids.txt" ] && grep -aq "COND warp" "$R/p4_join.log" 2>/dev/null && break; sleep 2; done
P4W=$(awk '{print $NF}' "$R/pids.txt")
RECT=$(powershell -NoProfile -ExecutionPolicy Bypass -File "$(cygpath -w $ROOT/Tools/net/winrect.ps1)" $P4W 0 0 | tr -d '\r')
echo "p4 window pid=$P4W rect=$RECT" | tee "$V/rect.txt"
set -- $RECT
date -u +%H:%M:%S.%N > "$V/rec_start_utc.txt"
ffmpeg -v error -y -f gdigrab -framerate 30 -draw_mouse 0 -offset_x $1 -offset_y $2 -video_size ${3}x${4} -i desktop -t ${SECS:-210} -c:v libx264 -preset ultrafast -crf 16 "$V/raw_p4.mkv"
echo "recorded $(date +%H:%M:%S)"
wait $NAT
tail -6 "$V/run.out" | cut -c1-200
