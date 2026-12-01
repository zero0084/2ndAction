#!/bin/bash
# 2026-12-01 成長の比較の続き: 走行中の試行(GAMEPID)の終わりを待つ → 開発版を作り直す(-blTimeoutKill)→ 上限で止まった条件と残りを流す
ROOT=$(cd "$(dirname "$0")/../.." && pwd); D=$ROOT/Docs/LdGap_2026-11-30
while kill -0 ${GAMEPID:-0} 2>/dev/null; do sleep 20; done
echo "previous run ended $(date +%H:%M:%S)"
CFGS=()
for c in "G9 new" "G9 old" "G0 new" "G0 old"; do
  set -- $c; d=$D/grow_swordsman_${1}_$2
  oc=$(grep -o '"outcome":"[a-z_]*"' "$d/result.json" 2>/dev/null | head -1)
  if [ "$oc" = '"outcome":"stop_at"' ]; then echo "keep $c ($oc)"; else echo "rerun $c (${oc:-none})"; [ -d "$d" ] && mv "$d" "$D/try2_timeout_$(basename $d)"; CFGS+=("$c"); fi
done
sed -i 's/-blAssistAlways 1 -blStopAt 90500/-blAssistAlways 1 -blTimeoutKill 1 -blStopAt 90500/' "$ROOT/Tools/qa/ldgap_1130.sh"
bash "$ROOT/Tools/qa/ldgap_1130.sh" build || exit 1
for c in "${CFGS[@]}"; do GROW_ONE="$c" bash "$ROOT/Tools/qa/ldgap_1130.sh" grow; done
echo "== summary"; C:/Users/0084k/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe -I -X utf8 "$ROOT/Tools/qa/ldgap_grow.py" "$D"
