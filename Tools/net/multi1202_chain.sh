#!/bin/bash
# 2026-12-02 マルチ総合試験の続き(死神の直し f62944a7 の後)。1つずつ(同時に動かすのは1つの試験だけ)
ROOT=$(cd "$(dirname "$0")/../.." && pwd); D=$ROOT/Docs/Multi_2026-12-02
log() { echo "$(date +%H:%M) $*" >> $D/chain.txt; }
log "start"
# 直しの後の VERSUS(4つの組)+ 強制終了の取り直し(前回は終了の番号が違って効かなかった)
bash $ROOT/Tools/net/multi1202.sh $D/r2f "v2_23 v2_32 v2_45 v2_54 vkilljoin ckilljoin"; log "r2f done"
# ONLINE(UGS development の Relay)2人
bash $ROOT/Tools/net/multi1202.sh $D/r2o "c2_12_online c2_21_online v2_23_online v2_32_online cdown_join_online ckilljoin_online ckillhost_online vkillhost_online"; log "r2o done"
# 部屋(満員/途中参加/ロビーの抜け直し/同じ部屋で2回/切断後の入り直し)
bash $ROOT/Tools/net/rooms1202.sh $D/rooms_local local "R1 R2 R3 R5"; log "rooms local done"
bash $ROOT/Tools/net/rooms1202.sh $D/rooms_online online "R1 R3 R5"; log "rooms online done"
# 人数の比較(全員カード Lv9。回る刃 / 追尾 / 攻撃)
NMIN=8 bash $ROOT/Tools/net/multi1202.sh $D/rn "n2_coop_orbit n4_coop_orbit n8_coop_orbit n2_coop_homing n4_coop_homing n8_coop_homing n2_versus_attack n4_versus_attack n8_versus_attack n4_coop_attack_online n8_coop_homing_online"; log "rn done"
# 長時間(CO-OP 2人・カード多め、上限 150 分)
bash $ROOT/Tools/net/multi1202.sh $D/rl "long_150"; log "rl done"
log "chain done"
