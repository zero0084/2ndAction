// 2026-12-01 カード200枚化: これまで FINAL EVOLUTION が無かった既存の 38 枚 + ULTIMATE の FINAL EVOLUTION(題/説明/分類)。
//  効果は「そのカード自身の効果を Lv9 の先へ」(増幅 13/9 = Lv13 相当。Lv5→9 と同じ傾きのまま。上限・1ランに1回などの決まりは変わらない)。
//  ULTIMATE だけは増幅しない(ゲージの消費/発動の条件/マルチの制限を変えない): ゲージの溜まり ×1.5・ボスへの割合のダメージ ×1.2(上限は同じ)。
//  FinalEvolutionTuning.DefaultEntries が読む。訳の ID: 題 11330〜11368 / 説明 11369〜11407
public static class FeExtraTable
{
    public struct Row { public string id, title, desc; public FinalEvolutionTuning.Module module; }
    static Row R(string id, FinalEvolutionTuning.Module m, string title, string desc) => new Row { id = id, module = m, title = title, desc = desc };
    const FinalEvolutionTuning.Module Mile = FinalEvolutionTuning.Module.Mile, Exp = FinalEvolutionTuning.Module.Exp, Risk = FinalEvolutionTuning.Module.EnemyChallenge,
        Boss = FinalEvolutionTuning.Module.BossChallenge, Guard = FinalEvolutionTuning.Module.Guard, Shield = FinalEvolutionTuning.Module.Shield, Heal = FinalEvolutionTuning.Module.Heal,
        Air = FinalEvolutionTuning.Module.Air, Move = FinalEvolutionTuning.Module.Movement, Burst = FinalEvolutionTuning.Module.DamageBurst, Special = FinalEvolutionTuning.Module.Special,
        Blood = FinalEvolutionTuning.Module.Blood, Revive = FinalEvolutionTuning.Module.Revive;

    public const string UltimateId = "character_ultimate";
    public const float UltimateGaugeMul = 1.5f, UltimateBossMul = 1.2f;

    public static readonly Row[] Rows =
    {
        R("combo_pay", Mile, "連撃の稼ぎ", "60秒間 連続ヒットで得るMILEがLv9を超えて増える(Lv13相当)"),
        R("hunt_pay", Mile, "狩りの稼ぎ", "60秒間 雑魚の撃破で得るMILEがLv9を超えて増える(Lv13相当)"),
        R("boss_pay", Mile, "王の報酬", "60秒間 ボスのMILEの増加がLv9を超えて大きくなる(Lv13相当)"),
        R("road_pay", Mile, "道の稼ぎ", "60秒間 1kmごとのMILEがLv9を超えて増える(Lv13相当)"),
        R("survival_pay", Mile, "生存の稼ぎ", "60秒間 30秒ごとのMILEがLv9を超えて増える(Lv13相当)"),
        R("combo_training", Exp, "連撃の修練", "60秒間 連続ヒットで得るEXPがLv9を超えて増える(Lv13相当・EXPの曲線は通す)"),
        R("hunt_training", Exp, "狩りの修練", "60秒間 雑魚の撃破で得るEXPがLv9を超えて増える(Lv13相当・EXPの曲線は通す)"),
        R("boss_training", Exp, "王との修練", "60秒間 ボスのEXPの増加がLv9を超えて大きくなる(Lv13相当・EXPの曲線は通す)"),
        R("road_training", Exp, "道の修練", "60秒間 1kmごとのEXPがLv9を超えて増える(Lv13相当・EXPの曲線は通す)"),
        R("survival_training", Exp, "生存の修練", "60秒間 30秒ごとのEXPがLv9を超えて増える(Lv13相当・EXPの曲線は通す)"),
        R("danger_bounty", Risk, "危険な賞金", "60秒間 危険と報酬の両方がLv9を超えて強まる(Lv13相当)"),
        R("sky_siege", Risk, "空の包囲網", "60秒間 空からの攻撃と報酬の両方がLv9を超えて強まる(Lv13相当)"),
        R("crossroads", Risk, "運命の分かれ道", "60秒間 分かれ道の危険と報酬の両方がLv9を超えて強まる(Lv13相当)"),
        R("high_stakes", Boss, "大勝負", "60秒間 ボスから受けるダメージとボスの報酬の両方がLv9を超えて強まる(Lv13相当)"),
        R("chain_bounty", Mile, "連鎖の賞金", "60秒間 連鎖の報酬がLv9を超えて増える(Lv13相当)"),
        R("iron_marathon", Mile, "鉄の行軍", "60秒間 走り続けた報酬がLv9を超えて増える(Lv13相当)"),
        R("trophy_hunt", Mile, "戦利品狩り", "60秒間 戦利品の報酬がLv9を超えて増える(Lv13相当)"),
        R("horizon", Mile, "地平の先へ", "60秒間 距離の報酬がLv9を超えて増える(Lv13相当)"),
        R("last_bastion", Shield, "不落の砦", "60秒間 一時シールドの枚数と再発動の速さがLv9を超えて上がる(合計3枚までは変わらない)"),
        R("overflow_ward", Shield, "溢れる守り", "60秒間 回復の超過を一時シールドへ変える割合がLv9を超えて上がる(合計3枚までは変わらない)"),
        R("revenge_armor", Guard, "報復の極み", "60秒間 強い被弾の後の軽減時間と攻撃の上昇がLv9を超えて上がる"),
        R("break_feast", Heal, "破砕の饗宴", "60秒間 BREAKでの回復がLv9を超えて増える(間隔は変わらない)"),
        R("iron_heart", Shield, "不壊の心臓", "60秒間 最大HPによる回復とShieldの回復の上昇がLv9を超えて大きくなる"),
        R("air_combo", Air, "空中乱舞", "60秒間 着地せずに当てる回数が減り、攻撃の上昇も大きくなる"),
        R("sky_breaker", Air, "天空粉砕", "60秒間 空中の攻撃のBREAKの溜まりがLv9を超えて上がる"),
        R("dive_boost", Move, "急降下の極み", "60秒間 急降下の着地の後の速さと攻撃の上昇がLv9を超えて上がる"),
        R("launch_master", Air, "打ち上げの極意", "60秒間 打ち上げた敵への攻撃とゆっくり落ちる効果がLv9を超えて上がる"),
        R("sonic_edge", Move, "超音速の刃", "60秒間 130km/h以上の攻撃とBREAKの上昇がLv9を超えて上がる"),
        R("second_rise", Revive, "再起の炎", "60秒間 再起の回復と強化がLv9を超えて上がる(1ランに1回は変わらない)"),
        R("shield_burst", Shield, "盾の大爆発", "60秒間 Shieldが壊れた時の衝撃が強く、間隔も短くなる"),
        R("blood_armor", Blood, "血の城壁", "60秒間 血の盾へ変える割合と最大数がLv9を超えて上がる"),
        R("elemental_chaos", Special, "混沌の極み", "60秒間 属性の種類による強化がLv9を超えて上がる"),
        R("elemental_focus", Special, "一意専心", "60秒間 属性1種類での強化がLv9を超えて上がる"),
        R("break_dominion", Burst, "破砕の覇者", "60秒間 BREAK中の敵への攻撃と報酬の上昇がLv9を超えて上がる"),
        R("endless_growth", Burst, "無限の成長", "60秒間 撃破ごとの攻撃の上昇と上限がLv9を超えて上がる(終われば戻る)"),
        R("final_drive", Move, "最終加速", "60秒間 80km以降の速さ・攻撃・BREAKの上昇がLv9を超えて上がる"),
        R("last_gamble", Risk, "破滅の賭け", "60秒間 危険も報酬もLv9を超えて強まる"),
        R("one_more_chance", Revive, "もう一度の先へ", "60秒間 踏みとどまった後の強化がLv9を超えて上がる(1ランに1回は変わらない)"),
        R(UltimateId, Special, "必殺の覚醒", "60秒間 必殺技のゲージが1.5倍溜まりやすく、ボスへの必殺技のダメージ+20%(上限・消費・発動の条件は変わらない)"),
    };

    public static (string id, string key)[] PendingList()
    {
        var l = new System.Collections.Generic.List<(string, string)>();
        for (int i = 0; i < Rows.Length; i++) l.Add(((11330 + i).ToString(), Rows[i].title));
        for (int i = 0; i < Rows.Length; i++) l.Add(((11369 + i).ToString(), Rows[i].desc));
        return l.ToArray();
    }
}
