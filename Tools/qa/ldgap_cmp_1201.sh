#!/bin/bash
# 2026-12-01 ラスダンのボス間隔: 居座りの修正・報酬(25〜85km のボス MILE ×2 / 省いた 1km の BONUS 抽選)の後の比較。強制撃破なし(上限 300 秒で記録して終わる)
#  1) 開発版  2) 関門の表(-qaLdGate S)  3) BuildLab: ラスダン G9 変更後 / 荒野街道 G9 / ラスダン G5(育成の途中)変更後 / ラスダン G9 変更前(-ldEveryKm 1 = 1km ごと・倍率なし)
#  使い方: bash Tools/qa/ldgap_cmp_1201.sh [段階の絞り込み 例 "build|sched|run"] / RUNS="ld_g9_new ..." で試行を選ぶ
ROOT=$(cd "$(dirname "$0")/../.." && pwd)
D=$ROOT/Docs/LdGap_2026-11-30/cmp; mkdir -p "$D"
ONLY=${1:-build|sched|run}
U="/c/Program Files/Unity/Hub/Editor/6000.6.10f1/Editor/Unity.exe"; P=$ROOT/Unity/2ndAction; EXE=$P/Builds/WindowsDevSandbox/OneMoreMile.exe
PY=C:/Users/0084k/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe
W() { cygpath -w "$1"; }; step() { echo "######## $1 $(date +%H:%M:%S)"; }; on() { echo "$1" | grep -Eq "$ONLY"; }
if on build; then
  step "build dev"
  "$U" -batchmode -quit -projectPath "$(W $P)" -executeMethod BuildWindowsProductSandbox.BuildDev -logFile "$(W $D/build_dev.log)"
  grep -a "result=\|error CS" "$D/build_dev.log" | sort -u | head -8; grep -aq "result=Succeeded" "$D/build_dev.log" || { echo "DEV BUILD FAILED"; exit 1; }
fi
if on sched; then
  step "schedule"
  S=$D/sched; mkdir -p "$S/save"
  timeout 900 "$EXE" -screen-width 1280 -screen-height 720 -screen-fullscreen 0 -titleScreen 0 -fileSave "$(W $S/save/save.json)" -qaLdGate "$(W $S)" -lgParts S -logFile "$(W $S/log.txt)" > /dev/null 2>&1
  grep -a -E "\[S\] gates|ALL CHECKS PASSED|CHECK\(S\) FAILED|\[FAIL\]" "$S"/qa_*.txt | cut -c1-200
fi
if on run; then
  for r in ${RUNS:-ld_g9_new wr_g9 ld_g5_new ld_g9_old}; do
    case $r in
      ld_g9_new) st=last_corridor; g=9; m=5; x="";;
      ld_g9_old) st=last_corridor; g=9; m=5; x="-ldEveryKm 1";;
      ld_g5_new) st=last_corridor; g=5; m=0; x="";;
      wr_g9)     st=wasteland_road; g=9; m=5; x="";;
    esac
    d=$D/$r; mkdir -p "$d"; step "run $r ($st G$g M$m $x)"
    timeout 12600 "$EXE" -screen-fullscreen 0 -screen-width 960 -screen-height 540 -titleScreen 0 -memSave \
      -qaBuildLab "$(W $d)" -blBuilds "$(W $ROOT/Docs/BuildLab/builds_v1.json)" -blBuild swordsman_B -blStage $st -blGrowth $g -blMastery $m \
      -blSeed 11 -encounterSeed 11 -blAssistAlways 1 -blStopAt 90500 -blBossLimit 300 -blMaxMin 200 $x -logFile "$(W $d/run.log)" > /dev/null 2>&1
    echo "exit=$?"; grep -o '"outcome":"[a-z_]*"\|"causeDetail":"[^"]*"\|"maxDistance":[0-9.]*' "$d/result.json" | head -3
  done
  "$PY" -I -X utf8 "$ROOT/Tools/qa/ldgap_grow.py" "$D"
fi
step "all done"
