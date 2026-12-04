#!/bin/bash
# 2026-12-05 最終確認: マルチの FINAL EVOLUTION(READY/候補/発動が無い)+ 世界カードの合算 + 第2段階の ONLINE(UGS development の Relay)
# wc.sh(../run/wc.sh)をそのまま使い、結果は run/ の下に wc_<名前> で出る → 最後に run4/ へ移す
cd /c/GameProject/2ndAction/Docs/WorldCards_2026-12-05/run; P=/c/Users/0084k/.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe
an() { $P -I -X utf8 ../gen/wc_model.py wc_$1 > wc_$1/analysis.txt; echo "  $1: PASS=$(grep -c PASS wc_$1/analysis.txt) FAIL=$(grep -c FAIL wc_$1/analysis.txt)"; grep FAIL wc_$1/analysis.txt | head -5; grep -a -h "WCFE" wc_$1/p*.log | cut -c1-330; rm -rf ../run4/wc_$1; mv wc_$1 ../run4/; }
S2A="-netAutoWC 3@2=danger_bounty:9;3@3=sky_siege:9;3@1=crossroads:5;9@2=boss_rush:5:choice;13@1=danger_bounty:9:choice;17@3=danger_bounty:9:choice;21@1=sky_siege:4:raw;22@2=crossroads:6:raw;3@1=tough_enemies:9;3@2=horde:9 -wcKill 10,26 -wcProbe 15 -wcEnd 44 -wcLogEvery 2"
for x in ${ONLY:-fec fev on2a on2b}; do case $x in
  # LAN 2人 CO-OP: 世界カード(第1/第2段階)+ FE の確認
  fec) LIM=200 bash wc.sh fec 2 "-netAutoWC 3@1=tough_enemies:9;3@2=tough_enemies:9;3@2=danger_bounty:9;3@1=sky_siege:5 -wcKill 10 -wcFe 14,attack_up -wcEnd 24 -wcLogEvery 2" 2>&1 | tail -1; an fec;;
  # LAN 2人 VERSUS
  fev) MODE=versus LIM=200 bash wc.sh fev 2 "-netAutoWC 3@1=horde:9;3@2=crossroads:9 -wcKill 10 -wcFe 14,phoenix -wcEnd 24 -wcLogEvery 2" 2>&1 | tail -1; an fev;;
  # ONLINE 3人(UGS development の Relay): 第2段階 4枚の混在・選択中/改造申告・上限・撃破の報酬 + FE
  on2a) ROOM=QAWC$RANDOM; JOINARG="-netAutoJoin online" X1="-netAutoOnline -netAutoRoom $ROOM -ugsProfile qawc_0" X2="-netAutoOnline -netAutoRoom $ROOM -ugsProfile qawc_1" X3="-netAutoOnline -netAutoRoom $ROOM -ugsProfile qawc_2" GAP=20 LIM=320 bash wc.sh on2a 3 "$S2A -wcFe 30,attack_up" 2>&1 | tail -1; an on2a;;
  # ONLINE 2人: BOSS RUSH を JOIN だけ → ボスの MILE(二重取りなし)
  on2b) ROOM=QAWC$RANDOM; JOINARG="-netAutoJoin online" X1="-netAutoOnline -netAutoRoom $ROOM -ugsProfile qawc_0" X2="-netAutoOnline -netAutoRoom $ROOM -ugsProfile qawc_1" GAP=20 LIM=300 bash wc.sh on2b 2 "-netAutoWC 3@2=boss_rush:9;3@1=danger_bounty:4 -wcKill 10 -wcBoss 14,22,1 -wcEnd 34 -wcLogEvery 2" 2>&1 | tail -1; an on2b;;
esac; done
