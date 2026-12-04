#!/bin/bash
# 依頼L 巡航の偽り対策(TryRemoteCruise/予測の速さ)の後の再確認。ビルド B
R=/c/GameProject/2ndAction/Docs/ReaperChase_2026-12-05/run; cd $R
export EXE=/c/GameProject/2ndAction/Unity/2ndAction/Builds/WindowsDevSandboxB/OneMoreMile.exe
export CONDS=AC KMH=100,900 SECS=20
for l in 0 0.5; do X="-netAutoReaperLLie $l" bash mp.sh est2_lie_$l 2 versus | tail -1; done
X="-netAutoReaperLStall 6:0 -netAutoReaperLLie 0" bash mp.sh est2_lie0_nostall 2 versus | tail -1
X="-netAutoReaperLStall 6:0.8 -netAutoReaperLLie 0" bash mp.sh est2_lie0_stall_0.8 2 versus | tail -1
for s in 0.8 1.5; do X="-netAutoReaperLStall 6:$s" bash mp.sh est2_stall_join_$s 2 versus | tail -1; done
CONDS=ACD KMH=100,300,900 SECS=30 bash mp.sh est2_reg_vs_join 2 versus | tail -1
CONDS=ACD KMH=100,300,900 SECS=30 bash mp.sh est2_reg_coop_join 2 coop | tail -1
CONDS=ACD KMH=100,300,900 SECS=30 bash mp.sh est2_reg_vs_host 1 versus | tail -1
