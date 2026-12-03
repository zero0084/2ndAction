#!/bin/bash
# 依頼F: VERSUS の部屋(試合時間の上限・死神の3択・HOST/JOIN の同期)+ 旧設定の移行。使い方: lobby.sh <名前> <HOSTの保存値> <幅> <高さ>
set -u
EXE=/c/GameProject/2ndAction/Unity/2ndAction/Builds/WindowsDevSandbox/OneMoreMile.exe
OUT=/c/GameProject/2ndAction/Docs/Multi_2026-12-03/G/lobby/$1
mkdir -p "$OUT" "$OUT/join"
seed() { printf '{"rows":[{"k":"net.reaperMin","t":0,"v":"%s"}]}' "$2" > "$1"; }
seed "$OUT/host_save.json" "$2"
[ -n "${JOIN_SEED:-}" ] && seed "$OUT/join/save.json" $JOIN_SEED  # 依頼G: 既定は作らない(1項目だけの保存は別の起動の控えから「復元」され、画面が隠れる)
W=$3; H=$4; TAG="_${W}x${H}"
"$EXE" -screen-fullscreen 0 -screen-width $W -screen-height $H -fileSave "$(cygpath -w $OUT/host_save.json)" -titleScreen 0 -lanRoomShots "$(cygpath -w $OUT)" -lanRole host -lanMode ${LM:-versus} -lanTag $TAG -logFile "$(cygpath -w $OUT/host.log)" &
HP=$!
sleep 3
"$EXE" -screen-fullscreen 0 -screen-width $W -screen-height $H -fileSave "$(cygpath -w $OUT/join/save.json)" -titleScreen 0 -lanRoomShots "$(cygpath -w $OUT)" -lanRole join -lanMode ${LM:-versus} -lanTag $TAG -logFile "$(cygpath -w $OUT/join.log)" &
JP=$!
for i in $(seq 1 150); do kill -0 $HP 2>/dev/null || kill -0 $JP 2>/dev/null || break; sleep 1; done
kill $HP $JP 2>/dev/null
grep -h "REAPER TIME setting migrated\|ROOM mode\|ROOM HOST reaper\|ROOM JOIN sees\|ROOM SHOT\|ROOM SHOTS done" "$OUT/host.log" "$OUT/join.log" | sed 's/^.*\(\[NET\]\|ROOM\)/\1/' | awk '!seen[$0]++'
echo "--- saved: host=$(cat $OUT/host_save.json | tr -d '\n ' | grep -o '"net.reaperMin","t":0,"v":"[0-9]*"') join=$(cat $OUT/join/save.json | tr -d '\n ' | grep -o '"net.reaperMin","t":0,"v":"[0-9]*"')"
