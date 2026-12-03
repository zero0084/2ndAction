#!/bin/bash
# 依頼I Part5(依頼Hの台本の再実行): 最後の開発版で VERSUS の脱落/TIME UP(依頼G の試験の再実行)
cd /c/GameProject/2ndAction
G=Docs/Multi_2026-12-03/I/regress/timeup; HP='20:50,40:50,60:50,80:50,100:50,120:50,140:50,160:50,180:50,200:50,220:50,240:50,260:50,280:50,300:50,320:50,340:50,360:50,380:50,400:50,420:50,440:50,460:50,480:50,500:50,520:50,540:50,560:50,580:50,600:50,620:50,640:50,660:50,680:50,700:50,720:50,740:50,760:50,780:50,800:50,820:50,840:50,860:50,880:50,900:50'
NEW=$PWD/Unity/2ndAction/Builds/WindowsDevSandbox/OneMoreMile.exe
V="-netAutoNatReaperMin 0 -netVersusLimitSeconds 300"
t() { echo "start $1 $(date +%H:%M:%S)"; }
t elim4l; EXE=$NEW SW=480 SH=270 NP=4 P3="-netAutoCondKillAt 130" P4="-netAutoCondKillAt 210" HOSTX="$V" COMMON="-netAutoCondHpAt $HP" bash Tools/net/natn.sh $G/elim4_local local versus 12 >/dev/null 2>&1; echo "done elim4_local"
t elim4o; EXE=$NEW SW=480 SH=270 NP=4 P2="-netAutoCondKillAt 150" P4="-netAutoCondKillAt 230" HOSTX="$V" COMMON="-netAutoCondHpAt $HP" bash Tools/net/natn.sh $G/elim4_online online versus 12 >/dev/null 2>&1; echo "done elim4_online"
t fast2;  EXE=$NEW SW=640 SH=360 NP=2 HOSTX="-netAutoNatReaperMin 0 -netVersusLimitSeconds 180" COMMON="-netAutoCondHpAt $HP -netAutoCondSpeedAt 5:3 -netLatency 300 -netJitter 60" bash Tools/net/natn.sh $G/timeup_fast2 local versus 8 >/dev/null 2>&1; echo "done timeup_fast2"
echo "ALL DONE"
