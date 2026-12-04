#!/bin/bash
# 依頼L エステルの追加検証(ソロ)第3弾: 最終ビルド C(借りの修正は不採用で戻した)。bash est_solo3.sh
R=/c/GameProject/2ndAction/Docs/ReaperChase_2026-12-05/run; cd $R
export EXE=/c/GameProject/2ndAction/Unity/2ndAction/Builds/WindowsDevSandboxC/OneMoreMile.exe
bash qa.sh $R/est3_surv_A -qaReaperSurv -rsCond A | tail -1
bash qa.sh $R/est3_surv_C -qaReaperSurv -rsCond C -rsSets shield,phoenix,omc,all | tail -1
for f in 15 30 120; do bash solo.sh $R/est3_fps$f -rpChars ninja,luka -rpConds AC -rpKmh 100,900 -rpSecs 40 -rpFps $f | tail -1; done
bash solo.sh $R/est3_hitch -rpChars ninja,luka -rpConds AC -rpKmh 100,900 -rpSecs 40 -rpHitch 5:0.5 | tail -1
bash solo.sh $R/est3_long -rpChars ninja,vampire,fighter,luka -rpConds CH -rpKmh 100,900 -rpSecs 300 | tail -1
# 4方向の攻撃で大鎌をかわし続けられるか(est_combo の luka K 900 は 40 秒で 7 回振って 0 回届いた)
bash solo.sh $R/est3_longK -rpChars luka,ninja,swordsman -rpConds K -rpKmh 100,900 -rpSecs 300 | tail -1
