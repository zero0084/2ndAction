#!/bin/bash
# 2026-11-29: batch4 の C(G9)が終わったら batch4 を止め(自分の試験だけ PID で)、batch5 → 製品版のコンパイル確認 → APK
ROOT=$(cd "$(dirname "$0")/../.." && pwd)
D=$ROOT/Docs/Sisters_2026-11-29
cd "$ROOT"
until grep -q "######## F_C G0" "$D/batch4.out"; do sleep 10; done
sleep 3
PAT="sis_batch_1129""d,sis""5.sh,nat""4.sh"
powershell -NoProfile -ExecutionPolicy Bypass -File "$(cygpath -w Tools/qa/stop_mine.ps1)" -patterns "$PAT"
sleep 3
rm -rf "$D"/multi/F_C_rearmelee_g0*
echo "switch $(date +%H:%M:%S)"
bash Tools/qa/sis_batch_1129e.sh > "$D/batch5.out" 2>&1
grep -q "######## all done" "$D/batch5.out" && bash Tools/qa/sis_apk_1129.sh > "$D/apk.out" 2>&1
echo "chain done $(date +%H:%M:%S)"
