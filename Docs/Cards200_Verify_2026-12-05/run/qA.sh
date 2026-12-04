#!/bin/bash
# 依頼J 取り直し A(開発版 WindowsDevSandbox): 撃破(正確なMILE/距離EXPなし)・条件付き・HP割合・ULTIMATE BUFF・マルチの取り直し
cd "$(dirname "$0")"
KILL=exp_up,pathfinder,more_enemies,executioner,mob_killer,tough_enemies,fast_enemies,long_haul,monster_rush,elite_enemies,horde,level_break,experience_burst,exp_converter,hell_mode,wanted,one_more_mile,the_long_road,pandemonium
COND=air_attack_up,first_strike,combo_plus,ground_fighter,sky_runner,sky_master,heavy_impact,ground_zero,skybound,combo_rush
HP=last_stand,blood_rush,adrenaline,berserk_drive,berserker,iron_will
RER=air_attack_up,berserker,break_dominion,experience_burst,greed,ground_breaker,heart_breaker,horde,piercing_blade,vanguard_charm
bash solo.sh $PWD/solo_kill -cjOnly P -cjIds $KILL
bash solo.sh $PWD/solo_cond -cjOnly C -cjIds $COND
bash solo.sh $PWD/solo_hp -cjOnly H -cjIds $HP
bash solo.sh $PWD/solo_ult -cjOnly U -cjIds speed_up
bash mp.sh b5 $KILL,$RER
echo "qA done"
