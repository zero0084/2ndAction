#!/bin/bash
# 依頼L マルチの実測: bash mp.sh <名前> <追われる人 1|2> <coop|versus> [local|online]  環境: CONDS KMH SECS CHAR X(追加の引数。例 "-netLatency 300 -netJitter 60")
cd /c/GameProject/2ndAction; W() { cygpath -w "$1"; }
T=$PWD/Docs/ReaperChase_2026-12-05/run; EXE=${EXE:-$PWD/Unity/2ndAction/Builds/WindowsDevSandbox/OneMoreMile.exe}
d=$T/mp_$1; rm -rf "$d"; mkdir -p "$d"
R="-netAutoReaperL $2 -netAutoReaperLConds ${CONDS:-ACDTF} -netAutoReaperLKmh ${KMH:-100,300,900} -netAutoReaperLSecs ${SECS:-20}"
B="-screen-fullscreen 0 -screen-width 480 -screen-height 270 -titleScreen 0 -netAutoMode $3 -netAutoStage wasteland_road -netAutoPlayers 2 -netAutoRunSeconds 20000 -netAutoNoBot -netAutoAssistOff -netAutoNatReaperMin 0 -netVersusLimitSeconds 1800 ${CHAR:+-netAutoChar $CHAR} $X"
if [ "${4:-local}" = online ]; then ROOM=QARPL$RANDOM; HN="-netAutoOnline -netAutoRoom $ROOM -ugsProfile qanatn_1"; JN="-netAutoJoin online -netAutoOnline -netAutoRoom $ROOM -ugsProfile qanatn_2"; else HN=""; JN="-netAutoJoin 127.0.0.1"; fi
mkdir -p "$d/hsave" "$d/jsave"  # 2026-12-05: HOST/JOIN の控え(SaveBackups)を分ける(同じフォルダだと JOIN が HOST の控えから復元した)
"$EXE" $B -fileSave "$(W $d/hsave/h.json)" -netAutoHost $HN $R -logFile "$(W $d/p1_host.log)" >/dev/null 2>&1 & hp=$!
if [ "${4:-local}" = online ]; then for w in $(seq 1 60); do grep -aq "Session created" "$d/p1_host.log" 2>/dev/null && break; sleep 3; done; else sleep 4; fi
"$EXE" $B -fileSave "$(W $d/jsave/j.json)" $JN $R -logFile "$(W $d/p2_join.log)" >/dev/null 2>&1 & jp=$!
t=0; LIM=${LIM:-1200}
while [ $t -lt $LIM ] && { kill -0 $hp 2>/dev/null || kill -0 $jp 2>/dev/null; }; do sleep 10; t=$((t+10)); done
kill $hp $jp 2>/dev/null
echo "== mp_$1 (${t}s) exc=$(cat $d/p*.log | grep -a 'Exception: ' | grep -vc LastException) rows=$(grep -ac 'RPLROW' $d/p1_host.log) me=$(grep -ac 'RPLME' $d/p*.log) spawn=$(grep -a 'RPL spawn' $d/p1_host.log | head -1)"
