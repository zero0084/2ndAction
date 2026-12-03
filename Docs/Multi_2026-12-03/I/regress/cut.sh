#!/bin/bash
# 依頼I Part5(依頼Hの台本の再実行)-D: 通信が止まって戻った後(-netAutoCondCutAt 秒:長さ = その端末の送受信を止める)。位置/距離/順位/結果が正しいか
cd /c/GameProject/2ndAction
H=Docs/Multi_2026-12-03/I/regress/cut
PY=/c/Users/0084k/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe
one() { # name net mode min
  local name=$1 net=$2 gm=$3 mn=$4
  echo "start $name $(date +%H:%M:%S)"
  NP=4 SW=480 SH=270 HOSTX="${HX:--netAutoNatReaperMin 0 -netVersusLimitSeconds 150}" COMMON="-netAutoCondHpKeep 3:60" P2="-netAutoCondCutAt ${C2:-45:8}" P3="-netAutoCondCutAt ${C3:-75:14}" P4="-netAutoCondCutAt ${C4:-100:4}" bash Tools/net/natn.sh $H/$name $net $gm $mn >/dev/null 2>&1
  [ $gm = versus ] && $PY -I -X utf8 Docs/Multi_2026-12-03/G2/vdist.py $H/$name > $H/$name/vdist.txt 2>&1
  echo "done $name: $(tail -1 $H/$name/vdist.txt 2>/dev/null) cuts=$(grep -ah 'COND cut start' $H/$name/p*_*.log | wc -l) sec=$(grep -ah '\[NET\]\[SEC\] rejected' $H/$name/p*_*.log | wc -l)"
  grep -h "NO SUMMARY\|Exception [1-9]" $H/$name/summary.txt
}
IFS=';' read -ra CS <<< "${CASES:-v4_local local versus 4;v4_online online versus 4;c4_local local coop 4}"  # 条件は ; 区切り
for c in "${CS[@]}"; do set -- $c; one "$@"; done
echo ALL DONE
