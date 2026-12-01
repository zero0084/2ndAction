// Every atomic gameplay effect a card can apply. A CardDefinition holds a
// list of (EffectType, value) pairs rather than one fixed effect, so a card
// like BERSERKER can combine an AttackPower buff with a MaxHp penalty in a
// single asset - no code change needed, just two CardEffect entries.
//
// Adding a genuinely new kind of effect still requires a case in
// GameManager.ApplyCardEffects (and whatever gameplay hook it drives), but
// any new card that only recombines existing EffectTypes needs nothing but
// a new CardDefinition asset - see CardDatabaseBuilder.
public enum EffectType
{
    // Multiplicative delta on PlayerController.runSpeed (e.g. +0.12 = +12%).
    MoveSpeed,
    // Flat delta added to PlayerController.AttackPower.
    AttackPower,
    // Multiplicative delta on PlayerController.jumpForce (e.g. +0.15 = +15%).
    JumpPower,
    // Flat int delta on PlayerController.maxJumps (extra air jumps).
    JumpCount,
    // Flat int delta on GameManager.maxLives (capped at maxLivesCap) - also
    // immediately heals up to the new cap, same as the original Heal card.
    MaxHp,
    // Multiplicative delta on the attack hitbox's size/reach.
    AttackRange,
    // Fractional speed-up of the attack animation/cooldown (e.g. 0.15 =
    // 15% faster combo tempo). Stacks multiplicatively across cards.
    AttackSpeed,
    // Flat delta added to AttackPower, but only while airborne.
    AirAttackPower,
    // Flat int number of shield charges added - each absorbs exactly one
    // hit that would otherwise cost a life.
    Shield,
    // Multiplicative delta on all EXP gained (distance, kills, bosses).
    ExpGain,
    // Probability [0..1] added to the per-kill lifesteal chance.
    LifestealChance,
    // Flat HP restored per successful lifesteal proc.
    LifestealAmount,
    // Multiplicative delta on how often enemy walls spawn (higher = more
    // frequent, i.e. more dangerous).
    EnemySpawnRate,

    // ===== Card Expansion/Gacha Evolution Ver.1 additions ===== //
    // Deliberately a modest, reusable set rather than one bespoke
    // EffectType per new card - most of the ~68 new cards this pass added
    // map onto some combination of these (see CardDatabaseBuilder's Specs
    // for exactly which). A few of the more thematically unique cards
    // (elemental status effects, true chain-lightning, etc.) intentionally
    // use a SIMPLIFIED placeholder mapping onto these same types rather
    // than a new bespoke mechanic - disclosed in each Spec's own comment.

    // Flat delta added to AttackPower, but only while GROUNDED (mirrors
    // AirAttackPower's own "only while airborne" - see PlayerController.
    // EffectiveAttackPower).
    GroundAttackPower,
    // Flat delta added to AttackPower only on the FINAL stage of the combo
    // chain (comboCount >= maxComboChain).
    ComboFinalStageBonus,
    // Flat delta added to AttackPower only on the FIRST hit of a fresh
    // combo (comboCount == 1).
    FirstHitBonus,
    // Flat delta added to AttackPower, scaled by how much HP is currently
    // missing (0 at full HP, full value at 0 HP) - a "fights harder while
    // hurt" berserk-style bonus.
    LowHpAttackBonus,
    // Flat delta added to AttackPower only while at full HP (Lives ==
    // maxLives).
    FullHpAttackBonus,
    // Flat delta added to AttackPower, scaled by how much of the Speed Up
    // ramp (PlayerController.GetSpeedMultiplier) has accumulated - "the
    // longer you've been running fast, the harder you hit".
    MomentumBonus,
    // Flat delta added ONLY when the target is a Boss (Dragon/Majin/
    // Mechanical Dragon) - see PlayerController.EffectiveBossAttackPower.
    BossDamageBonus,
    // Multiplicative delta (additive to a 1.0 baseline) on every grunt
    // Enemy's HP - see DistanceTierManager.EnemyHpFor.
    EnemyHpMultiplier,
    // Multiplicative delta (additive to a 1.0 baseline) on every Boss's
    // max HP - see BossManager.EffectiveBossMaxHp.
    BossHpMultiplier,
    // Multiplicative delta (additive to a 1.0 baseline) on MILE earned per
    // ordinary Enemy kill - see GameManager.RegisterEnemyKill.
    MileGainMultiplier,
    // Multiplicative delta (additive to a 1.0 baseline) on MILE earned per
    // Boss kill - see GameManager.RegisterBossDefeat.
    BossMileGainMultiplier,

    // ===== 属性(2026-10-03、ElementSystem / ElementStats 参照) =====
    // カードの取得でだけ付く。キャラ/敵の属性・弱点・相性は持たない。値はすべて加算で重なる。
    // 既存カードの数値はまだ入れていない(0=効果なし)。アセットには番号で保存されるので、必ず末尾に足すこと。
    // 炎: 命中時に確率で Burn(継続ダメージ)。Power = その命中のダメージに対する1秒あたりの割合
    BurnChance,
    BurnPower,
    BurnDuration,       // 秒(0なら ElementStats.DefaultBurnDuration)
    // 氷: 命中時に確率で Chill(行動が遅くなる)。蓄積で Freeze(雑魚は止まる/ボスは強めの減速に変換)
    ChillChance,
    ChillSlow,          // 0〜0.9(行動の遅さの割合)
    ChillDuration,      // 秒(0なら既定)
    FreezeStacks,       // この回数Chillが重なったらFreeze(0=Freezeなし)
    FreezeDuration,     // 秒(0なら既定)
    // 雷: 命中時に確率で落雷。近くの別の敵へ連鎖(Chain)
    LightningChance,
    LightningPower,     // その命中のダメージに対する割合(1体あたり)
    LightningChains,    // 連鎖する別の敵の数
    LightningRange,     // 連鎖の届く距離の追加(m)
    // 風: 命中時に確率で風刃(前方へ飛ぶ貫通の刃)。飛び道具の貫通の追加
    WindBladeChance,
    WindBladePower,     // 攻撃力に対する割合
    WindPierce,         // 飛び道具(と風刃)が貫通できる敵の数の追加
    WindRange,          // 風刃の飛ぶ距離の追加(m)
    // 血: 命中時に確率で Bleed(継続ダメージ)、Bleedのダメージの一部を回復、低HPほど強い
    BleedChance,
    BleedPower,
    BleedDuration,      // 秒(0なら既定)
    BleedLifesteal,     // Bleedのダメージに対する回復の割合
    BloodLowHpBonus,    // 失ったHPの割合 × この値 だけ Bleed が強くなる

    // ===== カードバランス v3(2026-10-03、GameManager.CardStats.cs / CardRules.cs) =====
    // 値はカードのLvから毎回計算し直す(CardEffect.scaling: 1Lvごと / 持っていれば一度 / 3Lvごと 等)。
    // 同じ系統は1つの枠へ足してから、枠ごとに一度だけ曲線(CardRules.Soft*)を通す(カードごとに掛け算しない)。
    // 属性の値(上の Burn*〜Blood*)は v3 で「その命中のダメージに対する割合」から「専用の基礎ダメージ」へ意味を変えた
    // (ElementSystem 参照。v3 より前にこれらを使うカードは無かった)。
    SpeedPct,               // 移動速度(加算 → CardRules.SoftSpeed)
    AttackPct,              // 攻撃力(無条件の枠 A → SoftAttack)
    JumpPct,                // ジャンプ力
    AttackSpeedPct,         // 攻撃速度(全部の攻撃)
    MainAttackSpeedPct,     // 攻撃速度(主攻撃=前/後の攻撃だけ。RAPID EDGE/COMBO RUSH)
    RangePct,               // 実効攻撃範囲(近接=判定 / 飛び道具=飛ぶ距離)
    MaxHpHearts,            // 最大HP(ハート。成長)
    SacrificeHearts,        // 最大HPを封印(ハート。払えた分だけ、そのカードの他の効果が効く)
    AirPct, GroundPct,      // 以下は条件の枠 C(命中ごとに足してから SoftCondition)
    FirstPct, ComboPct, FinisherPct,
    BossPct, MobPct,        // ボス / ボス以外
    AntiAirPct,             // 空中の敵(打ち上げ中/飛ぶ敵)
    DownPct,                // 下攻撃/叩きつけ/着地の衝撃
    FullHpPct,
    LowHp50Pct, LowHp25Pct, // HP50%以下 / さらに25%以下
    LowHpAttackSpeedPct,    // HP50%以下の攻撃速度(25%以下はこの2倍)
    LowHp25LifestealChance, // HP25%以下の吸収の確率
    SealedHeartPct,         // 封印したハート1つごと
    ComboEdgePct,           // 連続ヒット1つごと(最大 CardRules.ComboEdgeMaxSteps)
    AirDominionPct,         // 空中で当てた回数1つごと(着地まで、最大 AirDominionMaxStacks)
    MomentumPct,            // 100→150km/h で 0→この値
    OverdrivePct,           // OVERDRIVE 中の攻撃
    OverdriveAttackSpeedPct,// OVERDRIVE 中の攻撃速度
    OverdriveLevel,         // OVERDRIVE の Lv(発動までの時間)
    SonicBladeLevel,
    ShieldCapacity,         // Shield の最大数
    ShieldRecharge,         // Shield の回復の速さ(秒を短く)
    ShieldGuard,            // 防御カード(COUNTER 等)を持っていれば Shield 1 を保証
    CounterLevel, PerfectGuardLevel, FlameCounterLevel,
    SecondWindLevel, LastChanceLevel, PhoenixLevel,
    HealBonusHearts,        // 回復量の追加(ハート)
    OverhealLevel,          // 満タンで回復 → Shield
    PredatorLevel,          // ボスへの命中でも吸収の判定
    DoubleAttackChance,
    PierceLevel, ShockwaveLevel, ChainExplosionLevel, AerialBladeLevel, SkyMasterLevel,
    GroundBreakerLevel, ComboMasterLevel, HunterLevel, BrakeLevel,
    HurtInvincibleSeconds,  // 被弾後の無敵の延長(秒)
    HurtKnockbackReduce,    // 被弾ののけぞりの軽減(割合)
    HeavyArmorLevel,        // 強い一撃(ハート2つ以上)を1つ軽くする
    EnemyActionPct,         // 雑魚の行動の速さ
    EliteChance,            // 雑魚が精鋭になる確率
    BossRushLevel, WantedLevel,
    TreasureMilePct,        // BONUS ZONE などの宝・報酬の MILE
    DistanceMilePct,        // 距離の MILE
    DistanceExpPct,         // 距離の EXP
    KillExpPct,             // 撃破/ボス/BONUS の EXP
    // 属性 v3 の追加
    BurnPowerPct,           // 炎上の威力の割合
    InfernoLevel,
    FreezeThresholdReduce,  // 凍結までの冷気の回数を減らす
    AbsoluteZeroLevel,
    LightningDamagePct,
    LightningShock,         // 落雷で雑魚を一瞬止める(秒)
    LightningSplash,        // 落雷の周囲へのダメージの半径(m)
    WindSpeedPct,
    TornadoLevel,
    BloodBladeLevel,        // 満HPの間は出血の確率が2倍
    UltimateLevel,          // #100 ULTIMATE(2026-10-04): キャラ固有の必殺技のLv(Gauge/威力/前進/BUFF)
    // 属性20枚の再設計(2026-10-30)
    LightningCounterLevel,  // 命中を重ねると必ず落雷(Lv1 で13回ごと → Lv9 で5回ごと。ElementStats.LightningEvery)
    HitLifestealPct,        // 命中で与えたダメージに対する吸収(HP)の割合
    IceBreakPct,            // 冷えた/凍結したボスの BREAK の溜まりやすさ(凍結で満額、冷えは半分)
    // 2026-10-31 カード拡張(属性 12 枚)。どれも Lv が強さになる挙動(数値は ElementSystem.Expansion、表示は CardBehaviorText)。
    // アセットには数(int)で入るので、必ず末尾へ足す(途中に入れない)
    ScorchLevel,            // 炎上中の敵への攻撃力
    FireWhirlLevel,         // 炎上が近くの敵へ移る / 風刃が炎を運ぶ
    CombustionLevel,        // 炎上を4回重ねると爆発
    PermafrostLevel,        // 冷えの重なりで減速が強くなる
    GlacierGuardLevel,      // 凍結で Shield が回復
    ShatterStrikeLevel,     // 凍結中の敵を砕く追撃 / ボスは BREAK
    ConductorLevel,         // 帯電中の敵への攻撃力 / 冷えた敵への落雷
    VoltSurgeLevel,          // 1回の攻撃の命中3回ごとに追加の落雷
    JudgmentLevel,          // 落雷を溜めて大落雷
    SlipstreamLevel,        // 走る速さで風刃が強く
    UpdraftLevel,        // 空中の敵への攻撃力 / 空中での風の追撃
    TempestLevel,           // 風刃が連続で飛ぶ
    // 2026-11-06 共通カードの追加(MILE/EXP の条件つき報酬・リスク・複合 18 枚)。数値は CardRewards(Cards/CardRewards.cs)、表示は CardBehaviorText。
    // アセットには数(int)で入るので、必ず末尾へ足す(途中に入れない)
    ComboPayLevel,          // 連続ヒット10回ごとに MILE
    HuntPayLevel,           // 雑魚10体撃破ごとに MILE
    RoadPayLevel,           // 1km ごとに MILE
    SurvivalPayLevel,       // 30秒ごとに MILE
    ComboTrainingLevel,     // 連続ヒット10回ごとに EXP
    HuntTrainingLevel,      // 雑魚10体撃破ごとに EXP
    RoadTrainingLevel,      // 1km ごとに EXP
    SurvivalTrainingLevel,  // 30秒ごとに EXP
    BossExpPct,             // ボス撃破の EXP(撃破の EXP の枠に足して曲線を通す)
    DangerBountyLevel,      // 雑魚が高火力敵になる確率(リスク)
    SkySiegeLevel,          // 空中雑魚が出やすい(リスク)
    CrossroadsLevel,        // 判断イベントが早く・多く(リスク)
    HighStakesLevel,        // ボスから受けるダメージ(リスク)
    ChainBountyLevel,       // 10HIT 以上の連続ヒット中の撃破の MILE/EXP
    IronMarathonLevel,      // 被弾せずに 1km ごとに MILE/EXP
    TrophyHuntLevel,        // ボス撃破で、前のボスからの撃破数に応じた MILE/EXP
    HorizonLevel,           // 走行 10km ごとに MILE/EXP の割合
    // 2026-11-06 マップ専用カード 20 枚(Docs/Cards_2026-11-06/map_cards_v2.md)。どれも Lv が強さになる挙動(数値は MapCardRules、表示は CardBehaviorText)。
    // アセットには数(int)で入るので、必ず末尾へ足す(途中に入れない)
    LastBastionLevel,       // 自然洞窟: HP30% 以下で一時シールド
    OverflowWardLevel,      // 自然洞窟: 最大HPを超えた回復 → 一時シールド
    RevengeArmorLevel,      // 自然洞窟: 大きな被弾の後の軽減と攻撃
    BreakFeastLevel,        // 自然洞窟: BREAK させると回復
    IronHeartLevel,         // 自然洞窟: 5ハートを超えた最大HPで回復量・Shield の回復
    AirComboLevel,          // 天空回廊: 着地せずに当て続けると攻撃
    SkyBreakerLevel,        // 天空回廊: 空中の攻撃の BREAK
    DiveBoostLevel,         // 天空回廊: 急降下の着地の後の移動速度・攻撃
    LaunchMasterLevel,      // 天空回廊: 打ち上げた敵への空中の攻撃・落下をゆっくり
    SonicEdgeLevel,         // 天空回廊: 130km/h 以上で攻撃・BREAK
    SecondRiseLevel,        // ラスダン: 1ランに1回 HP25% 以下で回復と強化
    ShieldBurstLevel,       // ラスダン: Shield が壊れると衝撃
    BloodArmorLevel,        // ラスダン: 吸収の超過 → 血の盾
    ElementalChaosLevel,    // ラスダン: デッキの属性の種類が多いほど属性全体
    ElementalFocusLevel,    // ラスダン: デッキの属性が1種類なら、その属性
    BreakDominionLevel,     // ラスダン: BREAK 中の敵へ
    EndlessGrowthLevel,     // ラスダン: 撃破ごとに攻撃(そのランだけ)
    FinalDriveLevel,        // ラスダン: 80km 以降の移動速度・攻撃・BREAK
    LastGambleLevel,        // ラスダン: 危険(敵の攻撃 +1 ハート等)。報酬は既存の MILE/EXP の種類
    OneMoreChanceLevel,     // ラスダン: 1ランに1回 倒れるダメージでハート1つ残る
    // 2026-12-01 カード 200 種類化: 新カード 50 枚(Docs/Cards200_2026-12-01)。どれも Lv が強さになる挙動
    // (数値は Cards/Weapons/CardWeaponRules.cs、処理は CardWeapons / CardShot / CardOrbit / CardDefense、表示は CardBehaviorText)。
    // アセットには数(int)で入るので、必ず末尾へ足す(途中に入れない)
    ChaseSwordLevel,        // 01 荒野: 主攻撃に連動して小剣を直進
    BreakSealLevel,         // 02 荒野: 地上の主攻撃の BREAK 蓄積
    CruiseShotLevel,        // 03 荒野: 一定間隔の直進弾
    CrossFireLevel,         // 04 荒野: 一定間隔の直進弾+追尾弾
    PursuitMarkLevel,       // 05 荒野: 残り HP の少ない敵への主攻撃
    InterceptMarkLevel,     // 06 荒野: 攻撃動作中の敵への主攻撃
    ArcCannonLevel,         // 07 荒野: 一定間隔の放物線の砲弾
    HeavyGunPactLevel,      // 08 荒野: 弾の威力・貫通↑ / 発射間隔↑(代償)
    VanguardCharmLevel,     // 09 荒野: 主攻撃を当てた敵の次の接触ダメージを軽減
    HordePathLevel,         // 10 荒野: 雑魚の撃破で近くの雑魚を押し退ける
    ComboLingerLevel,       // 11 荒野: 連続 HIT の猶予
    PierceKitLevel,         // 12 荒野: 新カードの直進弾/直進剣の貫通
    GuardRingLevel,         // 13 洞窟: 回転刃
    ArrowWardLevel,         // 14 洞窟: 敵の飛び道具のダメージ軽減
    SteelCagePactLevel,     // 15 洞窟: 強い回転刃 / 最大 HP↓(代償)
    GuardOrbitLevel,        // 16 洞窟: 回転刃+弾消し
    EchoCrystalLevel,       // 17 洞窟: 跳ねる結晶弾
    BloodFrostLanceLevel,   // 18 洞窟: 冷えと出血の槍
    BraceLevel,             // 19 洞窟: 地上の被弾の押し戻し↓
    ImpactCharmLevel,       // 20 洞窟: 壁/障害物の衝突ダメージ軽減
    SealedArmorPactLevel,   // 21 洞窟: 最大 HP と軽減↑ / 受ける回復↓(代償)
    MirrorShieldLevel,      // 22 洞窟: 盾で防いだ弾を反射
    CrystalSatelliteLevel,  // 23 洞窟: 結晶の回転刃+盾の防御で装填
    TightRingPactLevel,     // 24 洞窟: 回転刃の威力/頻度↑ / 半径↓(代償)
    GuidingArrowLevel,      // 25 天空: 主攻撃に連動して追尾弾
    WindReadingLevel,       // 26 天空: 追尾弾の曲がりやすさ
    FamiliarPactLevel,      // 27 天空: 使い魔の追尾魔法 / 最大 HP↓(代償)
    GuidingWingsLevel,      // 28 天空: ジャンプ回数+空中の主攻撃に追尾魔法
    FarStrikeLevel,         // 29 天空: 離れた敵への攻撃
    ReturnBladeLevel,       // 30 天空: 往復する刃
    StardustRainLevel,      // 31 天空: 光の矢が降る
    DiveGuardLevel,         // 32 天空: 下攻撃の降下中の軽減
    WardingWingsLevel,      // 33 天空: ジャンプ回数+最初の空中被弾の軽減
    TailwindRangeLevel,     // 34 天空: 追加弾の飛距離
    HomecomingWingsLevel,   // 35 天空: ジャンプ回数+着地後の地上の一撃の BREAK
    LeapPactLevel,          // 36 天空: ジャンプ回数と空中攻撃の範囲 / 最大 HP↓(代償)
    CruiseChantLevel,       // 37 天空: 自動で弾を作るカードの間隔短縮と飛距離
    ArcaneLampLevel,        // 38 終焉ノ路: 一定間隔の追尾の魔法球
    FocusMarkLevel,         // 39 終焉ノ路: 主攻撃の相手を追尾の優先標的に
    SplitPactLevel,         // 40 終焉ノ路: 追加弾のコピー / 主攻撃の威力↓(代償)
    SwordArrayLevel,        // 41 終焉ノ路: 周回剣と追尾発射
    ShadowStakeLevel,       // 42 終焉ノ路: 印の後に頭上から剣
    FocusFireLevel,         // 43 終焉ノ路: 2種類のカードの追加攻撃で追撃
    SynergyEdgeLevel,       // 44 終焉ノ路: 主攻撃+カードの攻撃で次の主攻撃を強化
    DeflectPactLevel,       // 45 終焉ノ路: 弾の軽減 / 接触ダメージ↑(代償)
    ArcaneArmorLevel,       // 46 終焉ノ路: 追加弾の命中で装甲
    RecallMarkLevel,        // 47 終焉ノ路: 追尾弾の探し直し
    PriceChantLevel,        // 48 終焉ノ路: 自動魔法の威力/速度↑ / 主攻撃が遅く(代償)
    ElementWeaveLevel,      // 49 終焉ノ路: 属性を追加弾に乗せる
    RecastLevel             // 50 終焉ノ路: 外れた追加弾で次の発射待ちを短く
}
