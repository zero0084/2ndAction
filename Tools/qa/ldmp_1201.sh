#!/bin/bash
# 2026-12-01 終焉ノ路の MILE ×2 / 敵の攻撃 ×1.1 のマルチ確認(LAN 4 人、19.7km へ全員ワープ、自然な操作)
ROOT=$(cd "$(dirname "$0")/../.." && pwd); D=$ROOT/Docs/LdGap_2026-11-30/mp_mile; mkdir -p "$D"
PY=C:/Users/0084k/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe
CARDS="-netAutoCondCards 5:attack_up:9,heart_up:9,shield:9,iron_heart:9,jump_count_up:3"
for m in coop versus; do
  echo "######## $m $(date +%H:%M:%S)"
  STAGE=last_corridor COMMON="-netAutoNatRuns 1 $CARDS -netAutoCondWarpAt 20:19700" bash "$ROOT/Tools/net/nat4.sh" "$D/$m" local $m 7 > "$D/$m.out" 2>&1
  tail -6 "$D/$m.out" | cut -c1-200
  "$PY" -I -X utf8 "$ROOT/Tools/qa/ldmp_1201.py" "$D/$m" $m
done
