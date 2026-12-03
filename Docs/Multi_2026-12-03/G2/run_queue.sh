#!/bin/bash
# 依頼G(2通目) 修正後の回帰試験(1本ずつ。8人も1本と数える)
cd /c/GameProject/2ndAction
G=Docs/Multi_2026-12-03/G2; HP='20:50,40:50,60:50,80:50,100:50,120:50,140:50,160:50,180:50,200:50,220:50,240:50,260:50,280:50,300:50,320:50,340:50,360:50,380:50,400:50,420:50,440:50,460:50,480:50,500:50,520:50,540:50,560:50,580:50,600:50,620:50,640:50,660:50,680:50,700:50,720:50,740:50,760:50,780:50,800:50,820:50,840:50,860:50,880:50,900:50'
NEW=$PWD/Unity/2ndAction/Builds/WindowsDevSandbox/OneMoreMile.exe; OLD=$PWD/Unity/2ndAction/Builds/WindowsDevSandbox_F463/OneMoreMile.exe
V="-netAutoNatReaperMin 0 -netVersusLimitSeconds 300"
t() { echo "start $1 $(date +%H:%M:%S)"; }
t swap;    EXE=$NEW SW=640 SH=360 NP=2 CHAR1=dual_blade CHAR2=swordsman HOSTX="$V" COMMON="-netAutoCondHpAt $HP" bash Tools/net/natn.sh $G/swap2_local local versus 12 >/dev/null 2>&1; echo "done swap"
t vs4l;    EXE=$NEW SW=480 SH=270 NP=4 HOSTX="$V" COMMON="-netAutoCondHpAt $HP" bash Tools/net/natn.sh $G/vs4_local local versus 12 >/dev/null 2>&1; echo "done vs4_local"
t vs8l;    EXE=$NEW SW=320 SH=180 NP=8 HOSTX="$V" COMMON="-netAutoCondHpAt $HP" bash Tools/net/natn.sh $G/vs8_local local versus 12 >/dev/null 2>&1; echo "done vs8_local"
t vs2o;    EXE=$NEW SW=640 SH=360 NP=2 HOSTX="$V" COMMON="-netAutoCondHpAt $HP" bash Tools/net/natn.sh $G/vs2_online online versus 12 >/dev/null 2>&1; echo "done vs2_online"
t vs4o;    EXE=$NEW SW=480 SH=270 NP=4 HOSTX="$V" COMMON="-netAutoCondHpAt $HP" bash Tools/net/natn.sh $G/vs4_online online versus 12 >/dev/null 2>&1; echo "done vs4_online"
t vs8o;    EXE=$NEW SW=320 SH=180 NP=8 HOSTX="$V" COMMON="-netAutoCondHpAt $HP" bash Tools/net/natn.sh $G/vs8_online online versus 12 >/dev/null 2>&1; echo "done vs8_online"
t fast;    EXE=$NEW SW=640 SH=360 NP=2 HOSTX="-netAutoNatReaperMin 0 -netVersusLimitSeconds 180" COMMON="-netAutoCondHpAt $HP -netAutoSpeed 3 -netLatency 300 -netJitter 60" bash Tools/net/natn.sh $G/timeup_fast local versus 8 >/dev/null 2>&1; echo "done timeup_fast"
t coop;    EXE=$NEW SW=640 SH=360 NP=2 bash Tools/net/natn.sh $G/coop2 local coop 5 >/dev/null 2>&1; echo "done coop2"
t proto;   bash $G/proto.sh "$OLD" "$NEW" $G/proto_oldhost_newjoin >/dev/null 2>&1; bash $G/proto.sh "$NEW" "$OLD" $G/proto_newhost_oldjoin >/dev/null 2>&1; echo "done proto"
t real12;  EXE=$NEW SW=1280 SH=720 NP=2 HOSTX="-netAutoNatReaperMin 0" COMMON="-netAutoCondHpAt $HP -netAutoHudShots 600.6,719.9,720.4 -netAutoResultShot 3 -netAutoShotDir $(cygpath -w $PWD/$G/real12/shots)" bash Tools/net/natn.sh $G/real12 local versus 16 >/dev/null 2>&1; echo "done real12"
echo "ALL DONE"
