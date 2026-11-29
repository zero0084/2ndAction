#!/bin/bash
# 2026-11-29: 最終の形の試験(batch f)→ 製品版のコンパイル確認 → APK
ROOT=$(cd "$(dirname "$0")/../.." && pwd); D=$ROOT/Docs/Sisters_2026-11-29; cd "$ROOT"
bash Tools/qa/sis_batch_1129f.sh > "$D/batch6.out" 2>&1
grep -q "######## all done" "$D/batch6.out" && bash Tools/qa/sis_apk_1129.sh > "$D/apk.out" 2>&1
echo "chain done $(date +%H:%M:%S)"
