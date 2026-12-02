#!/bin/bash
# 2026-12-02 マルチ総合試験: 部屋(満員/途中参加/ロビーでの抜け直し/同じ部屋で2回目/切断後に入り直そうとする)。同じ PC の複数プロセス。
#  使い方: bash Tools/net/rooms1202.sh <出力フォルダ> [local|online] ["R1 R2 R3 R5"]
ROOT=$(cd "$(dirname "$0")/../.." && pwd); D=$(realpath -m "${1:?out}"); NET=${2:-local}; STEPS=${3:-"R1 R2 R3 R5"}; mkdir -p "$D"
EXE=${EXE:-$ROOT/Unity/2ndAction/Builds/WindowsDevSandbox/OneMoreMile.exe}
W() { cygpath -w "$1"; }
ROOMNAME=QAROOM$RANDOM
hnet() { [ $NET = online ] && echo "-netAutoOnline -netAutoRoom $ROOMNAME$1 -ugsProfile qaroom_h"; }
jnet() { [ $NET = online ] && echo "-netAutoJoin online -netAutoOnline -netAutoRoom $ROOMNAME$1 -ugsProfile qaroom_$2" || echo "-netAutoJoin 127.0.0.1"; }
start() { # start <log> <args...>  → 背景で起動して bash の PID を返す
  local log=$1; shift
  "$EXE" -screen-fullscreen 0 -screen-width 480 -screen-height 270 -titleScreen 0 -memSave "$@" -logFile "$(W $log)" > /dev/null 2>&1 &
  echo $!
}
waitlog() { local f=$1 pat=$2 lim=${3:-120}; for i in $(seq 1 $lim); do grep -aq "$pat" "$f" 2>/dev/null && return 0; sleep 1; done; return 1; }
stopall() { for p in "$@"; do kill $p 2>/dev/null; w=$(cat /proc/$p/winpid 2>/dev/null); [ -n "$w" ] && taskkill //F //PID $w > /dev/null 2>&1; done; }
report() { local f=$1; echo "  $(basename $f): $(grep -a -h 'SUMMARY reason' $f | tail -1 | sed 's/.*\[NETTEST\] utc=[^ ]* //' | cut -c1-120) | players $(grep -a -o 'players=[0-9]*/[0-9]*' $f | tail -1) | exc $(grep -a 'Exception: ' $f | grep -vc LastException)"; grep -a -h -i "ROOM FULL\|満員\|IN PROGRESS\|途中参加\|refus\|reject\|Disconnect\|切断" $f | grep -v "NATEV\|load t=" | sed 's/^.*\(\[NET[^]]*\]\)/\1/' | sort | uniq -c | sort -rn | head -6 | cut -c1-200; }
BASE="-netAutoMode coop -netAutoStage wasteland_road -netAutoBossHp 400000"
for st in $STEPS; do
  S=$D/$st; mkdir -p $S
  case $st in
    R1) # 2人の部屋: 2人目まで入った後に3人目(ロビー中)→ 満員で断られる。走り始めた後にもう1人 → 途中参加で断られる
      echo "== R1 full / in progress ($NET)" | tee -a $D/summary.txt
      h=$(start $S/host.log -netAutoHost $(hnet 1) -netAutoPlayers 2 -netAutoStartDelay 40 -netAutoRunSeconds 90 $BASE)
      [ $NET = online ] && waitlog $S/host.log "Session created" 90
      sleep 5; j=$(start $S/join.log $(jnet 1 2) -netAutoRunSeconds 90 $BASE)
      sleep 15; x=$(start $S/third_lobby.log $(jnet 1 3) -netAutoRunSeconds 30 $BASE)
      waitlog $S/host.log "RunStart\|Run started\|countdown" 120; sleep 25
      y=$(start $S/fourth_inrun.log $(jnet 1 4) -netAutoRunSeconds 30 $BASE)
      sleep 120; stopall $h $j $x $y
      for f in $S/*.log; do report $f; done | tee -a $D/summary.txt ;;
    R2) # ロビーで JOIN が抜けて入り直す → 2人で出発
      echo "== R2 lobby leave & rejoin ($NET)" | tee -a $D/summary.txt
      h=$(start $S/host.log -netAutoHost $(hnet 2) -netAutoPlayers 2 -netAutoStartDelay 60 -netAutoRunSeconds 60 -netAutoWaitPlayers 150 $BASE)
      [ $NET = online ] && waitlog $S/host.log "Session created" 90
      sleep 5; j=$(start $S/join.log $(jnet 2 2) -netAutoLobbyLeaveAt 8 -netAutoRejoinAfter 6 -netAutoRunSeconds 60 $BASE)
      sleep 170; stopall $h $j
      for f in $S/*.log; do report $f; done | tee -a $D/summary.txt ;;
    R3) # 同じ部屋で2回走る(1回目は 600m 付近で2人とも脱出 → ホーム → HOST がもう1回出発)。カードは毎回足す
      echo "== R3 two runs in one room ($NET)" | tee -a $D/summary.txt
      NP=2 P1="-netAutoNatRuns 2 -netAutoNatEscapeAt 900,900" P2="-netAutoNatEscapeAt 900,900" CARDS1="guard_ring:9,cruise_shot:9" CARDS2="steel_cage:9,arcane_lantern:9" bash "$ROOT/Tools/net/natn.sh" $S $NET coop 12 > $S/natn.out 2>&1
      cat $S/summary.txt | cut -c1-300 | tee -a $D/summary.txt
      grep -a -h "\[C2NET\] cards applied" $S/p*.log | cut -c1-120 | tee -a $D/summary.txt ;;
    R5) # 走っている途中で JOIN の通信が切れる(プロセスを強制終了)→ 同じ保存の JOIN が入り直そうとする → 途中参加は断られる。HOST はそのまま走り続ける
      echo "== R5 crash then try to rejoin mid-run ($NET)" | tee -a $D/summary.txt
      h=$(start $S/host.log -netAutoHost $(hnet 5) -netAutoPlayers 2 -netAutoStartDelay 40 -netAutoRunSeconds 150 $BASE)
      [ $NET = online ] && waitlog $S/host.log "Session created" 90
      sleep 5; j=$(start $S/join.log $(jnet 5 2) -netAutoRunSeconds 150 $BASE)
      sleep 90; stopall $j; echo "  killed JOIN at +90s" | tee -a $D/summary.txt
      sleep 10; j2=$(start $S/join_again.log $(jnet 5 2) -netAutoRunSeconds 40 $BASE)
      sleep 90; stopall $h $j2
      for f in $S/*.log; do report $f; done | tee -a $D/summary.txt ;;
  esac
done
echo "== rooms done" >> $D/summary.txt
