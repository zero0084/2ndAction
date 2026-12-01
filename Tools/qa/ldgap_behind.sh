#!/bin/bash
# 2026-12-01 ボスが後ろに居座る件の再現: BuildLab の部分試験(関門の 400m 手前へ、カードは Lv9)でボス戦だけを繰り返す。強制撃破なし(上限 300 秒で記録して終わる)
#  使い方: bash Tools/qa/ldgap_behind.sh <出力> [build] / 環境変数 GATES="35000 55000 ..." SEEDS="1 2" CH=swordsman EXTRA="..."
ROOT=$(cd "$(dirname "$0")/../.." && pwd); OUT=${1:?out}; mkdir -p "$OUT"; OUT=$(cd "$OUT" && pwd)
U="/c/Program Files/Unity/Hub/Editor/6000.6.10f1/Editor/Unity.exe"; P=$ROOT/Unity/2ndAction; EXE=$P/Builds/WindowsDevSandbox/OneMoreMile.exe
W() { cygpath -w "$1"; }
if [ "$2" = build ]; then
  "$U" -batchmode -quit -projectPath "$(W $P)" -executeMethod BuildWindowsProductSandbox.BuildDev -logFile "$(W $OUT/build_dev.log)"
  grep -a "result=\|error CS" "$OUT/build_dev.log" | sort -u | head -8; grep -aq "result=Succeeded" "$OUT/build_dev.log" || exit 1
fi
for g in ${GATES:-35000 55000 70000 75000 80000}; do for s in ${SEEDS:-1 2}; do
  d=$OUT/${CH:-swordsman}_${g}_s$s${TAG}; mkdir -p "$d"
  timeout 900 "$EXE" -screen-fullscreen 0 -screen-width 960 -screen-height 540 -titleScreen 0 -memSave \
    -qaBuildLab "$(W $d)" -blBuilds "$(W $ROOT/Docs/BuildLab/builds_v1.json)" -blBuild ${CH:-swordsman}_B -blStage last_corridor -blGrowth 9 -blMastery 5 \
    -blSeed $s -encounterSeed $s -blAssistAlways 1 -blPartialAt $g -blBossLimit 300 -blMaxMin 12 $EXTRA -logFile "$(W $d/run.log)" > /dev/null 2>&1
  oc=$(grep -o '"outcome":"[a-z_]*"' "$d/result.json" 2>/dev/null | head -1)
  echo "$g s$s $oc | $(grep -a '\[HaltWatch\] fight hold' $d/run.log | tail -1 | grep -o 'hold=[^ ]* .*maxAhead=[^ ]*') | $(grep -a '\[HaltWatch\] moves' $d/run.log | tail -1 | sed 's/.*moves(stopped) //')"
done; done
