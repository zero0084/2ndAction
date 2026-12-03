#!/bin/bash
# 依頼I Part5: 回帰(2/4/8人 × CO-OP/VERSUS × LOCAL/ONLINE(development Relay))+ HOST/JOIN の入れ替え。試験は 1 本ずつ(8人も 1 本)
cd /c/GameProject/2ndAction
R=Docs/Multi_2026-12-03/I/regress
PY=/c/Users/0084k/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe
one() { # name net mode np min [extra env]
  local name=$1 net=$2 gm=$3 np=$4 mn=$5
  echo "start $name $(date +%H:%M:%S)"
  local sw=480 sh=270; [ $np -ge 8 ] && { sw=320; sh=180; }
  NP=$np SW=$sw SH=$sh HOSTX="${HX:--netAutoNatReaperMin 0 -netVersusLimitSeconds 200}" COMMON="${CM:--netAutoCondHpKeep 3:60}" bash Tools/net/natn.sh $R/$name $net $gm $mn >/dev/null 2>&1
  [ $gm = versus ] && $PY -I -X utf8 Docs/Multi_2026-12-03/G2/vdist.py $R/$name > $R/$name/vdist.txt 2>&1
  echo "done $name $(date +%H:%M:%S): $(tail -1 $R/$name/vdist.txt 2>/dev/null)"
  grep -h "NO SUMMARY\|Exception [1-9]" $R/$name/summary.txt
}
IFS=';' read -ra CS <<< "${CASES:-c2_local local coop 2 5;v2_local local versus 2 5;c4_local local coop 4 5;v4_local local versus 4 5;c8_local local coop 8 5;v8_local local versus 8 5;c2_online online coop 2 5;v2_online online versus 2 5;c4_online online coop 4 5;v4_online online versus 4 5;c8_online online coop 8 5;v8_online online versus 8 5}"
for c in "${CS[@]}"; do set -- $c; one "$@"; done
echo ALL DONE
