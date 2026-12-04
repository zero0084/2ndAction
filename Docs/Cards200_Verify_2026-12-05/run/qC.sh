#!/bin/bash
# 依頼J 取り直し C: 開発版を作り直し(最も多い1撃の値・着地を待つ・SONIC到達・INFERNO延焼)→ 条件付き / HP割合(12秒)/ SONIC / INFERNO
cd "$(dirname "$0")"
COND=air_attack_up,first_strike,combo_plus,ground_fighter,sky_runner,sky_master,heavy_impact,ground_zero,skybound,combo_rush
HP=last_stand,blood_rush,adrenaline,berserk_drive,berserker,iron_will
bash /c/GameProject/2ndAction/Docs/Multi_2026-12-03/I/build.sh j_dev3 BuildWindowsProductSandbox.BuildDev | tail -3
bash solo.sh $PWD/solo_cond2 -cjOnly C -cjIds $COND
bash solo.sh $PWD/solo_hp2 -cjOnly H -cjSecs 12 -cjIds $HP
bash solo.sh $PWD/solo_ri -cjOnly RI -cjIds sonic_blade
bash solo.sh $PWD/solo_ult2 -cjOnly U -cjIds speed_up
echo "qC done"
