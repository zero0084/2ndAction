#!/bin/bash
# 2026-11-29 依頼⑦の続き②: 被ダメージの行方の記録(SisterDamageAudit)を直した版で、4人(C 構成 G9 / G0)とソロを1回ずつ
ROOT=$(cd "$(dirname "$0")/../.." && pwd)
D=$ROOT/Docs/Sisters_2026-11-29
U="/c/Program Files/Unity/Hub/Editor/6000.6.10f1/Editor/Unity.exe"
W() { cygpath -w "$1"; }
step() { echo "######## $1 $(date +%H:%M:%S)"; }
cd "$ROOT"
step "build dev"
"$U" -batchmode -quit -projectPath "$(W $ROOT/Unity/2ndAction)" -executeMethod BuildWindowsProductSandbox.BuildDev -logFile "$(W $D/build_dev4.log)"
grep -a "result=\|error CS" "$D/build_dev4.log" | sort -u | head -5
grep -aq "result=Succeeded" "$D/build_dev4.log" || { echo "DEV BUILD FAILED"; exit 1; }
step "M3_C G9"; CH1=gunslinger CH2=swordsman CH3=archer CH4=dual_blade GROWTH=9 bash Tools/net/sis5.sh M3_C_rearmelee_g9_dmg local coop 12
step "M3_C G0"; CH1=gunslinger CH2=swordsman CH3=archer CH4=dual_blade GROWTH=0 bash Tools/net/sis5.sh M3_C_rearmelee_g0_dmg local coop 12
step "M3_A G9"; CH1=dual_blade CH2=gunslinger CH3=swordsman CH4=archer GROWTH=9 bash Tools/net/sis5.sh M3_A_hostmelee_g9 local coop 12
step "M3_B G9"; CH1=archer CH2=dual_blade CH3=gunslinger CH4=swordsman GROWTH=9 bash Tools/net/sis5.sh M3_B_frontmelee_g9 local coop 12
step "solo dmg G9"; GROWTH=9 bash Tools/qa/sis_solo_build.sh "$D/solo_dmg" dual_blade gunslinger
step "solo dmg G0"; GROWTH=0 bash Tools/qa/sis_solo_build.sh "$D/solo_dmg" dual_blade gunslinger
for f in "$D"/solo_dmg/*/run.log; do echo "$(basename $(dirname $f)): $(grep -a 'SISDMG' $f | sed 's/.*SISDMG //' | cut -c1-200)"; done
step "swing check multi-hit chars"; bash Tools/qa/swingchk.sh "$D/swing2" gunslinger dragon_lancer
step "all done"
