#!/bin/bash
# 2026-12-01 カード200枚化: 開発版 → -qaCards200(A/F/X/E/C)。 bash cards200.sh [dir] [nobuild] [-c2Only ...]
ROOT=$(cd "$(dirname "$0")/../.." && pwd); D=$(realpath -m "${1:-$ROOT/Docs/Cards200_2026-12-01/qa}"); mkdir -p "$D"
U="/c/Program Files/Unity/Hub/Editor/6000.6.10f1/Editor/Unity.exe"; P=$ROOT/Unity/2ndAction; EXE=$P/Builds/WindowsDevSandbox/OneMoreMile.exe
W() { cygpath -w "$1"; }
if [ "$2" != nobuild ]; then
  "$U" -batchmode -quit -projectPath "$(W $P)" -executeMethod BuildWindowsProductSandbox.BuildDev -logFile "$(W $D/build_dev.log)"
  grep -a "result=\|error CS" "$D/build_dev.log" | sort -u | head -8; grep -aq "result=Succeeded" "$D/build_dev.log" || exit 1
fi
shift 2 2>/dev/null
run() { local n=$1 sw=$2 sh=$3 to=$4; shift 4; local S=$D/$n; mkdir -p "$S/save"
  timeout $to "$EXE" -screen-width $sw -screen-height $sh -screen-fullscreen 0 -titleScreen 0 -fileSave "$(W $S/save/save.json)" "$@" -logFile "$(W $S/log.txt)" > /dev/null 2>&1
  echo "== $n: $(grep -a -h -E 'ALL CHECKS PASSED|CHECK\(S\) FAILED' "$S"/qa_*.txt 2>/dev/null | tail -1) exceptions $(grep -a -c Exception "$S/log.txt")"
  grep -a -h "\[FAIL\]" "$S"/qa_*.txt 2>/dev/null | head -40 | cut -c1-260; }
run cards200 1280 720 ${TO:-5400} -qaCards200 "$(W $D/cards200)" "$@"
grep -a -h "checks passed" $D/cards200/qa_*.txt
