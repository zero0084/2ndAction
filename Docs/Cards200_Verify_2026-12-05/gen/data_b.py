# -*- coding: utf-8 -*-
# Part B: 12 element expansion (#101-112), 18 common (#113-130), 20 map cards (#131-150), 50 new (#151-200)
from data_a import MP_ELEM, MP_REW, MP_CH, MP_HP, MP_REV, MP_STAT, MP_PROC
CE = "Docs/CardExpansion_2026-10-31/report.md §1(最終値) / design.md §2"
FE_CE = "自分の効果×1.8(CardExpansion report §1)・カード別追加は文書なし; 持続60秒(旧10s)"
NB = "Docs/Cards_2026-11-06/new_cards_art_brief.md(効果欄) / request.md §6-9 / Docs/Report_2026-11-06.md §4"
FE38 = "カード別の仕様なし。Cards200 REPORT §3「FEが無かった既存38枚に同じ形(自分の効果の増幅+追加)で追加」; 持続60秒"
MC2 = "Docs/Cards_2026-11-06/map_cards_v2.md"
C200 = "Docs/Cards200_2026-12-01/estelle/req01.txt / estelle/names01.tsv / REPORT.md §2-3"
FE50 = "; 増幅はLv9→Lv13相当+専用の追加、持続60秒(Cards200 REPORT §3)"
GEN_AUTO = "主攻撃1押しにつき1回/追加攻撃から追加攻撃は出ない/自動発射の間隔下限0.6秒・短縮は合計55%まで・待ちは溜まらない(REPORT §2)"
GEN_DEF = "被弾の種類ごとに軽減、合計最大60%・最低1ダメージ(REPORT §2)"
MP_NEW = "HOST/JOINとも撃って当たる(JOINはHOSTの敵の写しを狙う)。他人には自分の弾は見えない(REPORT §7, Multi_2026-12-02 §4)。FEはマルチ無効"
MP_NEWDEF = "JOINは軽減倍率を被弾の申告に付け、HOSTが0.4〜1.2に抑えて掛ける(REPORT §2)。12-03に弾/近接の区別をJOINでも修正(Multi_2026-12-03 §3-3)。FEはマルチ無効"
MP_ORBIT = MP_NEW + "。CO-OPで後ろを走るJOINの回る刃は当たりにくい(VERIFY §3, 仕様)"
NV = "数値の仕様なし(req01は定性のみ)"

B = []
def add(*r): B.append(r)

# ---- 12 element expansion (CardExpansion 2026-10-31). Common: 単独でも属性発動(確率 Lv1 8%、以降+2%/Lv)
SELF = "単独でも属性発動(Lv1 8%、+2%/Lv: Lv5 16%・Lv9 24%)"
add("scorch","element","炎上中の敵への攻撃+(ボスにも)。"+SELF+"、炎上の基礎 4→8","炎上中の敵へ+6% | 炎上8% | 基礎4","+22% | 16% | 6 (直線補間)","+38% | 24% | 8","相手が炎上中","-","-",FE_CE,MP_ELEM,CE,"MED")
add("fire_whirl","element","炎上中の敵の近くの敵へ1秒ごと確率で炎上が移る。風刃が炎上中の敵に当たると周りへ炎を運ぶ(炎×風)。"+SELF,
    "移る15%/秒 | 距離1.6m | 風刃で半径1.6m","27% | 1.8m | 2.0m (直線補間)","39% | 2.0m | 2.4m","相手が炎上中","移るのは全体で1秒8回まで","-",FE_CE,MP_ELEM,CE,"MED")
add("combustion","element","炎上を4回重ねると爆発(その敵と周りへダメージ+炎上、爆発した敵の炎上は消える)。"+SELF,
    "威力18 | 半径2.3m","34 | 2.7m (直線補間)","50 | 3.1m","炎上4重","同じ敵4秒(ボス6秒)に1回、全体1秒5回","-",FE_CE,MP_ELEM,CE,"MED")
add("permafrost","element","冷えが重なるほど減速(2重目から1重ごと、最大3重分)。冷えの時間延長。"+SELF+"、冷え減速+20%",
    "1重ごと+3.5% | 冷え時間+0.15秒","+5.5% | +0.75秒 (直線補間)","+7.5% | +1.35秒","冷え2重以上","減速合計85%まで(ボスは半分の効き)","-",FE_CE,MP_ELEM,CE,"MED")
add("glacier_guard","element","このカードだけでShield1つ。敵の凍結(report: 凍結/冷え3回)でShieldが1つ回復。"+SELF,
    "回復の間隔19秒","15秒 (直線補間)","11秒","凍結(designは凍結、reportは凍結/冷え3回)","Shieldの最大数は増やさない","-",FE_CE,MP_ELEM,CE,"MED")
add("shatter_strike","element","凍結中の雑魚に当てると氷を砕く追撃(周りにも半分)。ボスは冷えの重なりで砕けBREAK(重なりは消える)。"+SELF,
    "威力30 | ボスBREAK+6%","54 | +10% (直線補間)","78 | +14%","design: ボスは冷え4重以上 / report: 凍結/冷え3回以上","同じボス8秒に1回、全体1秒6回","-",FE_CE,MP_ELEM,CE,"MED")
add("conductor","element","落雷を受けた敵が帯電(2秒)、帯電中の敵への攻撃+。冷え・凍結中の敵への落雷+・連鎖が届きやすい(氷×雷、連鎖距離+1m)。単独の落雷 5%→13%・威力3.3→5.7",
    "帯電中+6% | 冷えた敵への落雷+8% | 落雷5% | 威力3.3","+22% | +24% | 9% | 4.5 (直線補間)","+38% | +40% | 13% | 5.7","帯電中/冷え・凍結中","-","-",FE_CE,MP_ELEM,CE,"MED")
add("volt_surge","element","(design名OVERLOAD)1回の攻撃(1振り・1発射)の命中3回ごとに追加の落雷(最大3本)。単独の落雷 5%→13%・威力3.3→5.7",
    "追加落雷の威力65%(落雷比)","85% (直線補間)","105%","1回の攻撃で命中3回ごと","最大3本。design: 同じ敵0.4秒→report: 専用の間隔に変更","-",FE_CE,MP_ELEM,CE,"MED")
add("judgment_bolt","element","落雷を重ねると雷力が溜まり、満タンで次の落雷が大落雷(周り・雑魚を一瞬止める・ボスBREAK)。単独の落雷 5%→13%・威力3.3→5.7",
    "必要10回 | ×2.2 | BREAK+4%","8回 | ×3.0 | +6% (直線補間)","6回 | ×3.8 | +8%","落雷の蓄積","大落雷は4秒に1回","-",FE_CE,MP_ELEM,CE+"(design ×2.75→4.75 は report で ×2.2→3.8 に調整)","MED")
add("slipstream","element","走る速さに応じて風刃が強く・出やすく(40km/hから伸びて120km/hで最大)。単独の風刃 6%→22%・威力6→14",
    "最大で威力+14% | 確率+1.5%","+30% | +3.5% (直線補間)","+46% | +5.5%","40〜120km/h","120km/hで頭打ち","-",FE_CE,MP_ELEM,CE,"MED")
add("updraft","element","(design名SKYBREAKER)空中の敵(打ち上げ・飛ぶ敵)への攻撃+。自分も空中で当てると風の追撃。単独の風刃 6%→22%・威力6→14",
    "空中の敵へ+6% | 追撃7.5","+22% | 13.5 (直線補間)","+38% | 19.5","相手が空中/自分が空中で命中","同じ敵へ0.4秒に1回","-",FE_CE,MP_ELEM,CE,"MED")
add("tempest","element","風刃が連続で飛ぶ(Lv1-6で2本、Lv7-9で3本)。後の風刃は威力が低い。単独の風刃 6%→22%・威力6→14",
    "2本 | 後の風刃30%","2本 | 42% (直線補間)","3本 | 54%","風刃の発生時","風刃の発生0.25秒に1回、続けて飛ぶのは1秒に1回、ボスへは半分","-",FE_CE,MP_ELEM,CE+"(design 55→95% は report で 30→54% に調整)","MED")

# ---- 18 common cards (2026-11-06)
add("combo_pay","reward-economy","連続ヒット10回ごとに +1 MILE(Lvで増加、増え方は未規定)","10HITごと+1 MILE","未規定","未規定","連続ヒット10回ごと","-","-",FE38,MP_REW+"。JOINの継続ダメージが竜/魔人でHOSTのCOMBOに入る既知の軽微バグ(Multi_2026-12-03/I part3 §2)",NB,"LOW")
add("hunt_pay","reward-economy","雑魚10体撃破ごとに +1 MILE(Lvの増え方は未規定)","10体ごと+1 MILE","未規定","未規定","雑魚撃破10体ごと","-","-",FE38,MP_REW,NB,"LOW")
add("boss_pay","reward-economy","ボス撃破のMILE +12%/Lv","ボスMILE+12%","+60%","+108%","ボス撃破","-","-",FE38,MP_REW,NB,"MED")
add("road_pay","reward-economy","1kmごとに +2 MILE(Lvの増え方は未規定)","1kmごと+2 MILE","未規定","未規定","走行1kmごと","-","-",FE38,MP_REW,NB,"LOW")
add("survival_pay","reward-economy","30秒ごとに +1 MILE(Lvの増え方は未規定)","30秒ごと+1 MILE","未規定","未規定","生存30秒ごと","-","-",FE38,MP_REW,NB,"LOW")
add("combo_training","reward-economy","連続ヒット10回ごとに EXP(量は未規定)","未規定","未規定","未規定","連続ヒット10回ごと","-","-",FE38,MP_REW,NB,"LOW")
add("hunt_training","reward-economy","雑魚10体撃破ごとに EXP(量は未規定)","未規定","未規定","未規定","雑魚撃破10体ごと","-","-",FE38,MP_REW,NB,"LOW")
add("boss_training","reward-economy","ボス撃破のEXP +15%/Lv","ボスEXP+15%","+75%","+135%","ボス撃破","EXP曲線(撃破の枠かは未記載)","-",FE38,MP_REW,NB,"MED")
add("road_training","reward-economy","1kmごとに EXP(量は未規定)","未規定","未規定","未規定","走行1kmごと","-","-",FE38,MP_REW,NB,"LOW")
add("survival_training","reward-economy","30秒ごとに EXP(量は未規定)","未規定","未規定","未規定","生存30秒ごと","-","-",FE38,MP_REW,NB,"LOW")
add("danger_bounty","reward-economy","★3リスク: 雑魚が高火力敵(赤紫のオーラ)になる代わりにMILE/EXP(数値未規定)","未規定","未規定","未規定","-","-","高火力敵が増える",FE38,MP_CH,NB,"LOW")
add("sky_siege","reward-economy","★3リスク: 空中雑魚が増える代わりにEXP/MILE(数値未規定)","未規定","未規定","未規定","-","-","空中雑魚が増える",FE38,MP_CH,NB,"LOW")
add("crossroads","reward-economy","★3リスク: 判断イベントが早く・多くなる代わりにMILE/EXP(数値未規定)","未規定","未規定","未規定","-","-","判断イベント増",FE38,MP_CH,NB,"LOW")
add("high_stakes","reward-economy","★3リスク: ボスから受けるダメージ↑の代わりにボスのMILE/EXP(数値未規定)","未規定","未規定","未規定","ボス戦","-","ボスからの被ダメ増",FE38,"JOINで代償が掛かっていなかった→12-03にHOSTが適用(Multi_2026-12-03/H B2)。FEはマルチ無効",NB,"LOW")
add("chain_bounty","reward-economy","★4複合: 10HIT以上の連続ヒット中の撃破でMILE/EXP(数値未規定)","未規定","未規定","未規定","10HIT以上の連続中の撃破","-","-",FE38,MP_REW,NB,"LOW")
add("iron_marathon","reward-economy","★4複合: 被弾せずに1kmごとにMILE/EXP(数値未規定)","未規定","未規定","未規定","被弾なしの1km","-","-",FE38,MP_REW,NB,"LOW")
add("trophy_hunt","reward-economy","★4複合: ボス撃破で、前のボスからの撃破数に応じてMILE/EXP(数値未規定)","未規定","未規定","未規定","ボス撃破時","-","-",FE38,MP_REW,NB,"LOW")
add("horizon","reward-economy","★4複合: 10kmごとにMILEとEXPが伸びる(数値未規定)","未規定","未規定","未規定","距離10kmごと","-","-",FE38,MP_REW,NB,"LOW")

# ---- 20 map cards (map_cards_v2, explicit Lv1/5/9)
add("last_bastion","defense-heal-revive","HPが30%以下になった瞬間、一時シールド(8秒で消える)","一時シールド1 | 再発動90秒","2 | 75秒","3 | 60秒","HP30%以下になった瞬間","一時シールドは通常Shieldと別、合計上限3","-",FE38,MP_REV+"(I N2: JOINで誤発動の順序を修正)",MC2+" 自然洞窟#2","HIGH")
add("overflow_ward","defense-heal-revive","最大HPを超えた回復の一部を一時シールドへ(ハート1つ分=1枚)","超過30%を変換 | 最大1枚","50% | 2枚","70% | 3枚","最大HPを超える回復","20秒で消える・変換3秒に1回・一時シールド合計上限3・LateHealMulを通す","-",FE38,MP_HP,MC2+" 自然洞窟#3","HIGH")
add("revenge_armor","defense-heal-revive","ハート2つ以上の被弾の後: 受けるダメージ-1ハート(最低1)・攻撃+","3秒 | 攻撃+20%","4秒 | +30%","5秒 | +40%","ハート2つ以上の被弾(1ハートの接触では出ない)","再発動まで8秒","-",FE38,"JOINで効かなかった→12-03にHOSTが適用(Multi_2026-12-03/H B2・I B7)。FEはマルチ無効",MC2+" 自然洞窟#4","HIGH")
add("break_feast","defense-heal-revive","敵(ボス含む)をBREAKさせるとハート回復","回復1ハート","2ハート","3ハート","BREAKさせた時","20秒に1回","-",FE38,MP_HP,MC2+" 自然洞窟#5","HIGH")
add("iron_heart","defense-heal-revive","最大HPが5ハートを超えたぶん、1ハートにつき回復量・Shieldの回復の速さ+","+2%/ハート | 上限+30%","+3% | +40%","+4% | +50%","最大HP>5ハート","上限+30/40/50%(HEART UPと組んでも+50%)","-",FE38,MP_HP,MC2+" 自然洞窟#6","HIGH")
add("air_combo","conditional","着地せずにN回当てると3秒間攻撃+","5回で+10%","4回で+18%","3回で+26%","空中で連続命中","着地で数え直し","-",FE38,MP_STAT,MC2+" 天空回廊#7","HIGH")
add("sky_breaker","conditional","空中の攻撃のBREAKの溜まり+","BREAK+15%","+35%","+55%","自分が空中","-","-",FE38,"JOINのBREAK倍率がボスに乗らなかった→12-03修正(上限×4、Multi_2026-12-03/H B4)。FEはマルチ無効",MC2+" 天空回廊#8","HIGH")
add("dive_boost","conditional","急降下(Dive)で着地した後2.5秒 移動速度+・攻撃+","速度+10% | 攻撃+15%","+18% | +27%","+26% | +39%","Dive着地後2.5秒","着地ごと","-",FE38,MP_STAT,MC2+" 天空回廊#9","HIGH")
add("launch_master","conditional","打ち上げた敵への空中の攻撃+・打ち上げた敵の落下がゆっくり","攻撃+12% | 落下10%遅く","+28% | 20%","+44% | 30%","打ち上げた敵","入力受付・攻撃判定の時刻は変えない","-",FE38,"落下の遅さは敵を計算するHOSTのLvを使う(仕様上の制限、直さない: Multi_2026-12-03/I part3 §1)。攻撃の上乗せは本人のLv。FEはマルチ無効",MC2+" 天空回廊#10","HIGH")
add("sonic_edge","conditional","130km/h以上で攻撃+・BREAKの溜まり+","攻撃+15% | BREAK+10%","+31% | +26%","+47% | +42%","130km/h以上","事故ダメージ(130km/h以上3ハート)はそのまま","-",FE38,"JOINのBREAK倍率がボスに乗らなかった→12-03修正(Multi_2026-12-03/H B4)。FEはマルチ無効",MC2+" 天空回廊#11","HIGH")
add("second_rise","defense-heal-revive","1ランに1回、HP25%以下で最大HPの一部を回復+8秒 攻撃・移動速度+","回復30% | +20%","45% | +30%","60% | +40%","HP25%以下(倒れる時ではない)","1ランに1回","-",FE38,MP_REV,MC2+" ラスダン#12","HIGH")
add("shield_burst","auto-attack","Shield(一時シールド含む)が壊れると周囲3mに衝撃+ボスBREAK","攻撃力の300% | BREAK+5% | 6秒に1回","500% | +10% | 4.5秒","700% | +15% | 3秒","Shieldが壊れた時","間隔6/4.5/3秒(3秒以上)","-",FE38,MP_PROC,MC2+" ラスダン#13","HIGH")
add("blood_armor","defense-heal-revive","吸収(命中吸収・撃破回復・出血吸収)で最大HPを超えたぶんを血の盾(ハート単位で被弾を消す)へ。血の盾がある間 出血確率+",
    "超過50% | 最大1ハート | 出血+10%","75% | 2 | +20%","100% | 3 | +30%","吸収で最大HP超過","血の盾は10秒で1つずつ減る。回復の超過はOVERFLOW WARDより先","-",FE38,MP_ELEM,MC2+" ラスダン#14","HIGH")
add("elemental_chaos","map-rule","デッキの属性の種類数(炎/氷/雷/風/血)で属性の効果(確率・威力)全体+",
    "2種+6% | 3種+12% | 4種+20% | 5種+30%","+8% | +16% | +26% | +40%","+10% | +20% | +32% | +50%","今のデッキの属性カード","ELEMENTAL FOCUSと両方なら高い方だけ","-",FE38,MP_ELEM,MC2+" ラスダン#15","HIGH")
add("elemental_focus","map-rule","(v2仮名MONO ELEMENT)デッキの属性カードが1種類だけなら、その属性の威力・確率+(2種類なら半分、3種類以上は無し)",
    "威力+30% | 確率+10%","+50% | +20%","+70% | +30%","デッキの属性1種類(2種は半分)","ELEMENTAL CHAOSと両方なら高い方だけ","-",FE38,MP_ELEM,MC2+" ラスダン#16","HIGH")
add("break_dominion","conditional","BREAK中の敵へ攻撃+・属性の威力+・BREAK中に倒した敵のMILE/EXP+","攻撃+15% | 属性+10% | MILE/EXP+10%","+31% | +26% | +26%","+47% | +42% | +42%","相手がBREAK中","-","-",FE38,MP_STAT,MC2+" ラスダン#17","HIGH")
add("endless_growth","conditional","敵を倒すたび、そのランだけ攻撃+","1体ごと+0.2% | 上限+15%","+0.3% | +27%","+0.4% | +40%","撃破ごと","ランの終わりで消える","-",FE38,MP_STAT,MC2+" ラスダン#18(★4→★3)","HIGH")
add("final_drive","conditional","80km以降 移動速度+・攻撃+・BREAK+","速度+10% | 攻撃+30% | BREAK+20%","+15% | +50% | +40%","+20% | +70% | +60%","80km以降","事故・判断イベント・敵の火力は一切そのまま(速度による事故3ハート)","-",FE38,"JOINのBREAK倍率がボスに乗らなかった→12-03修正(Multi_2026-12-03/H B4)。FEはマルチ無効",MC2+" ラスダン#19","HIGH")
add("last_gamble","map-rule","【危険】(Lvで不変) 敵の攻撃+1ハートの確率30%・高火力敵+10%・判断イベントの間隔-30%・敵の密度+15% /【報酬】MILE+・EXP+",
    "MILE+100% | EXP+60%","+200% | +120%","+300% | +180%","-","敵のHPは上げない","危険側は全Lv同じ",FE38,MP_CH,MC2+" ラスダン#20","HIGH")
add("one_more_chance","defense-heal-revive","1ランに1回、倒れるダメージでもハート1つで残る(1.5秒無敵)→10秒 攻撃・移動速度・BREAK+",
    "攻撃+40% | 速度+15% | BREAK+30%","+70% | +22% | +55%","+100% | +30% | +80%","倒れるダメージ","1ランに1回、PHOENIXより先、CONTINUEとは別","-",FE38,MP_REV,MC2+" ラスダン#21","HIGH")

# ---- 50 new cards (Cards200, Estelle proposal req01: qualitative only)
def n(i,cat,rule,cond,cap,dem,fe,mp,conf="LOW",l1=NV,l5="未規定",l9="未規定"):
    add(i,cat,rule,l1,l5,l9,cond,cap,dem,fe+FE50,mp,C200,conf)
n("follow_blade","auto-attack","#01 追撃剣: 主攻撃に連動して小さな剣を前方へ直進(攻撃1回に1回・間隔あり)。実体の小剣、専用の発射間隔","主攻撃時",GEN_AUTO,"-","本体の剣に小剣2本(合計約1.5倍)",MP_NEW)
n("break_seal","conditional","#02 破勢の印: 地上の主攻撃のBREAK蓄積+","地上の主攻撃","-","-","このカードのBREAK補正を強化",MP_STAT)
n("cruise_shot","auto-attack","#03 巡行弾: 一定間隔で前方へ直進弾を自動発射(主攻撃不要)","時間経過",GEN_AUTO,"-","2連射(合計約1.5倍)",MP_NEW)
n("crossfire","auto-attack","#04 交差砲火: 一定間隔で直進弾と追尾弾を1発ずつ","時間経過",GEN_AUTO,"-","両方強化、直進弾が1体貫通",MP_NEW)
n("finish_mark","conditional","#05 追い討ちの刻印: 残りHPが少ない敵への主攻撃が強い","相手の残りHPが少ない","-","-","強化量と対象範囲が増える",MP_STAT)
n("intercept_seal","conditional","#06 迎撃の刻印: 攻撃動作中の敵への主攻撃が強い","相手が攻撃動作中","-","-","BREAK蓄積も少し増える",MP_STAT)
n("crescent_gun","auto-attack","#07 弧月砲: 一定間隔で放物線の砲弾、着弾で小爆発","時間経過",GEN_AUTO,"-","爆発の範囲と威力",MP_NEW)
n("siege_pact","other","#08 重砲の契約【契約】: 追加弾の威力・貫通↑、発射間隔↑(代償)","追加弾",GEN_AUTO,"発射間隔が長くなる","貫通後の減衰を緩める",MP_NEW)
n("vanguard_charm","defense-heal-revive","#09 先陣の護符: 主攻撃を当てた敵から受ける次の接触ダメージを短時間軽減","主攻撃を当てた敵からの次の接触",GEN_DEF,"-","軽減量と時間",MP_NEWDEF)
n("herd_splitter","other","#10 群れの抜け道: 主攻撃で雑魚を倒すと近くの雑魚を小さく押し退ける(ダメージなし)","主攻撃での雑魚撃破(カードの弾の撃破では押さない: Multi_2026-12-03/I N1)","-","-","範囲と対象数",
  "REPORT §7ではJOINはHOSTのみ扱い→12-03にJOINも有効(押せる雑魚だけ・1回1.6mまで、Multi_2026-12-03 §3)。FEはマルチ無効")
n("combo_echo","other","#11 連撃の余韻: 連続HITが途切れるまでの猶予+","連続HIT中","-","-","さらに延ばす",MP_STAT)
n("pierce_tuning","other","#12 貫通の手入れ: 新カードの直進弾・直進剣に追加の貫通","新カードの直進弾/直進剣","貫通に上限(REPORT §2)","-","貫通数+",MP_NEW)
n("guard_ring","auto-attack","#13 護輪刃: 周囲を回る刃(Lvで1→2枚)","常時","-","-","4枚・威力↑",MP_ORBIT,"LOW","刃1枚(威力は未規定)","未規定(1〜2枚)","刃2枚")
n("shot_ward","defense-heal-revive","#14 矢除けの結晶: 敵の飛び道具のHPダメージ軽減(Multi資料ではARROW WARDの名でも記載)","敵の飛び道具の被弾",GEN_DEF,"-","軽減↑",MP_NEWDEF)
add("steel_cage","auto-attack","#15 鋼刃の檻【契約】: 強めの回転刃3枚。威力 Lv1→5、Lv5→9 をそれぞれ直線(VERIFY §7、12-02 序盤弱体化後)。同じ敵へ0.5秒に1回",
    "刃3枚 | 威力5 | 封印1ハート","刃3枚 | 威力9 | 封印1ハート","刃3枚 | 威力14 | 封印1ハート","常時","同じ敵へ0.5秒に1回","最大HP: req01は-15%、REPORT/VERIFYはハート1つ封印",
    "5枚・強化(Lv13相当 威力17、VERIFY §7でFEは変更なし); 持続60秒",MP_ORBIT,"Docs/Cards200_2026-12-01/VERIFY.md §7 / "+C200,"HIGH")
n("ward_orbit","auto-attack","#16 守護の軌道: 回転刃2枚+一定間隔で壊せる通常弾を1発消す","常時/一定間隔","-","-","間隔短縮・弾を消すと弱い追尾結晶",
  "弾消し: REPORT §7ではHOSTのみ→12-03にJOINも有効(敵の火球だけ・分身から5.4m以内・1秒6回、Multi_2026-12-03 §3)。"+MP_ORBIT,"LOW","刃2枚(威力・間隔は未規定)","刃2枚","刃2枚")
n("echo_crystal","auto-attack","#17 反響晶: 一定間隔の結晶弾、命中後に別の敵へ1回跳ねる","時間経過",GEN_AUTO+"・探し直しに上限","-","もう1回跳ねる",MP_NEW)
n("bloodfrost","auto-attack","#18 血霜の槍: 一定間隔の槍、冷えと出血を同時に付与","時間経過",GEN_AUTO,"-","強化",
  "状態異常はREPORT §7ではHOSTのみ→12-03にJOINも有効(Multi_2026-12-03 §3-3)。"+MP_NEW)
n("ground_anchor","defense-heal-revive","#19 踏ん張り: 地上で被弾した時の押し戻しを短く","地上で被弾","-","-","さらに抑え、立て直しも早く",MP_NEWDEF)
n("impact_charm","defense-heal-revive","#20 耐衝の護符: 壁・障害物への衝突ダメージ軽減","壁/障害物への衝突",GEN_DEF,"-","軽減↑",MP_NEWDEF)
n("sealed_armor","defense-heal-revive","#21 封血の鎧【契約】: 最大HPと被ダメ軽減↑、受ける回復量↓(代償)","-",GEN_DEF,"受ける回復量が減る","HPと軽減↑",MP_NEWDEF)
n("mirror_shield","defense-heal-revive","#22 鏡盾: 盾を1枚持て、盾で防いだ通常弾を弱い反射弾で撃ち返す","Shieldで敵の通常弾を防いだ時","-","-","反射弾の威力と追尾↑",
  "JOINで反射しなかった→12-03修正(Multi_2026-12-03 §3-3)。"+MP_NEWDEF)
n("crystal_moon","auto-attack","#23 結晶の衛星: 弱い結晶の回転刃1枚。盾で防ぐと次の命中1回が強化+小衝撃(備蓄1)","常時/Shieldで防いだ時","備蓄1","-","結晶と追撃の強化",MP_ORBIT+"。CONTINUEで充填は消える(仕様、VERIFY §4)")
n("orbit_pact","other","#24 密環の契約【契約】: 回転刃の威力と命中頻度↑、半径↓(代償)","回転刃","-","回転の半径が小さい","威力↑(狭い軌道は維持)",MP_ORBIT)
n("guiding_light","auto-attack","#25 導きの矢: 主攻撃に連動して追尾する光の弾(攻撃1回に1回・間隔あり)","主攻撃時",GEN_AUTO,"-","2発(合計約1.5倍)",MP_NEW)
n("wind_reader","other","#26 風読み: 追尾弾の曲がりやすさ↑(単独では攻撃しない)","追尾弾","-","-","さらに↑",MP_NEW)
n("familiar_pact","auto-attack","#27 契約の使い魔【契約】: 使い魔が一定間隔で追尾魔法2発","時間経過",GEN_AUTO,"最大HP: req01は-15%(VERIFY §4は契約を封印ハートで扱う)","3発",MP_NEW)
n("seeker_wings","auto-attack","#28 翔導の翼: 最大ジャンプ回数+、空中の主攻撃に追尾魔法","空中の主攻撃",GEN_AUTO,"-","回数と魔法を強化",MP_NEW)
n("range_mark","conditional","#29 遠撃の刻印: 離れた敵への攻撃が少し強い(攻撃範囲ではなく距離で補正)","相手が遠い","-","-","強化↑",MP_STAT)
n("return_blade","auto-attack","#30 往還の刃: 刃が前へ飛んでプレイヤーへ戻る(行き帰り各1回)","時間経過",GEN_AUTO,"-","刃を大きく、帰りを強化",MP_NEW+"。天空の低速で空の敵にほぼ当たらない(調整候補、VERIFY §10)")
n("star_rain","auto-attack","#31 星屑雨: 前方の狭い範囲へ光の矢を数本降らせる","時間経過",GEN_AUTO,"-","本数と範囲↑",MP_NEW)
n("dive_ward","defense-heal-revive","#32 急降下の護り: 下攻撃の降下中、敵の攻撃のダメージ軽減","下攻撃の降下中",GEN_DEF,"-","軽減↑・着地直後まで",MP_NEWDEF)
n("aegis_wings","defense-heal-revive","#33 護身の翼: 最大ジャンプ回数+、離陸後の最初の空中被弾を軽減(着地で再準備)","離陸後の最初の空中被弾",GEN_DEF,"-","回数と軽減↑",MP_NEWDEF)
n("tailwind","other","#34 追い風の射程: 追加弾の飛距離+(map_cards_v1の不採用案TAILWINDとは別物)","追加弾","-","-","さらに+",MP_NEW)
n("landing_wings","conditional","#35 帰着の翼: 最大ジャンプ回数+、空中で当てて着地すると次の地上主攻撃のBREAK↑","空中で命中→着地→地上主攻撃","-","-","小さな衝撃も",MP_STAT)
n("leap_pact","constant-stat","#36 跳躍の契約【契約】: 最大ジャンプ回数と空中攻撃の範囲↑、最大HP↓(代償)","-","-","最大HP↓(量は未規定)","回数と範囲↑",MP_STAT)
n("cruise_cast","other","#37 巡航詠唱: 自動で弾を作るカードの発射間隔短縮・飛距離+","自動発射カード","間隔の短縮は合計55%まで・下限0.6秒","-","短縮↑",MP_NEW)
n("arcane_lantern","auto-attack","#38 魔導灯: 一定間隔で魔法球の追尾弾(主攻撃不要)","時間経過",GEN_AUTO,"-","2発(合計約1.5倍)",MP_NEW)
n("focus_mark","other","#39 集束の刻印: 主攻撃を当てた敵を追尾攻撃の優先標的に","主攻撃を当てた敵","-","-","印の時間↑・印の敵への追加攻撃↑",MP_NEW)
n("split_pact","other","#40 分裂の契約【契約】: 追加弾に小さなコピー1発、主攻撃の威力-10%(代償)","追加弾","コピーからコピーは出ない・合計に上限","主攻撃の威力-10%","コピー2発(合計に上限)",MP_NEW)
n("sword_array","auto-attack","#41 魔剣陣: 剣2枚が周回、一定間隔で1枚を追尾発射して補充","常時/一定間隔",GEN_AUTO,"-","周回4枚・発射2枚",MP_ORBIT)
n("shadow_spike","auto-attack","#42 影杭: 主攻撃で印、少し遅れて頭上から黒い剣","主攻撃の命中","-","-","大きな剣・周囲に小衝撃",MP_NEW)
n("convergence","conditional","#43 集中砲火: 同じ敵へ短時間に別々の2種類のカードの追加攻撃で追撃1回","2種類のカードの追加攻撃が同じ敵へ","追加攻撃から追加攻撃は出ない","-","追撃が小範囲攻撃に",MP_NEW)
n("synergy_blade","conditional","#44 相乗の刃: 同じ敵へ主攻撃とカードの追加攻撃で、次の主攻撃1回を強化","主攻撃+追加攻撃が同じ敵へ","-","-","BREAK補助も",MP_NEW+"。CONTINUEで貯めは消える(仕様、VERIFY §4)")
n("deflect_pact","defense-heal-revive","#45 偏向の契約【契約】: 敵の弾のダメージと吹き飛ばしを軽減、接触ダメージ↑(代償)","敵の弾の被弾",GEN_DEF,"接触ダメージが増える","弾への守り↑",MP_NEWDEF+"。I N4: 弾/近接の判定を1人用と同じ出どころの文字に修正")
n("arcane_armor","defense-heal-revive","#46 魔弾装甲: 追加弾を一定数当てると次の敵の攻撃を1回軽減する装甲(備蓄1・間隔あり)","追加弾の命中数","備蓄1・間隔あり",
  "-","軽減↑",MP_NEWDEF+"。CONTINUEで装甲は消える(仕様、VERIFY §4)")
n("retarget_seal","other","#47 帰刃の印: 標的が倒れた追尾弾が1回だけ別の敵を探し直す","追尾弾の標的が倒れた時","探し直しに上限","-","回数+",MP_NEW)
n("casting_pact","other","#48 対価の詠唱【契約】: 自動魔法の威力と速度↑、主攻撃が遅く(代償)","自動魔法","-","主攻撃が遅くなる","魔法側↑",MP_NEW)
n("element_weave","element","#49 属性織り: 取得済みの属性1種類を追加弾に弱く乗せる(デッキの前の属性を優先)","追加弾の命中","-","-","属性効果↑",
  "REPORT §7ではHOSTのみ→12-03にJOINも有効(Multi_2026-12-03 §3-3)。"+MP_NEW)
n("recast","other","#50 再詠唱: 追加弾が外れて消えると、そのカードの次の発射待ちを少し短く","追加弾が外れて消えた時",GEN_AUTO,"-","短縮↑",MP_NEW)
