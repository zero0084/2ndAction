#!/bin/bash
# 依頼G(2通目) 修正前(F463)/修正後 の同じ条件の 2人 VERSUS 300秒
cd /c/GameProject/2ndAction
for v in before after; do
  if [ $v = before ]; then E=$PWD/Unity/2ndAction/Builds/WindowsDevSandbox_F463/OneMoreMile.exe; else E=$PWD/Unity/2ndAction/Builds/WindowsDevSandbox/OneMoreMile.exe; fi
  EXE=$E SW=640 SH=360 NP=2 HOSTX='-netAutoNatReaperMin 0 -netVersusLimitSeconds 300' COMMON='-netAutoCondHpAt 20:50,40:50,60:50,80:50,100:50,120:50,140:50,160:50,180:50,200:50,220:50,240:50,260:50,280:50,300:50,320:50,340:50,360:50,380:50,400:50,420:50,440:50,460:50,480:50,500:50,520:50,540:50,560:50,580:50,600:50,620:50,640:50,660:50,680:50,700:50,720:50,740:50,760:50,780:50,800:50,820:50,840:50,860:50,880:50,900:50' bash Tools/net/natn.sh Docs/Multi_2026-12-03/G2/pair_$v local versus 12 > /dev/null 2>&1
  echo "done $v"
done
