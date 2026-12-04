#!/bin/bash
# 依頼L エステルの追加検証(マルチ、VERSUS で JOIN が追われる、LOCAL)。bash est_mp.sh
R=/c/GameProject/2ndAction/Docs/ReaperChase_2026-12-05/run; cd $R
export EXE=/c/GameProject/2ndAction/Unity/2ndAction/Builds/WindowsDevSandbox/OneMoreMile.exe
export CONDS=AC KMH=100,900 SECS=20
for s in 0.25 0.8 1 1.5 3; do X="-netAutoReaperLStall 6:$s" bash mp.sh est_stall_join_$s 2 versus | tail -1; done
for s in 0.8 1.5; do X="-netAutoReaperLStall 6:$s -netAutoReaperLStallWho alt" bash mp.sh est_stall_alt_$s 2 versus | tail -1; done
X="-netAutoReaperLStall 6:0.8 -netAutoReaperLStallWho host" bash mp.sh est_stall_host_0.8 2 versus | tail -1
X="-netAutoReaperLStall 6:1.5" bash mp.sh est_stall_coop_1.5 2 coop | tail -1
for l in 0 0.5 2; do X="-netAutoReaperLLie $l" bash mp.sh est_lie_$l 2 versus | tail -1; done
