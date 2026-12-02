#!/bin/bash
# 2026-12-02 マルチ総合試験: カードなしの基準(2/4/8人 CO-OP、8分)と部屋の試験の取り直し。長時間の試験の後に順番に
ROOT=$(cd "$(dirname "$0")/../.." && pwd); D=$ROOT/Docs/Multi_2026-12-02
PY=/c/Users/0084k/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe
until grep -q "chain done" $D/chain.txt 2>/dev/null; do sleep 60; done
mkdir -p $D/rb
for np in 2 4 8; do
  n=n${np}_coop_none
  echo "==== $n $(date +%H:%M)" >> $D/rb/summary.txt
  NP=$np bash $ROOT/Tools/net/natn.sh $D/rb/$n local coop 8 > $D/rb/$n.out 2>&1
  cat $D/rb/$n/summary.txt | cut -c1-200 >> $D/rb/summary.txt
  "$PY" -I -X utf8 "$(cygpath -w $ROOT/Tools/net/nat4.py)" "$(cygpath -w $D/rb/$n)" > "$D/rb/$n/nat4.txt" 2>&1
done
echo "$(date +%H:%M) base done" >> $D/chain.txt
bash $ROOT/Tools/net/rooms1202b.sh $D/rooms_b local "F L K"
bash $ROOT/Tools/net/rooms1202b.sh $D/rooms_b_online online "F K"
echo "$(date +%H:%M) rooms b done" >> $D/chain.txt
