#!/bin/bash
# 依頼I Part5(依頼Hの台本の再実行)-A: 高速走行と通信。2人 VERSUS、走る速さを km/h で保つ(-netAutoCondHoldKmh)。HP は保つ(倒れて試験が終わらないように)
cd /c/GameProject/2ndAction
H=Docs/Multi_2026-12-03/I/regress/speed
NEW=$PWD/Unity/2ndAction/Builds/WindowsDevSandbox/OneMoreMile.exe
OLD=$PWD/Unity/2ndAction/Builds/WindowsDevSandbox_F463/OneMoreMile.exe
PY=/c/Users/0084k/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe
V="-netAutoNatReaperMin 0 -netVersusLimitSeconds ${LIM:-100}"
one() { # name exe net kmh extra
  local name=$1 exe=$2 net=$3 kmh=$4; shift 4
  echo "start $name $(date +%H:%M:%S)"
  EXE=$exe SW=640 SH=360 NP=2 HOSTX="$V" COMMON="-netAutoCondHpKeep 3:60 -netAutoCondHoldKmh 5:$kmh $*" bash Tools/net/natn.sh $H/$name $net versus 6 >/dev/null 2>&1
  $PY -I -X utf8 Docs/Multi_2026-12-03/G2/vdist.py $H/$name > $H/$name/vdist.txt 2>&1
  echo "done $name: $(tail -1 $H/$name/vdist.txt) sec=$(grep -ah '\[NET\]\[SEC\] rejected' $H/$name/p*_*.log | wc -l)"
}
for c in ${CASES:-"k100 local 100" "k200 local 200" "k300 local 300" "k500 local 500" "k900 local 900" "k300_lat local 300 -netLatency 300 -netJitter 60" "k900_lat local 900 -netLatency 300 -netJitter 60" "k500_loss local 500 -netLatency 150 -netLoss 5" "k900_online online 900"}; do
  set -- $c; n=$1; net=$2; k=$3; shift 3; one $n $NEW $net $k "$@"
done
echo ALL DONE
