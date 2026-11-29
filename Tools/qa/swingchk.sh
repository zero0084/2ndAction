#!/bin/bash
# 2026-11-29 依頼⑦続き③: 全ボス共通の攻撃判定の修正(EnableSwing)を、通常ボス(黒騎士)とドラゴンで、修正の前後を比べる(1 プロセスずつ)。
#  QaSweep -qaChain(入力1回ごとの 受理/実行/命中)+ PRESSAUDIT(1回の押しで同じボスへ当たった回数の分布 / 同じ振りでの二重)
#  入力: 空中で上攻撃を続ける(U×8)と、いつものコンボ(U,F,F,F,U,F,F,F,D)。BREAK 中(ボスが動かない)で比べる
#  使い方: bash Tools/qa/swingchk.sh <出力フォルダ> [キャラ...]
ROOT=$(cd "$(dirname "$0")/../.." && pwd)
OUT=${1:?out}; shift; mkdir -p "$OUT"; OUT=$(cd "$OUT" && pwd)
CHARS=${*:-swordsman dual_blade ninja dragon_lancer}
EXE=${EXE:-$ROOT/Unity/2ndAction/Builds/WindowsDevSandbox/OneMoreMile.exe}
W() { cygpath -w "$1"; }
for ch in $CHARS; do
  for seq in "U,U,U,U,U,U,U,U" "U,F,F,F,U,F,F,F,D"; do
    for cyc in 1 0; do
      tag=${ch}_$(echo $seq | tr -d ',')_cyc$cyc; d=$OUT/$tag; mkdir -p "$d/save"
      echo "=== $tag $(date +%H:%M:%S)"
      timeout 900 "$EXE" -screen-fullscreen 0 -screen-width 960 -screen-height 540 -titleScreen 0 -fileSave "$(W $d/save/save.json)" \
        -qaChain "$(W $d)" -chChars $ch -chCases "wasteland_road:Wild/BlackKnight@45|Wild/Dragon@45" -chGaps 0.22,0.32 -chSeq "$seq" -swingCycle $cyc \
        -logFile "$(W $d/run.log)" > /dev/null 2>&1
      grep -a -h "\[chain\] PRESSAUDIT\|\[chain\] .* n=[0-9]" "$d/run.log" | sed 's/.*\[chain\]/[chain]/' | cut -c1-400
    done
  done
done
echo "=== done $(date +%H:%M:%S)"
