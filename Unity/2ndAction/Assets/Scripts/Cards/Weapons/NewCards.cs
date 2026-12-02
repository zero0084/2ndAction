using System.Collections.Generic;
using UnityEngine;

// 2026-12-01 カード200枚化(エステル案の新規50枚。名前/ID/図柄はエステルと決めた: Docs/Cards200_2026-12-01/estelle/names01.tsv)。
//  ここが新しい50枚の「表」と「数値」の唯一の置き場所:
//   ・表(Cards): ID/名前/レア度/マップ/分類/効果の種類(EffectType)/説明/効果の行/FINAL EVOLUTION の題と説明
//     → Editor/CardDatabaseBuilder(アセット)・Editor/CardBalanceV3(効果)・CardMapCategoryTable・FinalEvolutionTuning・CardBehaviorText・訳 が読む
//   ・数値(下の関数): Lv1 / Lv5 / Lv9 を直線でつなぐ(At)。FINAL EVOLUTION の間は Lv が 13 まで伸びる(増幅 13/9。同じ傾きのまま先へ)。
//     枚数・回数・上限は Cap で抑える(FE でも無限にしない)。
//  動きは CardWeapons(自動で撃つ/主攻撃に連動/回る刃)・CardShot(弾)・CardOrbit(回る刃)・CardDefense(被ダメージ)。
//  共通の決まり(依頼の共通ルール):
//   ・カードの弾/刃は「カードの追加攻撃」(elementProc)なので、ここから他のカードの追加攻撃・DOUBLE ATTACK・COMBO は出ない。
//     コピー(SPLIT PACT)からコピーは出ない・反射弾/属性から反射/属性はさらに出ない。
//   ・発射間隔の短縮は合計で元の 55% まで・0.6 秒より短くしない / 貫通は合計 5 まで / 探し直しは 3 回まで / 1人の弾は同時に 28 発まで。
//   ・敵がいない時は撃たない(待ちを溜めない: 準備ができた状態で待つだけ。1発ぶんより多く溜まらない)。
//   ・主攻撃だけの代償(SPLIT PACT の -10% / CASTING PACT の主攻撃の遅さ)はカードの弾には掛からない。
public static class NewCards
{
    public struct Card
    {
        public int no;
        public string id, name, nameJa;
        public int rarity; public CardMapCategory map; public CardCategory category; public ElementType element;
        public EffectType type;
        public string desc, behavior, feTitle, feDesc;
    }

    const CardMapCategory W = CardMapCategory.Wilderness, V = CardMapCategory.Cave, K = CardMapCategory.Sky, L = CardMapCategory.LastDungeon;
    const CardCategory A = CardCategory.Attack, D = CardCategory.Defense, M = CardCategory.Movement, R = CardCategory.Risk, X = CardCategory.Special;

    static Card C(int no, string id, string name, string nameJa, int rarity, CardMapCategory map, CardCategory cat, EffectType t, string desc, string behavior, string feTitle, string feDesc)
        => new Card { no = no, id = id, name = name, nameJa = nameJa, rarity = rarity, map = map, category = cat, element = ElementType.None, type = t, desc = desc, behavior = behavior, feTitle = feTitle, feDesc = feDesc };

    public static readonly Card[] Cards =
    {
        // ================================================================ 荒野街道(12)
        C(1, "follow_blade", "FOLLOW BLADE", "追撃剣", 1, W, A, EffectType.ChaseSwordLevel,
            "主攻撃を出すと、小さな剣が前へまっすぐ飛ぶ(攻撃1回に1本、0.45秒に1回まで)。SONIC BLADEの斬撃とは別の実体の剣で、PIERCE TUNINGなどの直進の補助が効く",
            "主攻撃で小剣 威力{0}・{1}秒に1回",
            "三連の追撃剣", "60秒間 小剣の左右に小さな剣が2本加わる(合計 約1.5倍)・威力も上がる"),
        C(2, "break_seal", "BREAK SEAL", "破勢の印", 1, W, A, EffectType.BreakSealLevel,
            "地上での主攻撃で、ボスのBREAKが溜まりやすくなる(+10%、Lv9で+30%)。空中の攻撃・カードの追加攻撃には効かない",
            "地上の主攻撃のBREAKの溜まり+{0}%",
            "砕けの大印", "60秒間 地上の主攻撃のBREAKの溜まりがさらに上がる"),
        C(3, "cruise_shot", "CRUISE SHOT", "巡行弾", 2, W, A, EffectType.CruiseShotLevel,
            "前方に敵がいる時、一定の間隔で前へまっすぐ弾を撃つ(主攻撃は要らない)。間隔は1.6秒(Lv9で1.0秒)",
            "{1}秒ごとに直進弾 威力{0}",
            "巡行の二連射", "60秒間 2発ずつ撃つ(合計 約1.5倍)・間隔も短くなる"),
        C(4, "crossfire", "CROSSFIRE", "交差砲火", 4, W, A, EffectType.CrossFireLevel,
            "前方に敵がいる時、一定の間隔で直進弾と追尾弾を1発ずつ撃つ。間隔は2.0秒(Lv9で1.4秒)",
            "{2}秒ごとに 直進弾 威力{0}+追尾弾 威力{1}",
            "十字砲火", "60秒間 両方の弾が強くなり、直進弾が敵を1体貫く"),
        C(5, "finish_mark", "FINISH MARK", "追い討ちの刻印", 1, W, A, EffectType.PursuitMarkLevel,
            "残りHPが少ない敵(30%以下、Lv9で40%以下)への主攻撃+15%(Lv9で+39%)",
            "HP{1}%以下の敵へ 主攻撃+{0}%",
            "止めの刻印", "60秒間 強化量と、対象になる残りHPの範囲が広がる"),
        C(6, "intercept_seal", "INTERCEPT SEAL", "迎撃の刻印", 1, W, A, EffectType.InterceptMarkLevel,
            "攻撃の動作中の敵(攻撃の判定が出ている間)への主攻撃+12%(Lv9で+36%)",
            "攻撃中の敵へ 主攻撃+{0}%",
            "迎撃の極み", "60秒間 強化が上がり、攻撃中のボスへのBREAKも+10%"),
        C(7, "crescent_gun", "CRESCENT GUN", "弧月砲", 2, W, A, EffectType.ArcCannonLevel,
            "前方に敵がいる時、一定の間隔で山なりの砲弾を撃ち、着弾した所で小さく爆発する。間隔は2.4秒(Lv9で1.8秒)",
            "{2}秒ごとに砲弾 爆発 威力{0}・半径{1}m",
            "満月砲", "60秒間 爆発の範囲と威力が上がる"),
        C(8, "siege_pact", "SIEGE PACT", "重砲の契約", 3, W, R, EffectType.HeavyGunPactLevel,
            "【契約】カードの直進弾・砲弾・往復の刃の威力+20%(Lv9で+50%)・貫通+1(Lv9で+2)。代わりにそれらの発射の間隔が25%長くなる",
            "直進/砲弾/往復の威力+{0}%・貫通+{1}・間隔+25%",
            "攻城の契約", "60秒間 威力がさらに上がり、貫いた後の威力の落ち方がゆるくなる"),
        C(9, "vanguard_charm", "VANGUARD CHARM", "先陣の護符", 1, W, D, EffectType.VanguardCharmLevel,
            "主攻撃を当てた敵から受ける体当たり・近接攻撃のダメージを、2秒間(Lv9で3秒間)15%(Lv9で35%)軽くする",
            "当てた敵からの接触/近接 {1}秒 -{0}%",
            "先陣の盾", "60秒間 軽くする量と時間が上がる"),
        C(10, "herd_splitter", "HERD SPLITTER", "群れの抜け道", 2, W, X, EffectType.HordePathLevel,
            "主攻撃で雑魚を倒すと、近くの雑魚(2.0m、Lv9で3.0m)を最大2体(Lv9で4体)小さく押しのける(ダメージなし)。ボス・押されない敵・イベントの敵には効かない",
            "撃破で半径{0}mの雑魚を{1}体まで押しのける",
            "群れ割り", "60秒間 押しのける範囲と数が上がる"),
        C(11, "combo_echo", "COMBO ECHO", "連撃の余韻", 1, W, A, EffectType.ComboLingerLevel,
            "連続ヒットが途切れるまでの猶予+0.3秒(Lv9で+0.9秒)。コンボの数や倍率そのものは増えない。カードの追加攻撃の命中は連続ヒットに数えない",
            "連続ヒットの猶予+{0}秒",
            "響き続ける連撃", "60秒間 猶予がさらに延びる"),
        C(12, "pierce_tuning", "PIERCE TUNING", "貫通の手入れ", 1, W, A, EffectType.PierceKitLevel,
            "新しいカードの直進弾・直進の剣(FOLLOW BLADE/CRUISE SHOT/CROSSFIREの直進弾/BLOODFROST)が敵をさらに1体(Lv5で2体、Lv9で3体)貫く。単独では攻撃しない",
            "カードの直進弾の貫通+{0}",
            "研ぎ澄ました貫通", "60秒間 貫通がさらに+1"),

        // ================================================================ 自然洞窟(12)
        C(13, "guard_ring", "GUARD RING", "護輪刃", 1, V, A, EffectType.GuardRingLevel,
            "周りを回る刃(Lv1〜4で1枚、Lv5〜9で2枚)。同じ敵へは0.5秒に1回まで当たる",
            "回る刃{1}枚 威力{0}",
            "四重の輪刃", "60秒間 刃が4枚になり、威力も上がる"),
        C(14, "shot_ward", "SHOT WARD", "矢除けの結晶", 1, V, D, EffectType.ArrowWardLevel,
            "敵の飛び道具(弾・火球)から受けるダメージ-10%(Lv9で-30%)。体当たり・近接・障害物には効かない",
            "敵の飛び道具のダメージ-{0}%",
            "弾除けの結晶壁", "60秒間 軽くする量が上がる"),
        C(15, "steel_cage", "STEEL CAGE", "鋼刃の檻", 3, V, R, EffectType.SteelCagePactLevel,
            "【契約】強い回る刃3枚。代わりに最大HPのハートを1つ封印する",
            "回る刃3枚 威力{0}・ハート1つ封印",
            "鋼の檻", "60秒間 刃が5枚になり、威力も上がる"),
        C(16, "ward_orbit", "WARD ORBIT", "守護の軌道", 4, V, D, EffectType.GuardOrbitLevel,
            "回る刃2枚。さらに一定の間隔(6秒、Lv9で4秒)で、近くの壊せる敵の弾を1発消す(Shieldとは別。消せない弾・死神の特別な弾は消さない)",
            "回る刃2枚 威力{0}・{1}秒ごとに敵の弾を1発消す",
            "守護の結晶", "60秒間 弾を消す間隔が短くなり、消した弾は弱い追尾の結晶になって飛ぶ"),
        C(17, "echo_crystal", "ECHO CRYSTAL", "反響晶", 2, V, A, EffectType.EchoCrystalLevel,
            "前方に敵がいる時、一定の間隔で結晶の弾を撃つ。当たると近くの別の敵へ1回跳ねる(跳ねた後は威力70%)。間隔は1.8秒(Lv9で1.2秒)",
            "{1}秒ごとに結晶 威力{0}・{2}回跳ねる",
            "共鳴晶", "60秒間 跳ねる回数+1"),
        C(18, "bloodfrost", "BLOODFROST", "血霜の槍", 4, V, A, EffectType.BloodFrostLanceLevel,
            "前方に敵がいる時、一定の間隔で槍を撃ち、当たった敵を冷やし(遅く)出血させる。敵を1体貫く。間隔は2.6秒(Lv9で1.8秒)",
            "{1}秒ごとに槍 威力{0}・冷え+出血",
            "血氷の大槍", "60秒間 槍の威力と冷え/出血が強くなる"),
        C(19, "ground_anchor", "GROUND ANCHOR", "踏ん張り", 1, V, D, EffectType.BraceLevel,
            "地上で被弾した時に押し戻される距離-25%(Lv9で-65%)。Lv5からは立て直しも早い(Lv9で-20%)。ダメージは変わらない",
            "地上の被弾の押し戻し-{0}%・立て直し-{1}%",
            "不動の錨", "60秒間 押し戻しをさらに抑え、立て直しも早い"),
        C(20, "impact_charm", "IMPACT CHARM", "耐衝の護符", 1, V, D, EffectType.ImpactCharmLevel,
            "壁・障害物・天井の針にぶつかった時のダメージ-20%(Lv9で-50%)。敵の攻撃・落下には効かない",
            "壁/障害物のダメージ-{0}%",
            "衝撃の護り", "60秒間 軽くする量が上がる"),
        C(21, "sealed_armor", "SEALED ARMOR", "封血の鎧", 3, V, R, EffectType.SealedArmorPactLevel,
            "【契約】最大HP+ハート1つ(Lv4で2つ、Lv7で3つ)・受けるダメージ-8%(Lv9で-16%)。代わりに受ける回復が30%少なくなる",
            "受けるダメージ-{0}%・回復-30%",
            "封じられた心臓", "60秒間 最大HPと軽くする量が上がる(終われば戻る)"),
        C(22, "mirror_shield", "MIRROR SHIELD", "鏡盾", 4, V, D, EffectType.MirrorShieldLevel,
            "Shieldを1つ持てる(最大3まで)。Shieldで敵の弾を防ぐと、弱い反射弾で近くの敵へ撃ち返す(1秒に1回まで)",
            "Shield+1・防いだ弾を撃ち返す 威力{0}",
            "鏡の城壁", "60秒間 反射弾の威力と追尾が上がる"),
        C(23, "crystal_moon", "CRYSTAL MOON", "結晶の衛星", 4, V, D, EffectType.CrystalSatelliteLevel,
            "弱い結晶が1つ周りを回る。Shieldで防ぐと結晶が光り、次の主攻撃の命中1回が強くなって小さな衝撃が出る(貯めは1回分まで)",
            "回る結晶 威力{0}・Shieldで防ぐと次の主攻撃+{1}%と衝撃",
            "満ちる月晶", "60秒間 結晶と、防いだ後の一撃が強くなる"),
        C(24, "orbit_pact", "ORBIT PACT", "密環の契約", 3, V, R, EffectType.TightRingPactLevel,
            "【契約】回る刃の威力+20%(Lv9で+50%)・同じ敵へ当たる間隔が短くなる(0.5秒→0.375秒)。代わりに回る半径が20%小さくなる",
            "回る刃の威力+{0}%・当たる間隔-25%・半径-20%",
            "密環の極み", "60秒間 回る刃の威力がさらに上がる(狭い軌道のまま)"),

        // ================================================================ 天空回廊(13)
        C(25, "guiding_light", "GUIDING LIGHT", "導きの矢", 1, K, A, EffectType.GuidingArrowLevel,
            "主攻撃を出すと、敵を追いかける光の弾が飛ぶ(攻撃1回に1発、0.5秒に1回まで)",
            "主攻撃で追尾弾 威力{0}・{1}秒に1回",
            "導きの双光", "60秒間 2発ずつ飛ぶ(合計 約1.5倍)"),
        C(26, "wind_reader", "WIND READER", "風読み", 1, K, A, EffectType.WindReadingLevel,
            "カードの追尾弾が曲がりやすくなる(+25%、Lv9で+65%)。単独では攻撃しない",
            "カードの追尾弾の曲がりやすさ+{0}%",
            "風を読む者", "60秒間 さらに曲がりやすくなる"),
        C(27, "familiar_pact", "FAMILIAR PACT", "契約の使い魔", 3, K, R, EffectType.FamiliarPactLevel,
            "【契約】使い魔がついてきて、一定の間隔で追尾魔法を2発撃つ。間隔は2.4秒(Lv9で1.6秒)。代わりに最大HPのハートを1つ封印する",
            "{1}秒ごとに追尾魔法2発 威力{0}・ハート1つ封印",
            "使い魔の群舞", "60秒間 3発ずつ撃つ"),
        C(28, "seeker_wings", "SEEKER WINGS", "翔導の翼", 4, K, M, EffectType.GuidingWingsLevel,
            "空中ジャンプ+1。空中で主攻撃を出すと追尾魔法が飛ぶ(0.6秒に1回まで)",
            "空中ジャンプ+1・空中の主攻撃で追尾魔法 威力{0}",
            "天翔の導き", "60秒間 空中ジャンプが増え、追尾魔法が2発になる"),
        C(29, "range_mark", "RANGE MARK", "遠撃の刻印", 1, K, A, EffectType.FarStrikeLevel,
            "3.5m以上離れた敵への攻撃+8%(Lv9で+24%)。飛び道具のキャラとカードの弾で効きやすい",
            "3.5m以上離れた敵へ+{0}%",
            "千里の刻印", "60秒間 強化量が上がる"),
        C(30, "return_blade", "RETURN BLADE", "往還の刃", 2, K, A, EffectType.ReturnBladeLevel,
            "前方に敵がいる時、一定の間隔で刃を前へ投げる。刃はプレイヤーの所へ戻り、行きと帰りで1回ずつ当たる。間隔は2.2秒(Lv9で1.6秒)",
            "{1}秒ごとに往復の刃 威力{0}(行き/帰り)",
            "大往還", "60秒間 刃が大きくなり、帰りが強くなる"),
        C(31, "star_rain", "STAR RAIN", "星屑雨", 2, K, A, EffectType.StardustRainLevel,
            "前方に敵がいる時、一定の間隔で敵のいる辺りへ光の矢を数本降らせる。3本(Lv5で4本、Lv9で5本)。間隔は3.0秒(Lv9で2.2秒)",
            "{2}秒ごとに光の矢{1}本 威力{0}",
            "流星群", "60秒間 本数と範囲が増える"),
        C(32, "dive_ward", "DIVE WARD", "急降下の護り", 1, K, D, EffectType.DiveGuardLevel,
            "下攻撃で降りている間、敵の攻撃のダメージ-25%(Lv9で-55%)",
            "下攻撃の降下中 敵の攻撃-{0}%",
            "降下の聖盾", "60秒間 軽くする量が上がり、着地の直後(0.5秒)まで続く"),
        C(33, "aegis_wings", "AEGIS WINGS", "護身の翼", 4, K, M, EffectType.WardingWingsLevel,
            "空中ジャンプ+1。地面を離れた後、空中で最初に受けるダメージ-30%(Lv9で-60%)。着地すると準備し直す",
            "空中ジャンプ+1・離陸後の最初の空中の被弾-{0}%",
            "守りの翼", "60秒間 空中ジャンプが増え、軽くする量も上がる"),
        C(34, "tailwind", "TAILWIND", "追い風の射程", 1, K, A, EffectType.TailwindRangeLevel,
            "カードの弾(直進/追尾/砲弾/往復)の飛ぶ距離+15%(Lv9で+45%)。単独では攻撃しない",
            "カードの弾の飛距離+{0}%",
            "大追い風", "60秒間 飛距離がさらに延びる"),
        C(35, "landing_wings", "LANDING WINGS", "帰着の翼", 4, K, M, EffectType.HomecomingWingsLevel,
            "空中ジャンプ+1。空中で攻撃を当ててから着地すると、2秒以内の次の地上の主攻撃でボスのBREAKが+20%(Lv9で+50%)溜まる",
            "空中ジャンプ+1・空中で当てて着地 → 次の地上の主攻撃のBREAK+{0}%",
            "帰着の衝撃", "60秒間 空中ジャンプが増え、着地の後の一撃で小さな衝撃も出る"),
        C(36, "leap_pact", "LEAP PACT", "跳躍の契約", 3, K, R, EffectType.LeapPactLevel,
            "【契約】空中ジャンプ+1(Lv4で+2、Lv7で+3)・空中での攻撃の範囲+10%(Lv9で+30%)。代わりに最大HPのハートを1つ封印する",
            "空中ジャンプ+{1}・空中の攻撃範囲+{0}%・ハート1つ封印",
            "天への契約", "60秒間 空中ジャンプと空中の攻撃範囲が上がる"),
        C(37, "cruise_cast", "CRUISE CAST", "巡航詠唱", 4, K, A, EffectType.CruiseChantLevel,
            "自動で撃つカードの発射の間隔-8%(Lv9で-20%)・飛ぶ距離+10%(Lv9で+30%)。単独では攻撃しない",
            "自動のカードの間隔-{0}%・飛距離+{1}%",
            "永劫の詠唱", "60秒間 間隔がさらに短くなる(短縮の合計の上限は変わらない)"),

        // ================================================================ 終焉ノ路(13)
        C(38, "arcane_lantern", "ARCANE LANTERN", "魔導灯", 1, L, A, EffectType.ArcaneLampLevel,
            "前方に敵がいる時、一定の間隔で敵を追いかける魔法の球を撃つ(主攻撃は要らない)。間隔は1.8秒(Lv9で1.2秒)",
            "{1}秒ごとに追尾の魔法球 威力{0}",
            "双子の魔導灯", "60秒間 2発ずつ撃つ(合計 約1.5倍)"),
        C(39, "focus_mark", "FOCUS MARK", "集束の刻印", 1, L, A, EffectType.FocusMarkLevel,
            "主攻撃を当てた敵に3秒(Lv9で5秒)印を付ける。カードの追尾弾は印の敵を先に狙い、印の敵へのカードの弾+10%(Lv9で+30%)",
            "主攻撃で{1}秒の印・印の敵へカードの弾+{0}%",
            "絶対照準", "60秒間 印が長く、印の敵への威力も上がる"),
        C(40, "split_pact", "SPLIT PACT", "分裂の契約", 3, L, R, EffectType.SplitPactLevel,
            "【契約】カードの直進弾・追尾弾が、威力40%(Lv9で60%)の小さな分身を1発出す(分身からは出ない。回る刃は分身しない)。代わりに主攻撃の威力-10%(カードの弾は下がらない)",
            "カードの弾に分身1発 威力{0}%・主攻撃-10%",
            "多重分裂", "60秒間 分身が2発になる(分身の合計には上限)"),
        C(41, "sword_array", "SWORD ARRAY", "魔剣陣", 4, L, A, EffectType.SwordArrayLevel,
            "剣2本が周りを回り、一定の間隔(3.0秒、Lv9で2.0秒)で1本を近くの敵へ撃ち出す。撃った剣は1秒で戻る",
            "回る剣2本 威力{0}・{2}秒ごとに追尾の剣 威力{1}",
            "千剣陣", "60秒間 回る剣が4本、撃ち出しが2本になる"),
        C(42, "shadow_spike", "SHADOW SPIKE", "影杭", 2, L, A, EffectType.ShadowStakeLevel,
            "主攻撃を当てた敵に影の印を付け、少し後に頭上から黒い剣が落ちる。1.2秒(Lv9で0.8秒)に1回",
            "主攻撃の印 → 影の剣 威力{0}・{1}秒に1回",
            "影の大杭", "60秒間 剣が大きくなり、落ちた所の周りに小さな衝撃"),
        C(43, "convergence", "CONVERGENCE", "集中砲火", 4, L, A, EffectType.FocusFireLevel,
            "同じ敵へ1秒の間に、別々の2種類のカードの追加攻撃が当たると、追撃が1回出る(同じ敵へは1.5秒に1回。この追撃は数えない)",
            "2種類のカードの弾が重なると追撃 威力{0}",
            "収束点", "60秒間 追撃が小さな範囲の攻撃になる"),
        C(44, "synergy_blade", "SYNERGY BLADE", "相乗の刃", 4, L, A, EffectType.SynergyEdgeLevel,
            "同じ敵へ1.5秒の間に主攻撃とカードの追加攻撃の両方が当たると、次の主攻撃の命中1回+25%(Lv9で+55%)(貯めは1回分まで)",
            "主攻撃とカードの弾の連携 → 次の主攻撃+{0}%",
            "共鳴の刃", "60秒間 強化が上がり、ボスのBREAKも溜まる"),
        C(45, "deflect_pact", "DEFLECT PACT", "偏向の契約", 3, L, R, EffectType.DeflectPactLevel,
            "【契約】敵の飛び道具のダメージ-15%(Lv9で-35%)・飛び道具でのけぞる距離も短くなる。代わりに敵の体当たりのダメージ+20%",
            "飛び道具-{0}%・体当たり+20%",
            "偏向の極み", "60秒間 飛び道具の軽減が上がる"),
        C(46, "arcane_armor", "ARCANE ARMOR", "魔弾装甲", 4, L, D, EffectType.ArcaneArmorLevel,
            "カードの弾を12回(Lv9で8回)当てると装甲が1つたまり、次に受ける敵の攻撃のダメージ-40%(Lv9で-70%)(装甲は1つまで・使った後3秒は貯まらない)",
            "カードの弾{1}回で装甲 → 次の被弾-{0}%",
            "魔弾の城", "60秒間 装甲の軽減が上がる"),
        C(47, "retarget_seal", "RETARGET SEAL", "帰刃の印", 1, L, A, EffectType.RecallMarkLevel,
            "カードの追尾弾の狙った敵が先に倒れた時、別の敵を探し直す(1回、Lv5で2回)",
            "追尾弾の探し直し{0}回",
            "帰還の印", "60秒間 探し直しの回数+1"),
        C(48, "casting_pact", "CASTING PACT", "対価の詠唱", 3, L, R, EffectType.PriceChantLevel,
            "【契約】自動で撃つカードの威力+15%(Lv9で+35%)・間隔-10%(Lv9で-20%)。代わりに主攻撃の攻撃速度-12%",
            "自動のカードの威力+{0}%・間隔-{1}%・主攻撃の速さ-12%",
            "詠唱の対価", "60秒間 自動のカードの威力がさらに上がる"),
        C(49, "element_weave", "ELEMENT WEAVE", "属性織り", 4, L, X, EffectType.ElementWeaveLevel,
            "カードの弾に、持っている属性1種類を弱く乗せる(デッキで前にある属性カードを優先。確率25%、Lv9で55%)。選ばれた属性は弾の色と詳細で分かる",
            "カードの弾に属性({1})確率{0}%",
            "七色の織り糸", "60秒間 属性が乗る確率が上がる"),
        C(50, "recast", "RECAST", "再詠唱", 2, L, X, EffectType.RecastLevel,
            "カードの弾が敵に当たらずに消えると、そのカードの次の発射までの待ちが15%(Lv9で35%)短くなる(分身は数えない・間隔の下限は変わらない)",
            "外れた弾 → 次の発射の待ち-{0}%",
            "連続詠唱", "60秒間 短くなる量が上がる"),
    };

    // ---------------------------------------------------------------- 引き
    static Dictionary<string, Card> byId;
    static Dictionary<EffectType, Card> byType;
    public static bool Has(string id) { Index(); return id != null && byId.ContainsKey(id); }
    public static Card Find(string id) { Index(); return id != null && byId.TryGetValue(id, out var c) ? c : default; }
    public static bool IsNewType(EffectType t) { Index(); return byType.ContainsKey(t); }
    public static Card ByType(EffectType t) { Index(); return byType.TryGetValue(t, out var c) ? c : default; }
    static void Index()
    {
        if (byId != null) return;
        byId = new Dictionary<string, Card>(); byType = new Dictionary<EffectType, Card>();
        foreach (var c in Cards) { byId[c.id] = c; byType[c.type] = c; }
    }
    static string[] ids;
    public static string[] Ids { get { if (ids == null) { ids = new string[Cards.Length]; for (int i = 0; i < Cards.Length; i++) ids[i] = Cards[i].id; } return ids; } }

    // 解放の距離(BEST)とガチャの段階(マップ専用カードと同じ決まり: ★1〜2 = 0m / ★3 = 5km / ★4 = 20km)
    public static float UnlockOf(int rarity) => LocCardMap.UnlockOf(rarity);
    public static int StageOf(int rarity) => LocCardMap.StageOf(rarity);

    // カードの効果(アセット)。主の Lv の効果 + 既存の種類の効果(ジャンプ/封印/Shield/最大HP/主攻撃の速さ)
    public static List<CardEffect> EffectsFor(string id)
    {
        var c = Find(id);
        var l = new List<CardEffect> { new CardEffect { type = c.type, value = 1f, scaling = CardScaling.PerLevel } };
        void Add(EffectType t, float v, CardScaling s) => l.Add(new CardEffect { type = t, value = v, scaling = s });
        switch (id)
        {
            case "steel_cage": case "familiar_pact": Add(EffectType.SacrificeHearts, 1f, CardScaling.Once); break;
            case "leap_pact": Add(EffectType.SacrificeHearts, 1f, CardScaling.Once); Add(EffectType.JumpCount, 1f, CardScaling.Once); Add(EffectType.JumpCount, 1f, CardScaling.After3); break;
            case "sealed_armor": Add(EffectType.MaxHpHearts, 1f, CardScaling.Every3); break;
            case "mirror_shield": Add(EffectType.ShieldCapacity, 1f, CardScaling.Once); break;
            case "seeker_wings": case "aegis_wings": case "landing_wings": Add(EffectType.JumpCount, 1f, CardScaling.Once); break;
            case "casting_pact": Add(EffectType.MainAttackSpeedPct, -0.12f, CardScaling.Once); break;
        }
        return l;
    }

    // ================================================================ Lv と数値
    // FINAL EVOLUTION の増幅(13/9)で Lv は 13 まで。Lv13 は「Lv5→9 と同じ傾きでもう4Lv分」
    public const int MaxLv = 13;
    public const float FeAmplify = 13f / 9f;
    public static int Lv(EffectType t)
    {
        var gm = GameManager.Instance;
        return gm != null ? Mathf.Clamp(Mathf.RoundToInt(gm.Card.Get(t)), 0, MaxLv) : 0;
    }
    public static bool Fe(string id) => FinalEvolution.IsActive(id);
    public static float At(int lv, float a, float b, float c)
    {
        lv = Mathf.Clamp(lv, 1, MaxLv);
        return lv <= 5 ? a + (b - a) * (lv - 1) / 4f : b + (c - b) * (lv - 5) / 4f;
    }
    public static int Steps(int lv, int a, int b, int c) => Mathf.FloorToInt(At(lv, a, b, c) + 1e-4f);

    // ---- 共通の上限
    public const float IntervalFloorSeconds = 0.6f;
    public const float IntervalMinScale = 0.55f;
    public const int PierceCap = 5, RetargetCap = 3, LiveShotCap = 28;
    public const float StraightRange = 10f, HomingRange = 12f, SeekAhead = 13f;

    // ---- 荒野街道
    public static float FollowPower(int lv) => At(lv, 0.30f, 0.46f, 0.62f);
    public const float FollowCooldown = 0.45f;
    public static float BreakSeal(int lv) => At(lv, 0.10f, 0.20f, 0.30f);
    public static float CruisePower(int lv) => At(lv, 0.35f, 0.55f, 0.75f);
    public static float CruiseInterval(int lv) => At(lv, 1.6f, 1.3f, 1.0f);
    public static float CrossStraight(int lv) => At(lv, 0.45f, 0.65f, 0.85f);
    public static float CrossHoming(int lv) => At(lv, 0.40f, 0.58f, 0.76f);
    public static float CrossInterval(int lv) => At(lv, 2.0f, 1.7f, 1.4f);
    public static float FinishPct(int lv) => At(lv, 0.15f, 0.27f, 0.39f);
    public static float FinishHp(int lv) => Mathf.Min(0.5f, At(lv, 0.30f, 0.35f, 0.40f));
    public static float InterceptPct(int lv) => At(lv, 0.12f, 0.24f, 0.36f);
    public static float ArcPower(int lv) => At(lv, 0.50f, 0.75f, 1.00f);
    public static float ArcRadius(int lv) => Mathf.Min(2.6f, At(lv, 1.4f, 1.7f, 2.0f));
    public static float ArcInterval(int lv) => At(lv, 2.4f, 2.1f, 1.8f);
    public static float SiegePower(int lv) => At(lv, 0.20f, 0.35f, 0.50f);
    public static int SiegePierce(int lv) => lv >= 9 ? 2 : 1;
    public const float SiegeIntervalMul = 1.25f;
    public static float VanguardReduce(int lv) => Mathf.Min(0.5f, At(lv, 0.15f, 0.25f, 0.35f));
    public static float VanguardSeconds(int lv) => At(lv, 2.0f, 2.5f, 3.0f);
    public static float HerdRadius(int lv) => Mathf.Min(3.8f, At(lv, 2.0f, 2.5f, 3.0f));
    public static int HerdCount(int lv) => Mathf.Min(6, Steps(lv, 2, 3, 4));
    public const float HerdPush = 1.2f;
    public static float ComboEcho(int lv) => Mathf.Min(1.5f, At(lv, 0.3f, 0.6f, 0.9f));
    public static int PierceTuning(int lv) => Mathf.Min(4, Steps(lv, 1, 2, 3));

    // ---- 自然洞窟
    public static float RingPower(int lv) => At(lv, 0.20f, 0.30f, 0.40f);
    public static int RingBlades(int lv) => lv >= 5 ? 2 : 1;
    public const float OrbitHitInterval = 0.5f, OrbitRadius = 1.6f;
    public static float ShotWard(int lv) => Mathf.Min(0.45f, At(lv, 0.10f, 0.20f, 0.30f));
    // 2026-12-02 マスター/エステル: 序盤を弱く(威力 Lv1 8→5 / Lv5 11→9 / Lv9 14 のまま)。
    //  FINAL EVOLUTION(Lv9 より上)は変えない: Lv9 から先は以前と同じ傾き(4 Lv で +0.15)で Lv13 相当 = 0.85(威力17)のまま
    public static float CagePower(int lv) => lv <= 9 ? At(lv, 0.25f, 0.45f, 0.70f) : 0.70f + 0.0375f * (Mathf.Min(lv, MaxLv) - 9);
    public static float WardOrbitPower(int lv) => At(lv, 0.25f, 0.35f, 0.45f);
    public static float WardOrbitInterval(int lv) => Mathf.Max(3f, At(lv, 6f, 5f, 4f));
    public const float WardOrbitReach = 2.4f;
    public static float EchoPower(int lv) => At(lv, 0.40f, 0.60f, 0.80f);
    public static float EchoInterval(int lv) => At(lv, 1.8f, 1.5f, 1.2f);
    public static int EchoBounces(bool fe) => fe ? 2 : 1;
    public const float EchoBounceRange = 5f, EchoBounceMul = 0.7f;
    public static float LancePower(int lv) => At(lv, 0.45f, 0.70f, 0.95f);
    public static float LanceInterval(int lv) => At(lv, 2.6f, 2.2f, 1.8f);
    public static float LanceChill(int lv) => Mathf.Min(0.45f, At(lv, 0.20f, 0.25f, 0.30f));
    public static float LanceBleedDps(int lv) => At(lv, 3f, 5f, 7f);
    public static float AnchorKnock(int lv) => Mathf.Min(0.85f, At(lv, 0.25f, 0.45f, 0.65f));
    public static float AnchorRecover(int lv) => Mathf.Clamp(At(lv, 0f, 0.10f, 0.20f), 0f, 0.35f);
    public static float ImpactCharm(int lv) => Mathf.Min(0.6f, At(lv, 0.20f, 0.35f, 0.50f));
    public static float SealedReduce(int lv) => Mathf.Min(0.24f, At(lv, 0.08f, 0.12f, 0.16f));
    public const float SealedHealMul = 0.7f;
    public static float MirrorPower(int lv) => At(lv, 0.50f, 0.75f, 1.00f);
    public static float MoonPower(int lv) => At(lv, 0.15f, 0.22f, 0.30f);
    public static float MoonCharge(int lv) => At(lv, 0.50f, 0.75f, 1.00f);
    public const float MoonShockRadius = 1.5f, MoonShockPower = 0.4f;
    public static float TightPower(int lv) => At(lv, 0.20f, 0.35f, 0.50f);
    public const float TightIntervalMul = 0.75f, TightRadiusMul = 0.8f;

    // ---- 天空回廊
    public static float GuidingPower(int lv) => At(lv, 0.28f, 0.42f, 0.56f);
    public const float GuidingCooldown = 0.5f;
    public static float WindReader(int lv) => At(lv, 0.25f, 0.45f, 0.65f);
    public static float FamiliarPower(int lv) => At(lv, 0.30f, 0.45f, 0.60f);
    public static float FamiliarInterval(int lv) => At(lv, 2.4f, 2.0f, 1.6f);
    public static float SeekerPower(int lv) => At(lv, 0.30f, 0.45f, 0.60f);
    public const float SeekerCooldown = 0.6f;
    public static float RangeMark(int lv) => At(lv, 0.08f, 0.16f, 0.24f);
    public const float RangeMarkMeters = 3.5f;
    public static float ReturnPower(int lv) => At(lv, 0.45f, 0.65f, 0.85f);
    public static float ReturnInterval(int lv) => At(lv, 2.2f, 1.9f, 1.6f);
    public static float StarPower(int lv) => At(lv, 0.25f, 0.33f, 0.41f);
    public static int StarCount(int lv) => Mathf.Min(7, Steps(lv, 3, 4, 5));
    public static float StarInterval(int lv) => At(lv, 3.0f, 2.6f, 2.2f);
    public static float DiveWard(int lv) => Mathf.Min(0.7f, At(lv, 0.25f, 0.40f, 0.55f));
    public static float AegisWings(int lv) => Mathf.Min(0.75f, At(lv, 0.30f, 0.45f, 0.60f));
    public static float Tailwind(int lv) => Mathf.Min(0.7f, At(lv, 0.15f, 0.30f, 0.45f));
    public static float LandingBreak(int lv) => At(lv, 0.20f, 0.35f, 0.50f);
    public const float LandingWindow = 2f;
    public static float LeapRange(int lv) => Mathf.Min(0.45f, At(lv, 0.10f, 0.20f, 0.30f));
    public static float CruiseCastInterval(int lv) => Mathf.Min(0.3f, At(lv, 0.08f, 0.14f, 0.20f));
    public static float CruiseCastRange(int lv) => Mathf.Min(0.45f, At(lv, 0.10f, 0.20f, 0.30f));

    // ---- 終焉ノ路
    public static float LanternPower(int lv) => At(lv, 0.35f, 0.55f, 0.75f);
    public static float LanternInterval(int lv) => At(lv, 1.8f, 1.5f, 1.2f);
    public static float FocusPct(int lv) => At(lv, 0.10f, 0.20f, 0.30f);
    public static float FocusSeconds(int lv) => At(lv, 3f, 4f, 5f);
    public static float SplitPower(int lv) => Mathf.Min(0.75f, At(lv, 0.40f, 0.50f, 0.60f));
    public const float SplitMainMul = 0.9f;
    public static float ArrayOrbitPower(int lv) => At(lv, 0.25f, 0.35f, 0.45f);
    public static float ArrayLaunchPower(int lv) => At(lv, 0.50f, 0.70f, 0.90f);
    public static float ArrayInterval(int lv) => Mathf.Max(1.4f, At(lv, 3.0f, 2.5f, 2.0f));
    public static float SpikePower(int lv) => At(lv, 0.60f, 0.90f, 1.20f);
    public static float SpikeCooldown(int lv) => Mathf.Max(0.6f, At(lv, 1.2f, 1.0f, 0.8f));
    public static float ConvergePower(int lv) => At(lv, 0.50f, 0.75f, 1.00f);
    public const float ConvergeWindow = 1.0f, ConvergeCooldown = 1.5f;
    public static float SynergyPct(int lv) => At(lv, 0.25f, 0.40f, 0.55f);
    public const float SynergyWindow = 1.5f;
    public static float DeflectReduce(int lv) => Mathf.Min(0.5f, At(lv, 0.15f, 0.25f, 0.35f));
    public const float DeflectContactMul = 1.2f;
    public static int ArmorHits(int lv) => Mathf.Max(6, Mathf.RoundToInt(At(lv, 12f, 10f, 8f)));
    public static float ArmorReduce(int lv) => Mathf.Min(0.8f, At(lv, 0.40f, 0.55f, 0.70f));
    public const float ArmorCooldown = 3f;
    public static int Retargets(int lv) => Mathf.Min(RetargetCap, lv >= 5 ? 2 : 1);
    public static float CastingPower(int lv) => At(lv, 0.15f, 0.25f, 0.35f);
    public static float CastingInterval(int lv) => Mathf.Min(0.25f, At(lv, 0.10f, 0.15f, 0.20f));
    public static float WeaveChance(int lv) => Mathf.Min(0.75f, At(lv, 0.25f, 0.40f, 0.55f));
    public static float Recast(int lv) => Mathf.Min(0.5f, At(lv, 0.15f, 0.25f, 0.35f));

    // 被ダメージの軽減の合計の上限(新しいカードどうしを重ねても完全な無敵にならない。1点は必ず通る)
    public const float ReduceCap = 0.6f;

    // ================================================================ 効果の行(カード詳細の Lv ごと。CardBehaviorText から)
    static string P(float k) => Mathf.RoundToInt(20f * k).ToString();
    static string Pc(float v) => Mathf.RoundToInt(v * 100f).ToString();
    static string S(float v) => v.ToString("0.##");
    public static string Describe(EffectType t, int lv)
    {
        var c = ByType(t);
        if (string.IsNullOrEmpty(c.id)) return "";
        return Loc.Src(c.behavior, Args(t, lv));
    }

    // 効果の行の差し込み値(試験: 訳した行が英語の型へ直接差し込んだ物と同じか)
    public static string[] Args(EffectType t, int lv)
    {
        var c = ByType(t);
        if (string.IsNullOrEmpty(c.id)) return new string[0];
        lv = Mathf.Clamp(lv, 1, 9);
        string[] a;
        switch (c.id)
        {
            case "follow_blade": a = new[] { P(FollowPower(lv)), S(FollowCooldown) }; break;
            case "break_seal": a = new[] { Pc(BreakSeal(lv)) }; break;
            case "cruise_shot": a = new[] { P(CruisePower(lv)), S(CruiseInterval(lv)) }; break;
            case "crossfire": a = new[] { P(CrossStraight(lv)), P(CrossHoming(lv)), S(CrossInterval(lv)) }; break;
            case "finish_mark": a = new[] { Pc(FinishPct(lv)), Pc(FinishHp(lv)) }; break;
            case "intercept_seal": a = new[] { Pc(InterceptPct(lv)) }; break;
            case "crescent_gun": a = new[] { P(ArcPower(lv)), S(ArcRadius(lv)), S(ArcInterval(lv)) }; break;
            case "siege_pact": a = new[] { Pc(SiegePower(lv)), SiegePierce(lv).ToString() }; break;
            case "vanguard_charm": a = new[] { Pc(VanguardReduce(lv)), S(VanguardSeconds(lv)) }; break;
            case "herd_splitter": a = new[] { S(HerdRadius(lv)), HerdCount(lv).ToString() }; break;
            case "combo_echo": a = new[] { S(ComboEcho(lv)) }; break;
            case "pierce_tuning": a = new[] { PierceTuning(lv).ToString() }; break;
            case "guard_ring": a = new[] { P(RingPower(lv)), RingBlades(lv).ToString() }; break;
            case "shot_ward": a = new[] { Pc(ShotWard(lv)) }; break;
            case "steel_cage": a = new[] { P(CagePower(lv)) }; break;
            case "ward_orbit": a = new[] { P(WardOrbitPower(lv)), S(WardOrbitInterval(lv)) }; break;
            case "echo_crystal": a = new[] { P(EchoPower(lv)), S(EchoInterval(lv)), EchoBounces(false).ToString() }; break;
            case "bloodfrost": a = new[] { P(LancePower(lv)), S(LanceInterval(lv)) }; break;
            case "ground_anchor": a = new[] { Pc(AnchorKnock(lv)), Pc(AnchorRecover(lv)) }; break;
            case "impact_charm": a = new[] { Pc(ImpactCharm(lv)) }; break;
            case "sealed_armor": a = new[] { Pc(SealedReduce(lv)) }; break;
            case "mirror_shield": a = new[] { P(MirrorPower(lv)) }; break;
            case "crystal_moon": a = new[] { P(MoonPower(lv)), Pc(MoonCharge(lv)) }; break;
            case "orbit_pact": a = new[] { Pc(TightPower(lv)) }; break;
            case "guiding_light": a = new[] { P(GuidingPower(lv)), S(GuidingCooldown) }; break;
            case "wind_reader": a = new[] { Pc(WindReader(lv)) }; break;
            case "familiar_pact": a = new[] { P(FamiliarPower(lv)), S(FamiliarInterval(lv)) }; break;
            case "seeker_wings": a = new[] { P(SeekerPower(lv)) }; break;
            case "range_mark": a = new[] { Pc(RangeMark(lv)) }; break;
            case "return_blade": a = new[] { P(ReturnPower(lv)), S(ReturnInterval(lv)) }; break;
            case "star_rain": a = new[] { P(StarPower(lv)), StarCount(lv).ToString(), S(StarInterval(lv)) }; break;
            case "dive_ward": a = new[] { Pc(DiveWard(lv)) }; break;
            case "aegis_wings": a = new[] { Pc(AegisWings(lv)) }; break;
            case "tailwind": a = new[] { Pc(Tailwind(lv)) }; break;
            case "landing_wings": a = new[] { Pc(LandingBreak(lv)) }; break;
            case "leap_pact": a = new[] { Pc(LeapRange(lv)), (1 + (lv - 1) / 3).ToString() }; break;
            case "cruise_cast": a = new[] { Pc(CruiseCastInterval(lv)), Pc(CruiseCastRange(lv)) }; break;
            case "arcane_lantern": a = new[] { P(LanternPower(lv)), S(LanternInterval(lv)) }; break;
            case "focus_mark": a = new[] { Pc(FocusPct(lv)), S(FocusSeconds(lv)) }; break;
            case "split_pact": a = new[] { Pc(SplitPower(lv)) }; break;
            case "sword_array": a = new[] { P(ArrayOrbitPower(lv)), P(ArrayLaunchPower(lv)), S(ArrayInterval(lv)) }; break;
            case "shadow_spike": a = new[] { P(SpikePower(lv)), S(SpikeCooldown(lv)) }; break;
            case "convergence": a = new[] { P(ConvergePower(lv)) }; break;
            case "synergy_blade": a = new[] { Pc(SynergyPct(lv)) }; break;
            case "deflect_pact": a = new[] { Pc(DeflectReduce(lv)) }; break;
            case "arcane_armor": a = new[] { Pc(ArmorReduce(lv)), ArmorHits(lv).ToString() }; break;
            case "retarget_seal": a = new[] { Retargets(lv).ToString() }; break;
            case "casting_pact": a = new[] { Pc(CastingPower(lv)), Pc(CastingInterval(lv)) }; break;
            case "element_weave": a = new[] { Pc(WeaveChance(lv)), Loc.Src(CardWeapons.WeaveElementName()) }; break;
            case "recast": a = new[] { Pc(Recast(lv)) }; break;
            default: a = new string[0]; break;
        }
        return a;
    }

    // 訳の ID(2026-12-01 第1段階): 説明 11130〜11179 / 効果の行 11180〜11229 / FE の題 11230〜11279 / FE の説明 11280〜11329
    public static (string id, string key)[] PendingList()
    {
        var l = new List<(string, string)>();
        for (int i = 0; i < Cards.Length; i++) l.Add(((11130 + i).ToString(), Cards[i].desc));
        for (int i = 0; i < Cards.Length; i++) l.Add(((11180 + i).ToString(), Cards[i].behavior));
        for (int i = 0; i < Cards.Length; i++) l.Add(((11230 + i).ToString(), Cards[i].feTitle));
        for (int i = 0; i < Cards.Length; i++) l.Add(((11280 + i).ToString(), Cards[i].feDesc));
        return l.ToArray();
    }
}
