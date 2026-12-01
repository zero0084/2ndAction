#!/bin/bash
# 2026-12-02 カード200枚化の通し(夜): 開発版 → 新カードの試験(全項目+バランス)→ 直した回帰の再試験 → 2人マルチ(カード持ち)
ROOT=$(cd "$(dirname "$0")/../.." && pwd); D=$(realpath -m "${1:-$ROOT/Docs/Cards200_2026-12-01/night}"); mkdir -p "$D"
U="/c/Program Files/Unity/Hub/Editor/6000.6.10f1/Editor/Unity.exe"; P=$ROOT/Unity/2ndAction; EXE=$P/Builds/WindowsDevSandbox/OneMoreMile.exe
W() { cygpath -w "$1"; }
: > $D/summary.txt
"$U" -batchmode -quit -projectPath "$(W $P)" -executeMethod BuildWindowsProductSandbox.BuildDev -logFile "$(W $D/build_dev.log)"
grep -a "result=\|error CS" "$D/build_dev.log" | sort -u | head -8 | tee -a $D/summary.txt; grep -aq "result=Succeeded" "$D/build_dev.log" || exit 1
run() { local n=$1 to=$2; shift 2; local S=$D/$n; mkdir -p "$S/save"; local t0=$(date +%s)
  timeout $to "$EXE" -screen-width 1280 -screen-height 720 -screen-fullscreen 0 -titleScreen 0 -fileSave "$(W $S/save/save.json)" "$@" -logFile "$(W $S/log.txt)" > /dev/null 2>&1
  echo "== $n: $(grep -a -h -E 'ALL CHECKS PASSED|CHECK\(S\) FAILED' "$S"/qa_*.txt 2>/dev/null | tail -1) exceptions $(grep -a -c 'Exception:' "$S/log.txt") $(( $(date +%s) - t0 ))s" | tee -a $D/summary.txt
  grep -a -h "\[FAIL\]" "$S"/qa_*.txt 2>/dev/null | head -15 | cut -c1-260 | tee -a $D/summary.txt; }
run cards200 5400 -qaCards200 "$(W $D/cards200)" -c2Only ADFXECB &
run mapcards 2400 -qaMapCards "$(W $D/mapcards)"
wait
run cardfix 1800 -qaCardFix "$(W $D/cardfix)" &
run cardv3 3600 -qaCardV3 "$(W $D/cardv3)"
wait
run fe2 2400 -qaFe2 "$(W $D/fe2)" -feSeconds 0
bash "$ROOT/Tools/qa/regress.sh" "$D/main" "^(retry)$"; cat "$D/main/summary.txt" >> $D/summary.txt
# 2人マルチ(LOCAL、協力): HOST と JOIN が別々の新カードを持って走る
bash "$ROOT/Tools/net/team.sh" c2mp local coop 150 "" "-c2Cards follow_blade:9,steel_cage:9,sword_array:9,shot_ward:9,heart_up:9" "-c2Cards cruise_shot:9,arcane_lantern:9,guard_ring:9,shot_ward:9,deflect_pact:9,sealed_armor:9" "$D/mp" > $D/mp_team.out 2>&1
for f in $D/mp/c2mp/*.log; do echo "-- $(basename $f)"; grep -a "\[C2NET\]" $f | tail -3; grep -a -c "Damage request" $f; done | tee -a $D/summary.txt
echo "== done" >> $D/summary.txt
