#!/bin/bash
# 2026-12-01 カード200枚化の回帰(既存のカードの試験 + 主要な回帰)。開発版は作ってあること。 bash cards200_regress.sh [dir]
ROOT=$(cd "$(dirname "$0")/../.." && pwd); D=$(realpath -m "${1:-$ROOT/Docs/Cards200_2026-12-01/regress}"); mkdir -p "$D"
EXE=$ROOT/Unity/2ndAction/Builds/WindowsDevSandbox/OneMoreMile.exe
W() { cygpath -w "$1"; }
run() { local n=$1 to=$2; shift 2; local S=$D/$n; mkdir -p "$S/save"
  local t0=$(date +%s)
  timeout $to "$EXE" -screen-width 1280 -screen-height 720 -screen-fullscreen 0 -titleScreen 0 -fileSave "$(W $S/save/save.json)" "$@" -logFile "$(W $S/log.txt)" > /dev/null 2>&1
  echo "== $n: $(grep -a -h -E 'ALL CHECKS PASSED|CHECK\(S\) FAILED' "$S"/qa_*.txt 2>/dev/null | tail -1) exceptions $(grep -a -c Exception "$S/log.txt") $(( $(date +%s) - t0 ))s" | tee -a $D/summary.txt
  grep -a -h "\[FAIL\]" "$S"/qa_*.txt 2>/dev/null | head -12 | cut -c1-240 | tee -a $D/summary.txt; }
: > $D/summary.txt
run mapcards 2400 -qaMapCards "$(W $D/mapcards)" &
run gachaodds 900 -qaGachaOdds "$(W $D/gachaodds)"
wait
run gachacat 1200 -qaGachaCat "$(W $D/gachacat)" &
run deck 1500 -qaDeck "$(W $D/deck)"
wait
run deckdup 900 -qaDeckDup "$(W $D/deckdup)" &
run cardfix 1800 -qaCardFix "$(W $D/cardfix)"
wait
run fe2 2400 -qaFe2 "$(W $D/fe2)" &
run cardv3 3600 -qaCardV3 "$(W $D/cardv3)"
wait
bash "$ROOT/Tools/qa/regress.sh" "$D/main" "^(rewards|boss|halt|result|retry|resume|fullrun20k|fps)$"
cat "$D/main/summary.txt" >> $D/summary.txt
