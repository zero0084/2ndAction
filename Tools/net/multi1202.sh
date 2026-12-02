#!/bin/bash
# 2026-12-02 マルチ総合試験(公開前の安定性)。同じ PC の複数プロセス(全員が本物の接続)。順番に1つずつ。
#  使い方: bash Tools/net/multi1202.sh <出力フォルダ> "手順 手順 …"
#  手順: c2_<HOSTの組><JOINの組>[_online]  例 c2_12 c2_21_online / cdown_join / cdown_host / v2_23 / v2_esc / vleave / vkilljoin / vkillhost / cleave / ckilljoin / ckillhost
#        n<人数>_<coop|versus>_<orbit|homing|attack>[_online]  例 n4_coop_orbit n8_versus_homing
#        long_<分>  (CO-OP 2人・カード多め・長時間)
#  カードの組(新カード50枚を5つに分けた。全部 Lv9。S4 は ELEMENT WEAVE 用に FLAME BLADE Lv5 も)
ROOT=$(cd "$(dirname "$0")/../.." && pwd); D=$(realpath -m "${1:?out}"); mkdir -p "$D"; STEPS=${2:?steps}
PY=/c/Users/0084k/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe
S1="guard_ring:9,steel_cage:9,ward_orbit:9,crystal_moon:9,orbit_pact:9,mirror_shield:9,shot_ward:9,impact_charm:9,ground_anchor:9,sealed_armor:9"
S2="cruise_shot:9,follow_blade:9,crossfire:9,crescent_gun:9,pierce_tuning:9,siege_pact:9,break_seal:9,finish_mark:9,intercept_seal:9,vanguard_charm:9"
S3="arcane_lantern:9,guiding_light:9,familiar_pact:9,wind_reader:9,focus_mark:9,retarget_seal:9,convergence:9,split_pact:9,synergy_blade:9,arcane_armor:9"
S4="star_rain:9,return_blade:9,echo_crystal:9,bloodfrost:9,tailwind:9,cruise_cast:9,casting_pact:9,recast:9,element_weave:9,range_mark:9,flame_blade:5"
S5="sword_array:9,shadow_spike:9,seeker_wings:9,aegis_wings:9,landing_wings:9,leap_pact:9,dive_ward:9,deflect_pact:9,herd_splitter:9,combo_echo:9"
ORB="guard_ring:9,steel_cage:9,ward_orbit:9,crystal_moon:9,sword_array:9"
HOM="arcane_lantern:9,guiding_light:9,familiar_pact:9,seeker_wings:9,wind_reader:9,focus_mark:9,split_pact:9"
ATK="cruise_shot:9,crossfire:9,crescent_gun:9,echo_crystal:9,bloodfrost:9,star_rain:9,return_blade:9,shadow_spike:9"
set_of() { case $1 in 1) echo $S1;; 2) echo $S2;; 3) echo $S3;; 4) echo $S4;; 5) echo $S5;; esac; }
run() { # run <名前> <人数> <local|online> <coop|versus> <分>  (環境変数 CARDS<n>/P<n>/KILLP<n>/HOSTX/COMMON をそのまま natn.sh へ)
  local name=$1 np=$2 net=$3 gm=$4 min=$5
  echo "==== $name NP=$np $net $gm ${min}min $(date +%H:%M)" | tee -a "$D/summary.txt"
  NP=$np bash "$ROOT/Tools/net/natn.sh" "$D/$name" $net $gm $min > "$D/$name.out" 2>&1
  cat "$D/$name/summary.txt" 2>/dev/null | cut -c1-260 | tee -a "$D/summary.txt"
  "$PY" -I "$(cygpath -w $ROOT/Tools/net/c2mp.py)" "$(cygpath -w $D/$name)" 2>&1 | cut -c1-400 | tee -a "$D/summary.txt"
  "$PY" -I -X utf8 "$(cygpath -w $ROOT/Tools/net/nat4.py)" "$(cygpath -w $D/$name)" > "$D/$name/nat4.txt" 2>&1; tail -25 "$D/$name/nat4.txt" | cut -c1-260 >> "$D/summary.txt"
}
clr() { unset CARDS1 CARDS2 CARDS3 CARDS4 CARDS5 CARDS6 CARDS7 CARDS8 P1 P2 P3 P4 P5 P6 P7 P8 KILLP1 KILLP2 KILLP3 KILLP4 KILLP5 KILLP6 KILLP7 KILLP8 HOSTX COMMON; }
for st in $STEPS; do
  clr; net=local; [[ $st == *_online ]] && net=online; base=${st%_online}
  case $base in
    c2_[1-5][1-5]) export CARDS1=$(set_of ${base:3:1}) CARDS2=$(set_of ${base:4:1}) P1="-netAutoNatEscapeAt 7000" P2="-netAutoNatEscapeAt 7500"; run $st 2 $net coop 14 ;;
    cdown_join) export CARDS1=$S2 CARDS2=$S3 P2="-netAutoCondKillAt 150"; run $st 2 $net coop 8 ;;
    cdown_host) export CARDS1=$S3 CARDS2=$S2 P1="-netAutoCondKillAt 150"; run $st 2 $net coop 8 ;;
    cleave) export CARDS1=$S1 CARDS2=$S2 P2="-netAutoNatLeave time:200"; run $st 2 $net coop 7 ;;
    ckilljoin) export CARDS1=$S1 CARDS2=$S2 KILLP2=230; run $st 2 $net coop 7 ;;
    ckillhost) export CARDS1=$S1 CARDS2=$S2 KILLP1=230; run $st 2 $net coop 7 ;;
    v2_[1-5][1-5]) export CARDS1=$(set_of ${base:3:1}) CARDS2=$(set_of ${base:4:1}) HOSTX="-netAutoNatReaperMin 5"; run $st 2 $net versus 12 ;;
    v2_esc) export CARDS1=$S2 CARDS2=$S3 HOSTX="-netAutoNatReaperMin 10" P2="-netAutoNatEscapeAt 2500"; run $st 2 $net versus 12 ;;
    vleave) export CARDS1=$S2 CARDS2=$S3 HOSTX="-netAutoNatReaperMin 10" P2="-netAutoNatLeave time:200"; run $st 2 $net versus 8 ;;
    vkilljoin) export CARDS1=$S2 CARDS2=$S3 HOSTX="-netAutoNatReaperMin 10" KILLP2=230; run $st 2 $net versus 8 ;;
    vkillhost) export CARDS1=$S2 CARDS2=$S3 HOSTX="-netAutoNatReaperMin 10" KILLP1=230; run $st 2 $net versus 8 ;;
    n[248]_*_*)
      np=${base:1:1}; gm=$(echo $base | cut -d_ -f2); kind=$(echo $base | cut -d_ -f3)
      case $kind in orbit) cs=$ORB;; homing) cs=$HOM;; attack) cs=$ATK;; esac
      for i in $(seq 1 $np); do export CARDS$i=$cs; done
      [ $gm = versus ] && export HOSTX="-netAutoNatReaperMin 5"
      run $st $np $net $gm ${NMIN:-8} ;;
    long_*) min=${base#long_}; export CARDS1="$S2,$ORB" CARDS2="$S3,steel_cage:9"; run $st 2 $net coop $min ;;
  esac
done
echo "== all done $(date +%H:%M)" | tee -a "$D/summary.txt"
