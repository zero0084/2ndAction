#!/bin/bash
# 2026-12-02 STEEL CAGE の序盤の弱体化(威力 Lv1 8→5 / Lv5 11→9 / Lv9 14)の確認。順番に1つずつ(2人だけ2プロセス)
#  使い方: bash Tools/qa/cards200_cage.sh [出力フォルダ] [手順 "build qa mp"]
ROOT=$(cd "$(dirname "$0")/../.." && pwd); D=$(realpath -m "${1:-$ROOT/Docs/Cards200_2026-12-01/cage}"); mkdir -p "$D"
STEPS=${2:-"build qa mp"}
U="/c/Program Files/Unity/Hub/Editor/6000.6.10f1/Editor/Unity.exe"; P=$ROOT/Unity/2ndAction; EXE=$P/Builds/WindowsDevSandbox/OneMoreMile.exe
W() { cygpath -w "$1"; }
ORB=steel_cage,guard_ring,ward_orbit,crystal_moon,sword_array,orbit_pact
for st in $STEPS; do
  case $st in
    build)
      "$U" -batchmode -quit -projectPath "$(W $P)" -executeMethod BuildWindowsProductSandbox.BuildDev -logFile "$(W $D/build_dev.log)"
      grep -a "result=\|error CS" "$D/build_dev.log" | sort -u | head -5 | tee -a $D/summary.txt; grep -aq "result=Succeeded" "$D/build_dev.log" || exit 1 ;;
    qa)
      S=$D/qa; mkdir -p $S/save
      timeout 5400 "$EXE" -screen-width 1280 -screen-height 720 -screen-fullscreen 0 -titleScreen 0 -fileSave "$(W $S/save/save.json)" -qaCards200 "$(W $S)" -c2Only AFEB -c2Ids $ORB -c2BalIds $ORB -c2BalLvls 1,5,9 -c2BalSecs 10 -logFile "$(W $S/log.txt)" > /dev/null 2>&1
      echo "== qa: $(grep -a -h -E 'ALL CHECKS PASSED|CHECK\(S\) FAILED' $S/qa_*.txt | tail -1) exceptions $(grep -a -c 'Exception: ' $S/log.txt)" | tee -a $D/summary.txt
      grep -a -h "\[FAIL\]" $S/qa_*.txt | head -10 | cut -c1-260 | tee -a $D/summary.txt
      grep -a -h "^steel_cage" $S/cards200_data.tsv | cut -c1-300 | tee -a $D/summary.txt
      grep -a -h "\[B\] \|\[E\] [a-z_]*: Lv9" $S/qa_*.txt | tee -a $D/summary.txt
      grep -a -h "" $S/cards200_func.tsv | grep -E "^(steel_cage|guard_ring|ward_orbit|crystal_moon|sword_array|orbit_pact)" | tee -a $D/summary.txt ;;
    mp)
      bash "$ROOT/Tools/net/team.sh" c2cage local coop 120 "-netAutoCombat -netAutoLead join -netAutoLeadGap 30" "-c2Cards steel_cage:1,guard_ring:9" "-c2Cards steel_cage:1,ward_orbit:9" "$D/mp" > $D/mp_team.out 2>&1
      for f in $D/mp/c2cage/*.log; do echo "-- $(basename $f)"; grep -a "\[C2NET\] fired" $f | tail -1; grep -a " combat t=" $f | tail -1 | grep -o "me=P.*" | cut -c1-230; grep -a "SUMMARY reason" $f | tail -1 | cut -c1-150; echo "Exception lines $(grep -a -c Exception $f)"; done | tee -a $D/summary.txt ;;
  esac
done
echo "== done" >> $D/summary.txt
