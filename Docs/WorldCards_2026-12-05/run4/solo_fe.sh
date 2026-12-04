#!/bin/bash
# 2026-12-05 最終確認: ソロの FINAL EVOLUTION(全カード)の回帰。開発版(別製品名)+ -fileSave
cd /c/GameProject/2ndAction; W() { cygpath -w "$1"; }
D=$(realpath -m Docs/WorldCards_2026-12-05/run4); EXE=Unity/2ndAction/Builds/WindowsDevSandbox/OneMoreMile.exe
run() { local n=$1 lim=$2; shift 2; local S=$D/$n; rm -rf "$S"; mkdir -p "$S/save"; timeout $lim "$EXE" -screen-width 1280 -screen-height 720 -screen-fullscreen 0 -titleScreen 0 -fileSave "$(W $S/save/save.json)" "$@" -logFile "$(W $S/log.txt)" > /dev/null 2>&1; echo "== $n exit=$?: $(grep -a -h -E 'ALL CHECKS PASSED|CHECK\(S\) FAILED' "$S"/qa_*.txt 2>/dev/null | tail -1) exceptions $(grep -a -c 'Exception: ' "$S/log.txt")"; grep -a -h "\[FAIL\]" "$S"/qa_*.txt 2>/dev/null | head -8 | cut -c1-300; }
for x in ${ONLY:-fe1 fe2 c2e}; do case $x in
  fe1) run solo_fe1 900 -qaFinalEvo "$(W $D/solo_fe1)" -feSeconds 0;;
  fe2) run solo_fe2 2400 -qaFe2 "$(W $D/solo_fe2)" -feSeconds 0;;
  c2e) run solo_c2e 2400 -qaCards200 "$(W $D/solo_c2e)" -c2Only E;;
esac; done
