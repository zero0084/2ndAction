#!/bin/bash
# 2026-12-02 マルチ総合試験: N 人(2/4/8)の通常条件の通し試験。Tools/net/nat4.sh を人数とカードで一般化した物(ゲームの操作は同じ -netAutoNatural)。
#  使い方: NP=2 bash Tools/net/natn.sh <出力フォルダ> local|online coop|versus <上限(分)>
#   ・同じ PC の N プロセス(HOST 1 + JOIN N-1)。全員が本物の接続(擬似の参加者は使わない)
#   ・保存: <出力>/saves/p<n>/save.json(-fileSave、人ごとのフォルダ)。初回は -netAutoNatSeed で準備
#   ・人ごとの引数: P<n>(例 P2="-netAutoNatLeave time:300")、カード: CARDS<n>="id:lv,id:lv"(-c2Cards。ランの始めに足す)、全員: COMMON、HOST だけ: HOSTX
#   ・人ごとの性格: -netAutoNatural <n>(5 人目以降は既定の性格。キャラは CHAR<n> で替えられる)
#   ・ONLINE は UGS development の Relay(-ugsProfile qanatn_<n>)
#   ・KILLP<n>=秒 で その人のプロセスを強制終了(通信の切断)。終了は自分が起動した PID だけ
#   ・メモリ: 30秒ごとに各プロセスの作業セット(MB)を mem.csv へ
OUT=${1:?out}; NET=${2:-local}; GM=${3:-coop}; MAXMIN=${4:-20}; NP=${NP:-2}
ROOT=$(cd "$(dirname "$0")/../.." && pwd)
EXE=${EXE:-$ROOT/Unity/2ndAction/Builds/WindowsDevSandbox/OneMoreMile.exe}
mkdir -p "$OUT"; OUT=$(cd "$OUT" && pwd); SAVES=${SAVES:-$OUT/saves}; mkdir -p "$SAVES"; SAVES=$(cd "$SAVES" && pwd)
for n in $(seq 1 $NP); do mkdir -p "$SAVES/p$n"; done
W() { cygpath -w "$1"; }
BASE="-titleScreen 0 -netAutoNatDoneDir $(W $OUT) -netAutoMode $GM -netAutoStage ${STAGE:-wasteland_road} -netAutoWaitPlayers 180 -netAutoNatMaxMin $MAXMIN -netAutoNatSeed 1 -netAutoRunSeconds 99999 -c2NoProbe 1 -c2Log ${C2LOG:-15} $COMMON"
if [ "$NET" = online ]; then ROOM=QANATN$RANDOM; HNET="-netAutoOnline -netAutoRoom $ROOM -ugsProfile qanatn_1"; GAP=8
else HNET=""; GAP=4; fi
SW=${SW:-480}; SH=${SH:-270}
pids=()
args_for() { local n=$1; eval "local px=\$P$n cx=\$CARDS$n ch=\$CHAR$n"; local s="$px"; [ -n "$cx" ] && s="$s -c2Cards $cx"; [ -n "$ch" ] && s="$s -netAutoNatChar $ch"; echo "$s"; }
"$EXE" -screen-fullscreen 0 -screen-width $SW -screen-height $SH -fileSave "$(W $SAVES/p1/save.json)" -netAutoHost $HNET -netAutoPlayers $NP -netAutoStartDelay $((GAP * NP + 20)) -netAutoNatural 1 $BASE $HOSTX $(args_for 1) -logFile "$(W $OUT/p1_host.log)" > /dev/null 2>&1 &
pids+=($!)
if [ "$NET" = online ]; then for w in $(seq 1 60); do grep -aq "Session created" "$OUT/p1_host.log" 2>/dev/null && break; sleep 3; done; echo "host room: $(grep -a -o "ONLINE CREATE ok=[A-Za-z]* in [0-9.]*s" "$OUT/p1_host.log" | head -1)" | tee "$OUT/room.txt"; fi
for n in $(seq 2 $NP); do
  sleep $GAP
  if [ "$NET" = online ]; then JNET="-netAutoJoin online -netAutoOnline -netAutoRoom $ROOM -ugsProfile qanatn_$n"; else JNET="-netAutoJoin 127.0.0.1"; fi
  "$EXE" -screen-fullscreen 0 -screen-width $SW -screen-height $SH -fileSave "$(W $SAVES/p$n/save.json)" $JNET -netAutoNatural $n $BASE $(args_for $n) -logFile "$(W $OUT/p${n}_join.log)" > /dev/null 2>&1 &
  pids+=($!)
done
sleep 8 # 起動直後の /proc/<pid>/winpid は起動前の仮の番号のことがある(2026-12-02: 強制終了が別の番号へ行って効かなかった)
wp=(); for p in "${pids[@]}"; do w=$(cat /proc/$p/winpid 2>/dev/null); wp+=(${w:-0}); done
echo "pids(bash) ${pids[*]} / windows ${wp[*]}" > "$OUT/pids.txt"
echo "sec,${wp[*]}" | tr ' ' ',' > "$OUT/mem.csv"
LIMIT=$((MAXMIN * 60 + 600)); t=0; killed=()
while [ $t -lt $LIMIT ]; do
  alive=0; for p in "${pids[@]}"; do kill -0 $p 2>/dev/null && alive=1; done
  [ $alive -eq 0 ] && break
  for n in $(seq 1 $NP); do eval "K=\$KILLP$n"; if [ -n "$K" ] && [ $t -ge $K ] && [ -z "${killed[$n]}" ]; then killed[$n]=1; i=$((n-1)); w=$(cat /proc/${pids[$i]}/winpid 2>/dev/null); w=${w:-${wp[$i]}}; r=$(taskkill //F //PID $w 2>&1 | tr -d "" | head -1); echo "t=$t force-kill p$n (windows pid $w) $r" | tee -a "$OUT/kills.txt"; fi; done
  if [ $((t % 30)) -eq 0 ]; then
    row="$t"; for w in "${wp[@]}"; do kb=$(tasklist //FI "PID eq $w" //FO CSV //NH 2>/dev/null | awk -F'","' '{gsub(/[^0-9]/,"",$5); print $5}'); row="$row,$(( ${kb:-0} / 1024 ))"; done
    echo "$row" >> "$OUT/mem.csv"
  fi
  sleep 5; t=$((t+5))
done
for p in "${pids[@]}"; do kill $p 2>/dev/null; done
for w in "${wp[@]}"; do [ "$w" != 0 ] && tasklist //FI "PID eq $w" //NH 2>/dev/null | grep -q OneMoreMile && taskkill //F //PID $w > /dev/null 2>&1; done
{
echo "== natn NP=$NP ($NET $GM) after ${t}s"
for f in "$OUT"/p*_*.log; do
  s=$(grep -a -h "SUMMARY reason" "$f" | tail -1 | sed 's/.*\[NETTEST\] utc=[^ ]* //' | cut -c1-140)
  echo "$(basename $f .log): ${s:-NO SUMMARY} | Exception $(grep -a "Exception: " "$f" | grep -vc "LastException")"
  grep -a -h "NATRESULT" "$f" | sed 's/.*\[NETTEST\] utc=[^ ]* //' | cut -c1-330
done
} | tee "$OUT/summary.txt"
