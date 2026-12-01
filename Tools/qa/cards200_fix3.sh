#!/bin/bash
# 2026-12-02 開発版 → 2人(JOIN の防御の申告)→ retry 回帰 → 8人(カード持ち)を順番に
ROOT=$(cd "$(dirname "$0")/../.." && pwd); D=$(realpath -m "${1:-$ROOT/Docs/Cards200_2026-12-01/night3}"); mkdir -p "$D"
U="/c/Program Files/Unity/Hub/Editor/6000.6.10f1/Editor/Unity.exe"; P=$ROOT/Unity/2ndAction
: > $D/summary.txt
"$U" -batchmode -quit -projectPath "$(cygpath -w $P)" -executeMethod BuildWindowsProductSandbox.BuildDev -logFile "$(cygpath -w $D/build_dev.log)"
grep -a "result=\|error CS" "$D/build_dev.log" | sort -u | head -5 | tee -a $D/summary.txt; grep -aq "result=Succeeded" "$D/build_dev.log" || exit 1
bash "$ROOT/Tools/net/team.sh" c2mp local coop 150 "" "-c2Cards follow_blade:9,steel_cage:9,sword_array:9,shot_ward:9,heart_up:9" "-c2Cards cruise_shot:9,arcane_lantern:9,guard_ring:9,shot_ward:9,deflect_pact:9,sealed_armor:9" "$D/mp" > $D/mp_team.out 2>&1
for f in $D/mp/c2mp/*.log; do echo "-- $(basename $f)"; grep -a "\[C2NET\]" $f | tail -3; grep -a "Damage claim.*C2Probe" $f | head -2; done | tee -a $D/summary.txt
bash "$ROOT/Tools/qa/regress.sh" "$D/main" "^(retry)$"; cat "$D/main/summary.txt" >> $D/summary.txt
CARDSETS="follow_blade:9,cruise_shot:9,guard_ring:9|crossfire:9,return_blade:9,steel_cage:9|arcane_lantern:9,star_rain:9,sword_array:9|echo_crystal:9,crescent_gun:9,ward_orbit:9|familiar_pact:9,guiding_light:9,bloodfrost:9|shadow_spike:9,crystal_moon:9,split_pact:9|seeker_wings:9,focus_mark:9,convergence:9|cruise_shot:9,casting_pact:9,cruise_cast:9" bash "$ROOT/Tools/net/mp8.sh" "$D/mp8" 8 120 local coop > $D/mp8.out 2>&1
cat $D/mp8.out >> $D/summary.txt
for f in $D/mp8/p*.log; do echo "$(basename $f): $(grep -a '\[C2NET\] fired' $f | tail -1)"; done >> $D/summary.txt
echo "== done" >> $D/summary.txt
