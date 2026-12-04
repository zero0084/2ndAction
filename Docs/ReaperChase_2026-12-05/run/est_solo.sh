#!/bin/bash
# 依頼L エステルの追加検証(ソロ)。順番に流す。bash est_solo.sh
R=/c/GameProject/2ndAction/Docs/ReaperChase_2026-12-05/run; cd $R
export EXE=/c/GameProject/2ndAction/Unity/2ndAction/Builds/WindowsDevSandbox/OneMoreMile.exe
bash solo.sh $R/est_combo -rpChars ninja,vampire,fighter,luka,swordsman -rpConds HXPQK -rpKmh 100,900 -rpSecs 40 | tail -1
bash qa.sh $R/est_surv_A -qaReaperSurv -rsCond A | tail -1
bash qa.sh $R/est_surv_C -qaReaperSurv -rsCond C -rsSets shield,phoenix,omc,all | tail -1
for f in 15 30 120; do bash solo.sh $R/est_fps$f -rpChars ninja,luka -rpConds AC -rpKmh 100,900 -rpSecs 40 -rpFps $f | tail -1; done
bash solo.sh $R/est_hitch -rpChars ninja,luka -rpConds AC -rpKmh 100,900 -rpSecs 40 -rpHitch 5:0.5 | tail -1
bash solo.sh $R/est_long -rpChars ninja,vampire,fighter,luka -rpConds CH -rpKmh 100,900 -rpSecs 300 | tail -1
