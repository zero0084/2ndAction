#!/bin/bash
# 2026-12-01 終焉ノ路への名称変更 + MILE ×2 / 敵の攻撃 ×1.1 の確認: 開発版 → -qaLdReward → -qaLdName(横/縦)→ ガチャの分類 → プロフィール → 回帰 rewards
ROOT=$(cd "$(dirname "$0")/../.." && pwd); D=${1:-$ROOT/Docs/LdGap_2026-11-30/name}; mkdir -p "$D"
U="/c/Program Files/Unity/Hub/Editor/6000.6.10f1/Editor/Unity.exe"; P=$ROOT/Unity/2ndAction; EXE=$P/Builds/WindowsDevSandbox/OneMoreMile.exe
W() { cygpath -w "$1"; }
LANGS=${LANGS:-ja,en,de,fr,ru,ar,ta,my,ms,ro,vi,ko,zh-Hans,th,hi}
if [ "$2" != nobuild ]; then
  "$U" -batchmode -quit -projectPath "$(W $P)" -executeMethod BuildWindowsProductSandbox.BuildDev -logFile "$(W $D/build_dev.log)"
  grep -a "result=\|error CS" "$D/build_dev.log" | sort -u | head -8; grep -aq "result=Succeeded" "$D/build_dev.log" || exit 1
fi
run() { local n=$1 sw=$2 sh=$3 to=$4; shift 4; local S=$D/$n; mkdir -p "$S/save"
  timeout $to "$EXE" -screen-width $sw -screen-height $sh -screen-fullscreen 0 -titleScreen 0 -fileSave "$(W $S/save/save.json)" "$@" -logFile "$(W $S/log.txt)" > /dev/null 2>&1
  echo "== $n: $(grep -a -h -E 'ALL CHECKS PASSED|CHECK\(S\) FAILED' "$S"/qa_*.txt 2>/dev/null | tail -1) exceptions $(grep -a -c Exception "$S/log.txt")"
  grep -a -h "\[FAIL\]" "$S"/qa_*.txt 2>/dev/null | head -8 | cut -c1-240; }
run ldreward 1280 720 1200 -qaLdReward "$(W $D/ldreward)"
grep -a -h -E "^\[(M|B|D|T|W)\]" $D/ldreward/qa_*.txt | cut -c1-300
run ldname_land 1280 720 1500 -qaLdName "$(W $D/ldname_land)" -lnLangs $LANGS
grep -a -h "name '\|text fit" $D/ldname_land/qa_*.txt | cut -c1-200
run ldname_port 720 1280 1500 -qaLdName "$(W $D/ldname_port)" -lnLangs ja,en,de,ru,ar,ta,my,ms,ro
run gachacat 1280 720 1500 -qaGachaCat "$(W $D/gachacat)" -gcLangs en,de,ru,ar,ta,my,ro
run profile 1280 720 2400 -qaProfile "$(W $D/profile)" -pfLangs ja,en,de,ru,ar,ta,my
bash "$ROOT/Tools/qa/regress.sh" "$D/regress" "^rewards$"; cat "$D/regress/summary.txt"
