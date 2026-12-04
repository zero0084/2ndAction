#!/bin/bash
# 依頼L マルチ 第3弾(修正後のみ、忍者): ONLINE(development Relay)VERSUS HOST/JOIN・CO-OP JOIN、LOCAL 遅延 300ms±60 / 150ms±30 の JOIN
cd /c/GameProject/2ndAction/Docs/ReaperChase_2026-12-05/run
export CHAR=ninja CONDS=ABCDF KMH=100,300,900 SECS=40 LIM=1300
bash mp.sh onl_vs_host 1 versus online
bash mp.sh onl_vs_join 2 versus online
bash mp.sh onl_coop_join 2 coop online
X="-netLatency 300 -netJitter 60" bash mp.sh lat300_vs_join 2 versus local
X="-netLatency 150 -netJitter 30" bash mp.sh lat150_coop_join 2 coop local
