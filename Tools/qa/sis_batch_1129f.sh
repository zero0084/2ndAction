#!/bin/bash
# 2026-11-29 依頼⑦の続き①: 最終の形(最初の技の前も狙いを回す・相手の前まで寄る・戦えた秒の少ない人から・隙を見せるのは2回目から)で A/B/C(G9)・C(G0)と、後ろの近接キャラの動画
ROOT=$(cd "$(dirname "$0")/../.." && pwd)
D=$ROOT/Docs/Sisters_2026-11-29
U="/c/Program Files/Unity/Hub/Editor/6000.6.10f1/Editor/Unity.exe"
W() { cygpath -w "$1"; }
step() { echo "######## $1 $(date +%H:%M:%S)"; }
cd "$ROOT"
step "build dev"
"$U" -batchmode -quit -projectPath "$(W $ROOT/Unity/2ndAction)" -executeMethod BuildWindowsProductSandbox.BuildDev -logFile "$(W $D/build_dev7.log)"
grep -a "result=\|error CS" "$D/build_dev7.log" | sort -u | head -5
grep -aq "result=Succeeded" "$D/build_dev7.log" || { echo "DEV BUILD FAILED"; exit 1; }
step "F_A G9"; CH1=dual_blade CH2=gunslinger CH3=swordsman CH4=archer GROWTH=9 bash Tools/net/sis5.sh F3_A_hostmelee_g9 local coop 12
step "F_B G9"; CH1=archer CH2=dual_blade CH3=gunslinger CH4=swordsman GROWTH=9 bash Tools/net/sis5.sh F3_B_frontmelee_g9 local coop 12
step "F_C G9"; CH1=gunslinger CH2=swordsman CH3=archer CH4=dual_blade GROWTH=9 bash Tools/net/sis5.sh F3_C_rearmelee_g9 local coop 12
step "F_C G0"; CH1=gunslinger CH2=swordsman CH3=archer CH4=dual_blade GROWTH=0 bash Tools/net/sis5.sh F3_C_rearmelee_g0 local coop 12
step "F_B G0"; CH1=archer CH2=dual_blade CH3=gunslinger CH4=swordsman GROWTH=0 bash Tools/net/sis5.sh F3_B_frontmelee_g0 local coop 12
step "F_A G0"; CH1=dual_blade CH2=gunslinger CH3=swordsman CH4=archer GROWTH=0 bash Tools/net/sis5.sh F3_A_hostmelee_g0 local coop 12
step "rear video"; SECS=150 bash Tools/net/sis_rearvideo.sh
step "all done"
