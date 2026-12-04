#!/bin/bash
# 依頼J 取り直し B(別製品名の開発版 WindowsDevSandboxC): 被弾で越えた瞬間/Shield が壊れた時(D・全200枚)と確率の発動の長い測定
cd "$(dirname "$0")"
export EXE=/c/GameProject/2ndAction/Unity/2ndAction/Builds/WindowsDevSandboxC/OneMoreMile.exe
CNT=thunder_strike,sonic_blade,blood_blade,high_voltage,flame_blade,frost_edge,wind_cutter,burning_soul,inferno,ice_prison,absolute_zero,chain_lightning,thunder_lord,gale,tornado,scorch,fire_whirl,combustion,permafrost,shatter_strike,conductor,volt_surge,judgment_bolt,slipstream,updraft,tempest
bash solo.sh $PWD/solo_def -cjOnly D
bash solo.sh $PWD/long_proc -cjOnly P -cjSecs 16 -cjIds $CNT
bash v3.sh $PWD/v3_cardv3 -qaCardV3
bash v3.sh $PWD/v3_mapcards -qaMapCards
echo "qB done"
