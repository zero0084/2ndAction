#!/bin/bash
# 依頼J マルチ全200枚(協力、HOST/JOIN、Lv1/5/9)を 50 枚ずつ。bash mp_all.sh
cd /c/GameProject/2ndAction/Docs/Cards200_Verify_2026-12-05/run
LIM=3600 bash mp.sh b1 all speed_up 50 | tail -1
LIM=3600 bash mp.sh b2 all double_attack 50 | tail -1
LIM=3600 bash mp.sh b3 all scorch 50 | tail -1
LIM=3600 bash mp.sh b4 all follow_blade 50 | tail -1
