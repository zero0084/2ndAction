#!/bin/bash
# 依頼L マルチ 第1弾(LOCAL、忍者): 修正前(-netAutoReaperLLegacy 1)と修正後 × VERSUS HOST/JOIN・CO-OP JOIN
cd /c/GameProject/2ndAction/Docs/ReaperChase_2026-12-05/run
export CHAR=ninja CONDS=ABCDF KMH=100,300,900 SECS=30 LIM=1500
for v in legacy fix; do
  [ $v = legacy ] && L="-netAutoReaperLLegacy 1" || L=""
  X="$L" bash mp.sh ${v}_vs_host 1 versus local
  X="$L" bash mp.sh ${v}_vs_join 2 versus local
  X="$L" bash mp.sh ${v}_coop_join 2 coop local
done
