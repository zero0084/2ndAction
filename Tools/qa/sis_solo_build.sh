#!/bin/bash
# 2026-11-29 依頼⑦続き②: ソロの三姉妹戦を、4人の試験と同じキャラ・デッキ(builds_v1.json の <キャラ>_B)・育成段階で(1 プロセスずつ)。
#  BuildLab の部分試験(-blPartialAt 100000: デッキのカードをランの中で Lv9 → 99,600m へ。最終戦の突破まで)。
#  操作はゲームの自動補助(4人の試験の人の代わりと同じ判断役)。試験用の攻撃力/HP の上乗せなし。保存はメモリの中だけ(-memSave)
#  EXTRA="-sisBuff 0" で強化前。使い方: GROWTH=0|9 bash Tools/qa/sis_solo_build.sh <出力フォルダ> [キャラ...]
ROOT=$(cd "$(dirname "$0")/../.." && pwd)
OUT=${1:?out}; shift; mkdir -p "$OUT"; OUT=$(cd "$OUT" && pwd)
CHARS=${*:-dual_blade swordsman gunslinger archer}
GROWTH=${GROWTH:-9}; MAST=$([ "$GROWTH" = 9 ] && echo 5 || echo 0)
EXE=${EXE:-$ROOT/Unity/2ndAction/Builds/WindowsDevSandbox/OneMoreMile.exe}
W() { cygpath -w "$1"; }
for ch in $CHARS; do
  d=$OUT/${ch}_G$GROWTH; mkdir -p "$d"
  echo "=== $ch G$GROWTH $(date +%H:%M:%S)"
  timeout 2400 "$EXE" -screen-fullscreen 0 -screen-width 960 -screen-height 540 -titleScreen 0 -memSave \
    -qaBuildLab "$(W $d)" -blBuilds "$(W $ROOT/Docs/BuildLab/builds_v1.json)" -blBuild ${ch}_B -blStage last_corridor -blGrowth $GROWTH -blMastery $MAST \
    -blSeed ${SEED:-7} -encounterSeed ${SEED:-7} -blPartialAt 100000 -blBossLimit 900 -blMaxMin 35 $EXTRA -logFile "$(W $d/run.log)" > /dev/null 2>&1
  "${PYX:-C:/Users/0084k/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe}" -I -X utf8 -c "
import json,sys
r=json.loads(open(sys.argv[1],encoding='utf-8').read().splitlines()[-1])
print('  outcome', r['outcome'], 'hitsTaken', r['hitsTaken'], 'level', r['level'], 'notes', r.get('notes','')[:80])
for b in r.get('bosses',[]):
  if b['dist']>=99000: print('  boss', b['names'][:40], 'sec %.1f'%b['seconds'], 'defeated', b['defeated'], 'hitsTaken', b['hitsTaken'], 'hp %d->%d'%(b['playerHpStart'],b['playerHpEnd']), 'drops', b['hpDrops'], 'swings', b['swings'])
" "$d/result.json" 2>&1 | head -12
done
echo "=== done $(date +%H:%M:%S)"
