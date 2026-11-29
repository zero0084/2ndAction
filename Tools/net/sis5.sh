#!/bin/bash
# 2026-11-29 依頼⑦の続き: 4人マルチの三姉妹戦を「実際に組めるデッキ × 育成段階」で(全カード Lv9 ではなく)。
#  キャラは人ごとに CH1..CH4(近接と遠距離を混ぜる)。デッキは Docs/BuildLab/builds_v1.json の <キャラ>_<TYPE>(既定 B = バランス)。
#  GROWTH=0 → 通常の育成(所持 Lv1・MASTERY なし)/ GROWTH=9 → 十分に育った(所持 Lv9・MASTERY ★5)。
#  どちらもランの中のデッキのカードは Lv9 まで取った状態(部分試験の「完成ビルド」と同じ。100km の時点)。試験用の攻撃力/HP の上乗せは使わない。
#  画面: HOST=横 / P2=縦・横から見る / P3=縦・上下2段 / P4=縦・斜め上。EXTRA="-sisShare 0" で狙いの順番の前の作り
#  使い方: CH1=.. CH2=.. CH3=.. CH4=.. GROWTH=9 bash Tools/net/sis5.sh <名前> [local|online] [coop|versus] [上限(分)]
ROOT=$(cd "$(dirname "$0")/../.." && pwd)
R=$ROOT/Docs/Sisters_2026-11-29/multi; mkdir -p "$R"
name=${1:?name}; NET=${2:-local}; GM=${3:-coop}; CAP=${4:-12}
TYPE=${TYPE:-B}; GROWTH=${GROWTH:-9}; MAST=$([ "$GROWTH" = 9 ] && echo 5 || echo 0)
BF=$(cygpath -w "$ROOT/Docs/BuildLab/builds_v1.json")
B() { echo "-netAutoNatChar $1 -netAutoNatBuild ${1}_$TYPE -netAutoNatBuildFile $BF -netAutoNatGrowth $GROWTH -netAutoNatMastery $MAST"; }
STAGE=last_corridor COMMON="-netAutoNatRuns 1 -netAutoCondWarpAt 20:99700 -netAutoCondDeckLv 15:9 $EXTRA" \
  P1="$(B ${CH1:-dual_blade}) -netAutoCondLdChoice ${LDC:-no}" P2="$(B ${CH2:-gunslinger}) -pview side -netAutoCondLdChoice none" \
  P3="$(B ${CH3:-swordsman}) -pview fold -netAutoCondLdChoice none" P4="$(B ${CH4:-archer}) -pview oblique -netAutoCondLdChoice none" \
  W1=640 H1=360 W2=360 H2=640 W3=360 H3=640 W4=360 H4=640 \
  bash "$ROOT/Tools/net/nat4.sh" "$R/$name" "$NET" "$GM" "$CAP" > "$R/$name.out" 2>&1
echo "== $name: CH=${CH1:-dual_blade},${CH2:-gunslinger},${CH3:-swordsman},${CH4:-archer} TYPE=$TYPE GROWTH=$GROWTH EXTRA=$EXTRA" | tee "$R/$name.cond"
tail -12 "$R/$name.out" | cut -c1-240
grep -a -h "NATBUILD\|COND deck" "$R/$name"/p*_*.log | sed 's/.*\[NETTEST\] utc=[^ ]* //' | cut -c1-260
"${PYX:-C:/Users/0084k/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe}" -I -X utf8 "$ROOT/Tools/net/sis5.py" "$R/$name"
