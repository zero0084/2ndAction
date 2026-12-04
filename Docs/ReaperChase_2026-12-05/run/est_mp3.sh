#!/bin/bash
# 依頼L 最終ビルド C(偽りの巡航+加速の遅れの借り)でのマルチの回帰。bash est_mp3.sh
R=/c/GameProject/2ndAction/Docs/ReaperChase_2026-12-05/run; cd $R
export EXE=/c/GameProject/2ndAction/Unity/2ndAction/Builds/WindowsDevSandboxC/OneMoreMile.exe
export CONDS=ACD KMH=100,300,900 SECS=30
X="-netLatency 300 -netJitter 60" bash mp.sh fin_lat300_vs_join 2 versus | tail -1
bash mp.sh fin_onl_vs_join 2 versus online | tail -1
CONDS=AC KMH=100,900 SECS=30 X="-netAutoReaperLStall 6:0.8" bash mp.sh fin_stall08_vs_join 2 versus | tail -1
CONDS=AC KMH=100,900 SECS=30 X="-netAutoReaperLStall 6:1.5 -netAutoReaperLStallWho alt" bash mp.sh fin_stallalt15_vs_join 2 versus | tail -1
CONDS=AC KMH=100,900 SECS=40 X="-netAutoReaperLLie 0" bash mp.sh fin_lie0_vs_join 2 versus | tail -1
CONDS=AC KMH=100,900 SECS=40 X="-netAutoReaperLLie 0 -netAutoReaperLLegacy 0" bash mp.sh fin_lie0_coop_join 2 coop | tail -1
# ビルドと同時に流した est2_reg_vs_join は HOST の重いフレーム(0.29 秒)で分身が 110m 前へ飛んだ → ビルド無しで取り直す
bash mp.sh fin_vs_join 2 versus | tail -1
bash mp.sh fin_coop_join 2 coop | tail -1
