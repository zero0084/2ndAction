#!/bin/bash
# 2026-11-30 ラスダンのボス間隔(21〜89km は 5km ごと)の確認一式。重い処理は 1 つずつ。保存は試験用(-fileSave / -memSave)だけ。
#  1) 開発版の Windows ビルド  2) ソロ(-qaLdGate: 表/20→25/85→90/ラン再開/CONTINUE/疾走出発)
#  3) マルチ 4 人(CO-OP 20km・85km の手前へ全員ワープ / VERSUS 20km)  4) 製品版のコンパイル確認 → 確認用 APK(versionCode を戻す)
#  5) 変更前後の成長の比較(BuildLab、0〜90.5km、-ldEveryKm 1 = 変更前)
#  使い方: bash Tools/qa/ldgap_1130.sh [段階の絞り込み 例 "build|solo|multi|apk|grow"]
ROOT=$(cd "$(dirname "$0")/../.." && pwd)
D=$ROOT/Docs/LdGap_2026-11-30; mkdir -p "$D"
ONLY=${1:-build|solo|multi|apk|grow}
U="/c/Program Files/Unity/Hub/Editor/6000.6.10f1/Editor/Unity.exe"
P=$ROOT/Unity/2ndAction
EXE=$P/Builds/WindowsDevSandbox/OneMoreMile.exe
PY=C:/Users/0084k/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe
W() { cygpath -w "$1"; }
step() { echo "######## $1 $(date +%H:%M:%S)"; }
on() { echo "$1" | grep -Eq "$ONLY"; }

if on build; then
  step "build dev"
  "$U" -batchmode -quit -projectPath "$(W $P)" -executeMethod BuildWindowsProductSandbox.BuildDev -logFile "$(W $D/build_dev.log)"
  grep -a "result=\|error CS" "$D/build_dev.log" | sort -u | head -8
  grep -aq "result=Succeeded" "$D/build_dev.log" || { echo "DEV BUILD FAILED"; exit 1; }
fi

if on solo; then
  step "solo qaLdGate"
  S=$D/solo; mkdir -p "$S/save"
  timeout 2400 "$EXE" -screen-width 1280 -screen-height 720 -screen-fullscreen 0 -titleScreen 0 -fileSave "$(W $S/save/save.json)" \
    -qaLdGate "$(W $S)" -logFile "$(W $S/log.txt)" > /dev/null 2>&1
  echo "exit=$?"; q=$(ls "$S"/qa_*.txt 2>/dev/null | head -1)
  [ -n "$q" ] && { grep -a "FAIL\|\[S\] gates\|\[all\]" "$q" | cut -c1-300; grep -a -E "ALL CHECKS PASSED|CHECK\(S\) FAILED" "$q" | tail -1; }
  echo "exceptions $(grep -a -c Exception "$S/log.txt")"
fi

if on multi; then
  CARDS="-netAutoCondCards 5:attack_up:9,heart_up:9,shield:9,iron_heart:9,jump_count_up:3"
  step "multi coop 20km"
  STAGE=last_corridor COMMON="-netAutoNatRuns 1 $CARDS -netAutoCondWarpAt 20:19700" bash "$ROOT/Tools/net/nat4.sh" "$D/mp_coop20" local coop 10 > "$D/mp_coop20.out" 2>&1
  tail -10 "$D/mp_coop20.out" | cut -c1-200
  step "multi coop 85km"
  STAGE=last_corridor COMMON="-netAutoNatRuns 1 $CARDS -netAutoCondWarpAt 20:84700" bash "$ROOT/Tools/net/nat4.sh" "$D/mp_coop85" local coop 9 > "$D/mp_coop85.out" 2>&1
  tail -10 "$D/mp_coop85.out" | cut -c1-200
  step "multi versus 20km"
  STAGE=last_corridor COMMON="-netAutoNatRuns 1 $CARDS -netAutoCondWarpAt 20:19700" bash "$ROOT/Tools/net/nat4.sh" "$D/mp_vs20" local versus 10 > "$D/mp_vs20.out" 2>&1
  tail -10 "$D/mp_vs20.out" | cut -c1-200
  for r in mp_coop20 mp_coop85 mp_vs20; do "$PY" -I -X utf8 "$ROOT/Tools/qa/ldgap_mp.py" "$D/$r"; done
fi

if on apk; then
  step "release compile check"
  "$U" -batchmode -quit -projectPath "$(W $P)" -executeMethod ReleaseCompileCheck.Run -logFile "$(W $D/build_release_check.log)"
  echo "exit=$?"; grep -a "ReleaseCompileCheck\|error CS" "$D/build_release_check.log" | sort -u | tail -8
  step "apk"
  "$U" -batchmode -quit -projectPath "$(W $P)" -executeMethod BuildAndroid.Build -logFile "$(W $D/build_apk.log)"
  echo "exit=$?"; grep -a "BuildAndroid\|error CS\|Build Finished\|result" "$D/build_apk.log" | sort -u | tail -8
  ls -la --time-style=+%Y-%m-%d_%H:%M:%S "$P/Builds/Android/2ndAction.apk"
  grep -n "AndroidBundleVersionCode" "$P/ProjectSettings/ProjectSettings.asset"
  sed -i 's/AndroidBundleVersionCode: 460/AndroidBundleVersionCode: 459/' "$P/ProjectSettings/ProjectSettings.asset"
  grep -n "AndroidBundleVersionCode" "$P/ProjectSettings/ProjectSettings.asset"
fi

if on grow; then
  # 変更前(-ldEveryKm 1)/ 変更後、通常の育成(G0)と育ちきり(G9 + MASTERY★5)。0〜90.5km(ボスラッシュの入口)で止める
  if [ -n "$GROW_ONE" ]; then CFGL=("$GROW_ONE"); else CFGL=("G9 new" "G9 old" "G0 new" "G0 old"); fi
  for cfg in "${CFGL[@]}"; do
    set -- $cfg; g=${1#G}; v=$2
    ch=${GROW_CHAR:-swordsman}; d=$D/grow_${ch}_G${g}_$v; mkdir -p "$d"
    MAST=$([ "$g" = 9 ] && echo 5 || echo 0); X=$([ "$v" = old ] && echo "-ldEveryKm 1" || echo "")
    step "grow $ch G$g $v"
    timeout 10800 "$EXE" -screen-fullscreen 0 -screen-width 960 -screen-height 540 -titleScreen 0 -memSave \
      -qaBuildLab "$(W $d)" -blBuilds "$(W $ROOT/Docs/BuildLab/builds_v1.json)" -blBuild ${ch}_B -blStage last_corridor -blGrowth $g -blMastery $MAST \
      -blSeed 11 -encounterSeed 11 -blAssistAlways 1 -blTimeoutKill 1 -blStopAt 90500 -blBossLimit 300 -blMaxMin 170 $X -logFile "$(W $d/run.log)" > /dev/null 2>&1
    echo "exit=$?"
    "$PY" -I -X utf8 -c "
import json,sys
r=json.loads(open(sys.argv[1],encoding='utf-8').read().splitlines()[-1])
print('  outcome',r['outcome'],'maxD %.0f'%r['maxDistance'],'game %.1fmin'%(r['gameSeconds']/60),'Lv',r['level'],'bosses',r['bossesDefeated'],'hits',r['hitsTaken'])" "$d/result.json" 2>&1 | head -3
  done
  "$PY" -I -X utf8 "$ROOT/Tools/qa/ldgap_grow.py" "$D"
fi
step "all done"
