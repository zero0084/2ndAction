#!/bin/bash
# 依頼J マルチ(HOST/JOIN)の実測: bash mp.sh <名前> <カード|all> [From] [Count]  例: bash mp.sh b1 all "" 50
# 1枠15秒 × カード × Lv(1/5/9)。HOST と JOIN は同じ黒剣士・協力・荒野・その場に立ったまま。開発版 + -fileSave
cd /c/GameProject/2ndAction; W() { cygpath -w "$1"; }
T=$PWD/Docs/Cards200_Verify_2026-12-05/run; EXE=${EXE:-$PWD/Unity/2ndAction/Builds/WindowsDevSandbox/OneMoreMile.exe}
d=$T/mp_$1; rm -rf "$d"; mkdir -p "$d"
J="-netAutoCardJ $2 -netAutoCardJLvs ${LVS:-1,5,9}"; [ -n "$3" ] && J="$J -netAutoCardJFrom $3"; [ -n "$4" ] && J="$J -netAutoCardJCount $4"
B="-screen-fullscreen 0 -screen-width 480 -screen-height 270 -titleScreen 0 -netAutoMode ${MODE:-coop} -netAutoStage wasteland_road -netAutoPlayers 2 -netAutoRunSeconds 20000 -netAutoNoBot -netAutoAssistOff $X"
mkdir -p "$d/hsave" "$d/jsave"  # 2026-12-05: HOST/JOIN の控え(SaveBackups)を分ける(同じフォルダだと JOIN が HOST の控えから復元した)
"$EXE" $B -fileSave "$(W $d/hsave/h.json)" -netAutoHost $J -logFile "$(W $d/p1_host.log)" >/dev/null 2>&1 & hp=$!
sleep 4
"$EXE" $B -fileSave "$(W $d/jsave/j.json)" -netAutoJoin 127.0.0.1 $J -logFile "$(W $d/p2_join.log)" >/dev/null 2>&1 & jp=$!
t=0; LIM=${LIM:-12000}
while [ $t -lt $LIM ] && { kill -0 $hp 2>/dev/null || kill -0 $jp 2>/dev/null; }; do sleep 10; t=$((t+10)); done
kill $hp $jp 2>/dev/null
echo "== mp_$1 (${t}s) exc=$(cat $d/p*.log | grep -a 'Exception: ' | grep -vc LastException) dmg=$(grep -ac 'CJDMG' $d/p1_host.log) hurt=$(grep -ac 'CJHURT ' $d/p1_host.log) fe=$(grep -ac 'CJFE' $d/p*.log)"
