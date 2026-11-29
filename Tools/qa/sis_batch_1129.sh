#!/bin/bash
# 2026-11-29 依頼⑦の続き ①②③ の試験一式(1つずつ順番に。重い処理は同時に1つ)
ROOT=$(cd "$(dirname "$0")/../.." && pwd)
D=$ROOT/Docs/Sisters_2026-11-29
U="/c/Program Files/Unity/Hub/Editor/6000.6.10f1/Editor/Unity.exe"
W() { cygpath -w "$1"; }
step() { echo "######## $1 $(date +%H:%M:%S)"; }
cd "$ROOT"
step "build dev"
"$U" -batchmode -quit -projectPath "$(W $ROOT/Unity/2ndAction)" -executeMethod BuildWindowsProductSandbox.BuildDev -logFile "$(W $D/build_dev2.log)"
grep -a "result=\|error CS" "$D/build_dev2.log" | sort -u | head -5
grep -aq "result=Succeeded" "$D/build_dev2.log" || { echo "DEV BUILD FAILED"; exit 1; }
# ① 近接キャラを HOST / 前の JOIN(P2)/ 後ろの JOIN(P4)に。各回 近接2・遠距離2
step "M_A melee HOST (G9)";  CH1=dual_blade CH2=gunslinger CH3=swordsman CH4=archer GROWTH=9 bash Tools/net/sis5.sh M_A_hostmelee_g9 local coop 12
step "M_B melee front JOIN (G9)"; CH1=archer CH2=dual_blade CH3=gunslinger CH4=swordsman GROWTH=9 bash Tools/net/sis5.sh M_B_frontmelee_g9 local coop 12
step "M_C melee rear JOIN (G9)"; CH1=gunslinger CH2=swordsman CH3=archer CH4=dual_blade GROWTH=9 bash Tools/net/sis5.sh M_C_rearmelee_g9 local coop 12
step "M_C0 rear JOIN, rotation OFF (before)"; CH1=gunslinger CH2=swordsman CH3=archer CH4=dual_blade GROWTH=9 EXTRA="-sisShare 0" bash Tools/net/sis5.sh M_C0_rearmelee_g9_noshare local coop 12
# ② 通常の育成(G0)と、強化前(-sisBuff 0)
step "M_C G0"; CH1=gunslinger CH2=swordsman CH3=archer CH4=dual_blade GROWTH=0 bash Tools/net/sis5.sh M_C_rearmelee_g0 local coop 12
step "M_A G0"; CH1=dual_blade CH2=gunslinger CH3=swordsman CH4=archer GROWTH=0 bash Tools/net/sis5.sh M_A_hostmelee_g0 local coop 12
step "M_C G9 buff OFF"; CH1=gunslinger CH2=swordsman CH3=archer CH4=dual_blade GROWTH=9 EXTRA="-sisBuff 0" bash Tools/net/sis5.sh M_C_rearmelee_g9_buff0 local coop 12
# ② ソロ(同じキャラ・デッキ)
step "solo G9"; GROWTH=9 bash Tools/qa/sis_solo_build.sh "$D/solo" dual_blade swordsman gunslinger archer
step "solo G0"; GROWTH=0 bash Tools/qa/sis_solo_build.sh "$D/solo" dual_blade swordsman gunslinger archer
# ③ 通常ボス/ドラゴン(ソロ、修正の前後)
step "swing check"; bash Tools/qa/swingchk.sh "$D/swing" swordsman dual_blade ninja
# ③ マルチの HOST/JOIN で通常ボス(1km)とドラゴン(80km)
step "M_W wasteland bosses multi"
R=$D/multi; BF=$(W $ROOT/Docs/BuildLab/builds_v1.json)
B() { echo "-netAutoNatChar $1 -netAutoNatBuild ${1}_B -netAutoNatBuildFile $BF -netAutoNatGrowth 9 -netAutoNatMastery 5"; }
STAGE=wasteland_road COMMON="-netAutoNatRuns 1 -netAutoCondDeckLv 15:9 -netAutoCondWarpAt 200:79400" \
  P1="$(B swordsman)" P2="$(B dual_blade)" P3="$(B gunslinger)" P4="$(B ninja)" \
  bash Tools/net/nat4.sh "$R/M_W_wasteland_bosses" local coop 10 > "$R/M_W_wasteland_bosses.out" 2>&1
tail -6 "$R/M_W_wasteland_bosses.out" | cut -c1-200
grep -a -h "PRESSAUDIT" "$R/M_W_wasteland_bosses"/p*_*.log | sed 's/.*\[NETTEST\] utc=[^ ]* //' | cut -c1-700
grep -a -h "\[NET\]\[BOSS\] Death\|\[NET\]\[BOSS\] Spawn" "$R/M_W_wasteland_bosses/p1_host.log" | cut -c1-110 | head
step "rear video"; SECS=210 bash Tools/net/sis_rearvideo.sh
step "all done"
