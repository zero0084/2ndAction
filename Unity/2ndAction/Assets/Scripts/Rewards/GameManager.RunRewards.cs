using UnityEngine;

// ラン中の MILE / EXP の受け取り口(2026-10-15)。決まりは RunRewards.cs の先頭。
//  計算の順番: 基本(種類の MILE × 距離/強さの係数)÷ 分配の人数 × 自分の補正(MILE 系のカード / GREED / 宝の補正)+ 端数の繰り越し
//  ・端数は1つの入れ物(mileCarry)に全部の経路から貯め、1 を超えた分だけ整数の MILE に入れる(少ない報酬が毎回の切り捨てで消えない)。
//    2026-10-15 第2弾: 以前は経路ごとに別の入れ物で、距離の分は毎回切り捨てていた → 経路ごとの端数が帰還で消え、
//    分配で 72 → 23(3人)/17(4人)になっていた(正しくは 24/18)。今は距離の分の整数化に残りの端数を足すので、
//    持ち帰り = floor(全経路の正確な合計)。帰還(と YES の受け取り)で整数にする時の 1 未満だけが切り捨てられる。
//    端数も中断データに保存する(再開で消えない・増えない)
//  ・分配の人数はランの始めに決めて保存する(途中で計算し直さない)
public partial class GameManager
{
    public int MileShareCount { get; private set; } = 1;   // 分配の人数(1 = ソロ)
    float mileCarry; // 全経路の端数(0〜1)
    public float MileCarryDebug => mileCarry; // 確認用
    // 確認用: 経路ごとの「分配前の基本」と「分配・補正の後の正確な値」の合計(0 = 距離 は都度計算、1 雑魚 / 2 ボス / 3 BONUS / 4 リング)
    public readonly float[] MileBaseDbg = new float[5], MileExactDbg = new float[5];
    public float DistanceMileBase => MileDistanceForRun / 100f * Mathf.Max(0f, 1f + Card.Get(EffectType.DistanceMilePct));
    // 2026-11-28(マスター決定): 協力で退出/切断が確定した人は、それ以降の分配の人数から外す。すでに配った分は計算し直さない
    //  → 距離の MILE は「人数が変わるまでに走った距離 ÷ その時の人数」を足し込み、それ以降の距離だけ新しい人数で割る
    //    (カードの距離 MILE の倍率は今まで通り全体に掛ける)
    double shareMetersBanked; float shareMetersAt;
    float ShareMeters => (float)(shareMetersBanked + Mathf.Max(0f, MileDistanceForRun - shareMetersAt) / Mathf.Max(1, MileShareCount));
    public float DistanceMileExact => ShareMeters / 100f * Mathf.Max(0f, 1f + Card.Get(EffectType.DistanceMilePct)) * LastDungeonMileMul;
    // 2026-12-01(マスター決定: ラスダンまで来たご褒美): ラスダンのランの MILE は、すべての経路(距離/雑魚/ボス/BONUS・WANTED/カードの固定報酬/疾走のリング)で
    //  分配・カード・GREED・HORIZON などの後に 1 回だけ ×runMileMul。90km 以降・ONE MORE MILE? の後も同じラン。ホームで得る MILE は AddMile の直呼びなので対象外
    public float LastDungeonMileMul => ActiveRunStageId == BossManager.LastStageId && !ArenaMode.Active && !TutorialMode.Active
        && !(Debug.isDebugBuild && BossManager.DevLastEveryKm) ? Mathf.Max(0f, LastDungeonBossTuning.I.runMileMul) : 1f;
    // HOST が撃破の知らせで決めた分配の人数(その報酬だけ。0 = この端末の今の人数)
    public static int ShareOverride;
    public int ShareChanges { get; private set; } // 確認用
    // 協力: 分配の人数を減らす(退出/切断が確定した時だけ。増やさない)。HOST と参加者の両方で、HOST の表の状態から
    public void MpReduceShare(int n, string why)
    {
        n = Mathf.Clamp(n, 1, 8);
        if (n >= MileShareCount) return;
        shareMetersBanked += Mathf.Max(0f, MileDistanceForRun - shareMetersAt) / Mathf.Max(1, MileShareCount);
        shareMetersAt = MileDistanceForRun;
        Debug.Log($"[Reward] MILE share 1/{MileShareCount} -> 1/{n} ({why}); distance so far {shareMetersAt:F0}m stays at the old share (banked {shareMetersBanked:F1}m)");
        MileShareCount = n; ShareChanges++;
    }
    public float TakeHomeExactDebug => DistanceMileExact + MileExactDbg[1] + MileExactDbg[2] + MileExactDbg[3] + MileExactDbg[4];
    void Track(int ch, float baseAmount, float exact) { MileBaseDbg[ch] += baseAmount; MileExactDbg[ch] += exact; }

    // ランの始め(ApplyGameStart): CPU サポート = 自分 + 仲間 / 協力マルチ = 参加した人間 / それ以外 = 1
    void DecideMileShare()
    {
        int n = 1;
        if (NetRunLauncher.IsMultiplayerRun)
        {
            bool coop = NetMatch.Mode == MultiplayerGameMode.Coop;
            if (coop) n = Mathf.Max(1, NetSession.ConnectedPlayerCount);
        }
        else n = 1 + CpuParty.Allies.Count;
        MileShareCount = Mathf.Clamp(n, 1, 8);
        shareMetersBanked = 0; shareMetersAt = 0f; ShareChanges = 0; ShareOverride = 0;
        mileCarry = 0f; System.Array.Clear(MileBaseDbg, 0, 5); System.Array.Clear(MileExactDbg, 0, 5);
        Debug.Log($"[Reward] MILE share for this run: 1/{MileShareCount} ({(NetRunLauncher.IsMultiplayerRun ? NetMatch.Mode.ToString() : CpuParty.Allies.Count > 0 ? "CPU support" : "solo")})");
    }

    static int TakeWhole(ref float carry, float amount)
    {
        if (amount <= 0f) return 0;
        carry += amount;
        int whole = Mathf.FloorToInt(carry + 1e-4f);
        if (whole > 0) carry -= whole;
        if (carry < 0f) carry = 0f;
        return whole;
    }
    float Share(float baseAmount) => baseAmount / Mathf.Max(1, ShareOverride > 0 ? ShareOverride : MileShareCount);

    // 雑魚: mileBase = 種類の MILE × 距離の係数(精鋭は ×3 済み)。grantExp=false は協力マルチの分け前だけ(EXP/撃破数はラストヒットの人)
    bool TimeUpRewardFrozen => !QaLegacyH && NetMatch.TimeUpFrozen;
    // 2026-12-05 世界共有カード: ws = その敵が出た時に HOST が付けた世界の報酬(マルチ。ソロは 0 で、世界カードの報酬は今まで通り自分の倍率に入っている)。
    //  個人の MILE の倍率と「足してから」掛ける(掛け合わせない → 世界カードを 1 人だけが持つ時はソロと同じ額)。EXP は撃破の枠に足して曲線
    public static int WorldRewardKills; public static float WorldMileAdded, WorldExpBucketAdded; // 確認用
    public void RegisterEnemyKill(float mileBase = 1f, float expMul = 1f, bool grantExp = true, WorldEffects.Stamp ws = default)
    {
        if (TimeUpRewardFrozen) return; // 2026-12-04 依頼H: VERSUS の時間切れから結果までの間(最大 約4秒)は撃破の報酬/EXP を増やさない(順位表の確定と同じ時点で止める)
        if (EscapeFrozen || IsGameOver) return; // 脱出の成功の確定後は報酬を増やさない(2026-10-24)。2026-11-27: ランの終了後も(協力で先に帰還した人に、走り続ける仲間の撃破の分け前が入り続け、RESULT の表示 +110 と保存 +108 がずれていた)
        float chain = CardRewards.ChainBonusNow(this); // 2026-11-06 CHAIN BOUNTY: 10HIT 以上の連続ヒット中の撃破は MILE と撃破の EXP(枠に足して曲線)
        if (grantExp)
        {
            EnemyKillCount++;
            float wExp = Mathf.Max(0f, ws.Exp);
            GainExp(enemyKillExp * (chain > 0f || wExp > 0f ? CardRules.ExpMultiplier(ExpBucketKill + chain + wExp) : KillExpScale) * Mathf.Max(0f, expMul)); // v3: 精鋭は EXP×2
            CardRewards.OnEnemyKilled(this); // 2026-11-06 HUNT PAY / HUNT TRAINING / TROPHY HUNT の数え
            MapOnKill(); // 2026-11-06 ENDLESS GROWTH(撃破の数。マルチはラストヒットの人)
            UltimateArt.OnEnemyKilled(expMul > 1.5f); // #100 ULTIMATE の Gauge(発動中は溜まらない)
            TryLifesteal();
            ChallengeTracker.OnEnemyKilled(); // 2026-11-07 プロフィール: 空中で倒した(常設チャレンジ。最後の一撃の人だけ)
        }
        // Card Expansion/Gacha Evolution Ver.1 - Tough/Fast/Elite Enemies, Treasure Hunter, Mob Killer, Executioner, Hell Mode, etc.
        float exact = Share(Mathf.Max(0f, mileBase)) * (MileGainMultiplier + Mathf.Max(0f, ws.Mile)) * FinalEvolution.MileMul; // FINAL EVOLUTION(GREED)。2026-12-05: + 世界の報酬
        if (ws.Any) { WorldRewardKills++; WorldMileAdded += Share(Mathf.Max(0f, mileBase)) * Mathf.Max(0f, ws.Mile); if (grantExp) WorldExpBucketAdded += Mathf.Max(0f, ws.Exp); }
        exact *= (1f + chain) * CardRewards.HorizonMileMul(this); // 2026-11-06 CHAIN BOUNTY / HORIZON
        exact *= LastDungeonMileMul; // 2026-12-01 ラスダン
        Track(1, Mathf.Max(0f, mileBase), exact);
        RunEnemyMile += TakeWhole(ref mileCarry, exact);
    }

    // BONUS ZONE / WANTED の MILE(宝の補正込み)。実際に整数として入った量を返す
    public int AddRunBonusMile(int amount)
    {
        if (amount <= 0 || IsGameOver || EscapeFrozen) return 0;
        // カード v3: TREASURE HUNTER は宝・報酬(BONUS ZONE の宝運びゴブリン/黄金スライム/ミミック/CLEAR/PERFECT、WANTED の賞金)を増やす
        // マルチ: BONUS ZONE は出ない。WANTED の賞金(2026-10-15 第3弾): 協力は全員が受け取り(撃破の知らせで共有)、ほかの MILE と同じく人数で分配。
        // 対戦は今までどおり(HOST の端末だけ、割らない)
        bool versus = NetRunLauncher.IsMultiplayerRun && NetMatch.Mode != MultiplayerGameMode.Coop;
        float baseAmount = versus ? amount : Share(amount);
        float exact = baseAmount * MileGainMultiplier * FinalEvolution.MileMul * Mathf.Max(0f, 1f + Card.Get(EffectType.TreasureMilePct));
        exact *= CardRewards.HorizonMileMul(this); // 2026-11-06 HORIZON
        exact *= LastDungeonMileMul; // 2026-12-01 ラスダン
        Track(3, amount, exact);
        int add = TakeWhole(ref mileCarry, exact);
        RunBonusMile += add;
        return add;
    }

    // ボス: mileBase = 種類の MILE × 1.5 × 強さの係数(出した時に決めた値)/ expFraction = 次のレベルまでの量に対する割合
    public static int WorldRewardBosses; // 確認用
    public void RegisterBossDefeat(float mileBase, float expFraction, bool grantExp = true, WorldEffects.Stamp ws = default)
    {
        if (TimeUpRewardFrozen) return; // 2026-12-04 依頼H(上と同じ)
        if (EscapeFrozen || IsGameOver) return; // 脱出の成功の確定後は報酬を増やさない(2026-10-24)。2026-11-27: ランの終了後も(協力で先に帰還した人に、走り続ける仲間の撃破の分け前が入り続け、RESULT の表示 +110 と保存 +108 がずれていた)
        float dominion = MapCardRules.TakeBrokenKillMul(); // 2026-11-06 BREAK DOMINION: BREAK 中に倒したボスの MILE/EXP
        if (grantExp)
        {
            BossKillCount++;
            MapOnKill(); // 2026-11-06 ENDLESS GROWTH(ボスも1体)
            CpuParty.OnBossDefeated(); // CPU サポート: 仲間も1枚取る(報酬はランに1回だけ。仲間の分は増やさない)
            float exp = Mathf.Max(RunRewards.BossExpMin, ExpToNext * Mathf.Max(0f, expFraction));
            float bossScale = CardRules.ExpMultiplier(ExpBucketKill + Mathf.Max(0f, ws.Exp) + Card.Get(EffectType.BossExpPct)) * dominion; // 2026-12-05: + 世界の撃破 EXP(ボスを出した時の値) // 2026-11-06 BOSS TRAINING / HIGH STAKES: ボス撃破の EXP も撃破の枠に足して曲線(BREAK DOMINION は最後に掛ける)
            LastBossExpGranted = exp * bossScale * expGainMultiplier;
            GainBossExp(exp * bossScale);
            CardRewards.OnBossKilled(this); // 2026-11-06 TROPHY HUNT
            UltimateArt.OnBossKilled(); // #100 ULTIMATE の Gauge
            TryLifesteal();
        }
        // Card Expansion/Gacha Evolution Ver.1 - Boss Challenge/Rush, One More Mile, Pandemonium, etc.
        float exact = Share(Mathf.Max(0f, mileBase)) * (BossMileGainMultiplier + Mathf.Max(0f, ws.BossMile)) * FinalEvolution.MileMul; // 2026-12-05: + 世界のボス MILE(出した時の値)
        if (ws.Any) WorldRewardBosses++;
        exact *= CardRewards.HorizonMileMul(this); // 2026-11-06 HORIZON
        exact *= dominion; // 2026-11-06 BREAK DOMINION
        exact *= LastDungeonMileMul; // 2026-12-01 ラスダン
        Track(2, Mathf.Max(0f, mileBase), exact);
        int add = TakeWhole(ref mileCarry, exact);
        RunBossMile += add;
        LastBossMileGranted = add;
        RewardLedger.Note("BossDefeat", $"grantExp={grantExp} mile+{add} bossMile={RunBossMile} kills={BossKillCount} exp={(grantExp ? LastBossExpGranted : 0f):F1}");
        // Item 11 - a Boss kill is rare and meaningful enough to save immediately
        RequestInterruptSave(); // 2026-10-10: 戦闘中は間引いて保存(Android の保存は毎回 XML を書き直す)
    }
    // 以前の形(固定の MILE)。種類の格は分からないので大ボス扱い
    public void RegisterBossDefeat(int mileReward = 50) => RegisterBossDefeat(mileReward, RunRewards.BossExpFraction(RunRewards.BossClass.Big));
    public float LastBossExpGranted { get; private set; }
    public int LastBossMileGranted { get; private set; }

    // ボスの EXP は、カードを選んでいる最中(ソロ)でも捨てずに預かり、選び終えてから入れる(連続撃破で消えないように)
    float heldBossExp;
    void GainBossExp(float amount)
    {
        if (amount <= 0f) return;
        if (levelUpPending && !NetMatch.Active) { heldBossExp += amount; return; }
        GainExp(amount);
    }
    void FlushHeldBossExp()
    {
        if (heldBossExp <= 0f || levelUpPending || IsGameOver) return;
        float a = heldBossExp; heldBossExp = 0f;
        GainExp(a);
    }

    // 2026-11-06 共通カードの固定の報酬(CardRewards: COMBO PAY 等)。BONUS と同じ経路(分配の人数で割る。対戦は割らない)。
    // MILE の倍率のカードは掛けない。実際に整数として入った量を返す
    public int AddCardRewardMile(float amount)
    {
        if (amount <= 0f || IsGameOver || EscapeFrozen) return 0;
        bool versus = NetRunLauncher.IsMultiplayerRun && NetMatch.Mode != MultiplayerGameMode.Coop;
        float exact = (versus ? amount : Share(amount)) * LastDungeonMileMul; // 2026-12-01 ラスダン
        Track(3, amount, exact);
        int add = TakeWhole(ref mileCarry, exact);
        RunBonusMile += add;
        return add;
    }
    // 固定の EXP(カードを選んでいる最中はボスの EXP と同じく預かる)
    public void AddCardRewardExp(float amount)
    {
        if (amount <= 0f || IsGameOver || EscapeFrozen) return;
        GainBossExp(amount);
    }

    // 疾走のリングの代わりの MILE(全カードが Lv9 の時)
    int ShareRingMile(int amount) { float exact = Share(amount); Track(4, amount, exact); return TakeWhole(ref mileCarry, exact); }
    // 帰還/YES で整数にした後(距離の分の整数化が残りの端数を含むので、ここで空にする)
    void ConsumeMileCarry() { mileCarry = 0f; System.Array.Clear(MileBaseDbg, 0, 5); System.Array.Clear(MileExactDbg, 0, 5); }

    // 中断データ
    void FillRewardSnapshot(RunCheckpoint.Data d)
    {
        d.mileShare = MileShareCount;
        d.mileCarry = mileCarry; d.carryEnemy = d.carryBoss = d.carryBonus = d.carryRing = 0f;
        d.heldBossExp = heldBossExp;
        d.pendingLevelUps = pendingLevelUpCount; // ボスの報酬の直後は、ボス戦の間のレベルアップがまだ順番待ち
    }
    void RestoreRewardSnapshot(RunCheckpoint.Data d)
    {
        MileShareCount = Mathf.Clamp(d.mileShare > 0 ? d.mileShare : 1 + CpuParty.Allies.Count, 1, 8);
        shareMetersBanked = 0; shareMetersAt = 0f; // 中断データはソロ/CPU サポートだけ(途中で人数は変わらない)
        mileCarry = Mathf.Repeat(d.mileCarry + d.carryEnemy + d.carryBoss + d.carryBonus + d.carryRing, 1f); // 以前の形(経路ごと)も1つへ
        System.Array.Clear(MileBaseDbg, 0, 5); System.Array.Clear(MileExactDbg, 0, 5);
        heldBossExp = d.heldBossExp;
        pendingLevelUpCount = Mathf.Max(0, d.pendingLevelUps);
    }
}
