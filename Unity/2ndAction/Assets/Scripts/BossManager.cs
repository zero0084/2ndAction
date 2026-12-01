using UnityEngine;

// Watches run distance and triggers a boss checkpoint every bossRepeatInterval
// starting from the very first one, freezing regular enemy spawning and
// spawning however many dragons/majins that checkpoint calls for. The
// counts are derived purely from the checkpoint's index rather than
// tracked incrementally, so the schedule always matches:
//
//   checkpoint 1 (1000m): dragon x1
//   checkpoint 2 (2000m): dragon x2
//   checkpoint 3 (3000m): dragon x3
//   checkpoint 4 (4000m): dragon x4
//   checkpoint 5 (5000m): majin x1 (dragon count wraps back to 0)
//   checkpoint 6 (6000m): majin x1, dragon x1
//   checkpoint 7 (7000m): majin x1, dragon x2
//   checkpoint 9 (9000m): majin x1, dragon x4
//   checkpoint 10 (10000m): majin x2 (dragon count wraps back to 0)
//   checkpoint 11 (11000m): majin x2, dragon x1
//   ...
//
// i.e. majinCount = checkpointIndex / majinCycleLength (integer division),
// dragonCount = checkpointIndex % majinCycleLength.
public partial class BossManager : MonoBehaviour
{
    public static BossManager Instance { get; private set; }

    public Transform player;
    public Sprite squareSprite;
    public Sprite[] dragonIdleFrames;
    public Sprite[] dragonChargeFrames;
    public Sprite[] dragonFireFrames;
    public Sprite[] majinIdleFrames;
    public Sprite[] majinAttackFrames;

    // Boss Defeat Presentation pass - shared between Dragon/Majin (see
    // DragonController/MajinController's own finalHitSparkSprite/
    // bossDeathSmokeSprite fields, which these get copied into at spawn).
    public Sprite bossHitSparkSprite;
    public Sprite bossDeathSmokeSprite;

    // ボス撃破時の飛散パーティクル色(2026-09-10) - マスター指定「ドラゴン=
    // 赤、機械龍=黄、魔人=紫」。各Spawn*でController.defeatBurstColorへ
    // コピーする。雑魚敵の青はEnemyController側の既定値。
    public Color dragonDefeatBurstColor = new Color(1f, 0.3f, 0.18f, 1f);
    public Color majinDefeatBurstColor = new Color(0.7f, 0.35f, 1f, 1f);
    // No dedicated files yet - PlaySfx is null-safe, so these can stay
    // unassigned without breaking anything (see SceneBuilder).
    public AudioClip bossFinalHitSe;
    public AudioClip bossDefeatSe;

    public bool deathDefaultFacingRight = true;

    // Distance Level Design Ver.1, item 8 - Death/Grim Reaper. Explicitly
    // NOT a fight - no collider, no damage, no chase, no HP - "戦闘仕様・
    // 無敵仕様・追跡速度などは後で設計" per the brief; this is only the
    // "100,000m検知 -> Death出現 -> ゲーム継続" confirmation the brief asks
    // for this pass, nothing more. null-safe - never spawns without art.
    public Sprite deathSprite;
    public float deathSpawnDistance = 100000f;
    public float deathSpawnBehindPlayer = 6f;
    bool deathSpawned;

    public float bossRepeatInterval = 1000f;
    // Every this-many checkpoints, the majin count steps up by one and the
    // dragon count wraps back to 0 (see the table above).
    public int majinCycleLength = 5;

    // Bugfix 2026-09-06 - "Boss→現状より明確に巨大であること". Dragon/
    // MechanicalDragon/Death (GrimReaper) share this single scale field -
    // no separate Visual child exists for any of them (SpriteRenderer/
    // Collider/Rigidbody all live on the same Transform, see SpawnDragon's
    // own comment), so this is the one existing lever for their size and it
    // scales the Collider right along with the Visual, same as it always
    // has - not a new side effect introduced here.
    public float dragonScale = 2.3f;
    public float dragonStandoffDistance = 8f;
    public float dragonSpacing = 4f;
    public float dragonScatterJitter = 2f;
    public int dragonMaxHp = 200;

    // Majin sits further back than the dragons by default (dragonStandoffDistance
    // is its own zero point) so a mixed encounter reads as two distinct
    // depths rather than everything piled on the same line.
    public float majinScale = 2.7f; // Bugfix 2026-09-06 - see dragonScale's own comment
    public float majinStandoffDistance = 16f;
    public float majinSpacing = 6f;
    public float majinScatterJitter = 2.5f;
    // maxHp is set per-encounter as dragonMaxHp * majinHpMultiplier rather
    // than a fixed field, so tuning the dragon's HP keeps the two in sync.
    public float majinHpMultiplier = 6f;

    // Safety net for the scatter: caps the nearest boss's distance so at
    // least one of each type is always visible the moment the encounter
    // starts, regardless of how the random jitter/shuffle played out.
    public float maxGuaranteedVisibleDistance = 16f;

    // ===== 荒野街道ボス追加(2026-09-20) =====
    // 荒野街道の固定スケジュール(距離→ボス)。true(既定)なら従来の
    // 「1000mごとにドラゴン/魔人」の周期ロジックの代わりにこの表で出現する
    // (従来ロジックのコードは残してあり、falseで復帰できる)。
    // (2026-09-26) Debug Modeでの距離短縮(0.2倍)は廃止 - 距離ワープボタンで代替する。
    // 100,000mの死神は従来どおり別系統(SpawnDeath、Gateにはならない)。
    public bool useWildSchedule = true;
    [System.Serializable]
    public class WildBossArt
    {
        public WildBossKind kind;
        public Sprite idle, move, windup, attack;
    }
    public WildBossArt[] wildArt;

    // ===== ボス遭遇スケジュール(1000m周期の階層構造) =====
    // 優先順位: 10,000m単位の専用大型ボス > 5,000m単位のゴブリン・ウルフライダー > 1,000m単位の巨大オオカミ。
    // 10,000m単位は同じ地点で下位のボスを重複出現させない。100,000mは死神(SpawnDeath)なのでゲートを作らない。
    public float gateIntervalMeters = 1000f;
    public int wolfMaxCount = 4;               // 巨大オオカミの最大同時出現数
    public float wolfCountStepMeters = 12000f; // この距離ごとに1体増える
    public int riderMaxCount = 3;              // ウルフライダーの最大同時出現数
    public float riderCountStepMeters = 20000f;
    public float smallBossHpPerKm = 0.03f;     // 距離に応じた雑魚ボスHP倍率(1+km*この値、上限3倍)
    static readonly WildBossKind[] TenKmBosses =
    {
        WildBossKind.Serpent, WildBossKind.Cyclops, WildBossKind.Spider, WildBossKind.Golem, WildBossKind.Griffin,
        WildBossKind.Hydra, WildBossKind.Demon, WildBossKind.Dragon, WildBossKind.BlackKnight,
    };
    int gateK = 1;               // 次に来るゲートは gateK * gateIntervalMeters(m)
    int currentGateK = 1;
    int aliveWildThisEncounter;

    // ===== 自然洞窟ボス追加(2026-09-22) =====
    // 荒野街道(WildBossKind/ResolveGate/SpecFor/SpawnWild)をそのまま流用し、
    // ステージが自然洞窟の間だけこちらの表を使う並行実装。ゲート進行(gateK/
    // currentGateK/aliveWildThisEncounter/100,000mの死神)自体はステージに
    // 依存しない共通の仕組みなのでそのまま共有し、「kが来たときにどのボスを
    // 出すか/どう生成するか」だけをステージで分岐する。
    bool IsCaveStage => GameManager.Instance != null && GameManager.Instance.ActiveRunStageId == "natural_cave";

    [System.Serializable]
    public class CaveBossArt
    {
        public CaveBossKind kind;
        public Sprite idle, move, windup, attack;
    }
    public CaveBossArt[] caveArt;

    public int centipedeMaxCount = 4;               // 巨大ムカデの最大同時出現数
    public float centipedeCountStepMeters = 12000f;
    public int scorpionCaveMaxCount = 3;            // 巨大サソリの最大同時出現数
    public float scorpionCaveCountStepMeters = 20000f;

    static readonly CaveBossKind[] CaveTenKmBosses =
    {
        CaveBossKind.Mole, CaveBossKind.Troll, CaveBossKind.Worm, CaveBossKind.CrystalGolem, CaveBossKind.Bat,
        CaveBossKind.ScorpionKing, CaveBossKind.Basilisk, CaveBossKind.Drake, CaveBossKind.AncientDemon,
    };

    // 荒野街道のResolveGateと全く同じ形(優先順位: 10,000m専用大型 > 5,000m系
    // > 1,000m系。同じkで複数種類が重複することはif/else-ifの構造上起きない)。
    bool ResolveCaveGate(int k, out CaveBossKind kind, out int count)
    {
        float meters = k * gateIntervalMeters;
        count = 1;
        if (k % 10 == 0)
        {
            int idx = (k / 10 - 1) % 10;
            if (idx >= CaveTenKmBosses.Length) { kind = CaveBossKind.Centipede; return false; }
            kind = CaveTenKmBosses[idx];
            return true;
        }
        if (k % 5 == 0)
        {
            kind = CaveBossKind.Scorpion;
            count = Mathf.Clamp(1 + Mathf.FloorToInt(meters / Mathf.Max(1f, scorpionCaveCountStepMeters)), 1, Mathf.Max(1, scorpionCaveMaxCount));
            return true;
        }
        kind = CaveBossKind.Centipede;
        count = Mathf.Clamp(1 + Mathf.FloorToInt(meters / Mathf.Max(1f, centipedeCountStepMeters)), 1, Mathf.Max(1, centipedeMaxCount));
        return true;
    }

    // k番目のゲート(k*1000m)に出すボス。falseなら通常ボスのゲートは無い(100,000mの死神など)。
    bool ResolveGate(int k, out WildBossKind kind, out int count)
    {
        float meters = k * gateIntervalMeters;
        count = 1;
        if (k % 10 == 0)
        {
            int idx = (k / 10 - 1) % 10;
            if (idx >= TenKmBosses.Length) { kind = WildBossKind.Wolf; return false; }
            kind = TenKmBosses[idx];
            return true;
        }
        if (k % 5 == 0)
        {
            kind = WildBossKind.GoblinRider;
            count = Mathf.Clamp(1 + Mathf.FloorToInt(meters / Mathf.Max(1f, riderCountStepMeters)), 1, Mathf.Max(1, riderMaxCount));
            return true;
        }
        kind = WildBossKind.Wolf;
        count = Mathf.Clamp(1 + Mathf.FloorToInt(meters / Mathf.Max(1f, wolfCountStepMeters)), 1, Mathf.Max(1, wolfMaxCount));
        return true;
    }

    // ===== 天空回廊ボス追加(2026-09-25) =====
    // 荒野街道/自然洞窟と同じゲート進行を共有し、天空回廊の間だけこの表を使う。
    //   10,000m単位: 専用大型ボス(ベヒーモス〜天界の守護者) > 5,000m単位: 魔人 > 1,000m単位: ドラゴン
    // ドラゴン/魔人は既存のDragonController/MajinController(天空回廊の元々のボス)をそのまま使う。
    bool IsSkyStage => GameManager.Instance != null && GameManager.Instance.ActiveRunStageId == "sky_corridor";

    [System.Serializable]
    public class SkyBossArt
    {
        public SkyBossKind kind;
        public Sprite idle, move, windup, attack;
    }
    public SkyBossArt[] skyArt;

    public int skyDragonMaxCount = 4;               // ドラゴンの最大同時出現数
    public float skyDragonCountStepMeters = 12000f; // この距離ごとに1体増える
    public int skyMajinMaxCount = 3;                // 魔人の最大同時出現数
    public float skyMajinCountStepMeters = 10000f;  // 15,000m以降で2体、25,000m以降で3体
    public float skyDragonLandingFromMeters = 3000f; // この距離以降のドラゴンは着地噛みつきも使う

    static readonly SkyBossKind[] SkyTenKmBosses =
    {
        SkyBossKind.Behemoth, SkyBossKind.Titan, SkyBossKind.Jellyfish, SkyBossKind.Leviathan, SkyBossKind.Fenrir,
        SkyBossKind.SkyGolem, SkyBossKind.Phoenix, SkyBossKind.SkySerpent, SkyBossKind.Guardian,
    };

    bool ResolveSkyGate(int k, out SkyBossKind kind, out int count)
    {
        float meters = k * gateIntervalMeters;
        count = 1;
        if (k % 10 == 0)
        {
            int idx = (k / 10 - 1) % 10;
            if (idx >= SkyTenKmBosses.Length) { kind = SkyBossKind.Dragon; return false; } // 100,000m = 死神
            kind = SkyTenKmBosses[idx];
            return true;
        }
        if (k % 5 == 0)
        {
            kind = SkyBossKind.Majin;
            count = Mathf.Clamp(1 + Mathf.FloorToInt((meters - 5000f) / Mathf.Max(1f, skyMajinCountStepMeters)), 1, Mathf.Max(1, skyMajinMaxCount));
            return true;
        }
        kind = SkyBossKind.Dragon;
        count = Mathf.Clamp(1 + Mathf.FloorToInt(meters / Mathf.Max(1f, skyDragonCountStepMeters)), 1, Mathf.Max(1, skyDragonMaxCount));
        return true;
    }

    // ===== LAST CORRIDOR(ラストダンジョン、2026-09-29 / ボス構成 2026-10-05) =====
    // 専用ボスは作らず、3ステージの既存ボスを使う。0〜89km の関門は格(1,000m/5,000m/10,000m)ごとのプールから抽選
    // (LastDungeonBossTuning / BossManager.LastDungeon.cs)。90〜98km はボスラッシュ、99km〜は関門なし、100km は三姉妹。
    public const string LastStageId = "last_corridor";

    // ===== ラストダンジョン: ボスラッシュ(90,000〜98,000m)と節目のボスの抽選は BossManager.LastDungeon.cs(2026-10-05) =====

    // 台本のボス戦(100,000mの三姉妹): 通常の関門と同じく距離を止め、雑魚/障害物を止め、ボス曲にする。
    public void BeginScriptedBossPhase(BossBgmTier tier, string musicKey)
    {
        IsBossPhase = true;
        // 2026-11-28: マルチ(三姉妹戦)= 全員を戦いの並びで止める(前のラッシュで「再開」のままだと足止めの合図が出なかった)。
        //  三姉妹の入れ替わり(前半の1人ずつの間)でボスが居ない瞬間も、勝利までは止めたまま(scriptedHold)
        if (MpRun.On || ReaperSisterBoss.HaltFight) { RunResumed = false; scriptedHold = true; } // 2026-11-28 依頼⑦(追加): ソロも三姉妹を全員倒すまで止めたまま(前のラッシュの「再開」を持ち越さない)
        BossMusicTier = tier;
        BossMusicKey = musicKey;
        BossDefeatedThisPhase = false;
        if (GameManager.Instance != null) { GameManager.Instance.ClampMaxDistanceTo(GameManager.Instance.MaxDistance); GameManager.Instance.BeginBossDistanceExclusion(); }
        if (TerrainManager.Instance != null) TerrainManager.Instance.ClearAllEnemies();
    }
    public void MarkScriptedBossDefeated() { BossDefeatedThisPhase = true; scriptedHold = false; }
    bool scriptedHold;
    public void EndScriptedBossPhase()
    {
        scriptedHold = false;
        EndBossPhase();
        if (GameManager.Instance != null) GameManager.Instance.EndBossDistanceExclusion();
    }
    bool IsLastStage => GameManager.Instance != null && GameManager.Instance.ActiveRunStageId == LastStageId;
    enum GateFamily { Wild, Cave, Sky }
    struct LastBoss { public GateFamily family; public int kind; public LastBoss(GateFamily f, int k) { family = f; kind = k; } }
    static readonly LastBoss[] LastTenKmBosses =
    {
        new LastBoss(GateFamily.Wild, (int)WildBossKind.Golem),
        new LastBoss(GateFamily.Cave, (int)CaveBossKind.CrystalGolem),
        // 30km(崩壊。床の下が深い断面)は飛ぶフェニックス、60km(奈落。床が細い橋)は下からせり上がるタイタン
        // (タイタンは床の後ろから現れる演出なので、断面の深い区間では体のほとんどが断面に隠れて見えなかった: 2026-09-30)
        new LastBoss(GateFamily.Sky, (int)SkyBossKind.Phoenix),
        new LastBoss(GateFamily.Wild, (int)WildBossKind.Hydra),
        new LastBoss(GateFamily.Cave, (int)CaveBossKind.Basilisk),
        new LastBoss(GateFamily.Sky, (int)SkyBossKind.Titan),
        new LastBoss(GateFamily.Wild, (int)WildBossKind.BlackKnight),
        new LastBoss(GateFamily.Cave, (int)CaveBossKind.AncientDemon),
        new LastBoss(GateFamily.Sky, (int)SkyBossKind.Guardian),
    };

    bool ResolveLastGate(int k, out GateFamily family, out int kind, out int count)
    {
        count = 1; kind = 0;
        family = GateFamily.Wild;
        bool beyond = LastDungeonFlow.BeyondActive && k > 100; // ONE MORE MILE? の YES の後(2026-10-13 第3弾): 101km 以降は通常の関門が戻る
        if (!beyond && RushEnabled && k >= RushFirstK) return k <= RushLastK; // 90〜98k=ボスラッシュ(StartRushGateが出す)、99k以降=関門なし(静寂区間→三姉妹)
        if (k < 1 || (k >= 100 && !beyond)) return false;          // 100,000m = 三姉妹/死神
        if (!beyond && LastTempoSkipsGate(k)) return false;        // 2026-11-30: 21〜89km は 5km ごとだけ(間の 1km は関門なし)
        // 関門はある(種類は戦闘の開始時にプールから抽選する: StartLastMilestoneGate)。ここでは格のプールの先頭を返す(確認用)
        var ld = LastDungeonBossTuning.I;
        var pool = k % 10 == 0 ? ld.pool10k : k % 5 == 0 ? ld.pool5k : ld.pool1k;
        if (pool != null && pool.Count > 0) ParseKey(pool[0], out family, out kind);
        return true;
    }

    // 2026-11-03(中盤のテンポ): 通常マップの 20〜90km は 5km ごとの関門だけ(DifficultyTuning)。0〜20km と 90km 以降は今までどおり
    bool TempoSkipsGate(int k) => !IsLastStage && DifficultyTuning.SkipsGate(k, gateIntervalMeters);
    // 2026-12-01(マスター決定: ラスダンまで来たご褒美): ラスダンの 25〜85km の関門のボスの撃破 MILE を上げる(試作 ×2、LastDungeonBossTuning.midGateMileMul)。
    //  ボスラッシュ(90km〜)/三姉妹/ONE MORE MILE? の後/1〜20km は今までどおり。出現の時に決める(マルチは HOST の値が全員に配られる)
    int LastGateMile(int mile)
    {
        if (mile <= 0 || !IsLastStage || RushGateK > 0 || (CurrentBossEncounter != null && CurrentBossEncounter.continuous)) return mile;
        if (Debug.isDebugBuild && DevLastEveryKm) return mile; // 開発用の比較(変更前 = 1km ごと・倍率なし)
        var ld = LastDungeonBossTuning.I;
        int k = currentGateK;
        if (k < ld.midMileFromK || k > ld.midMileToK || (LastDungeonFlow.BeyondActive && k > 100)) return mile;
        return Mathf.RoundToInt(mile * Mathf.Max(0f, ld.midGateMileMul));
    }
    // BONUS ZONE(2026-12-01): ラスダンで省いた 1km の地点(21〜89km の 5km の倍数でない所)。通常マップの DifficultyTuning.SkipsGate と同じ使い方
    public static bool LastStageSkipsGateKm(int k) => Instance != null && Instance.IsLastStage && !(LastDungeonFlow.BeyondActive && k > 100) && Instance.LastTempoSkipsGate(k);
    // 2026-11-30(ラスダン中盤のテンポ): ボスの間隔だけ通常マップと同じ形にする(HP/被ダメージ/回復などの DifficultyTuning はラスダンへ当てない)。
    //  0〜20km は 1km ごと、21〜89km は 5km ごと(5km = 中 / 10km = 大の格はそのまま)。90km からのボスラッシュは対象外
    public static bool DevLastEveryKm; // 開発用(変更前との比較だけ): ラスダンの関門を今までどおり 1km ごとにする(-ldEveryKm 1)
    bool LastTempoSkipsGate(int k)
    {
        var ld = LastDungeonBossTuning.I;
        if (!ld.fiveKmGatesAfter || (Debug.isDebugBuild && DevLastEveryKm)) return false;
        return k > ld.everyKmUntilK && k < RushFirstK && k % 5 != 0;
    }

    void SkipEmptyGates()
    {
        int guard = 0;
        if (IsLastStage)
        {
            while (guard++ < 20 && !ResolveLastGate(gateK, out _, out _, out _)) gateK++;
        }
        else if (IsSkyStage)
        {
            while (guard++ < 20 && (!ResolveSkyGate(gateK, out _, out _) || FinaleSkipsGate(gateK) || TempoSkipsGate(gateK))) gateK++;
        }
        else if (IsCaveStage)
        {
            while (guard++ < 20 && (!ResolveCaveGate(gateK, out _, out _) || FinaleSkipsGate(gateK) || TempoSkipsGate(gateK))) gateK++;
        }
        else
        {
            while (guard++ < 20 && (!ResolveGate(gateK, out _, out _) || FinaleSkipsGate(gateK) || TempoSkipsGate(gateK))) gateK++; // 2026-10-24: 91〜94km は雑魚の大群(関門なし)
        }
    }

    float WildTargetDistance()
    {
        return gateK * gateIntervalMeters;
    }

    float CurrentTargetDistance() => useWildSchedule ? WildTargetDistance() : nextBossDistance;

    public bool IsBossPhase { get; private set; }

    // 2026-10-15 第2弾: ボスの EXP の格は「関門の役割」で決める(1km の関門 = 小 / 5km = 中 / 10km = 大 / ボスラッシュ = 大)。
    // 以前(第1弾)はボスの種類で決めていて、11km 以降の 1km の関門で撃破済みの大ボスが再戦に出ると、毎km 大ボスの EXP(次の Lv の 80%)が入り、
    // レベルアップが速くなりすぎていた(12km の 1km の関門で 984 EXP)。MILE は今までどおり種類と強さで決める。
    // メカドラゴン / 死神(特別)は種類のまま。関門の外(開発用の出現など)も種類のまま。
    public RunRewards.BossClass GateRewardClass(string key)
    {
        var byKind = RunRewards.ClassOf(key);
        if (byKind == RunRewards.BossClass.Elite) return byKind;
        // 2026-10-24: 95〜99km の3連戦は格ごと(C1/C2 = 小、C3 = 中。15体 + 関門の報酬5回でレベルアップが多くなりすぎないように)
        if (CurrentTrio != null && IsBossPhase) { int c = CurrentTrio.classes[Mathf.Clamp(CurrentTrio.idx, 0, CurrentTrio.classes.Count - 1)]; return c >= 2 ? RunRewards.BossClass.Mid : RunRewards.BossClass.Small; }
        if (RushGateK > 0 || (CurrentBossEncounter != null && CurrentBossEncounter.continuous)) return RunRewards.BossClass.Big;
        int k = currentGateK;
        if (!IsBossPhase || k <= 0) return byKind;
        return k % 10 == 0 ? RunRewards.BossClass.Big : k % 5 == 0 ? RunRewards.BossClass.Mid : RunRewards.BossClass.Small;
    }
    static string KindKey(WildBossKind k) => "Wild/" + k;
    static string KindKey(CaveBossKind k) => "Cave/" + k;
    static string KindKey(SkyBossKind k) => "Sky/" + k;
    // Bugfix 2026-09-06, item "Boss戦中Distance停止" - called by GameManager
    // exactly where Boss Reward processing actually finishes (SaveCheckpoint
    // time), NOT at the boss's own death - see CheckEncounterComplete's own
    // comment for why IsBossPhase itself no longer flips false there.
    // 2026-10-16 第6弾: ラスダン(ソロ/CPU)では、ラッシュの間に選べなかったレベルアップを、三姉妹戦の前に全部処理する。
    // 選択が残っている/開いている間は三姉妹戦を始めない(念のため最長 10秒)
    float finaleWaitFrom = -1f;
    public int FinaleWaitedForChoices { get; private set; }
    bool FinaleWaitsForChoices()
    {
        var gm = GameManager.Instance;
        if (!IsLastStage || FinaleAt100k == null || gm == null || NetRunLauncher.IsMultiplayerRun || WorldProgress.FrontHigh < deathSpawnDistance) return false;
        bool pending = gm.PendingLevelUpCount > 0 || gm.LevelUpPending || gm.IsRewardSequenceRunning || gm.BossRewardDeferredPending;
        if (!pending) { finaleWaitFrom = -1f; return false; }
        if (finaleWaitFrom < 0f) { finaleWaitFrom = Time.unscaledTime; FinaleWaitedForChoices++; Debug.Log($"[LastDungeon] 100km: {gm.PendingLevelUpCount} level-up choice(s) left - the sisters wait until they are done"); }
        return Time.unscaledTime - finaleWaitFrom < 10f;
    }

    public void EndBossPhase()
    {
        IsBossPhase = false; BossMusicKey = null; BossDefeatedThisPhase = false;
        ResetRematchEncounter();
        CurrentBossEncounter = null; encounterHasCave = false; bossKeys.Clear(); RushGateK = 0; CurrentTrio = null;
        if (RunResumed) Debug.Log($"[BossRun] BossPhaseEnd after resumed run (d={(GameManager.Instance != null ? GameManager.Instance.MaxDistance : 0f):F0})");
        RunResumed = false; encounterResumable = false;
        if (pendingChosen) { nextGateNotBefore = Time.time + Mathf.Max(0f, BossBattleTuning.I.pendingSafeDelay); pendingChosen = false; }
    }

    // ===================================================================== //
    // ボス戦の強化(2026-10-01): 時間内に倒せなければラン再開 / ボスが残る間は次のボスを保留
    // ===================================================================== //
    // IsBossPhase … ボスの遭遇が続いている(=次の距離のボスを始めない)。ラン再開後もボスが残る限りtrue。
    // HoldsRun    … ランを止めている(距離が進まない/雑魚/障害物を出さない)。ラン再開でfalseになる。
    // SpawnsHeld  … 雑魚の出現を止めている(ラン再開から zakoResumeDelay 秒は止めたまま)。
    public bool RunResumed { get; private set; }
    // 2026-11-24(マスター依頼: マルチで1人のボス戦/カード選択が全員の停止に広がる): マルチでは、ボスを倒した時点で止めるのをやめる
    //  (以前は報酬を選び終えるまで = HOST がとどめを刺した時は HOST のカード選択の間じゅう、闘技場にいる全員と後から着いた人が止まっていた)。
    //  報酬のカードを選ぶ本人だけが止まる(PlayerController.NetIsChoosing)。シングルは従来どおり報酬まで止める
    public bool HoldsRun => IsBossPhase && !RunResumed && !MpBossFightOver;
    // 2026-11-25(マスター依頼 第2): マルチでは「全部のボスに致命の一撃が入った」時点で、足止めと雑魚の出現の停止をやめる。
    //  以前は撃破の扱い(BossDefeatedThisPhase)が倒れる演出(約2秒)の後で、その間は闘技場の全員が止まり、
    //  さらに報酬を選び終えるまで(=遭遇の終わり)雑魚が出なかった(HOST がカードを選ぶ間、ほかの人の前に雑魚が出ない)。
    //  倒れる演出・報酬の選択はそのまま(選ぶ本人だけ止まる)。ラッシュ/3連戦/乱入は今まで通り(次のボスがいる)
    public bool MpBossFightOver => MpRun.On && IsBossPhase && (BossDefeatedThisPhase
        || (mpFightSeen && mpNoFightSince >= 0f && Time.time - mpNoFightSince >= 0.3f && CurrentTrio == null && !MapRushActive && !AirRaidActive && !scriptedHold));
    bool mpFightSeen; float mpNoFightSince = -1f;
    void TickMpFightOver()
    {
        if (!IsBossPhase || !MpRun.On) { mpFightSeen = false; mpNoFightSince = -1f; return; }
        if (BossBattle.AnyBossFighting) { mpFightSeen = true; mpNoFightSince = -1f; }
        else if (mpFightSeen && mpNoFightSince < 0f) { mpNoFightSince = Time.time; NetMatch.MarkDirty(); Debug.Log($"[BossRun] multiplayer: every boss has taken its lethal hit -> the run is not held (defeat presentation/reward continue)"); }
    }
    public bool SpawnsHeld => IsBossPhase && !MpBossFightOver && (!RunResumed || Time.time - resumedAt < BossBattleTuning.I.zakoResumeDelay || MapRushActive || AirRaidActive); // 2026-11-04: 空中ボスの乱入の間も雑魚を足さない(画面を散らかさない) / 2026-10-15: 各マップのラッシュの間は雑魚を出さない(出して消すの繰り返しにしない)
    public float EncounterSeconds => encounterTimer;
    public float ResumeSecondsTotal => resumeSeconds;
    public float ResumeSecondsLeft => Mathf.Max(0f, resumeSeconds - encounterTimer);
    public bool ResumeCountdownVisible => encounterResumable && IsBossPhase && !RunResumed && !BossDefeatedThisPhase && AliveBossCount > 0 && encounterTimer > 0f && ResumeSecondsLeft <= 5f;
    public int ResumeCount { get; private set; }
    public int PendingSkippedCount { get; private set; }
    public string LastGateDecision { get; private set; } = "";
    public int CurrentGateIndex => currentGateK;
    public int NextGateIndex => gateK;
    bool encounterResumable, pendingChosen;
    float encounterTimer, resumeSeconds, resumedAt, nextGateNotBefore;
    int catchUpFloorK;
    string encounterKey = "";

    bool StageUsesBattle => GameManager.Instance != null && (System.Array.IndexOf(BossBattleTuning.I.resumeStages, GameManager.Instance.ActiveRunStageId) >= 0 || IsLastStage);

    void BeginEncounterClock(string key)
    {
        encounterKey = key;
        // 2026-10-07: 通常のボス戦は倒すまで続く(時間切れで通常のランへ戻る「ラン再開」は廃止)。未決着のまま進むと次のボスが
        // 不自然な場面に出ていたため。ラスダン 90km 以降のボスラッシュ(走りながら距離でボスが加わる)は別の仕組み(RushGateK)で変わらない。
        encounterResumable = false;
        RunResumed = false;
        encounterTimer = -2.2f; // 登場の演出のぶん(ボスへ集中できる時間は「倒すまでの秒数」に含めない)
        var tn = BossBattleTuning.I;
        var e = tn.For(key);
        int k = currentGateK;
        resumeSeconds = e.resumeSecondsOverride > 0f ? e.resumeSecondsOverride : k % 10 == 0 ? tn.resumeSpecial : k % 5 == 0 ? tn.resumeStrong : tn.resumeNormal;
        Debug.Log($"[BossRun] EncounterStart key={key} gate={k * gateIntervalMeters:F0}m resumeAfter={(encounterResumable ? resumeSeconds.ToString("F0") + "s" : "off")}");
    }

    void TickResume()
    {
        if (!IsBossPhase || RunResumed || BossDefeatedThisPhase) return;
        if (AliveBossCount <= 0) return;
        // 撃破の演出中(倒れている最中)は数えない: 倒した直後にラン再開にならないように
        if (!BossBattle.AnyBossFighting && AliveMajinCount <= 0) return;
        encounterTimer += Time.deltaTime; // 戦闘の経過時間(記録/表示用)。2026-10-07: 通常のボス戦は時間でラン再開しない(encounterResumable は常に false)
        if (encounterResumable && encounterTimer >= resumeSeconds) ResumeRun();
    }

    public void ResumeRun()
    {
        if (RunResumed || !IsBossPhase) return;
        RunResumed = true;
        resumedAt = Time.time;
        ResumeCount++;
        if (GameManager.Instance != null) GameManager.Instance.ResumeBossDistance();
        Debug.Log($"[BossRun] RunResumed key={encounterKey} after {encounterTimer:F1}s alive={AliveBossCount} d={(GameManager.Instance != null ? GameManager.Instance.MaxDistance : 0f):F0}");
        BossBattleHud.Banner("ラン再開! ボスはまだ追ってくる", new Color(1f, 0.55f, 0.35f), BossBattleTuning.I.resumeBannerSeconds);
        if (AudioManager.Instance != null) AudioManager.Instance.PlaySe(SeId.BossWarning);
    }

    // 遭遇の終わり(撃破)に次の関門を決める。ラン再開中に通過した関門は「1つだけ保留して後で出す」(またはすべて飛ばす)。
    // 同じ関門を二重に出さない/保留を積み上げない: 保留を選んだら、その時点までに通過した関門はすべて済み扱い(catchUpFloorK)。
    void ChooseNextGate()
    {
        int baseNext = currentGateK + 1;
        float d = GateDistance(); // 2026-10-11: 通過済みの関門も共有世界の進行距離で数える(以前は HOST 自身の距離)
        int passedMax = Mathf.FloorToInt((d + 0.5f) / Mathf.Max(1f, gateIntervalMeters));
        int from = Mathf.Max(baseNext, catchUpFloorK);
        if (passedMax >= from)
        {
            int best = -1, bestTier = -1;
            for (int k = from; k <= passedMax; k++)
            {
                if (!GateExists(k)) continue;
                int tier = k % 10 == 0 ? 2 : k % 5 == 0 ? 1 : 0;
                if (tier >= bestTier) { bestTier = tier; best = k; }
            }
            catchUpFloorK = passedMax + 1;
            if (best > 0 && BossBattleTuning.I.pendingMode == BossPendingMode.PendingOne)
            {
                PendingSkippedCount += Mathf.Max(0, passedMax - from); // 選ばれなかった関門
                gateK = best;
                pendingChosen = true;
                LastGateDecision = $"pending {best * gateIntervalMeters:F0}m (passed {from * gateIntervalMeters:F0}-{passedMax * gateIntervalMeters:F0}m while the boss was alive)";
            }
            else
            {
                PendingSkippedCount += passedMax - from + 1;
                gateK = passedMax + 1;
                LastGateDecision = $"skipped {from * gateIntervalMeters:F0}-{passedMax * gateIntervalMeters:F0}m";
            }
        }
        else
        {
            gateK = Mathf.Max(baseNext, catchUpFloorK);
            LastGateDecision = $"next {gateK * gateIntervalMeters:F0}m";
        }
        SkipEmptyGates();
        Debug.Log($"[BossRun] NextGate {LastGateDecision} -> gate {gateK * gateIntervalMeters:F0}m (d={d:F0})");
    }

    bool GateExists(int k)
    {
        if (IsLastStage) return ResolveLastGate(k, out _, out _, out _);
        if (FinaleSkipsGate(k) || TempoSkipsGate(k)) return false;
        if (IsSkyStage) return ResolveSkyGate(k, out _, out _);
        if (IsCaveStage) return ResolveCaveGate(k, out _, out _);
        return ResolveGate(k, out _, out _);
    }

    // ===== BGM用(2026-09-29): 今のボス戦の曲の系統と、撃破済みか =====
    // 1000mごと=通常 / 5000mごと=強敵 / 10000mごと=特殊。キーは「ステージ/ボスの種類」(個別曲の上書きに使う)。
    public BossBgmTier BossMusicTier { get; private set; }
    public string BossMusicKey { get; private set; }        // 戦闘が始まるまではnull(警告演出の間は道中曲のまま)
    public bool BossDefeatedThisPhase { get; private set; } // 撃破〜報酬選択の間(道中曲へ戻す)
    public bool DeathSpawned => deathSpawned;              // 100,000mの死神(専用曲)
    void SetBossMusic(int k, string kindName)
    {
        BossMusicTier = k % 10 == 0 ? BossBgmTier.Special : k % 5 == 0 ? BossBgmTier.Strong : BossBgmTier.Normal;
        string stage = GameManager.Instance != null ? GameManager.Instance.ActiveRunStageId : "";
        BossMusicKey = $"{stage}/{kindName}";
        BossDefeatedThisPhase = false;
    }
    public int BossesDefeated { get; private set; }
    public float NextBossDistance => CurrentTargetDistance();
    // Bugfix 2026-09-08 (Bug #001 診断フェーズ) - read-only surface for
    // BossDiagnostics' Freeze Snapshot ("AliveBossCount"/"CurrentBossCount").
    public int AliveDragonCount => Mathf.Max(0, aliveDragonsThisEncounter);
    public int AliveMajinCount => Mathf.Max(0, aliveMajinsThisEncounter);
    public int AliveWildCount => Mathf.Max(0, aliveWildThisEncounter);
    public int AliveBossCount => AliveDragonCount + AliveMajinCount + AliveWildCount;

    float nextBossDistance;
    int aliveDragonsThisEncounter;
    int aliveMajinsThisEncounter;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        nextBossDistance = EffectiveStartDistance();
    }

    float EffectiveRepeatInterval()
    {
        return bossRepeatInterval;
    }

    // First encounter is checkpoint 1 (one interval in), matching the
    // original dragon-only pacing the player is used to - not
    // majinCycleLength intervals in, which skipped every encounter before
    // the first majin appeared (checkpoints 1-4 never triggered at all).
    float EffectiveStartDistance()
    {
        return EffectiveRepeatInterval();
    }

    void Update() { using (FrameCost.Scope("BossMgr")) UpdateMeasured(); }
    void UpdateMeasured()
    {
        if (GameManager.Instance == null || !GameManager.Instance.HasStarted || GameManager.Instance.IsGameOver) return;
        // マルチプレイPhase 2 - JOIN側はボスを自分で出現させない(HOSTが出現を確定して共有する)。
        if (NetCombat.SuppressLocalBossSpawn) return;
        TickMpFightOver(); // 2026-11-25: マルチの「全部のボスに致命の一撃」(HOST だけ。JOIN は HOST の OpBossHold に従う)

#if UNITY_EDITOR
        // 動作確認用(Editor専用): F1〜F11で荒野街道ボスを即時出現(順序は
        // WildBossKind: Wolf, GoblinRider, Serpent, Cyclops, Spider, Golem,
        // Griffin, Hydra, Demon, Dragon, BlackKnight)。実機/ビルドには含まれない。
        // 自然洞窟ボス追加(2026-09-22) - F1〜F11は荒野街道の11種で既に埋まって
        // いるため、Shift+F1〜F11で自然洞窟ボス(CaveBossKind: Centipede,
        // Scorpion, Mole, Troll, Worm, CrystalGolem, Bat, ScorpionKing,
        // Basilisk, Drake, AncientDemon)を即時出現させる(Shift併用時は荒野
        // 街道側を発火させない)。
        bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        // 天空回廊ボス追加(2026-09-25) - Ctrl+F1〜F11で天空回廊ボス(SkyBossKind: Dragon, Majin,
        // Behemoth, Titan, Jellyfish, Leviathan, Fenrir, SkyGolem, Phoenix, SkySerpent, Guardian)。
        bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        for (int k = 0; k < 11; k++)
        {
            if (!Input.GetKeyDown(KeyCode.F1 + k)) continue;
            if (ctrl) DebugForceSpawnSky((SkyBossKind)k);
            else if (shift) DebugForceSpawnCave((CaveBossKind)k);
            else DebugForceSpawn((WildBossKind)k);
        }
        if (Input.GetKeyDown(KeyCode.Backspace)) { foreach (var wb in FindObjectsByType<WildBossBase>(FindObjectsSortMode.None)) wb.TakeDamage(99999, wb.CenterWorld); }
        if (Input.GetKeyDown(KeyCode.F12)) { GameManager.Instance.DebugSetInvincible(true); }
        if (Input.GetKeyDown(KeyCode.M)) { if (ctrl) DebugForceSpawnSky(SkyBossKind.Dragon, 4); else if (shift) DebugForceSpawnCave(CaveBossKind.Centipede, 4); else DebugForceSpawn(WildBossKind.Wolf, 4); }        // 複数体確認
        if (Input.GetKeyDown(KeyCode.N)) { if (ctrl) DebugForceSpawnSky(SkyBossKind.Majin, 3); else if (shift) DebugForceSpawnCave(CaveBossKind.Scorpion, 3); else DebugForceSpawn(WildBossKind.GoblinRider, 3); } // 複数体確認
        if (Input.GetKeyDown(KeyCode.R)) SpawnDeath();                                 // 死神
#endif

        // Distance Level Design Ver.1, item 8 - "100,000m検知 -> Death出現
        // -> ゲーム継続". Deliberately checked BEFORE the IsBossPhase guard
        // below (and independent of the 1000m checkpoint cycle entirely) -
        // Death is a one-time event that should still fire even if a
        // regular boss encounter happens to be in progress right at
        // 100,000m, and must never block or get blocked by it. Does NOT
        // end/pause the run - "100,000m到達でRunを強制終了しない".
        // マルチ(2026-10-11): HOST 自身の距離ではなく共有世界の進行距離(WorldProgress.FrontHigh: 最前の人の最高到達。シングルは自分の距離)。
        // JOIN が先頭でも、その人が 100,000m に着けば出る。一度出たら先頭が入れ替わっても/後ろへ下がっても二度と出さない(TryTrigger)
        // 2026-10-15: 各マップのラッシュが残っている間は出さない(99km の足止めで距離は止まるが、念のため)
        if (!deathSpawned && !ArenaMode.Active && !(IsBossPhase && (MapRushActive || TrioActive)) && !FinaleWaitsForChoices() && WorldProgress.FrontHigh >= deathSpawnDistance && WorldProgress.TryTrigger("death_100k")) // 開発用の闘技場では死神/三姉妹を出さない
        {
            deathSpawned = true;
            if (GameManager.Instance.DebugMode) Debug.Log($"[Distance] {Mathf.RoundToInt(deathSpawnDistance)} reached");
            // ラストダンジョン(2026-09-30): 追跡の死神ではなく、三姉妹との正式な戦闘(LastDungeonFlow)
            if (FinaleAt100k != null) FinaleAt100k();
            else SpawnDeath();
        }

        CaveBossTick(); // 自然洞窟ボス強化(2026-10-04): ボス区間をプレイヤーに追従
        TickResume();
        LastDungeonTick(); // ラスダンのボス構成(2026-10-05): ボスラッシュの増援/消えたボスの見張り/入口の足止め
        TrioTick();        // 通常マップの終盤(2026-10-24): 95〜99km のボス3体の関門の次のボス
        ZakoRushTick();    // 90〜95km の雑魚の大群の段階の知らせ
        AirRaidTick();     // 2026-11-04: 空中ボスの乱入(予告 → 出現 → 制限時間/関門の手前で飛び去る)
        if (IsBossPhase) return;
        if (Time.time < nextGateNotBefore) return; // 保留していたボスは、前のボスの報酬の後に少し空けてから
        if (SuppressGates) return; // ラストダンジョンの静寂区間〜エンディング: 通常のボスの関門を作らない
        // BONUS ZONE(2026-09-29): 区画の最中はボスを始めない(BonusZoneが次のボスの手前で自分から終わる)
        if (BonusZone.Instance != null && BonusZone.Instance.BlocksBoss) return;
        if (player == null || dragonIdleFrames == null || dragonIdleFrames.Length == 0) return;
        // ラスダン 90〜98km(2026-10-06): 走りながらのボスラッシュは距離を止めない(関門の演出/距離の固定を通らずに始める)
        if (TryStartSetRush()) return;       // 2026-11-06: 通常マップ 95〜98km の3体同時の組
        if (TryStartContinuousRush()) return;

        float targetDistance = CurrentTargetDistance();
        float gateDistance = GateDistance();
        if (gateDistance >= targetDistance)
        {
            // Reserved immediately (not inside StartBossPhase any more) so
            // this Update() guard (top of the method) stops re-triggering
            // on the very next frame while the Presentation pass is still
            // playing - MaxDistance stays >= nextBossDistance continuously
            // until the encounter actually ends, well after this moment.
            IsBossPhase = true;
            if (GameManager.Instance != null) GameManager.Instance.LogBoss("PhaseStart");

            // Distance Level Design Ver.1.1, item 1 - Boss Gate locks here:
            // snap Distance to EXACTLY this checkpoint (not whatever
            // fractional overshoot triggered this frame) - see
            // GameManager.ReportDistance's own early-return, which is what
            // actually keeps it frozen at this value for the rest of the
            // fight.
            if (GameManager.Instance != null)
            {
                // ボス戦の強化(2026-10-01): 保留していた関門(すでに通り過ぎている)では距離を関門まで戻さない
                float md = GameManager.Instance.MaxDistance;
                // 2026-11-24: マルチでは距離を関門へ戻さない(HOST だけ距離が変わり、端末ごとに距離がずれる原因だった)
                if (MpRun.On) Debug.Log($"[BossRun] Gate {targetDistance:F0}m (multiplayer: distances are not clamped, HOST={md:F0}m front={gateDistance:F0}m)");
                else if (md >= targetDistance - 0.5f && md - targetDistance < 30f) GameManager.Instance.ClampMaxDistanceTo(targetDistance);
                else if (md < targetDistance) Debug.Log($"[BossRun] Gate {targetDistance:F0}m reached by the front player P{WorldRange.WorldFrontPlayer} (front={gateDistance:F0}m, HOST={md:F0}m) - HOST distance not moved");
                else Debug.Log($"[BossRun] PendingGateStart {targetDistance:F0}m at d={md:F0}");
                // Bugfix 2026-09-06, item "Boss中Distanceの根本修正" - marks
                // the exact moment raw Player movement stops counting
                // toward Distance (see GameManager.BeginBossDistanceExclusion's
                // own comment for why this is needed on top of the
                // IsBossPhase freeze above).
                GameManager.Instance.BeginBossDistanceExclusion();
            }

            // Boss Milestone Presentation pass - wraps the existing
            // StartBossPhase (untouched below) as a callback; falls back to
            // calling it directly if the scene was built before this
            // manager existed, so a boss can never fail to spawn.
            int checkpointIndexForPresentation = Mathf.RoundToInt(targetDistance / EffectiveRepeatInterval());
            bool isFirstEncounter = useWildSchedule ? gateK == 1 : checkpointIndexForPresentation <= 1;
            if (BossMilestonePresentation.Instance != null)
            {
                BossMilestonePresentation.Instance.Play(targetDistance, isFirstEncounter, StartBossPhase);
            }
            else
            {
                StartBossPhase();
            }
        }
    }

    // ===== マルチ Phase 3.1: ボスの関門と登場位置は「走っている全員の最前」(WorldFront)基準 =====
    // HOSTがカード選択/DOWN/後方でも、最前の人が関門に着けばボスが始まる(出すのは今まで通りHOST)。
    // シングル/JOINは今まで通り自分の距離。
    float GateDistance()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return 0f;
        if (!NetCombat.Authority || !WorldRange.HasAlive) return gm.MaxDistance;
        return (float)WorldProgress.FrontHigh; // 2026-10-11: 最前の最高到達(先頭が脱落しても下がらない)
    }

    // ボスの登場位置の基準: マルチのHOSTは最前で走っている人(カード選択中でない)、それ以外は自分
    Transform SpawnRef()
    {
        if (!NetCombat.Authority || !WorldRange.HasAlive) return player;
        var f = WorldRange.FrontRunning();
        return f.T != null ? f.T : player;
    }

    // ボス戦の開始で雑魚を片付ける: シングルは全部(従来どおり)。マルチは「ボスが出る辺り」(最前の人の画面の少し後ろから先)だけ。
    // 後ろの人がこれから戦うはずの雑魚まで消さない。
    void ClearEnemiesForBoss()
    {
        TerrainManager tm = TerrainManager.Instance;
        if (tm == null) return;
        if (NetCombat.Authority && WorldRange.ActiveCount > 1) tm.ClearEnemiesFrom(SpawnRef().position.x - 30f);
        else tm.ClearAllEnemies();
    }

    void StartBossPhase()
    {
        IsBossPhase = true; // idempotent - already set above when the presentation exists
        SetBossMusic(1, "Legacy"); // 旧スケジュール用の既定(荒野/洞窟/天空の各ゲートはStartWildPhaseで種類ごとに上書き)

        if (useWildSchedule)
        {
            StartWildPhase();
            return;
        }

        int checkpointIndex = Mathf.RoundToInt(nextBossDistance / EffectiveRepeatInterval());
        int majinCount = checkpointIndex / majinCycleLength;
        int dragonCount = checkpointIndex % majinCycleLength;

        aliveMajinsThisEncounter = majinCount;
        aliveDragonsThisEncounter = dragonCount;

        // Auto-run stays on during the fight; each boss tracks the player's
        // base auto-run speed every frame so it holds a constant distance
        // while running, and only an attack lunge/recoil actually changes
        // the gap.
        ClearEnemiesForBoss();

        float[] dragonDistances = BuildScatteredDistances(dragonCount, dragonStandoffDistance, dragonSpacing, dragonScatterJitter);
        for (int i = 0; i < dragonCount; i++)
        {
            SpawnDragon(dragonDistances[i]);
        }

        float[] majinDistances = BuildScatteredDistances(majinCount, majinStandoffDistance, majinSpacing, majinScatterJitter);
        for (int i = 0; i < majinCount; i++)
        {
            SpawnMajin(majinDistances[i]);
        }

        if (GameManager.Instance != null) GameManager.Instance.LogBoss("CombatStart");
    }

    // Lays out one evenly-spaced "slot" per boss so they can never end up
    // stacked on the exact same spot, jitters each slot, then shuffles the
    // assignment so the scatter doesn't read as "closest one always spawns
    // first".
    float[] BuildScatteredDistances(int count, float baseStandoff, float spacing, float jitter)
    {
        if (count <= 0) return new float[0];

        float[] distances = new float[count];
        for (int i = 0; i < count; i++)
        {
            float slotCenter = baseStandoff + i * spacing;
            distances[i] = Mathf.Max(2f, slotCenter + Random.Range(-jitter, jitter));
        }

        int nearestIndex = 0;
        for (int i = 1; i < distances.Length; i++)
        {
            if (distances[i] < distances[nearestIndex]) nearestIndex = i;
        }
        if (distances[nearestIndex] > maxGuaranteedVisibleDistance)
        {
            distances[nearestIndex] = baseStandoff;
        }

        for (int i = distances.Length - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (distances[i], distances[j]) = (distances[j], distances[i]);
        }

        return distances;
    }

    // configure: Init直前の追加設定(天空回廊のドラゴン用、2026-09-25追加。既存呼び出しはnull=従来どおり)。
    // マルチプレイPhase 2 - 共有ボスの出現記録(HOST)/パペットの再構築(JOIN)用の入口。
    void SpawnDragon(float standoffDistanceForThisDragon, System.Action<DragonController> configure = null) { NetCombat.BeginBossSpawn(NetCombat.BossMethod.Dragon, 0, 0, standoffDistanceForThisDragon); try { SpawnDragonImpl(standoffDistanceForThisDragon, configure); } finally { NetCombat.EndBossSpawn(); } }

    void SpawnDragonImpl(float standoffDistanceForThisDragon, System.Action<DragonController> configure = null)
    {
        GameObject go = new GameObject("Dragon");
        go.tag = "Boss";
        go.transform.localScale = Vector3.one * dragonScale;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sortingOrder = RenderOrder.Boss;

        BoxCollider2D col = go.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = new Vector2(2.2f, 2.0f);
        var colDebug = go.AddComponent<ColliderDebugView>();
        colDebug.color = new Color(1f, 0.4f, 0f);

        var rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;

        DragonController dragon = go.AddComponent<DragonController>();
        dragon.idleFrames = dragonIdleFrames;
        dragon.chargeFrames = dragonChargeFrames;
        dragon.fireFrames = dragonFireFrames;
        dragon.squareSprite = squareSprite;
        dragon.maxHp = EffectiveBossMaxHp(dragonMaxHp);
        dragon.standoffDistance = standoffDistanceForThisDragon;
        dragon.finalHitSparkSprite = bossHitSparkSprite;
        dragon.bossDeathSmokeSprite = bossDeathSmokeSprite;
        dragon.finalHitSe = AudioManager.Se(SeId.BossFinalHit, bossFinalHitSe);
        dragon.bossDefeatSe = AudioManager.Se(SeId.BossDefeat, bossDefeatSe);
        dragon.defeatBurstColor = dragonDefeatBurstColor; // 撃破パーティクル=赤

        // Bugfix 2026-09-05, item 6 - "Boss/EnemyがPlayer方向を向かない"
        // covered every OTHER species already (see EnemyFacing.cs's own
        // comment listing what it's applied to), but the real Dragon boss
        // never actually had this component attached at all - unlike
        // Mechanical Dragon below, which already does. Same reasoning as
        // that one: no separate Visual child (SpriteRenderer/Collider share
        // this Transform), col.size has no offset so flipping localScale.x
        // is safe, alwaysFacePlayer=true since the boss's own forward drift
        // isn't a meaningful walking direction. dragonIdleFrames' art
        // (idle_00.png) faces/bites LEFT natively, so defaultFacingRight=
        // false.
        var dragonFacing = go.AddComponent<EnemyFacing>();
        dragonFacing.visual = go.transform;
        dragonFacing.defaultFacingRight = false;
        dragonFacing.alwaysFacePlayer = true;
        dragonFacing.player = player;

        configure?.Invoke(dragon);
        dragon.Init(SpawnRef());
    }

    // Distance Level Design Ver.1, item 8 - see GrimReaperController's own
    // comment for exactly what this does/doesn't do. Positioned a fixed
    // distance BEHIND the player (not ahead, not on top of them) so it
    // reads as "something arrived from behind" without ever risking
    // overlapping the player or any terrain/enemy at the moment it spawns.
    // マルチプレイPhase 2 - 共有ボスの出現記録(HOST)/パペットの再構築(JOIN)用の入口。
    // デバッグ/自動テスト用: 100,000m到達と同じ死神の開始(BGMの切り替えも同じフラグ)をその場で起こす。
    public void DebugSpawnReaper() { if (deathSpawned) return; deathSpawned = true; SpawnDeath(); }

    // 2026-11-05 VERSUS の死神の乱入時間(NetMatch.Rules2、HOST のみ): 100,000m 前でも死神(追跡)を出す。
    //  100,000m と同じ世界のイベント "death_100k" を使う = どちらが先でも 1 体だけ(二重に出ない)。
    //  ラッシュ/三姉妹/選択待ちの間は待つ(false を返し、次のフレームでまた試す)
    public bool TryForceReaperByTime()
    {
        if (deathSpawned) return false;
        if (ArenaMode.Active || (IsBossPhase && (MapRushActive || TrioActive)) || FinaleWaitsForChoices()) return false;
        if (!WorldProgress.TryTrigger("death_100k")) return false;
        deathSpawned = true;
        Debug.Log($"[Reaper] forced by the VERSUS reaper time at {WorldProgress.FrontHigh:F0}m");
        SpawnDeath();
        return true;
    }
    public void DebugMarkDeathSpawned() { deathSpawned = true; }
    // ONE MORE MILE? の YES の後(2026-10-13 第3弾): 三姉妹は済み。from(m)の次の 1km から関門を再び作る
    public void BeginBeyondGates(float from)
    {
        deathSpawned = true;
        int k = Mathf.Max(101, Mathf.CeilToInt(from / Mathf.Max(1f, gateIntervalMeters)));
        gateK = k; currentGateK = k - 1; catchUpFloorK = k;
        Debug.Log($"[BossRun] beyond: gates resume from {k * gateIntervalMeters:F0}m");
    } // 開発版のエンドロール/ONE MORE MILE?から始める時: 100,000mの三姉妹戦/死神を出さない

    void SpawnDeath() { NetCombat.BeginBossSpawn(NetCombat.BossMethod.Reaper); try { SpawnDeathImpl(); } finally { NetCombat.EndBossSpawn(); } }

    void SpawnDeathImpl()
    {
        if (player == null) return;
        // 死神三姉妹(2026-09-29): ステージの担当(荒野街道=長女/自然洞窟=次女/天空回廊=三女)を、画面左端の外から出す。
        // マルチのJOINでは同じステージIDで同じ姉妹のパペットが作られる(NetCombat.BossMethod.Reaper)。
        string stage = GameManager.Instance != null ? GameManager.Instance.ActiveRunStageId : "";
        Transform anchor = SpawnRef(); // マルチ(2026-10-11): 100,000m に着いた最前の人の後ろから(シングルは自分)
        Vector3 pos = anchor.position + new Vector3(-deathSpawnBehindPlayer * 4f, 0f, 0f);
        ReaperBase.Spawn(stage, anchor, deathSprite, pos);
        if (GameManager.Instance != null && GameManager.Instance.DebugMode) Debug.Log("[Boss] Death Spawn");
    }

    // マルチプレイPhase 2 - 共有ボスの出現記録(HOST)/パペットの再構築(JOIN)用の入口。
    void SpawnMajin(float standoffDistanceForThisMajin, System.Action<MajinController> configure = null) { NetCombat.BeginBossSpawn(NetCombat.BossMethod.Majin, 0, 0, standoffDistanceForThisMajin); try { SpawnMajinImpl(standoffDistanceForThisMajin, configure); } finally { NetCombat.EndBossSpawn(); } }

    void SpawnMajinImpl(float standoffDistanceForThisMajin, System.Action<MajinController> configure = null)
    {
        GameObject go = new GameObject("Majin");
        go.tag = "Boss";
        go.transform.localScale = Vector3.one * majinScale;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sortingOrder = RenderOrder.Boss;

        BoxCollider2D col = go.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = new Vector2(2.4f, 2.6f);
        var colDebug = go.AddComponent<ColliderDebugView>();
        colDebug.color = new Color(0.6f, 0.1f, 0.7f);

        var rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;

        MajinController majin = go.AddComponent<MajinController>();
        majin.idleFrames = majinIdleFrames;
        majin.attackFrames = majinAttackFrames;
        majin.squareSprite = squareSprite;
        majin.maxHp = EffectiveBossMaxHp(Mathf.RoundToInt(dragonMaxHp * majinHpMultiplier));
        majin.standoffDistance = standoffDistanceForThisMajin;
        majin.finalHitSparkSprite = bossHitSparkSprite;
        majin.bossDeathSmokeSprite = bossDeathSmokeSprite;
        majin.finalHitSe = AudioManager.Se(SeId.BossFinalHit, bossFinalHitSe);
        majin.bossDefeatSe = AudioManager.Se(SeId.BossDefeat, bossDefeatSe);
        majin.defeatBurstColor = majinDefeatBurstColor; // 撃破パーティクル=紫

        // Bugfix 2026-09-05, item 6 - same reasoning as SpawnDragon's
        // matching block above. majinIdleFrames' art is a roughly
        // front-facing symmetric pose (no strong left/right lean), so
        // defaultFacingRight's exact value barely changes the visual either
        // way here - kept at the class default (true) rather than guessing
        // a lean that isn't really there.
        var majinFacing = go.AddComponent<EnemyFacing>();
        majinFacing.visual = go.transform;
        majinFacing.alwaysFacePlayer = true;
        majinFacing.player = player;

        configure?.Invoke(majin);
        majin.Init(SpawnRef());
    }

    // Only ends the boss phase once every dragon AND every majin spawned
    // this encounter is down. Does NOT end the game - the run just
    // continues.
    public void OnDragonDefeated()
    {
        ChallengeTracker.OnBossDefeated("Dragon"); // 2026-11-07 プロフィール
        BossesDefeated++;
        aliveDragonsThisEncounter--;
        CheckEncounterComplete();
    }

    public void OnMajinDefeated()
    {
        ChallengeTracker.OnBossDefeated("Majin"); // 2026-11-07 プロフィール
        BossesDefeated++;
        aliveMajinsThisEncounter--;
        CheckEncounterComplete();
    }

    void CheckEncounterComplete()
    {
        if (aliveDragonsThisEncounter <= 0 && aliveMajinsThisEncounter <= 0 && aliveWildThisEncounter <= 0)
        {
            if (TrioContinues()) return; // 2026-10-24: 95〜99km の3連戦 = まだ次のボスがいる(関門は終わらない)
            if (CurrentTrio != null) TrioCleared();
            BossDefeatedThisPhase = true; // BGM: 撃破したら道中曲へ戻す
            NetMatch.MarkDirty(); // 2026-11-25: マルチ: 撃破の時のチーム走行距離をすぐ届ける
            if (MapRushActive) OnMapRushCleared(); // 2026-10-15: 各マップのラッシュを終えた(90km の門番を倒した扱い)
            // 疾走出発の解放(2026-10-05): ソロの通常ランで 10,000m 刻みの門番を実際に倒した記録(闘技場/DEBUG RUN/マルチは除く)
            if (useWildSchedule && currentGateK > 0 && currentGateK % 10 == 0 && !ArenaMode.Active && !NetRunLauncher.IsMultiplayerRun && GameManager.Instance != null)
                SprintRecords.MarkGateCleared(GameManager.Instance.ActiveRunStageId, currentGateK);
            RegisterEncounterDefeated(); // 再戦プールへ(2026-10-02)
            // 自然洞窟ボス拡張(2026-09-22) - StartWildPhaseで設定したボス
            // 遭遇区間の戦闘可能スペース保証を、遭遇終了時に必ず解除する。
            if (TerrainManager.Instance != null && TerrainManager.Instance.cave != null)
            {
                TerrainManager.Instance.cave.ClearBossClearZone();
            }

            // Bugfix 2026-09-06, item 2 - "Boss撃破後にゲームが停止する"
            // state-transition trace, stage 1/9.
            if (GameManager.Instance != null) GameManager.Instance.LogBossRewardStage("BossDefeated (CheckEncounterComplete entry)");
            if (GameManager.Instance != null) GameManager.Instance.LogBoss("Defeated");

            // Boss Defeat Presentation pass - captured BEFORE nextBossDistance
            // advances, so the Clear text reports the checkpoint that was
            // just cleared (1000m/2000m/...), not the next one.
            float clearedDistance = CurrentTargetDistance();
            int checkpointIndex = Mathf.RoundToInt(clearedDistance / EffectiveRepeatInterval());
            bool isFirstEncounter = useWildSchedule ? currentGateK == 1 : checkpointIndex <= 1;

            // Bugfix 2026-09-06, item "Boss戦中Distance停止" - IsBossPhase
            // used to flip false right here, at the exact moment the last
            // boss dies - but GameManager.ReportDistance's Boss Gate guard
            // reads this SAME flag, so Distance (and Enemy Wall spawning,
            // and TerrainManager's safe-terrain suppression) all silently
            // resumed the instant the boss died, well before Boss Defeat
            // Presentation even started - let alone before the Boss Reward
            // card choice below actually finished. The brief's own flow is
            // "撃破 -> Defeat演出 -> Reward -> Gameplay復帰 -> Distance再開",
            // so this now stays true straight through both of those and
            // only clears via EndBossPhase(), called from GameManager at
            // the exact point Boss Reward processing itself completes
            // (SaveCheckpoint time - see ApplyUpgradeByCardId/
            // RunBossRewardChoice).
            if (useWildSchedule) ChooseNextGate();
            else nextBossDistance += EffectiveRepeatInterval();

            // Presentation only - fires once the encounter's LAST boss has
            // finished its own individual death presentation (see
            // DragonController/MajinController.FinalHitAndDie, which is
            // what actually calls OnDragonDefeated/OnMajinDefeated above,
            // now at the END of that short sequence instead of instantly).
            // Falls back to nothing (not an error) if the scene was built
            // before this manager existed - IsBossPhase/nextBossDistance
            // above are already fully updated regardless.
            if (BossDefeatPresentation.Instance != null)
            {
                BossDefeatPresentation.Instance.Play(clearedDistance, isFirstEncounter);
            }
            if (GameManager.Instance != null) GameManager.Instance.LogBossRewardStage("BossDefeatPresentation.Play returned (stage 2/9)");

            // Run Continuation/Checkpoint Ver.1, item 6/7 - "Boss撃破 ->
            // Boss Defeat Presentation -> BOSS REWARD". Reuses the exact
            // same Presentation-priority deferral Level Up already has (see
            // GameManager.TriggerBossRewardChoice) - it waits for the
            // BossDefeatPresentation banner just started above to finish
            // before actually pausing/showing cards, so the two never
            // visually fight each other.
            if (GameManager.Instance != null) GameManager.Instance.TriggerBossRewardChoice();
        }
    }

    // Run Continuation/Checkpoint Ver.1, item 7 - called once by
    // GameManager.BeginContinuedRun right after MaxDistance is set to the
    // Checkpoint's distance, so the Boss schedule resumes exactly where it
    // left off instead of re-initializing to EffectiveStartDistance() (which
    // would otherwise immediately misfire a Boss Gate at the player's actual,
    // far-ahead position). checkpointDistance is always itself a boss-clear
    // point (SaveCheckpoint only ever runs right after one), so the next one
    // due is simply one interval further - no need to re-derive
    // majinCount/dragonCount separately; StartBossPhase already re-derives
    // those purely from nextBossDistance/EffectiveRepeatInterval() the next
    // time a Boss Gate actually triggers.
    public void RestoreNextBossDistance(float checkpointDistance)
    {
        IsBossPhase = false;
        RunResumed = false; encounterResumable = false; pendingChosen = false; catchUpFloorK = 0; nextGateNotBefore = 0f; // ボス戦の強化: 再開/ワープで保留を持ち越さない
        CurrentBossEncounter = null; RushGateK = 0; encounterHasCave = false; bossKeys.Clear(); CurrentTrio = null; ResetAirRaid();
        nextBossDistance = checkpointDistance + EffectiveRepeatInterval();

        // 荒野街道スケジュール: チェックポイント距離より先の最初のエントリへ。
        gateK = Mathf.Max(1, Mathf.FloorToInt((checkpointDistance + 1f) / Mathf.Max(1f, gateIntervalMeters)) + 1);
        SkipEmptyGates();
    }

    // ===== 荒野街道ボス(WildBossBase系) / 自然洞窟ボス =====
    // ボス戦の強化(2026-10-01)を使うステージ(まず荒野街道)。洞窟/天空はBossBattleTuningのentriesとresumeStagesで広げる。
    public static string[] BattleTunedStages = { "wasteland_road", "natural_cave", "sky_corridor", LastStageId }; // 自然洞窟は2026-10-04、天空回廊/ラスダンは2026-10-05から
    bool BattleTunedStage => GameManager.Instance != null && System.Array.IndexOf(BattleTunedStages, GameManager.Instance.ActiveRunStageId) >= 0;

    void StartWildPhase()
    {
        SkipEmptyGates();
        currentGateK = gateK;

        aliveDragonsThisEncounter = 0;
        aliveMajinsThisEncounter = 0;
        aliveWildThisEncounter = 0;
        ClearEnemiesForBoss();

        BeginEncounter(gateK, false); // 遭遇(1つの関門のボス全員)をまとめて持つ(2026-10-05)
        if (IsLastStage)
        {
            ResetRematchEncounter(); CurrentEncounterKey = "";
            if (RushEnabled && gateK >= RushFirstK && gateK <= RushLastK) { StartRushGate(gateK); return; }
            if (!ResolveLastGate(gateK, out _, out _, out _)) { IsBossPhase = false; return; }
            StartLastMilestoneGate(); // 0〜89km: 格ごとのプールから抽選(ラスダンの倍率つき)
            return;
        }

        // 通常マップの終盤(2026-10-24): 95〜99km はボス3体を1体ずつ
        if (FinaleTrioGate(gateK)) { ResetRematchEncounter(); CurrentEncounterKey = ""; StartTrioGate(gateK); return; }

        if (IsSkyStage)
        {
            if (!ResolveSkyGate(gateK, out SkyBossKind skyKind, out int skyCount)) { IsBossPhase = false; return; }
            int sk = (int)skyKind; DecideEncounter(GateFamily.Sky, ref sk, ref skyCount); skyKind = (SkyBossKind)sk; // 再戦の抽選(2026-10-02)
            skyCount = FormationClampCount(skyCount + BossRushExtra());
            StartSkyGate(skyKind, skyCount);
            AddFormationExtras(Key(GateFamily.Sky, (int)skyKind), skyCount); // 2026-10-28: 距離の予算で追加のボス(30km〜)
            return;
        }

        if (IsCaveStage)
        {
            if (!ResolveCaveGate(gateK, out CaveBossKind caveKind, out int caveCount)) { IsBossPhase = false; return; }
            int ck = (int)caveKind; DecideEncounter(GateFamily.Cave, ref ck, ref caveCount); caveKind = (CaveBossKind)ck; // 再戦の抽選(2026-10-02)
            caveCount = FormationClampCount(caveCount + BossRushExtra());
            StartCaveGate(caveKind, caveCount);
            AddFormationExtras(Key(GateFamily.Cave, (int)caveKind), caveCount); // 2026-10-28
            return;
        }

        if (!ResolveGate(gateK, out WildBossKind gateKind, out int gateCount)) { IsBossPhase = false; return; }
        int wk = (int)gateKind; DecideEncounter(GateFamily.Wild, ref wk, ref gateCount); gateKind = (WildBossKind)wk; // 再戦の抽選(2026-10-02)
        gateCount = FormationClampCount(gateCount + BossRushExtra());
        StartWildGate(gateKind, gateCount);
        AddFormationExtras(Key(GateFamily.Wild, (int)gateKind), gateCount); // 2026-10-28
    }

    // カードバランス v3(2026-10-03): BOSS RUSH - 関門ごとに確率(8%/Lv)でボスがもう1体加わる(追加の Boss Encounter)。
    // 10km の専用ボスとボスラッシュ(ラストダンジョン)の関門には足さない。HOST/シングルが決める(敵の出現と同じ)。
    public static int BossRushExtras;
    int BossRushExtra()
    {
        var gm = GameManager.Instance;
        if (gm == null || gateK % 10 == 0 || RushGateK != 0) return 0;
        float ch = Mathf.Clamp01(0.08f * gm.Card.Get(EffectType.BossRushLevel));
        if (ch <= 0f || Random.value >= ch) return 0;
        BossRushExtras++; rushExtraGateK = gateK;
        BossBattleHud.Banner("BOSS RUSH! もう1体", new Color(1f, 0.5f, 0.35f), 1.4f);
        return 1;
    }

    void StartSkyGate(SkyBossKind skyKind, int skyCount)
    {
        {
            SetBossMusic(gateK, skyKind.ToString());
            BeginEncounterClock(skyKind.ToString());
            StartSkyEncounter(skyKind, skyCount);
            if (GameManager.Instance != null)
            {
                GameManager.Instance.LogBoss("CombatStart");
                if (GameManager.Instance.DebugMode) Debug.Log($"[Boss] Sky spawn kind={skyKind} count={skyCount} at {WildTargetDistance()}m");
            }
        }
    }

    void StartCaveGate(CaveBossKind caveKind, int caveCount)
    {
        {
            SetBossMusic(gateK, caveKind.ToString());
            BeginEncounterClock(caveKind.ToString());
            aliveWildThisEncounter = caveCount;
            if (IsLastStage) encounterHasCave = true; // ラスダン: 洞窟ボスの間は天井の区間を追従させる(CaveBossTick)
            // ボス遭遇区間だけ、最低限の戦闘可能スペース(通常天井相当・針なし)
            // を保証する。マップ全体の生成システムは変更しない(区間限定・
            // このコンポーネントの寿命(CheckEncounterComplete)で必ず解除)。
            if (TerrainManager.Instance != null && TerrainManager.Instance.cave != null && player != null)
            {
                TerrainManager.Instance.cave.SetBossClearZone(SpawnRef().position.x, 40f);
            }
            for (int i = 0; i < caveCount; i++) SpawnCaveBoss(caveKind, i);

            if (GameManager.Instance != null)
            {
                GameManager.Instance.LogBoss("CombatStart");
                if (GameManager.Instance.DebugMode) Debug.Log($"[Boss] Cave spawn kind={caveKind} count={caveCount} at {WildTargetDistance()}m");
            }
        }
    }

    void StartWildGate(WildBossKind gateKind, int gateCount)
    {
        SetBossMusic(gateK, gateKind.ToString());
        BeginEncounterClock(gateKind.ToString());
        var e = new { kind = gateKind, count = gateCount };

        if (e.kind == WildBossKind.Dragon)
        {
            aliveDragonsThisEncounter = e.count;
            for (int i = 0; i < e.count; i++) SpawnWastelandDragon(dragonStandoffDistance + i * dragonSpacing);
        }
        else
        {
            aliveWildThisEncounter = e.count;
            for (int i = 0; i < e.count; i++) SpawnWild(e.kind, i);
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.LogBoss("CombatStart");
            if (GameManager.Instance.DebugMode) Debug.Log($"[Boss] Wild spawn kind={e.kind} count={e.count} at {WildTargetDistance()}m");
        }
    }

    // 種別ごとの既定値(HP/MILE/世界の高さ/入場時の間合い/撃破パーティクル色)。
    struct WildSpec
    {
        public int hp, mile; public float height, gap; public Color burst;
        public WildSpec(int hp, int mile, float height, float gap, Color burst) { this.hp = hp; this.mile = mile; this.height = height; this.gap = gap; this.burst = burst; }
    }

    static WildSpec SpecFor(WildBossKind kind)
    {
        switch (kind)
        {
            case WildBossKind.Wolf: return new WildSpec(240, 30, 2.8f, 9f, new Color(0.7f, 0.7f, 0.8f));
            case WildBossKind.GoblinRider: return new WildSpec(400, 60, 3.6f, 9f, new Color(0.5f, 0.8f, 0.3f));
            case WildBossKind.Serpent: return new WildSpec(550, 90, 3.2f, 9f, new Color(0.4f, 0.9f, 0.4f));
            case WildBossKind.Cyclops: return new WildSpec(800, 120, 6.0f, 10f, new Color(0.9f, 0.6f, 0.3f));
            case WildBossKind.Spider: return new WildSpec(1000, 150, 2.8f, 9f, new Color(0.7f, 0.4f, 0.8f));
            case WildBossKind.Golem: return new WildSpec(1300, 200, 5.5f, 10f, new Color(0.8f, 0.7f, 0.5f));
            case WildBossKind.Griffin: return new WildSpec(1500, 260, 3.4f, 9f, new Color(1f, 0.9f, 0.5f));
            case WildBossKind.Hydra: return new WildSpec(1800, 320, 5.0f, 10f, new Color(0.3f, 1f, 0.6f));
            case WildBossKind.Demon: return new WildSpec(2000, 400, 4.5f, 9f, new Color(0.8f, 0.3f, 1f));
            case WildBossKind.BlackKnight: return new WildSpec(2800, 500, 3.2f, 9f, new Color(0.5f, 0.6f, 1f));
            // 2026-11-06 荒野街道のラスボス(98km)。高さ = 見えている体(軍旗の先まで)。通常の大ボスより一回り大きい
            case WildBossKind.Garmud: return new WildSpec(4300, 700, 8.0f, 12f, new Color(1f, 0.55f, 0.25f));
            default: return new WildSpec(300, 50, 3f, 9f, Color.white);
        }
    }

    WildBossArt FindArt(WildBossKind kind)
    {
        if (wildArt == null) return null;
        foreach (var a in wildArt) if (a != null && a.kind == kind) return a;
        return null;
    }

    // マルチプレイPhase 2 - 共有ボスの出現記録(HOST)/パペットの再構築(JOIN)用の入口。
    void SpawnWild(WildBossKind kind, int index) { NetCombat.BeginBossSpawn(NetCombat.BossMethod.Wild, (int)kind, index); try { SpawnWildImpl(kind, index); } finally { NetCombat.EndBossSpawn(); } }

    void SpawnWildImpl(WildBossKind kind, int index)
    {
        WildBossArt art = FindArt(kind);
        WildSpec spec = SpecFor(kind);

        GameObject go = new GameObject("WildBoss_" + kind);
        go.tag = "Boss";
        WildBossBase boss;
        switch (kind)
        {
            case WildBossKind.Wolf: boss = go.AddComponent<WolfBoss>(); break;
            case WildBossKind.GoblinRider: boss = go.AddComponent<GoblinRiderBoss>(); break;
            case WildBossKind.Serpent: boss = go.AddComponent<SerpentBoss>(); break;
            case WildBossKind.Cyclops: boss = go.AddComponent<CyclopsBoss>(); break;
            case WildBossKind.Spider: boss = go.AddComponent<SpiderBoss>(); break;
            case WildBossKind.Golem: boss = go.AddComponent<GolemBoss>(); break;
            case WildBossKind.Griffin: boss = go.AddComponent<GriffinBoss>(); break;
            case WildBossKind.Hydra: boss = go.AddComponent<HydraBoss>(); break;
            case WildBossKind.Demon: boss = go.AddComponent<DemonBoss>(); break;
            case WildBossKind.Garmud: boss = go.AddComponent<GarmudBoss>(); break;
            default: boss = go.AddComponent<BlackKnightBoss>(); break;
        }

        boss.bossName = kind.ToString();
        float hpScale = RematchHpScaleOr((kind == WildBossKind.Wolf || kind == WildBossKind.GoblinRider) ? Mathf.Min(3f, 1f + currentGateK * smallBossHpPerKm) : 1f);
        boss.maxHp = EffectiveBossMaxHp(Mathf.RoundToInt(spec.hp * hpScale));
        if (BattleTunedStage) boss.ApplyTuning(kind.ToString()); // ボス戦の強化(2026-10-01): 段階/必殺技/崩し
        ApplyRematchTo(boss); // 再戦の強化(2026-10-02)
        boss.slotIndex = index;
        boss.mileReward = LastGateMile(RunRewards.BossMile(spec.mile, hpScale)); // 2026-10-15: 基本 × 1.5 × 強さ(距離で伸びる HP / 再戦の強化)
        boss.rewardClassOverride = GateRewardClass(KindKey(kind)); // 2026-10-15 第2弾: EXP は関門の役割(1km/5km/10km)で
        boss.bodyHeight = spec.height;
        boss.startGap = spec.gap + index * 3.5f; // 複数出現時は少しずつ間隔をずらす
        boss.defeatBurstColor = spec.burst;
        boss.squareSprite = squareSprite;
        boss.hitSparkSprite = bossHitSparkSprite;
        boss.deathSmokeSprite = bossDeathSmokeSprite;
        boss.finalHitSe = AudioManager.Se(SeId.BossFinalHit, bossFinalHitSe);
        boss.defeatSe = AudioManager.Se(SeId.BossDefeat, bossDefeatSe);
        if (art != null)
        {
            boss.idleSprite = art.idle;
            boss.moveSprite = art.move;
            boss.windupSprite = art.windup;
            boss.attackSprite = art.attack;
        }
        if (kind == WildBossKind.Garmud && boss.idleSprite == null) boss.idleSprite = FinalBossIdle("garmud", FindArt(WildBossKind.Golem)); // ラスボスの絵は Resources/BossAnim から(無ければ仮の絵)
        // 素材が無い場合でも戦えるよう、単色ブロックで代用(見た目は仮)
        if (boss.idleSprite == null) boss.idleSprite = squareSprite;

        boss.Init(SpawnRef());
    }

    // ===== 自然洞窟ボス: 種別ごとの既定値/生成(SpecFor/FindArt/SpawnWildと同じ形) =====
    struct CaveSpec
    {
        public int hp, mile; public float height, gap; public Color burst;
        public CaveSpec(int hp, int mile, float height, float gap, Color burst) { this.hp = hp; this.mile = mile; this.height = height; this.gap = gap; this.burst = burst; }
    }

    static CaveSpec SpecForCave(CaveBossKind kind)
    {
        switch (kind)
        {
            case CaveBossKind.Centipede: return new CaveSpec(260, 32, 2.6f, 9f, new Color(0.7f, 0.75f, 0.5f));
            case CaveBossKind.Scorpion: return new CaveSpec(420, 62, 3.2f, 9f, new Color(0.6f, 0.9f, 0.5f));
            case CaveBossKind.Mole: return new CaveSpec(550, 95, 3.0f, 9f, new Color(0.6f, 0.45f, 0.3f));
            case CaveBossKind.Troll: return new CaveSpec(850, 125, 5.8f, 10f, new Color(0.85f, 0.6f, 0.3f));
            case CaveBossKind.Worm: return new CaveSpec(1100, 160, 4.2f, 10f, new Color(0.45f, 0.85f, 0.5f));
            case CaveBossKind.CrystalGolem: return new CaveSpec(1400, 210, 5.6f, 10f, new Color(0.55f, 0.85f, 1f));
            case CaveBossKind.Bat: return new CaveSpec(1600, 270, 3.0f, 9f, new Color(0.7f, 0.6f, 0.9f));
            case CaveBossKind.ScorpionKing: return new CaveSpec(1900, 330, 4.6f, 10f, new Color(0.9f, 0.5f, 0.55f));
            case CaveBossKind.Basilisk: return new CaveSpec(2100, 410, 3.4f, 9f, new Color(0.6f, 0.9f, 0.35f));
            case CaveBossKind.Drake: return new CaveSpec(2600, 470, 4.4f, 9f, new Color(1f, 0.55f, 0.25f));
            case CaveBossKind.AncientDemon: return new CaveSpec(2900, 520, 3.6f, 9f, new Color(0.75f, 0.25f, 1f));
            // 2026-11-06 自然洞窟のラスボス(98km)。低く長い体(高さ = 見えている体、幅は約1.6倍)
            case CaveBossKind.Noctaris: return new CaveSpec(4400, 720, 7.2f, 12f, new Color(0.55f, 0.85f, 1f));
            default: return new CaveSpec(300, 50, 3f, 9f, Color.white);
        }
    }

    CaveBossArt FindCaveArt(CaveBossKind kind)
    {
        if (caveArt == null) return null;
        foreach (var a in caveArt) if (a != null && a.kind == kind) return a;
        return null;
    }

    // マルチプレイPhase 2 - 共有ボスの出現記録(HOST)/パペットの再構築(JOIN)用の入口。
    void SpawnCaveBoss(CaveBossKind kind, int index) { NetCombat.BeginBossSpawn(NetCombat.BossMethod.Cave, (int)kind, index); try { SpawnCaveBossImpl(kind, index); } finally { NetCombat.EndBossSpawn(); } }

    void SpawnCaveBossImpl(CaveBossKind kind, int index)
    {
        CaveBossArt art = FindCaveArt(kind);
        CaveSpec spec = SpecForCave(kind);

        GameObject go = new GameObject("CaveBoss_" + kind);
        go.tag = "Boss";
        WildBossBase boss;
        switch (kind)
        {
            case CaveBossKind.Centipede: boss = go.AddComponent<CentipedeBoss>(); break;
            case CaveBossKind.Scorpion: boss = go.AddComponent<ScorpionBoss>(); break;
            case CaveBossKind.Mole: boss = go.AddComponent<MoleBoss>(); break;
            case CaveBossKind.Troll: boss = go.AddComponent<TrollBoss>(); break;
            case CaveBossKind.Worm: boss = go.AddComponent<WormBoss>(); break;
            case CaveBossKind.CrystalGolem: boss = go.AddComponent<CrystalGolemBoss>(); break;
            case CaveBossKind.Bat: boss = go.AddComponent<BatBoss>(); break;
            case CaveBossKind.ScorpionKing: boss = go.AddComponent<ScorpionKingBoss>(); break;
            case CaveBossKind.Basilisk: boss = go.AddComponent<BasiliskBoss>(); break;
            case CaveBossKind.Drake: boss = go.AddComponent<DrakeBoss>(); break;
            case CaveBossKind.Noctaris: boss = go.AddComponent<NoctarisBoss>(); break;
            default: boss = go.AddComponent<AncientDemonBoss>(); break;
        }

        boss.bossName = kind.ToString();
        // 不具合修正(2026-09-26) - 自然洞窟ボスの素材(実イラスト/手続き的シルエットとも)は
        // 頭が画面右向きに描かれているのに、WildBossBaseの既定(artFacesLeft=true=左向き素材)の
        // ままだったため、常にプレイヤーと逆を向いて表示されていた。
        boss.artFacesLeft = false;
        float hpScale = RematchHpScaleOr((kind == CaveBossKind.Centipede || kind == CaveBossKind.Scorpion) ? Mathf.Min(3f, 1f + currentGateK * smallBossHpPerKm) : 1f);
        boss.maxHp = EffectiveBossMaxHp(Mathf.RoundToInt(spec.hp * hpScale));
        if (BattleTunedStage) boss.ApplyTuning(kind.ToString()); // 自然洞窟ボス強化(2026-10-04): 荒野街道と同じ段階/必殺技/崩し
        ApplyRematchTo(boss); // 再戦の強化(2026-10-02)
        boss.slotIndex = index;
        boss.mileReward = LastGateMile(RunRewards.BossMile(spec.mile, hpScale)); // 2026-10-15: 基本 × 1.5 × 強さ(距離で伸びる HP / 再戦の強化)
        boss.rewardClassOverride = GateRewardClass(KindKey(kind)); // 2026-10-15 第2弾: EXP は関門の役割(1km/5km/10km)で
        boss.bodyHeight = spec.height;
        boss.startGap = spec.gap + index * 3.5f;
        boss.defeatBurstColor = spec.burst;
        boss.squareSprite = squareSprite;
        boss.hitSparkSprite = bossHitSparkSprite;
        boss.deathSmokeSprite = bossDeathSmokeSprite;
        boss.finalHitSe = AudioManager.Se(SeId.BossFinalHit, bossFinalHitSe);
        boss.defeatSe = AudioManager.Se(SeId.BossDefeat, bossDefeatSe);
        if (art != null)
        {
            boss.idleSprite = art.idle;
            boss.moveSprite = art.move;
            boss.windupSprite = art.windup;
            boss.attackSprite = art.attack;
        }
        // 実イラスト未着手の間は、CaveBossFxの手続き的シルエットを暫定ボディ
        // として使う(荒野街道のsquareSprite代用と同じ位置づけ - 差し替え
        // 前提の仮素材)。
        if (kind == CaveBossKind.Noctaris && boss.idleSprite == null) { var ca = FindCaveArt(CaveBossKind.CrystalGolem); boss.idleSprite = FinalBossIdle("noctaris", null) ?? (ca != null ? ca.idle : null); } // ラスボス(無ければ仮の絵)
        if (boss.idleSprite == null) boss.idleSprite = CaveBodySilhouette(kind);
        if (boss.windupSprite == null) boss.windupSprite = boss.idleSprite;

        boss.Init(SpawnRef());
    }

    static Sprite CaveBodySilhouette(CaveBossKind kind)
    {
        switch (kind)
        {
            case CaveBossKind.Centipede: return CaveBossFx.Centipede();
            case CaveBossKind.Scorpion: return CaveBossFx.Scorpion();
            case CaveBossKind.Mole: return CaveBossFx.Mole();
            case CaveBossKind.Troll: return CaveBossFx.Troll();
            case CaveBossKind.Worm: return CaveBossFx.Worm();
            case CaveBossKind.CrystalGolem: return CaveBossFx.CrystalGolem();
            case CaveBossKind.Bat: return CaveBossFx.Bat();
            case CaveBossKind.ScorpionKing: return CaveBossFx.ScorpionKing();
            case CaveBossKind.Basilisk: return CaveBossFx.Basilisk();
            case CaveBossKind.Drake: return CaveBossFx.Drake();
            default: return CaveBossFx.AncientDemon();
        }
    }

    // ===== 天空回廊ボス: 遭遇開始/種別ごとの既定値/生成 =====
    void StartSkyEncounter(SkyBossKind kind, int count)
    {
        if (kind == SkyBossKind.Dragon || kind == SkyBossKind.Majin)
        {
            // 既存コントローラーのボス: 遭遇数だけ先に確定し、遠方シルエットの接近演出の後に実体を出す。
            if (kind == SkyBossKind.Dragon) aliveDragonsThisEncounter = count;
            else aliveMajinsThisEncounter = count;
            StartCoroutine(SkyAirborneEntrance(kind, count));
            return;
        }
        aliveWildThisEncounter = count;
        for (int i = 0; i < count; i++) SpawnSkyBoss(kind, i);
    }

    // 遠方(背景レイヤー)を小さなシルエットが近づいてくる → 画面右外から実体が飛来(既存の登場処理)。
    System.Collections.IEnumerator SkyAirborneEntrance(SkyBossKind kind, int count)
    {
        Sprite[] frames = kind == SkyBossKind.Dragon ? dragonIdleFrames : majinIdleFrames;
        float baseScale = kind == SkyBossKind.Dragon ? dragonScale : majinScale;
        for (int i = 0; i < count; i++)
        {
            Vector2 from = new Vector2(0.62f + i * 0.08f, 0.9f - i * 0.05f);
            Vector2 to = new Vector2(1.08f, 0.66f - i * 0.06f);
            // ドラゴン素材は左向き(頭が左)なので、右へ流れる間は反転させない方が「こちらへ向かってくる」に見える
            SkyFlyby.Create(frames, from, to, baseScale * 0.18f, baseScale * 0.6f, 1.3f, new Color(0.4f, 0.47f, 0.66f, 0.8f), false);
        }
        yield return new WaitForSeconds(1.15f);
        if (kind == SkyBossKind.Dragon)
        {
            float[] d = BuildScatteredDistances(count, dragonStandoffDistance, dragonSpacing, dragonScatterJitter);
            for (int i = 0; i < count; i++) SpawnSkyDragon(d[i]);
        }
        else
        {
            float[] d = BuildScatteredDistances(count, majinStandoffDistance, majinSpacing, majinScatterJitter);
            for (int i = 0; i < count; i++) SpawnSkyMajin(d[i]);
        }
    }

    float SkySmallBossHpScale() => Mathf.Min(3f, 1f + currentGateK * smallBossHpPerKm);

    // 1,000m ドラゴン(天空回廊の既存ドラゴン)。火炎弾(反射可能)はそのまま、低空突進を有効化、
    // skyDragonLandingFromMeters以降は着地噛みつきも使う(いずれもDragonControllerの既存機能)。
    // マルチプレイPhase 2 - 共有ボスの出現記録(HOST)/パペットの再構築(JOIN)用の入口。
    void SpawnSkyDragon(float standoff) { NetCombat.BeginBossSpawn(NetCombat.BossMethod.SkyDragon, 0, 0, standoff); try { SpawnSkyDragonImpl(standoff); } finally { NetCombat.EndBossSpawn(); } }

    void SpawnSkyDragonImpl(float standoff)
    {
        SpawnDragon(standoff, dragon =>
        {
            dragon.gameObject.name = "SkyDragon";
            dragon.chargeAttackEnabled = true;
            dragon.landingAttackEnabled = currentGateK * gateIntervalMeters >= skyDragonLandingFromMeters;
            dragon.landingAttackChance = 0.2f;
            dragon.maxHp = EffectiveBossMaxHp(Mathf.RoundToInt(dragonMaxHp * RematchHpScaleOr(SkySmallBossHpScale())));
            dragon.mileReward = LastGateMile(RunRewards.BossMile(50, RematchHpScaleOr(SkySmallBossHpScale()))); // 2026-10-15: 天空 1km の竜(小ボス。以前は既定の 50 のまま)
            dragon.rewardClass = RunRewards.BossClass.Small;
            if (BattleTunedStage)
            {
                // 天空ボス強化(2026-10-05): 第1段階=低空の噛みつきも使う / 必殺技 DRAGON FIRE CHARGE / 後の低空の隙 / 再戦の段階
                dragon.skyMode = true;
                dragon.landingAttackEnabled = true;
                dragon.landingAttackChance = Mathf.Max(dragon.landingAttackChance, 0.25f);
                dragon.EnableWastelandBattle(BossBattleTuning.I.For("SkyDragon"));
                if (CurrentEncounterIsRematch && currentTier != null) dragon.ApplyRematchTier(currentTier, BossRematchTuning.I.tiers.IndexOf(currentTier));
            }
        });
    }

    // マルチプレイPhase 2 - 共有ボスの出現記録(HOST)/パペットの再構築(JOIN)用の入口。
    void SpawnSkyMajin(float standoff) { NetCombat.BeginBossSpawn(NetCombat.BossMethod.SkyMajin, 0, 0, standoff); try { SpawnSkyMajinImpl(standoff); } finally { NetCombat.EndBossSpawn(); } }

    void SpawnSkyMajinImpl(float standoff)
    {
        SpawnMajin(standoff, majin =>
        {
            majin.gameObject.name = "SkyMajin";
            majin.maxHp = EffectiveBossMaxHp(Mathf.RoundToInt(dragonMaxHp * majinHpMultiplier * RematchHpScaleOr(SkySmallBossHpScale())));
            majin.mileReward = LastGateMile(RunRewards.BossMile(100, RematchHpScaleOr(SkySmallBossHpScale()))); // 2026-10-15: 天空 5km の魔人(以前は既定の 100 のまま)
            if (BattleTunedStage) majin.EnableSkyBattle(BossBattleTuning.I.For("Majin"), CurrentEncounterIsRematch ? currentTier : null, currentTier != null ? BossRematchTuning.I.tiers.IndexOf(currentTier) : -1); // 天空ボス強化(2026-10-05)
        });
    }

    struct SkySpec
    {
        public int hp, mile; public float height, gap; public Color burst;
        public SkySpec(int hp, int mile, float height, float gap, Color burst) { this.hp = hp; this.mile = mile; this.height = height; this.gap = gap; this.burst = burst; }
    }

    // 神話級・天災級のため、同じ距離帯の荒野街道/自然洞窟ボスよりHP/MILE/体格を一段上げる。
    static SkySpec SpecForSky(SkyBossKind kind)
    {
        switch (kind)
        {
            case SkyBossKind.Behemoth: return new SkySpec(700, 110, 4.8f, 9f, new Color(0.55f, 0.8f, 1f));
            case SkyBossKind.Titan: return new SkySpec(1100, 160, 14f, 9f, new Color(0.8f, 0.85f, 0.95f));
            case SkyBossKind.Jellyfish: return new SkySpec(1300, 200, 4.4f, 8f, new Color(0.6f, 0.95f, 1f));
            case SkyBossKind.Leviathan: return new SkySpec(1600, 250, 4.6f, 7f, new Color(0.7f, 0.85f, 1f));
            case SkyBossKind.Fenrir: return new SkySpec(1800, 310, 3.8f, 7f, new Color(0.6f, 0.85f, 1f));
            case SkyBossKind.SkyGolem: return new SkySpec(2100, 370, 6.2f, 9f, new Color(0.85f, 0.8f, 0.7f));
            case SkyBossKind.Phoenix: return new SkySpec(2200, 430, 4.4f, 8f, new Color(1f, 0.55f, 0.2f));
            case SkyBossKind.SkySerpent: return new SkySpec(2500, 490, 3.4f, 8f, new Color(0.75f, 0.85f, 1f));
            case SkyBossKind.Guardian: return new SkySpec(3200, 580, 3.6f, 7f, new Color(1f, 0.92f, 0.65f));
            case SkyBossKind.MechDragon: return new SkySpec(4400, 900, 5.5f, 8f, new Color(0.45f, 0.75f, 1f)); // 希少な強敵: 全ボスで最上位の HP(ラスダンの倍率込みで同じ距離の上位ボスの約1.4倍)
            case SkyBossKind.Seraphiel: return new SkySpec(4600, 760, 8.4f, 12f, new Color(1f, 0.92f, 0.6f)); // 2026-11-06 天空回廊のラスボス(98km)。高さ = 光輪から衣の裾まで
            default: return new SkySpec(600, 80, 3f, 9f, Color.white);
        }
    }

    SkyBossArt FindSkyArt(SkyBossKind kind)
    {
        if (skyArt == null) return null;
        foreach (var a in skyArt) if (a != null && a.kind == kind) return a;
        return null;
    }

    // マルチプレイPhase 2 - 共有ボスの出現記録(HOST)/パペットの再構築(JOIN)用の入口。
    void SpawnSkyBoss(SkyBossKind kind, int index) { NetCombat.BeginBossSpawn(NetCombat.BossMethod.Sky, (int)kind, index); try { SpawnSkyBossImpl(kind, index); } finally { NetCombat.EndBossSpawn(); } }

    void SpawnSkyBossImpl(SkyBossKind kind, int index)
    {
        SkyBossArt art = FindSkyArt(kind);
        SkySpec spec = SpecForSky(kind);

        GameObject go = new GameObject("SkyBoss_" + kind);
        go.tag = "Boss";
        WildBossBase boss;
        switch (kind)
        {
            case SkyBossKind.Behemoth: boss = go.AddComponent<BehemothBoss>(); break;
            case SkyBossKind.Titan: boss = go.AddComponent<SkyTitanBoss>(); break;
            case SkyBossKind.Jellyfish: boss = go.AddComponent<SkyJellyfishBoss>(); break;
            case SkyBossKind.Leviathan: boss = go.AddComponent<LeviathanBoss>(); break;
            case SkyBossKind.Fenrir: boss = go.AddComponent<FenrirBoss>(); break;
            case SkyBossKind.SkyGolem: boss = go.AddComponent<SkyGolemBoss>(); break;
            case SkyBossKind.Phoenix: boss = go.AddComponent<PhoenixBoss>(); break;
            case SkyBossKind.SkySerpent: boss = go.AddComponent<SkySerpentBoss>(); break;
            case SkyBossKind.MechDragon: boss = go.AddComponent<MechDragonBoss>(); break;
            case SkyBossKind.Guardian: boss = go.AddComponent<CelestialGuardianBoss>(); break;
            case SkyBossKind.Seraphiel: boss = go.AddComponent<SeraphielBoss>(); break;
            default: boss = go.AddComponent<CelestialGuardianBoss>(); break;
        }

        boss.bossName = kind.ToString();
        boss.maxHp = EffectiveBossMaxHp(Mathf.RoundToInt(spec.hp * RematchHpScaleOr(1f)));
        if (BattleTunedStage) boss.ApplyTuning(kind.ToString()); // 天空ボス強化(2026-10-05): 荒野/洞窟と同じ段階/必殺技/崩し
        ApplyRematchTo(boss); // 再戦の強化(2026-10-02)
        boss.slotIndex = index;
        boss.mileReward = LastGateMile(RunRewards.BossMile(spec.mile, RematchHpScaleOr(1f))); // 2026-10-15
        boss.rewardClassOverride = GateRewardClass(KindKey(kind));
        boss.bodyHeight = spec.height;
        boss.startGap = spec.gap + index * 3.5f;
        boss.defeatBurstColor = spec.burst;
        boss.squareSprite = squareSprite;
        boss.hitSparkSprite = bossHitSparkSprite;
        boss.deathSmokeSprite = bossDeathSmokeSprite;
        boss.finalHitSe = AudioManager.Se(SeId.BossFinalHit, bossFinalHitSe);
        boss.defeatSe = AudioManager.Se(SeId.BossDefeat, bossDefeatSe);
        if (kind == SkyBossKind.MechDragon) MechDragonBoss.LoadArt(boss); // 姿勢の絵は Resources から(シーンの作り直し不要)
        if (art != null)
        {
            boss.idleSprite = art.idle;
            boss.moveSprite = art.move;
            boss.windupSprite = art.windup;
            boss.attackSprite = art.attack;
        }
        // 実イラストが無い場合の暫定ボディ(自然洞窟のCaveBodySilhouetteと同じ位置づけ)
        if (kind == SkyBossKind.Seraphiel && boss.idleSprite == null) { var ga = FindSkyArt(SkyBossKind.Guardian); boss.idleSprite = FinalBossIdle("seraphiel", null) ?? (ga != null ? ga.idle : null); } // ラスボス(無ければ仮の絵)
        if (boss.idleSprite == null) boss.idleSprite = SkyBossFx.Placeholder(kind);
        if (boss.windupSprite == null) boss.windupSprite = boss.idleSprite;

        boss.Init(SpawnRef());
    }

    // 80,000m ドラゴン: 既存DragonControllerに突進と着地攻撃を有効化して流用。
    // マルチプレイPhase 2 - 共有ボスの出現記録(HOST)/パペットの再構築(JOIN)用の入口。
    void SpawnWastelandDragon(float standoff) { NetCombat.BeginBossSpawn(NetCombat.BossMethod.WastelandDragon, 0, 0, standoff); try { SpawnWastelandDragonImpl(standoff); } finally { NetCombat.EndBossSpawn(); } }

    void SpawnWastelandDragonImpl(float standoff)
    {
        GameObject go = new GameObject("WildBoss_Dragon");
        go.tag = "Boss";
        go.transform.localScale = Vector3.one * dragonScale;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sortingOrder = RenderOrder.Boss;

        BoxCollider2D col = go.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = new Vector2(2.2f, 2.0f);
        var colDebug = go.AddComponent<ColliderDebugView>();
        colDebug.color = new Color(1f, 0.4f, 0f);

        var rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;

        DragonController dragon = go.AddComponent<DragonController>();
        dragon.idleFrames = dragonIdleFrames;
        dragon.chargeFrames = dragonChargeFrames;
        dragon.fireFrames = dragonFireFrames;
        dragon.squareSprite = squareSprite;
        dragon.maxHp = EffectiveBossMaxHp(Mathf.RoundToInt(2500 * RematchHpScaleOr(1f)));
        dragon.standoffDistance = standoff;
        dragon.chargeAttackEnabled = true;
        dragon.landingAttackEnabled = true;
        dragon.mileReward = LastGateMile(RunRewards.BossMile(450, RematchHpScaleOr(1f))); // 2026-10-15: 荒野 80km の竜(大ボス)
        if (BattleTunedStage) dragon.EnableWastelandBattle(BossBattleTuning.I.For("Dragon"));
        dragon.finalHitSparkSprite = bossHitSparkSprite;
        dragon.bossDeathSmokeSprite = bossDeathSmokeSprite;
        dragon.finalHitSe = AudioManager.Se(SeId.BossFinalHit, bossFinalHitSe);
        dragon.bossDefeatSe = AudioManager.Se(SeId.BossDefeat, bossDefeatSe);
        dragon.defeatBurstColor = dragonDefeatBurstColor;

        var facing = go.AddComponent<EnemyFacing>();
        facing.visual = go.transform;
        facing.defaultFacingRight = false;
        facing.alwaysFacePlayer = true;
        facing.player = player;

        dragon.Init(SpawnRef());
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // 自動テスト用(開発版のみ, 2026-10-02 カードバランス調査): family 0=荒野(Dragon=荒野ドラゴン) 1=洞窟 2=天空
    public void DebugSpawnBossForTest(int family, int kind)
    {
        if (family == 1) DebugForceSpawnCave((CaveBossKind)kind);
        else if (family == 2) DebugForceSpawnSky((SkyBossKind)kind);
        else DebugForceSpawn((WildBossKind)kind);
    }

    void DebugForceSpawn(WildBossKind kind, int count = 1)
    {
        IsBossPhase = true;
        if (TerrainManager.Instance != null) TerrainManager.Instance.ClearAllEnemies();
        CurrentBossEncounter = null; // 試験で消すボスを「撃破の処理を通らずに消えた」と見張りが数えないように(進行中の関門ごと捨てる。2026-10-28)
        foreach (var o in GameObject.FindGameObjectsWithTag("Boss")) Destroy(o);
        aliveDragonsThisEncounter = 0; aliveMajinsThisEncounter = 0; aliveWildThisEncounter = 0;
        if (kind == WildBossKind.Dragon) { aliveDragonsThisEncounter = 1; SpawnWastelandDragon(dragonStandoffDistance); }
        else { aliveWildThisEncounter = count; for (int i = 0; i < count; i++) SpawnWild(kind, i); }
        BeginEncounterClock(kind.ToString());
        Debug.Log("[Boss] DebugForceSpawn " + kind);
    }

    void DebugForceSpawnCave(CaveBossKind kind, int count = 1)
    {
        IsBossPhase = true;
        if (TerrainManager.Instance != null) TerrainManager.Instance.ClearAllEnemies();
        CurrentBossEncounter = null;
        foreach (var o in GameObject.FindGameObjectsWithTag("Boss")) Destroy(o);
        aliveDragonsThisEncounter = 0; aliveMajinsThisEncounter = 0; aliveWildThisEncounter = 0;
        if (TerrainManager.Instance != null && TerrainManager.Instance.cave != null && player != null)
        {
            TerrainManager.Instance.cave.SetBossClearZone(player.position.x, 40f);
        }
        aliveWildThisEncounter = count;
        for (int i = 0; i < count; i++) SpawnCaveBoss(kind, i);
        Debug.Log("[Boss] DebugForceSpawnCave " + kind);
    }

    void DebugForceSpawnSky(SkyBossKind kind, int count = 1)
    {
        IsBossPhase = true;
        if (TerrainManager.Instance != null) TerrainManager.Instance.ClearAllEnemies();
        CurrentBossEncounter = null;
        foreach (var o in GameObject.FindGameObjectsWithTag("Boss")) Destroy(o);
        aliveDragonsThisEncounter = 0; aliveMajinsThisEncounter = 0; aliveWildThisEncounter = 0;
        // 実際のゲートと同じく「戦闘中の移動を距離から除外」を開始しておく(報酬完了時のEndと対になる)。
        if (GameManager.Instance != null) GameManager.Instance.BeginBossDistanceExclusion();
        StartSkyEncounter(kind, count);
        Debug.Log("[Boss] DebugForceSpawnSky " + kind + " x" + count);
    }
#endif

    public static int BossDefeatHeals; // 確認用
    void BossDefeatHeal()
    {
        var gm = GameManager.Instance;
        if (gm == null || ArenaMode.Active) return;
        string st = gm.ActiveRunStageId;
        if (!(st == "wasteland_road" || st == "natural_cave" || st == "sky_corridor")) return;
        int h = DifficultyTuning.BossDefeatHealHearts(gm.MaxDistance);
        if (h <= 0) return;
        gm.KitHeal(h * CombatScale.HpPerHeart); BossDefeatHeals++;
    }

    public void OnWildBossDefeated(WildBossBase who = null)
    {
        ChallengeTracker.OnBossDefeated(who != null ? who.DeathKey : null); // 2026-11-07 プロフィール: ラスボス/ノーダメージのボス撃破(ボス戦が終わる前に見る)
        BossesDefeated++;
        aliveWildThisEncounter--;
        EncounterOnDefeated(who);
        SetOnBossDefeated(who);
        BossDefeatHeal();
        var enc = CurrentBossEncounter;
        if (RushGateK > 0) Debug.Log($"[BossRush] Boss Defeated {(who != null ? who.bossName : "?")} (gate {RushGateK * 1000}m, remaining {aliveWildThisEncounter}, waiting {(enc != null ? enc.waiting.Count : 0)})");
        // ボスラッシュ: 撃破で次(OnKill)/誰も居なくなったら待っているボスを出す。待っているボスも残り数に入っているので関門は終わらない
        if (RushGateK > 0 && enc != null && enc.waiting.Count > 0) { RushSpawnDue(enc); return; }
        if (RushGateK > 0 && aliveWildThisEncounter <= 0) RushGateK = 0;
        CheckEncounterComplete();
    }

    // Card Expansion/Gacha Evolution Ver.1 - "Boss Challenge"-family cards
    // (BossHpMultiplier) apply here, on top of whatever base HP the
    // existing Dragon/Majin/Mechanical Dragon formulas already compute.
    int EffectiveBossMaxHp(int baseHp)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (NetTestBossHpOverride > 0) return NetTestBossHpOverride;
#endif
        float multiplier = GameManager.Instance != null ? GameManager.Instance.BossHpMultiplier : 1f;
        // 2026-10-02: ボスHPの再設計案(開発版DEBUGで15/20/25発を選んだ時だけ。既定/製品版は1)
        multiplier *= BossHpPlan.Multiplier(BossHpPlan.CurrentDistance);
        multiplier *= DifficultyTuning.BossHpScale(BossHpPlan.CurrentDistance); // 2026-11-05: 通常マップの序盤のボス戦を短く(デッキ 3 段階の調整)
        return Mathf.Max(1, Mathf.RoundToInt(baseHp * Mathf.Max(0.01f, multiplier)));
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // マルチプレイPhase 2の自動テスト用(開発ビルドのみ): 荒野街道ボスを即時出現させる。
    public static int NetTestBossHpOverride;
    public void NetTestSpawnWild(WildBossKind kind, int count)
    {
        IsBossPhase = true;
        if (GameManager.Instance != null) GameManager.Instance.BeginBossDistanceExclusion();
        if (TerrainManager.Instance != null) TerrainManager.Instance.ClearAllEnemies();
        currentGateK = gateK;
        aliveWildThisEncounter = count;
        for (int i = 0; i < count; i++) SpawnWild(kind, i);
        BeginEncounterClock(kind.ToString()); // ボス戦の強化: マルチの自動テストでもラン再開を確かめる
    }
#endif

    // マルチプレイPhase 2 - JOIN側: HOSTが出現させたボスと同じ生成処理でパペットを作る
    // (NetCombat.CreatingPuppet中なので、各ボスのInitはAIを始めずに戻る)。
    public void NetSpawnPuppet(NetCombat.BossMethod method, int kind, int index, float standoff)
    {
        switch (method)
        {
            case NetCombat.BossMethod.Wild: SpawnWild((WildBossKind)kind, index); break;
            case NetCombat.BossMethod.Cave: SpawnCaveBoss((CaveBossKind)kind, index); break;
            case NetCombat.BossMethod.Sky: SpawnSkyBoss((SkyBossKind)kind, index); break;
            case NetCombat.BossMethod.Dragon: SpawnDragon(standoff); break;
            case NetCombat.BossMethod.WastelandDragon: SpawnWastelandDragon(standoff); break;
            case NetCombat.BossMethod.SkyDragon: SpawnSkyDragon(standoff); break;
            case NetCombat.BossMethod.Majin: SpawnMajin(standoff); break;
            case NetCombat.BossMethod.SkyMajin: SpawnSkyMajin(standoff); break;
            case NetCombat.BossMethod.LegacyMechDragon: break; // 旧メカドラゴン(撤去、2026-10-13)。番号だけ残す
            case NetCombat.BossMethod.Reaper: SpawnDeath(); break;
            case NetCombat.BossMethod.Sister: ReaperSisterBoss.Create((ReaperSister)kind, player, index, 1, standoff); break; // 2026-11-28 ラスダンの三姉妹(HP は HOST の値で上書き)
        }
    }
}
