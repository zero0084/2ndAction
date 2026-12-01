#!/bin/bash
# 2026-12-02 夜の通しで落ちた所の再試験: FE(ULTIMATE の効き / PHOENIX の穴落ち)+ 2人マルチ(JOIN のカードの狙い・防御の申告)
ROOT=$(cd "$(dirname "$0")/../.." && pwd); D=$(realpath -m "${1:-$ROOT/Docs/Cards200_2026-12-01/night2}"); mkdir -p "$D"
P=$ROOT/Unity/2ndAction; EXE=$P/Builds/WindowsDevSandbox/OneMoreMile.exe
W() { cygpath -w "$1"; }
: > $D/summary.txt
S=$D/fe2; mkdir -p $S/save
FERUN() { timeout 2400 "$EXE" -screen-width 1280 -screen-height 720 -screen-fullscreen 0 -titleScreen 0 -fileSave "$(W $S/save/save.json)" -qaFe2 "$(W $S)" -feSeconds 0 -logFile "$(W $S/log.txt)" > /dev/null 2>&1; }

bash "$ROOT/Tools/net/team.sh" c2mp local coop 150 "" "-c2Cards follow_blade:9,steel_cage:9,sword_array:9,shot_ward:9,heart_up:9" "-c2Cards cruise_shot:9,arcane_lantern:9,guard_ring:9,shot_ward:9,deflect_pact:9,sealed_armor:9" "$D/mp" > $D/mp_team.out 2>&1
FERUN
echo "== fe2: $(grep -a -h -E 'ALL CHECKS PASSED|CHECK\(S\) FAILED' $S/qa_*.txt | tail -1) exceptions $(grep -a -c 'Exception: ' $S/log.txt)" | tee -a $D/summary.txt
grep -a -h "\[FAIL\]\|normal PHOENIX used" $S/qa_*.txt | head -15 | cut -c1-260 | tee -a $D/summary.txt
for f in $D/mp/c2mp/*.log; do echo "-- $(basename $f)"; grep -a "\[C2NET\]" $f | tail -4; echo "damage requests $(grep -a -c 'Damage request' $f)"; grep -a "Damage claim.*Fireball" $f | head -3; done | tee -a $D/summary.txt
echo "== done" >> $D/summary.txt
