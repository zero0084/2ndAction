#!/bin/bash
# 依頼I Part5 回帰の待ち行列(1 本ずつ。8人も 1 本)。各段の結果は *.out
cd /c/GameProject/2ndAction/Docs/Multi_2026-12-03/I/regress
R=$PWD; T() { echo "### $1 $(date +%H:%M:%S)"; }
T proto;  bash proto.sh  > proto.out 2>&1
T solo;   bash ../../G2/solo.sh $R/solo > solo.out 2>&1
T swap;   for s in "swapA dual_blade swordsman" "swapB swordsman dual_blade"; do set -- $s; (cd /c/GameProject/2ndAction; EXE=$PWD/Unity/2ndAction/Builds/WindowsDevSandbox/OneMoreMile.exe SW=640 SH=360 NP=2 CHAR1=$2 CHAR2=$3 HOSTX="-netAutoNatReaperMin 0 -netVersusLimitSeconds 200" COMMON="-netAutoCondHpKeep 3:60" bash Tools/net/natn.sh $R/$1 local versus 5 >/dev/null 2>&1; /c/Users/0084k/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe -I -X utf8 Docs/Multi_2026-12-03/G2/vdist.py $R/$1 > $R/$1/vdist.txt 2>&1); echo "$1: $(tail -1 $1/vdist.txt)"; done > swap.out
T regress; bash regress.sh > regress.out 2>&1
T speed;  bash speed.sh  > speed.out 2>&1
T cut;    bash cut.sh    > cut.out 2>&1
T timeup; bash timeup.sh > timeup.out 2>&1
T end
