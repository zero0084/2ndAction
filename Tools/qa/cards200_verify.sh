#!/bin/bash
# 2026-12-02 カード200枚化 確認版(APK460)の追加確認。順番に1つずつ(2人の ONLINE だけ2プロセス)。
#  使い方: bash Tools/qa/cards200_verify.sh [出力フォルダ] [手順 "build K online V F"]
#  K = CONTINUE / online = UGS development の Relay で HOST/JOIN がカードを持って走る / V = 見やすさ(横・縦)/ F = 実際の敵への命中率
ROOT=$(cd "$(dirname "$0")/../.." && pwd); D=$(realpath -m "${1:-$ROOT/Docs/Cards200_2026-12-01/verify}"); mkdir -p "$D"
STEPS=${2:-"build K online V F"}
U="/c/Program Files/Unity/Hub/Editor/6000.6.10f1/Editor/Unity.exe"; P=$ROOT/Unity/2ndAction; EXE=$P/Builds/WindowsDevSandbox/OneMoreMile.exe
W() { cygpath -w "$1"; }
RES() { echo "$(grep -a -h -E 'ALL CHECKS PASSED|CHECK\(S\) FAILED' $1/qa_*.txt | tail -1) exceptions $(grep -a -c 'Exception: ' $1/log.txt)"; }
QA() { # QA <名前> <幅> <高さ> <引数...>
  local n=$1 w=$2 h=$3; shift 3; local S=$D/$n; rm -rf "$S"; mkdir -p "$S/save"
  timeout 5400 "$EXE" -screen-width $w -screen-height $h -screen-fullscreen 0 -titleScreen 0 -fileSave "$(W $S/save/save.json)" -qaC2Verify "$(W $S)" "$@" -logFile "$(W $S/log.txt)" > /dev/null 2>&1
  echo "== $n: $(RES $S)" | tee -a $D/summary.txt
  grep -a -h "\[FAIL\]" $S/qa_*.txt | head -12 | cut -c1-260 | tee -a $D/summary.txt
}
for st in $STEPS; do
  case $st in
    build)
      "$U" -batchmode -quit -projectPath "$(W $P)" -executeMethod BuildWindowsProductSandbox.BuildDev -logFile "$(W $D/build_dev.log)"
      grep -a "result=\|error CS" "$D/build_dev.log" | sort -u | head -5 | tee -a $D/summary.txt; grep -aq "result=Succeeded" "$D/build_dev.log" || exit 1 ;;
    K) QA K 1280 720 -c2vOnly K ;;
    online)
      bash "$ROOT/Tools/net/team.sh" c2online online coop 150 "" "-c2Cards follow_blade:9,steel_cage:9,sword_array:9,star_rain:9,shot_ward:9" "-c2Cards cruise_shot:9,arcane_lantern:9,guard_ring:9,crossfire:9,shot_ward:9,deflect_pact:9" "$D/online" > $D/online_team.out 2>&1
      for f in $D/online/c2online/*.log; do echo "-- $(basename $f)"; grep -a -o "ONLINE [A-Z]* ok=[A-Za-z]* in [0-9.]*s" $f | head -2; grep -a "\[C2NET\]" $f | tail -2; grep -a " combat t=" $f | tail -1 | grep -o "me=P.*"; grep -a "SUMMARY reason" $f | tail -1 | cut -c1-200; echo "Exception lines $(grep -a -c Exception $f)"; done | tee -a $D/summary.txt ;;
    online2)
      bash "$ROOT/Tools/net/team.sh" c2online2 online coop 150 "-netAutoCombat" "-c2Cards follow_blade:9,steel_cage:9,sword_array:9,star_rain:9,shot_ward:9" "-c2Cards cruise_shot:9,arcane_lantern:9,guard_ring:9,crossfire:9,shot_ward:9,deflect_pact:9" "$D/online" > $D/online2_team.out 2>&1
      for f in $D/online/c2online2/*.log; do echo "-- online2 $(basename $f)"; grep -a -o "ONLINE [A-Z]* ok=[A-Za-z]* in [0-9.]*s" $f | head -2; grep -a "\[C2NET\] fired" $f | tail -1; grep -a " combat t=" $f | tail -1 | grep -o "me=P.*" | cut -c1-260; grep -a "SUMMARY reason" $f | tail -1 | cut -c1-170; echo "Exception lines $(grep -a -c Exception $f)"; done | tee -a $D/summary.txt ;;
    online3)
      bash "$ROOT/Tools/net/team.sh" c2online3 online coop 150 "-netAutoCombat -netAutoLead join -netAutoLeadGap 30" "-c2Cards arcane_lantern:9,star_rain:9,shot_ward:9" "-c2Cards guard_ring:9,steel_cage:9,cruise_shot:9,shot_ward:9" "$D/online" > $D/online3_team.out 2>&1
      for f in $D/online/c2online3/*.log; do echo "-- online3 (JOIN leads) $(basename $f)"; grep -a -o "ONLINE [A-Z]* ok=[A-Za-z]* in [0-9.]*s" $f | head -2; grep -a "\[C2NET\] fired" $f | tail -1; grep -a " combat t=" $f | tail -1 | grep -o "me=P.*" | cut -c1-260; grep -a "SUMMARY reason" $f | tail -1 | cut -c1-170; echo "Exception lines $(grep -a -c Exception $f)"; done | tee -a $D/summary.txt ;;
    apk)
      "$U" -batchmode -quit -projectPath "$(W $P)" -executeMethod BuildAndroid.BuildProbe -probeOut Builds/SizeProbe/c2verify.apk -logFile "$(W $D/build_apk.log)"
      grep -a "probe result=\|error CS" "$D/build_apk.log" | sort -u | head -5 | tee -a $D/summary.txt ;;
    android) bash "$ROOT/Tools/qa/cards200_android_vis.sh" "$D/android" "$P/Builds/SizeProbe/c2verify.apk" 2>&1 | tee -a $D/summary.txt ;;
    V) QA V_land 1280 720 -c2vOnly V; QA V_port 608 1080 -c2vOnly V ;;
    F) QA F 1280 720 -c2vOnly F ;;
  esac
done
echo "== done" >> $D/summary.txt
