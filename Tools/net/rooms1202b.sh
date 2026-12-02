#!/bin/bash
# 2026-12-02 マルチ総合試験: 部屋の試験(通常条件の試験 natn.sh を土台に、追加の参加者を外から起動する)。同じ PC の複数プロセス。
#  使い方: bash Tools/net/rooms1202b.sh <出力フォルダ> [local|online] ["F L K"]
#   F: 2人の部屋(-netMaxPlayers 2)に、ロビー中の3人目と、走り始めた後の4人目が入ろうとする → 満員/途中参加で断られ、2人は普通に走る
#   L: JOIN がロビーで抜けて入り直す → 2人で出発する
#   K: 走っている途中で JOIN のプロセスを強制終了 → 同じ保存で起動し直して入ろうとする → 途中参加で断られる。HOST は走り続ける
ROOT=$(cd "$(dirname "$0")/../.." && pwd); D=$(realpath -m "${1:?out}"); NET=${2:-local}; STEPS=${3:-"F L K"}; mkdir -p "$D"
EXE=${EXE:-$ROOT/Unity/2ndAction/Builds/WindowsDevSandbox/OneMoreMile.exe}
W() { cygpath -w "$1"; }
extra() { # extra <出力> <番号> <秒> … 追加の参加者(通常条件の人)を起動し、秒後に止める
  local S=$1 n=$2 secs=$3; mkdir -p $S/saves/p$n
  local room=$(grep -a -o "name='[A-Z0-9]*'" $S/p1_host.log 2>/dev/null | head -1 | cut -d"'" -f2)
  local jn="-netAutoJoin 127.0.0.1"; [ $NET = online ] && jn="-netAutoJoin online -netAutoOnline -netAutoRoom $room -ugsProfile qaroomx_$n"
  "$EXE" -screen-fullscreen 0 -screen-width 480 -screen-height 270 -titleScreen 0 -fileSave "$(W $S/saves/p$n/save.json)" $jn -netAutoNatural $n -netAutoNatSeed 1 -netAutoMode coop -netAutoStage wasteland_road -netAutoWaitPlayers 60 -netAutoNatMaxMin 3 -netAutoRunSeconds 99999 -logFile "$(W $S/p${n}_extra.log)" > /dev/null 2>&1 &
  local p=$!; sleep $secs; kill $p 2>/dev/null; local w=$(cat /proc/$p/winpid 2>/dev/null); [ -n "$w" ] && taskkill //F //PID $w > /dev/null 2>&1
}
why() { grep -a -h -i "ROOM FULL\|満員\|IN PROGRESS\|途中\|rejected\|refused\|approval\|Connection lost\|DisconnectReason\|SUMMARY reason" $1 | grep -v "(at \|^ *at \|load t=" | sed 's/.*\[NETTEST\] utc=[^ ]* //' | cut -c1-200 | sort | uniq -c | head -6; }
for st in $STEPS; do
  S=$D/$st; rm -rf $S; mkdir -p $S
  case $st in
    F) echo "== F room full / in progress ($NET)" | tee -a $D/summary.txt
       HOSTX="-netMaxPlayers 2 -netAutoStartDelay 90" CARDS1="guard_ring:9,cruise_shot:9" CARDS2="steel_cage:9,arcane_lantern:9" P1="-netAutoNatEscapeAt 1500" P2="-netAutoNatEscapeAt 1500" NP=2 bash $ROOT/Tools/net/natn.sh $S $NET coop 6 > $S/natn.out 2>&1 &
       nb=$!; sleep 22; extra $S 3 60; sleep 30; extra $S 4 60; wait $nb
       cat $S/summary.txt | cut -c1-220 | tee -a $D/summary.txt
       for n in 3 4; do echo " p$n (extra):"; why $S/p${n}_extra.log; done | tee -a $D/summary.txt ;;
    L) echo "== L lobby leave & rejoin ($NET)" | tee -a $D/summary.txt
       CARDS1="guard_ring:9" CARDS2="steel_cage:9" P2="-netAutoLobbyLeaveAt 6 -netAutoRejoinAfter 5" P1="-netAutoNatEscapeAt 1200" NP=2 bash $ROOT/Tools/net/natn.sh $S $NET coop 5 > $S/natn.out 2>&1
       cat $S/summary.txt | cut -c1-220 | tee -a $D/summary.txt
       grep -a -h "AURA\|Client connected\|players=2/2\|Run start" $S/p*.log | grep -v "(at " | sed 's/.*\[NETTEST\] utc=[^ ]* //' | cut -c1-160 | head -8 | tee -a $D/summary.txt ;;
    K) echo "== K crash then rejoin attempt mid-run ($NET)" | tee -a $D/summary.txt
       CARDS1="guard_ring:9,cruise_shot:9" CARDS2="steel_cage:9,arcane_lantern:9" KILLP2=150 NP=2 bash $ROOT/Tools/net/natn.sh $S $NET coop 5 > $S/natn.out 2>&1 &
       nb=$!; sleep 175
       # 同じ保存(p2)で入り直そうとする
       room=$(grep -a -o "name='[A-Z0-9]*'" $S/p1_host.log 2>/dev/null | head -1 | cut -d"'" -f2)
       jn="-netAutoJoin 127.0.0.1"; [ $NET = online ] && jn="-netAutoJoin online -netAutoOnline -netAutoRoom $room -ugsProfile qanatn_2"
       "$EXE" -screen-fullscreen 0 -screen-width 480 -screen-height 270 -titleScreen 0 -fileSave "$(W $S/saves/p2/save.json)" $jn -netAutoNatural 2 -netAutoMode coop -netAutoStage wasteland_road -netAutoWaitPlayers 60 -netAutoNatMaxMin 2 -netAutoRunSeconds 99999 -logFile "$(W $S/p2_again.log)" > /dev/null 2>&1 &
       pa=$!; sleep 70; kill $pa 2>/dev/null; w=$(cat /proc/$pa/winpid 2>/dev/null); [ -n "$w" ] && taskkill //F //PID $w > /dev/null 2>&1
       wait $nb
       cat $S/summary.txt $S/kills.txt | cut -c1-220 | tee -a $D/summary.txt
       echo " p2 again:" | tee -a $D/summary.txt; why $S/p2_again.log | tee -a $D/summary.txt
       grep -a -h "Client disconnected\|share" $S/p1_host.log | grep -v "(at " | cut -c1-160 | head -4 | tee -a $D/summary.txt ;;
  esac
done
echo "== rooms b done" >> $D/summary.txt
