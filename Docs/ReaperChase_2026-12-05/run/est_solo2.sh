#!/bin/bash
# 依頼L エステルの追加検証(ソロ)第2弾: 加速の遅れの借り(lagDebt)の修正後のビルド C で。bash est_solo2.sh
R=/c/GameProject/2ndAction/Docs/ReaperChase_2026-12-05/run; cd $R
export EXE=/c/GameProject/2ndAction/Unity/2ndAction/Builds/WindowsDevSandboxC/OneMoreMile.exe
bash solo.sh $R/est2_pulse_before -rpLegacyDebt 1 -rpChars ninja,luka,swordsman -rpConds Q -rpKmh 100,300 -rpSecs 40 | tail -1
bash solo.sh $R/est2_pulse_after -rpChars ninja,luka,swordsman -rpConds Q -rpKmh 100,300 -rpSecs 40 | tail -1
bash solo.sh $R/est2_pulse11_before -rpLegacyDebt 1 -rpPulse 1.1 -rpChars ninja,luka -rpConds Q -rpKmh 100,300 -rpSecs 40 | tail -1
bash solo.sh $R/est2_pulse11_after -rpPulse 1.1 -rpChars ninja,luka -rpConds Q -rpKmh 100,300 -rpSecs 40 | tail -1
bash solo.sh $R/est2_reg -rpChars ninja,vampire,fighter,luka,swordsman,dragon_lancer -rpConds ABCDFG -rpKmh 100,300,900 -rpSecs 40 | tail -1
bash solo.sh $R/est2_combo -rpChars ninja,vampire,fighter,luka,swordsman -rpConds HXPQK -rpKmh 100,900 -rpSecs 40 | tail -1
bash qa.sh $R/est2_surv_A -qaReaperSurv -rsCond A | tail -1
bash qa.sh $R/est2_surv_C -qaReaperSurv -rsCond C -rsSets shield,phoenix,omc,all | tail -1
for f in 15 30 120; do bash solo.sh $R/est2_fps$f -rpChars ninja,luka -rpConds ACQ -rpKmh 100,900 -rpSecs 40 -rpFps $f | tail -1; done
bash solo.sh $R/est2_hitch -rpChars ninja,luka -rpConds ACQ -rpKmh 100,900 -rpSecs 40 -rpHitch 5:0.5 | tail -1
bash solo.sh $R/est2_long -rpChars ninja,vampire,fighter,luka -rpConds CHQ -rpKmh 100,900 -rpSecs 300 | tail -1
