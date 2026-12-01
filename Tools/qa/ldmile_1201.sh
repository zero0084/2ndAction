#!/bin/bash
# 2026-12-01 ラスダンの MILE ×2 / 敵の攻撃 ×1.1: 開発版 → -qaLdReward → 回帰(rewards / login_win)
ROOT=$(cd "$(dirname "$0")/../.." && pwd); D=${1:-$ROOT/Docs/LdGap_2026-11-30/mile2}; mkdir -p "$D"
U="/c/Program Files/Unity/Hub/Editor/6000.6.10f1/Editor/Unity.exe"; P=$ROOT/Unity/2ndAction; EXE=$P/Builds/WindowsDevSandbox/OneMoreMile.exe
W() { cygpath -w "$1"; }
if [ "$2" != nobuild ]; then
  "$U" -batchmode -quit -projectPath "$(W $P)" -executeMethod BuildWindowsProductSandbox.BuildDev -logFile "$(W $D/build_dev.log)"
  grep -a "result=\|error CS" "$D/build_dev.log" | sort -u | head -8; grep -aq "result=Succeeded" "$D/build_dev.log" || exit 1
fi
S=$D/ldreward; mkdir -p "$S/save"
timeout 1200 "$EXE" -screen-width 1280 -screen-height 720 -screen-fullscreen 0 -titleScreen 0 -fileSave "$(W $S/save/save.json)" -qaLdReward "$(W $S)" -logFile "$(W $S/log.txt)" > /dev/null 2>&1
grep -a -E "^\[(M|B|D|T|W)\]|FAIL|ALL CHECKS PASSED|CHECK\(S\) FAILED" "$S"/qa_*.txt | cut -c1-260
bash "$ROOT/Tools/qa/regress.sh" "$D/regress" "^(rewards|login_win)$"
