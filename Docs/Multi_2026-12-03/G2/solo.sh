#!/bin/bash
# 依頼G(2通目): ソロの距離が変わらないこと(開発版 + -fileSave。初回プレイ〜1,000m ボス〜帰還の確認 ReleaseRunProbe の 1→強制終了→2)
cd /c/GameProject/2ndAction; W() { cygpath -w "$1"; }
OUT=$1; mkdir -p $OUT; EXE=$PWD/Unity/2ndAction/Builds/WindowsDevSandbox/OneMoreMile.exe
for ph in 1 2; do
  "$EXE" -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -fileSave "$(W $OUT/save.json)" -runProbe "$(W $OUT)" -runProbePhase $ph -logFile "$(W $OUT/p$ph.log)" >/dev/null 2>&1 & p=$!
  sleep 6; w=$(cat /proc/$p/winpid 2>/dev/null); t=0
  while kill -0 $p 2>/dev/null && [ $t -lt 900 ]; do
    if [ -f $OUT/kill_me.txt ] || grep -aq "^DONE\|^KILL" $OUT/run_probe_$ph.txt 2>/dev/null; then sleep 2; break; fi
    sleep 3; t=$((t+3))
  done
  kill $p 2>/dev/null; [ -n "$w" ] && taskkill //F //PID $w >/dev/null 2>&1; rm -f $OUT/kill_me.txt; sleep 3
  echo "phase $ph (${t}s): $(grep -ac '^PASS' $OUT/run_probe_$ph.txt) PASS / $(grep -ac '^FAIL' $OUT/run_probe_$ph.txt) FAIL"; grep -a '^FAIL' $OUT/run_probe_$ph.txt | cut -c1-200
done
