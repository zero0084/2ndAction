#!/bin/bash
# 世界共有カードのマルチ試験: bash wc.sh <名前> <人数> "<全員の引数>"   (人ごとの追加は X1 / X2 / ... の環境変数)
#   例: bash wc.sh s2 2 "-netAutoWC 3@1=tough_enemies:9;3@2=tough_enemies:9 -wcKill 1.5,12 -wcEnd 20"
# 開発版(別製品名)+ -fileSave(人ごとに別フォルダ)。協力/荒野/黒剣士/補助なし。MODE=versus で対戦、NET="-netSimLatency ..." 等は X? で
cd /c/GameProject/2ndAction; W() { cygpath -w "$1"; }
T=$PWD/Docs/WorldCards_2026-12-05/run; EXE=${EXE:-$PWD/Unity/2ndAction/Builds/WindowsDevSandbox/OneMoreMile.exe}
d=$T/wc_$1; rm -rf "$d"; mkdir -p "$d"; N=${2:-2}
B="-screen-fullscreen 0 -screen-width ${SW:-400} -screen-height ${SH:-225} -titleScreen 0 -netAutoMode ${MODE:-coop} -netAutoStage wasteland_road -netAutoPlayers $N -netMaxPlayers $N -netAutoRunSeconds 20000 -netAutoNoBot -netAutoAssistOff -netAutoWaitPlayers 150 $NETX"
pids=()
for i in $(seq 1 $N); do
  mkdir -p "$d/s$i"; xv="X$i"; extra="${!xv}"
  if [ $i -eq 1 ]; then role="-netAutoHost"; name=p1_host; else role="${JOINARG:--netAutoJoin 127.0.0.1}"; name=p${i}_join; fi
  # 引数の中の ; は eval しないのでそのまま渡す
  "$EXE" $B -fileSave "$(W $d/s$i/s.json)" $role $3 $extra -logFile "$(W $d/$name.log)" >/dev/null 2>&1 & pids+=($!)
  sleep ${GAP:-3}
done
echo "${pids[@]}" > "$d/pids.txt"
# 作業セット(MB)と CPU 時間(秒)を 10 秒ごと(自分が起動した PID だけ)
wp=(); for p in "${pids[@]}"; do w=$(cat /proc/$p/winpid 2>/dev/null); wp+=(${w:-0}); done
echo "sec,${wp[*]}" | tr ' ' ',' > "$d/mem.csv"; echo "sec,${wp[*]}" | tr ' ' ',' > "$d/cpu.csv"
t=0; LIM=${LIM:-600}
alive() { for p in "${pids[@]}"; do kill -0 $p 2>/dev/null && return 0; done; return 1; }
while [ $t -lt $LIM ] && alive; do
  if [ $((t % 10)) -eq 0 ]; then
    rm=$t; rc=$t
    for w in "${wp[@]}"; do
      line=$(tasklist //V //FI "PID eq $w" //FO CSV //NH 2>/dev/null | head -1)
      kb=$(echo "$line" | awk -F'","' '{gsub(/[^0-9]/,"",$5); print $5}'); ct=$(echo "$line" | awk -F'","' '{print $8}')
      sec=$(echo "$ct" | awk -F: '{print ($1*3600)+($2*60)+$3}' 2>/dev/null)
      rm="$rm,$(( ${kb:-0} / 1024 ))"; rc="$rc,${sec:-0}"
    done
    echo "$rm" >> "$d/mem.csv"; echo "$rc" >> "$d/cpu.csv"
  fi
  sleep 5; t=$((t+5))
done
for p in "${pids[@]}"; do kill $p 2>/dev/null; done
echo "== wc_$1 (${t}s) exc=$(cat $d/p*.log | grep -a 'Exception: ' | grep -vc LastException) state=$(grep -ac WCSTATE $d/p1_host.log) seg=$(grep -ac '\[World\] seg' $d/p1_host.log) fin=$(grep -alc 'WC finished' $d/p*.log | wc -l)/$N"
