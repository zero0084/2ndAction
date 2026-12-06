using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

// マルチプレイ対応Phase 2(2026-09-26) - 敵・ボスを「ネットワーク上の1体」として共有する層。
//
// 権威(Authority)はHOST(サーバー)に一本化する:
//  - 敵/ボスの出現・AI(既存のT0〜T5行動/ボスAIそのまま)・ノックバック/打ち上げ/叩き落とし・
//    HP・死亡・ラストヒットは、すべてHOSTの既存ゲームコードがそのまま計算する。
//  - HOSTは出現した敵/ボスに NetworkEnemyId を振り、出現/HP/死亡/消滅をReliableで、
//    位置/姿勢/見た目をUnreliable(20Hz、補間用)でJOIN側へ送る。
//  - JOIN側は自分では敵/ボスを一切生成しない(ローカルの出現処理は抑止)。受け取った敵/ボスを
//    同じ生成処理で「見た目と当たり判定だけのパペット」として作り、AIを止めて位置を補間表示する。
//  - JOIN側のプレイヤー攻撃がパペットに当たったら、HPは減らさずに「ダメージ要求」
//    (攻撃者/対象/ダメージ/攻撃種別/HitSequenceId)をHOSTへ送る。HOSTが受け取った順に既存の
//    被弾処理へ流してHPを確定し、結果を全員へ配る(ダメージの確定経路は常にHOSTの1本だけ)。
//  - HPが0になった瞬間にHOSTが IsDead と LastHitPlayer を確定・ロックする。死亡後に届いた攻撃は
//    無視されるので、ほぼ同時の攻撃でもラストヒットは必ず1人に決まり、両端末で一致する。
//
// シングルプレイ(マルチRunでない/セッション無し)では Authority/Replica が常にfalseで、
// ゲーム側のフックは何もしない。
[DefaultExecutionOrder(1150)] // FloatingOrigin(1000)/NetPlayer(1100)の後 = シフト確定後の座標で送受信する
public class NetCombat : MonoBehaviour
{
    public static NetCombat Instance { get; private set; }

    const string MsgReliable = "OMM.Combat";      // HOST→JOIN: 出現/HP/死亡/消滅
    const string MsgState = "OMM.CombatState";    // HOST→JOIN: 位置/姿勢(非信頼)
    const string MsgHit = "OMM.CombatHit";        // JOIN→HOST: ダメージ要求

    const byte OpEnemySpawn = 1, OpBossSpawn = 2, OpDamage = 3, OpDeath = 4, OpDespawn = 5, OpReject = 6, OpBanner = 7, OpWanted = 8, OpBossHold = 9, OpEarlyTele = 10, OpEarlyCancel = 11, OpElemFx = 12;
    const byte HitDamage = 1, HitVacuum = 2;
    const byte HitQuiet = 3, HitControl = 4, HitPush = 5; // 2026-12-03 版 20: JOIN のカードの効果の結果(NetCardProxy)

    public const float StateSendRate = 20f;
    // 補間の遅延。敵はプレイヤーの走行速度で動くことが多い(打ち上げ中など)ため遅延を置かず、最新の値から
    // 直近の速度で外挿する(3倍速の2プロセス試験で表示誤差が最小、ガタつきの増加は見られなかった)。
    // 実機のWi-Fiで補正の飛びが目立つ場合は0.03〜0.05へ。-netEnemyDelay で変更可(自動テスト用)。
    public static double InterpDelay = 0.0;
    const int MaxEntitiesPerStatePacket = 13; // 2026-10-12: 1体の最大 58B × 13 + 見出し = 約 770B(以前の 10体 × 78B と同じ程度に収める)
    const float BehindDespawnDistance = 70f;      // 全プレイヤーがこれ以上通過した敵はHOSTが片付ける

    // ===== 役割 =====
    public static bool Authority => NetRunLauncher.IsMultiplayerRun && NetSession.IsActive && NetSession.Manager.IsServer;
    public static bool Replica => NetRunLauncher.IsMultiplayerRun && NetSession.IsActive && !NetSession.Manager.IsServer && NetSession.Manager.IsConnectedClient;
    // JOIN側で、HOSTから届いた物以外の敵/ボスを生成しない。
    public static bool CreatingPuppet { get; private set; }
    public static bool SuppressLocalEnemySpawn => Replica && !CreatingPuppet;
    public static bool SuppressLocalBossSpawn => Replica && !CreatingPuppet;

    public static int LocalPlayerNumber => NetPlayer.Local != null && NetPlayer.Local.PlayerNumber > 0 ? NetPlayer.Local.PlayerNumber : 1;

    // ===== エンティティ =====
    public enum Kind : byte { Enemy = 1, Boss = 2 }
    public enum BossMethod : byte { None = 0, Wild, Cave, Sky, Dragon, WastelandDragon, SkyDragon, Majin, SkyMajin, LegacyMechDragon, Reaper, Sister } // Sister = ラスダンの三姉妹の正式戦(2026-11-28、末尾に追加) // LegacyMechDragon: 撤去した旧メカドラゴン(番号を詰めると Reaper の番号が変わるので残す)

    public class Entity
    {
        public int Id;
        public Kind Kind;
        public string TypeKey = "";
        public GameObject Go;
        public EnemyController Enemy;
        public WildBossBase Wild;
        public DragonController Dragon;
        public MajinController Majin;
        public ReaperBase Reaper;
        public Transform Visual;
        public SpriteRenderer Sr;
        public List<Sprite> SpriteTable;
        public int Hp, MaxHp;
        public bool Dead;
        public int LastDamagedBy;     // 最後にダメージを成立させたプレイヤー番号(1〜)
        public int LastHitPlayer;     // HPを0にしたプレイヤー番号(死亡の瞬間にロック。0=プレイヤー以外/未確定)
        public int LastDamageSourcePlayer => LastDamagedBy;
        public byte DeathCause;       // 0=攻撃 1=落下 2=その他
        public int MileReward;
        public EnemySpawnInfo SpawnInfo;
        public BossSpawnInfo BossSpawn;
        public bool SpawnSent;
        public bool WantedSent; // 2026-10-15: WANTED の印を送った
        public int RunSeed;
        // HOST: 送信の間引き
        public double SentX; public float SentY; public float SentTime = -99f; public int SentHash;
        // HOST: 送り先(プレイヤー番号 1〜8)ごとの最後の送信(2026-10-11 Interest Range)
        public readonly int[] VHash = new int[NetInterest.MaxPlayers + 1];
        public readonly float[] VTime = { -99f, -99f, -99f, -99f, -99f, -99f, -99f, -99f, -99f };
        public readonly int[] VTarget = new int[NetInterest.MaxPlayers + 1]; // その送り先へ最後に送った「狙っている人」
        public float LastDamagedTime = -99f; // 最後にダメージが成立した時刻(直前まで戦っていた人へは範囲外でも送る)
        // JOIN: 補間
        public readonly List<State> Buffer = new List<State>();
        public bool HasState;
        public bool Revealed;
        public float LocalHitCooldown;
        public int Target;            // Phase 2.5: 狙っているプレイヤー番号(HOST=選択結果 / JOIN=受信値)
        public EnemyTargetSelector Selector;
    }

    // 位置/姿勢の1サンプル(全種共通の器。使わない欄は0のまま)
    public struct State
    {
        public double Time;
        public int Id;
        public double X; public float Y;
        public float RotZ, ScaleX, ScaleY;
        public byte Flags;
        public byte SpriteIdx;
        public float VisScaleX, VisScaleY, VisRotZ, VisPosX, VisPosY;
        public uint Color;
        public byte Pose; public sbyte Facing; public byte Windup, Attack;
        public uint BaseColor; public float ExtraX, ExtraY; public short Order; public byte FramesSet;
        public uint Flash;
        public byte Target;           // Phase 2.5: このエンティティが狙っているプレイヤー番号(0=なし)
        public byte Combo;            // 2026-10-21: ボスの BREAK コンボの状態(BossJuggle.NetPack: 基準の人/受付/締めの合図/浮き/膝つき)
        public byte Stagger;          // 2026-11-07(同期の版 13): ボスの崩しのゲージ(HOST が決めた値。0〜254 = 割合 / 255 = BREAK 中)。JOIN の HP バーの下のゲージに出す
    }
    // 2026-11-28(版 18): 0〜126 = 割合 / 127〜253 = 怒り中で BREAK できない(割合は 127 を引く)/ 255 = BREAK 中
    public static byte PackStagger(float fraction, bool broken, bool locked = false) => broken ? (byte)255 : (byte)((locked ? 127 : 0) + Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(fraction) * 126f), 0, 126));
    public static float UnpackStagger(byte b, out bool broken) => UnpackStagger(b, out broken, out _);
    public static float UnpackStagger(byte b, out bool broken, out bool locked) { broken = b == 255; locked = !broken && b >= 127; return broken ? 1f : (locked ? b - 127 : b) / 126f; }
    public const byte FlagReacting = 1, FlagHpBar = 2, FlagHurtbox = 4, FlagVisible = 8, FlagFlash = 16, FlagHitFlash = 32;

    readonly Dictionary<int, Entity> entities = new Dictionary<int, Entity>();
    public IReadOnlyDictionary<int, Entity> Entities => entities;
    static int nextId = 1;
    int currentSceneSeed;

    // JOIN: 届いたがまだ処理できないReliableメッセージ(シーン読み込み待ち)
    readonly List<(int seed, byte[] data)> pendingReliable = new List<(int, byte[])>();

    // HOST: 二重処理防止(クライアントごとの処理済みHitSequenceId)
    readonly Dictionary<ulong, HashSet<int>> processedHits = new Dictionary<ulong, HashSet<int>>();
    int localHitSeq;

    // 集計(デバッグ/自動テスト用)
    public int StatSpawns, StatDeaths, StatDamageEvents, StatHitRequestsSent, StatHitRequestsApplied, StatHitRequestsIgnored, StatDuplicateHits;
    public readonly List<string> KillLog = new List<string>();

    bool handlersRegistered;
    NetworkManager registeredManager;
    float stateTimer;
    Transform puppetRoot;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (Instance != null) return;
        var go = new GameObject("[NetCombat]");
        DontDestroyOnLoad(go);
        go.AddComponent<NetCombat>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        string[] args = System.Environment.GetCommandLineArgs();
        for (int i = 0; Debug.isDebugBuild && i + 1 < args.Length; i++) // 2026-11-14 製品版では起動引数を読まない
            if (args[i] == "-netEnemyDelay" && double.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double d)) InterpDelay = d;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        if (Instance != this) return;
        Instance = null;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void OnSceneLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m)
    {
        // シーンを読み込み直した = 前のRunの敵/ボスは全て消えている。
        entities.Clear();
        processedHits.Clear();
        NetCardProxy.ResetCounters(); // 2026-12-03
        puppetRoot = null;
        LastBossRewardRecipient = 0;
        currentSceneSeed = NetRunLauncher.IsMultiplayerRun ? NetRunLauncher.ActiveRunSeed : 0;
        KillLog.Clear();
        StatSpawns = StatDeaths = StatDamageEvents = StatHitRequestsSent = StatHitRequestsApplied = StatHitRequestsIgnored = StatDuplicateHits = 0;
    }

    public static void Log(string tag, string msg) => Debug.Log($"[NET][{tag}] {msg}");
    static string P(int playerNumber) => playerNumber > 0 ? "P" + playerNumber : "none";
    static string KindTag(Kind k) => k == Kind.Boss ? "BOSS" : "ENEMY";

    // ===================================================================== //
    // 接続の監視
    // ===================================================================== //

    bool wasReplica, wasAuthority;

    void Update()
    {
        NetworkManager nm = NetSession.Manager;
        bool active = NetSession.IsActive && nm != null && nm.CustomMessagingManager != null;
        if (active) NetStats.Frame(); // 送受信量/フレーム時間の1秒ごとの集計(人数を増やした時の比較用)
        if (active && (!handlersRegistered || registeredManager != nm))
        {
            nm.CustomMessagingManager.RegisterNamedMessageHandler(MsgReliable, NetStats.Counted(MsgReliable, OnReliable));
            nm.CustomMessagingManager.RegisterNamedMessageHandler(MsgState, NetStats.Counted(MsgState, OnState));
            nm.CustomMessagingManager.RegisterNamedMessageHandler(MsgHit, NetStats.Counted(MsgHit, OnHitRequest));
            handlersRegistered = true;
            registeredManager = nm;
        }
        else if (!active && handlersRegistered)
        {
            handlersRegistered = false;
            registeredManager = null;
        }

        bool replica = Replica, authority = Authority;
        if (wasReplica && !replica) OnReplicaLost();
        if (wasAuthority && !authority) OnAuthorityLost();
        wasReplica = replica; wasAuthority = authority;

        if (replica) ProcessPendingReliable();
        if (authority) TickBossHoldBroadcast();
        UpdateRemoteAttackers();
    }

    // ===== ボス戦の停止戦(2026-10-29): HOST が「ボス戦で止まる(距離を止める)遭遇の最中か」と戦闘範囲の位置(論理X)を配る =====
    // JOIN は自分の BossManager が遭遇を持たない(HOST だけが出す)ので、これで止まる。各端末は自分のプレイヤーが戦闘範囲に
    // 入った時に止まる(後ろの人は追いつくまで走る = 無関係な人を急に止めない)。変わった時と、念のため3秒ごとに送る
    public static bool RemoteBossHold { get; private set; }
    public static double RemoteHoldAnchorLX { get; private set; }
    public static double HoldAnchorLX { get; private set; } // HOST/シングル: 戦闘範囲の基準(最前の人の論理X)
    public static int BossHoldSent, BossHoldReceived;

    // ===== 予兆の先読み(2026-10-29): HOST が決めた攻撃の範囲と「予兆(溜め)が始まる共通時計の時刻」を早めに JOIN へ送る =====
    // JOIN は自分のプレイヤーの能力の速さから先読みの長さを決め、その時刻より前に先読みの印を出す。攻撃の時刻/判定は HOST のまま。
    // 遅れて届いて、もう予兆が始まる時刻を過ぎていれば出さない(古い予兆を後から出さない)
    public static int EarlyTeleSent, EarlyTeleReceived, EarlyTeleLate;
    public static void SendEarlyTelegraph(int bossId, BossTelegraphMarker[] zones, float facing, double baseStartNetNow)
    {
        if (!Authority || Instance == null || zones == null) return;
        NetworkManager nm = NetSession.Manager;
        if (nm == null || nm.CustomMessagingManager == null) return;
        int n = 0; foreach (var z in zones) if (z != null) n++;
        if (n == 0) return;
        using (var w = new FastBufferWriter(64 + n * 16, Allocator.Temp))
        {
            w.WriteValueSafe(NetRunLauncher.ActiveRunSeed);
            w.WriteValueSafe(OpEarlyTele);
            w.WriteValueSafe(bossId); w.WriteValueSafe(facing); w.WriteValueSafe(baseStartNetNow); w.WriteValueSafe((byte)Mathf.Min(n, 8));
            int k = 0;
            foreach (var z in zones)
            {
                if (z == null || k >= 8) continue; k++;
                w.WriteValueSafe(z.RelCenter.x); w.WriteValueSafe(z.RelCenter.y); w.WriteValueSafe(z.Size.x); w.WriteValueSafe(z.Size.y);
            }
            SendReliableToClients(w);
        }
        EarlyTeleSent++;
    }
    public static void SendEarlyCancel(int bossId)
    {
        if (!Authority || Instance == null) return;
        NetworkManager nm = NetSession.Manager;
        if (nm == null || nm.CustomMessagingManager == null) return;
        using (var w = new FastBufferWriter(32, Allocator.Temp))
        {
            w.WriteValueSafe(NetRunLauncher.ActiveRunSeed);
            w.WriteValueSafe(OpEarlyCancel);
            w.WriteValueSafe(bossId);
            SendReliableToClients(w);
        }
    }
    static bool holdAnchorFresh;
    // HOST: 戦闘範囲の基準 = 最前で走っている人の論理X(止まる遭遇の始まりに1回。BossHalt が同じフレームに先に呼んでもよい)
    // 2026-11-27(マスター要望「ボス戦で距離/位置がずれる」): 基準は「全員が止まる共通の位置」。最前の人が関門に着いた所から、
    //  止まりきるのに要る距離より先で、穴/上下ルートの分岐が無い所を HOST が1か所だけ決める(地形は全端末で同じ作り)。
    //  以前は最前の人の位置だけを送り、止まる所は各端末が平らな所を探して決めていた → マルチは関門の前を平らにできないため
    //  60〜200m 進んでから止まることがあり、同じボス戦なのに 4人が中央 31m・最大 100m 以上離れて止まっていた(4人の通し試験 L1)
    public static void RefreshHoldAnchor()
    {
        // 2026-11-27: 1回のボス戦で1回だけ決める(合図を送る所と BossHalt の両方から呼ばれ、同じ遭遇で2回決めていた →
        //  距離を数えない区間が 0.5m ずれて2つ開き、片方だけ閉じて、以後ずっと全員の距離が止まった。B4 で発見)
        if (holdAnchorFresh) return;
        var f = WorldRange.FrontRunning();
        Transform t = f.T != null ? f.T : (PlayerController.Instance != null ? PlayerController.Instance.transform : null);
        double front = t != null ? t.position.x + FloatingOrigin.Offset : 0.0;
        float speed = PlayerController.Instance != null ? PlayerController.Instance.AbilityRunSpeed : 20f;
        HoldAnchorLX = t != null && BossHalt.SharedStop ? SharedStopLX(front, speed) : front;
        HoldGateLX = front;
        if (t != null && BossHalt.SharedStop)
        {
            Debug.Log($"[BossHalt] shared stop for everyone at {HoldAnchorLX:F1} (front {front:F1}, +{HoldAnchorLX - front:F1}m)");
            if (GameManager.Instance != null) GameManager.Instance.MpOpenBossSegment(front); // 関門から先はボス戦が終わるまで誰の距離にも数えない(全員が関門の距離で戦い、ボスの後もそろって進む)
        }
        holdAnchorFresh = true;
    }
    public static double HoldGateLX { get; private set; } // HOST: 関門に着いた時の最前の人の論理X(距離を数えない区間の始まり)
    // 最前の人の論理X から、止まりきるのに要る距離(+余裕)より先で、立つ所の前後に穴が無く、上下ルートの分岐の中でない最初の所
    static double SharedStopLX(double frontLX, float speed)
    {
        var tm = TerrainManager.Instance;
        // 並ぶ一番後ろ(8人目)も関門より前に立つ(関門の距離ちょうどで止まる)
        double start = frontLX + Mathf.Max(BossHalt.BrakeDistance(speed) + 2f, BossHalt.LineSpacing * 7f + 1f);
        if (tm == null) return start;
        for (double lx = start; lx <= start + 240.0; lx += 2.0)
        {
            float x = (float)(lx - FloatingOrigin.Offset);
            float a = x - BossHalt.LineSpacing * 8f - 4f, b = x + 10f; // 並ぶ所(8人分)と、その少し前
            if (!tm.IsGenerated(b)) break;
            if (tm.FirstPitBetween(a, b).HasValue) continue;
            bool branch = false;
            for (float s = a; s <= b; s += 2f) if (tm.IsInBranchRoute(s)) { branch = true; break; }
            if (branch) continue;
            return lx;
        }
        // 見つからない(地形が先までできていない等): 穴だけ避ける。それも無ければ止まりきれる所
        for (double lx = start; lx <= start + 240.0; lx += 2.0)
        {
            float x = (float)(lx - FloatingOrigin.Offset);
            if (!tm.IsGenerated(x + 6f)) break;
            if (!tm.FirstPitBetween(x - 4f, x + 6f).HasValue) return lx;
        }
        return start;
    }
    public static void ResetBossHold() { holdAnchorFresh = false; RemoteBossHold = false; RemoteHoldAnchorLX = 0.0; HoldAnchorLX = 0.0; HoldGateLX = 0.0; if (Instance != null) Instance.lastHoldSent = false; }
    bool lastHoldSent; float holdResendAt;
    void TickBossHoldBroadcast()
    {
        var bm = BossManager.Instance;
        bool hold = bm != null && bm.HoldsRun;
        if (hold && !lastHoldSent && !holdAnchorFresh) RefreshHoldAnchor();
        // 2026-11-27: ボス戦の終わり。距離を数えない区間を「止まる所」と「今の最前の人(戦いの踏み込みで前へ出た人)」の大きい方で閉じ、終わりを全員へ送る
        if (!hold && lastHoldSent && BossHalt.SharedStop && HoldGateLX != 0.0)
        {
            double end = HoldAnchorLX;
            foreach (var q in WorldRange.GetActivePlayers()) end = System.Math.Max(end, q.SceneX + FloatingOrigin.Offset);
            HoldAnchorLX = end;
            if (GameManager.Instance != null) GameManager.Instance.MpCloseBossSegment(HoldGateLX, end);
        }
        if (!hold) holdAnchorFresh = false;
        if (hold == lastHoldSent && Time.unscaledTime < holdResendAt) return;
        lastHoldSent = hold; holdResendAt = Time.unscaledTime + 3f;
        NetworkManager nm = NetSession.Manager;
        if (nm == null || nm.CustomMessagingManager == null) return;
        using (var w = new FastBufferWriter(32, Allocator.Temp))
        {
            w.WriteValueSafe(NetRunLauncher.ActiveRunSeed);
            w.WriteValueSafe(OpBossHold);
            w.WriteValueSafe(hold);
            w.WriteValueSafe(HoldAnchorLX);
            w.WriteValueSafe(HoldGateLX); // 通信の版 16
            SendReliableToClients(w);
        }
        BossHoldSent++;
    }

    // JOIN側で接続が切れた: パペットはHOSTが居ないと動けないので片付け、以降はシングルと同じ
    // ローカル生成へ戻る(例外の連打を起こさないことが目的)。
    void OnReplicaLost()
    {
        int n = 0;
        foreach (var e in entities.Values)
        {
            if (e.Go != null) { Destroy(e.Go); n++; }
        }
        entities.Clear();
        pendingReliable.Clear();
        // 2026-11-27(4人の通し試験 D3): HOST がボス戦の最中に切断すると、「ボス戦で止まる」(RemoteBossHold)が立ったまま残り、
        //  参加者が全員その場で止まったまま動けなくなっていた(280秒) → 止める合図を解き、距離を数えない区間もここで閉じる
        bool wasHold = RemoteBossHold;
        RemoteBossHold = false;
        var pc = PlayerController.Instance;
        if (GameManager.MpBossSegmentOpen && GameManager.Instance != null && pc != null)
            GameManager.Instance.MpCloseOpenBossSegment(pc.transform.position.x + FloatingOrigin.Offset);
        Log("SYNC", $"connection lost (JOIN) - removed {n} shared puppets, local spawning resumes{(wasHold ? " (boss hold released)" : "")}");
    }

    void OnAuthorityLost()
    {
        int n = entities.Count;
        entities.Clear();
        processedHits.Clear();
        Log("SYNC", $"connection lost (HOST) - {n} shared entities become local-only");
    }

    // ===================================================================== //
    // HOST: 登録・送信
    // ===================================================================== //

    // Phase 2.5: 直近に倒されたボスの報酬を受け取るプレイヤー(ラストヒット本人。攻撃以外の死因なら最後にダメージを与えた人)。
    public static int LastBossRewardRecipient { get; private set; }

    public static Entity Find(int id) => Instance != null && Instance.entities.TryGetValue(id, out Entity e) ? e : null;

    static List<Sprite> BuildEnemySpriteTable(GameObject go)
    {
        var list = new List<Sprite>();
        var sr = go.GetComponentInChildren<SpriteRenderer>();
        if (sr != null && sr.sprite != null) list.Add(sr.sprite);
        var anim = go.GetComponent<EnemyAnimator>();
        if (anim != null)
        {
            if (anim.attackSprite != null) list.Add(anim.attackSprite);
            if (anim.runFrames != null) foreach (var s in anim.runFrames) if (s != null && !list.Contains(s)) list.Add(s);
            // 天空回廊Enemy(2026-09-28): 状態ごとの絵もJOINへ(HOST/JOINとも同じ順で並べる)
            var p = anim.poses;
            if (p != null)
                foreach (var s in new[] { p.telegraph, p.attack, p.recover, p.hit, p.death, p.dormant, p.wake, p.charge, p.dive })
                    if (s != null && !list.Contains(s)) list.Add(s);
        }
        return list;
    }

    // GroundFactory.CreateEnemyの最後から呼ばれる(HOSTのみ登録)。
    public static void OnEnemyCreated(GameObject go, EnemySpawnInfo info)
    {
        if (!Authority || Instance == null || go == null) return;
        var ec = go.GetComponent<EnemyController>();
        if (ec == null) return;
        var e = new Entity
        {
            Id = nextId++, Kind = Kind.Enemy, Go = go, Enemy = ec, RunSeed = NetRunLauncher.ActiveRunSeed,
            Sr = go.GetComponentInChildren<SpriteRenderer>(), MaxHp = ec.maxHp, Hp = ec.maxHp, MileReward = ec.mileReward,
        };
        e.Visual = e.Sr != null ? e.Sr.transform : go.transform;
        e.TypeKey = info.DefId ?? "";
        e.SpawnInfo = info;
        ec.NetId = e.Id;
        Instance.entities[e.Id] = e;
        AttachTargetSelector(e);
    }

    // ===================================================================== //
    // Phase 2.5: ターゲット選択(HOSTのAIが全ての活動中プレイヤーから狙う相手を選ぶ)
    // ===================================================================== //

    static void AttachTargetSelector(Entity e)
    {
        if (e.Go == null) return;
        var sel = e.Go.GetComponent<EnemyTargetSelector>();
        if (sel == null) sel = e.Go.AddComponent<EnemyTargetSelector>();
        if (e.Kind == Kind.Boss)
        {
            // ボスは位置取りが大きく動くため、乗り換えを慎重に(近さの差4m以上、最低2秒は同じ相手)。
            sel.switchMargin = 4f;
            sel.minHoldTime = 2f;
            sel.waitRange = 40f; // Phase 3.1: カード選択中の人を、近くに他の人がいなければ待つ
            // 2026-12-06 マスターの依頼: VERSUS の死神は遅い人(いちばん後ろの人)から狙う。CO-OP・前の決まり(-vsLegacyRules)は今まで通り近い人
            if (e.Reaper != null && NetMatch.Mode == MultiplayerGameMode.Versus && !NetMatch.LegacyVersusRules)
            {
                sel.strategy = NetTargets.Strategy.Rearmost;
                sel.switchMargin = 5f;
                sel.minHoldTime = 3f;
            }
        }
        e.Selector = sel;
        int id = e.Id;
        sel.OnTargetChanged = c =>
        {
            Entity ent = Find(id);
            if (ent == null) return;
            int before = ent.Target;
            ent.Target = c.Player;
            ApplyTarget(ent, c.T);
            if (before != c.Player) Log("TARGET", $"{KindTag(ent.Kind)} id={ent.Id} type={ent.TypeKey} Target P{(before > 0 ? before.ToString() : "-")} -> {(c.Player > 0 ? "P" + c.Player : "none (no active player)")} (switches={sel.SwitchCount})");
        };
    }

    static void ApplyTarget(Entity e, Transform t)
    {
        if (t == null || e.Go == null) return;
        if (e.Enemy != null)
        {
            var esb = e.Go.GetComponent<EnemySpecialBehavior>();
            if (esb != null) esb.player = t;
            foreach (var f in e.Go.GetComponentsInChildren<EnemyFacing>(true)) f.player = t;
        }
        if (e.Wild != null) e.Wild.NetSetTarget(t, e.Selector);
        if (e.Dragon != null) e.Dragon.NetSetTarget(t, e.Selector);
        if (e.Majin != null) e.Majin.NetSetTarget(t, e.Selector);
        if (e.Reaper != null) e.Reaper.NetSetTarget(t);
        if (e.Kind == Kind.Boss)
            foreach (var f in e.Go.GetComponentsInChildren<EnemyFacing>(true)) f.player = t;
    }

    // GroundFactory.ApplyAttackSpriteから呼ばれる: 敵の種類(EnemyDefinition)を確定する。
    public static void OnEnemyDefinitionKnown(GameObject go, EnemyDefinition def)
    {
        if (!Authority || Instance == null || go == null || def == null) return;
        var ec = go.GetComponent<EnemyController>();
        if (ec == null || ec.NetId == 0) return;
        if (Instance.entities.TryGetValue(ec.NetId, out Entity e) && !e.SpawnSent)
        {
            e.TypeKey = def.enemyId;
            e.SpawnInfo.DefId = def.enemyId;
        }
    }

    // ===== ボス =====
    static BossMethod pendingBossMethod;
    static int pendingBossKind, pendingBossIndex;
    static float pendingBossStandoff;
    static int bossSpawnDepth;

    // BossManagerの各Spawn*の入口/出口から呼ぶ。入れ子(SkyDragon→Dragon)では外側を採用する。
    public static void BeginBossSpawn(BossMethod method, int kind = 0, int index = 0, float standoff = 0f)
    {
        if (bossSpawnDepth++ > 0) return;
        pendingBossMethod = method; pendingBossKind = kind; pendingBossIndex = index; pendingBossStandoff = standoff;
    }

    public static void EndBossSpawn()
    {
        if (--bossSpawnDepth <= 0) { bossSpawnDepth = 0; pendingBossMethod = BossMethod.None; }
    }

    // ボスのInitから呼ばれる。JOINでパペットとして作っている最中ならtrue(AIを始めない)。
    public static bool OnBossInit(MonoBehaviour boss)
    {
        if (CreatingPuppet)
        {
            puppetBuilt = boss;
            return true;
        }
        if (!Authority || Instance == null || boss == null) return false;
        var e = new Entity { Id = nextId++, Kind = Kind.Boss, Go = boss.gameObject, RunSeed = NetRunLauncher.ActiveRunSeed };
        e.BossSpawn = new BossSpawnInfo { Method = pendingBossMethod, KindValue = pendingBossKind, Index = pendingBossIndex, Standoff = pendingBossStandoff };
        AttachBossComponent(e, boss);
        e.TypeKey = boss.GetType().Name;
        Instance.entities[e.Id] = e;
        AttachTargetSelector(e);
        return false;
    }

    static MonoBehaviour puppetBuilt;

    static void AttachBossComponent(Entity e, MonoBehaviour boss)
    {
        e.Wild = boss as WildBossBase;
        e.Dragon = boss as DragonController;
        e.Majin = boss as MajinController;
        e.Reaper = boss as ReaperBase;
        if (e.Wild != null) { e.Wild.NetId = e.Id; e.MaxHp = e.Wild.maxHp; e.Hp = e.Wild.maxHp; e.MileReward = e.Wild.mileReward; }
        if (e.Dragon != null) { e.Dragon.NetId = e.Id; e.MaxHp = e.Dragon.maxHp; e.Hp = e.Dragon.maxHp; e.MileReward = e.Dragon.mileReward; }
        if (e.Majin != null) { e.Majin.NetId = e.Id; e.MaxHp = e.Majin.maxHp; e.Hp = e.Majin.maxHp; e.MileReward = e.Majin.mileReward; }
        if (e.Reaper != null) { e.MaxHp = 0; e.Hp = 0; }
        var sr = boss.GetComponent<SpriteRenderer>();
        e.Sr = sr;
        Transform vis = boss.transform.Find("Visual");
        e.Visual = vis != null ? vis : boss.transform;
    }

    public static Entity FindByGo(GameObject go)
    {
        if (Instance == null || go == null) return null;
        foreach (var e in Instance.entities.Values) if (e.Go == go) return e;
        return null;
    }

    void LateUpdate()
    {
        if (Authority) NetElementFx.Tick(); // 2026-10-30: 属性の見た目の知らせ(0.1秒ごとに1通)
        else if (Replica) NetCardProxy.Tick(); // 2026-12-03: JOIN のカードの静かなダメージ(0.1秒ごとにまとめて)
        if (Authority) AuthorityLateUpdate();
        else if (Replica) ReplicaLateUpdate();
    }

    void AuthorityLateUpdate()
    {
        NetworkManager nm = NetSession.Manager;
        if (nm == null || nm.CustomMessagingManager == null) return;

        // 出現の通知(このフレームに登録された物) - 種類の確定(ApplyAttackSprite)を待ってから送る。
        List<int> gone = null;
        foreach (var e in entities.Values)
        {
            if (!e.SpawnSent && e.Go != null && !e.Dead)
            {
                SendSpawn(e);
                e.SpawnSent = true;
            }
            // 2026-10-15 第4弾: WANTED の賞金首(協力)。出現の知らせの後に、賞金首であること(賞金)を送る(JOIN の見た目と数えを合わせる)
            if (e.SpawnSent && !e.WantedSent && !e.Dead && e.Enemy != null && e.Enemy.WantedBounty > 0)
            {
                e.WantedSent = true;
                SendWanted(e);
            }
            bool alive = e.Go != null && e.Go.activeInHierarchy;
            if (!alive)
            {
                (gone ??= new List<int>()).Add(e.Id);
            }
        }
        if (gone != null)
        {
            foreach (int id in gone)
            {
                Entity e = entities[id];
                if (e.SpawnSent) SendDespawn(e);
                entities.Remove(id);
            }
        }

        CleanupPassedEnemies();

        stateTimer += Time.unscaledDeltaTime;
        float interval = 1f / StateSendRate;
        if (stateTimer < interval) return;
        stateTimer = Mathf.Min(stateTimer - interval, interval);
        SendStates();
    }

    // 全プレイヤーが十分前方へ通過した敵だけをHOSTが片付ける(片方のプレイヤーの都合で消さない)。
    // ボスは対象外(撃破/正式なボス戦終了でのみ消える)。
    void CleanupPassedEnemies()
    {
        if (!AllPlayersRearmostSceneX(out float rear)) return;
        List<Entity> remove = null;
        foreach (var e in entities.Values)
        {
            if (e.Kind != Kind.Enemy || e.Go == null || e.Dead) continue;
            if (e.Go.transform.position.x < rear - BehindDespawnDistance) (remove ??= new List<Entity>()).Add(e);
        }
        if (remove == null) return;
        foreach (var e in remove) e.Go.SetActive(false); // 次のフレームで消滅として通知される
    }

    void SendSpawn(Entity e)
    {
        double lx = e.Go.transform.position.x + FloatingOrigin.Offset;
        float y = e.Go.transform.position.y;
        using (var w = new FastBufferWriter(256, Allocator.Temp))
        {
            w.WriteValueSafe(e.RunSeed);
            if (e.Kind == Kind.Enemy)
            {
                w.WriteValueSafe(OpEnemySpawn);
                w.WriteValueSafe(e.Id);
                var si = e.SpawnInfo;
                w.WriteValueSafe(new FixedString64Bytes(si.DefId ?? ""));
                w.WriteValueSafe(lx); w.WriteValueSafe(y);
                // 2026-12-05: 精鋭(ELITE)は登録の後に最大 HP が上がる → 送る時の値に合わせる(JOIN の HP の表示が上限を超えていた。世界の精鋭で増える)
                if (e.Enemy != null && e.Enemy.maxHp > e.MaxHp) e.MaxHp = e.Enemy.maxHp;
                w.WriteValueSafe(e.MaxHp); w.WriteValueSafe(e.Enemy != null ? e.Enemy.NetHp : e.Hp);
                w.WriteValueSafe(si.Flags);
                w.WriteValueSafe((byte)si.MovementType); w.WriteValueSafe((byte)si.BehaviorKind); w.WriteValueSafe((byte)si.AiTier);
                w.WriteValueSafe(si.VisualScale); w.WriteValueSafe(si.MileReward); w.WriteValueSafe(si.Tint);
                w.WriteValueSafe(si.KnockbackDistance); w.WriteValueSafe(si.KnockbackDuration);
            }
            else
            {
                w.WriteValueSafe(OpBossSpawn);
                w.WriteValueSafe(e.Id);
                var bi = e.BossSpawn;
                w.WriteValueSafe((byte)bi.Method); w.WriteValueSafe(bi.KindValue); w.WriteValueSafe(bi.Index); w.WriteValueSafe(bi.Standoff);
                w.WriteValueSafe(lx); w.WriteValueSafe(y);
                w.WriteValueSafe(e.MaxHp); w.WriteValueSafe(CurrentHp(e));
            }
            SendReliableToClients(w);
        }
        StatSpawns++;
        Log(KindTag(e.Kind), $"Spawn id={e.Id} type={e.TypeKey} x={lx:F1} y={y:F2} hp={CurrentHp(e)}/{e.MaxHp} authority=HOST");
    }

    void SendDespawn(Entity e)
    {
        using (var w = new FastBufferWriter(32, Allocator.Temp))
        {
            w.WriteValueSafe(e.RunSeed);
            w.WriteValueSafe(OpDespawn);
            w.WriteValueSafe(e.Id);
            w.WriteValueSafe(e.Dead);
            SendReliableToClients(w);
        }
        if (!e.Dead)
        {
            string where = e.Go != null && AllPlayersRangeSceneX(out float rear, out float front) ? $" enemyX={e.Go.transform.position.x + FloatingOrigin.Offset:F1} rearPlayerX={rear + FloatingOrigin.Offset:F1} frontPlayerX={front + FloatingOrigin.Offset:F1}" : "";
            Log(KindTag(e.Kind), $"Despawn id={e.Id} (alive, removed by host){where}");
        }
    }

    // 2026-10-30: 属性の見た目の知らせ(NetElementFx)。中身は NetElementFx が書く
    public static void SendElemFx(System.Action<FastBufferWriter> write, int size, out int bytes)
    {
        bytes = 0;
        if (!Authority || Instance == null) return;
        NetworkManager nm = NetSession.Manager;
        if (nm == null || nm.CustomMessagingManager == null) return;
        using (var w = new FastBufferWriter(Mathf.Max(64, size), Allocator.Temp, 65536))
        {
            w.WriteValueSafe(NetRunLauncher.ActiveRunSeed);
            w.WriteValueSafe(OpElemFx);
            write(w);
            bytes = w.Length;
            SendReliableToClients(w);
        }
    }

    static void SendReliableToClients(FastBufferWriter w)
    {
        NetworkManager nm = NetSession.Manager;
        foreach (ulong clientId in nm.ConnectedClientsIds)
        {
            if (clientId == NetworkManager.ServerClientId) continue;
            NetStats.SendNamed(nm.CustomMessagingManager, MsgReliable, clientId, w, NetworkDelivery.ReliableSequenced);
        }
    }

    static int CurrentHp(Entity e)
    {
        if (e.Enemy != null) return e.Enemy.NetHp;
        if (e.Wild != null) return e.Wild.Hp;
        if (e.Dragon != null) return e.Dragon.Hp;
        if (e.Majin != null) return e.Majin.Hp;
        return e.Hp;
    }

    readonly List<State> sendBuf = new List<State>();

    // 2026-10-11 Interest Range: 送り先(JOIN)ごとに、その人の近くの物は高頻度・遠くの物は低頻度で送る(NetInterest)。
    // 以前は「全プレイヤーを含む範囲」の中の敵をすべて全員へ20Hzで送っていたので、2人が数km離れると間の敵まで全部が高頻度になっていた
    readonly List<State> stateBuf = new List<State>();
    readonly List<Entity> stateEnt = new List<Entity>();
    readonly List<int> stateHash = new List<int>();

    void SendStates()
    {
        NetworkManager nm = NetSession.Manager;
        double now = nm.ServerTime.Time;
        float unow = Time.unscaledTime;
        stateBuf.Clear(); stateEnt.Clear(); stateHash.Clear();
        foreach (var e in entities.Values)
        {
            if (!e.SpawnSent || e.Go == null || !e.Go.activeInHierarchy) continue;
            State s = Capture(e);
            s.Time = now;
            stateBuf.Add(s); stateEnt.Add(e); stateHash.Add(StateHash(s));
        }
        foreach (var v in NetInterest.Viewers())
        {
            int vi = Mathf.Clamp(v.Pn, 0, NetInterest.MaxPlayers);
            sendBuf.Clear();
            for (int i = 0; i < stateBuf.Count; i++)
            {
                var e = stateEnt[i];
                // 狙いが変わった時はすぐ送る(その人の画面で「まだ自分を狙っている」ように見えるのを残さない)
                bool targetChanged = e.VTarget[vi] != e.Target;
                bool near = e.Kind == Kind.Boss || targetChanged || NetInterest.InRange(v, e.Go.transform.position.x)
                    || (v.Pn > 0 && e.Target == v.Pn)
                    || (v.Pn > 0 && e.LastDamagedBy == v.Pn && unow - e.LastDamagedTime < NetInterest.RecentFight);
                bool changed = stateHash[i] != e.VHash[vi];
                float since = unow - e.VTime[vi];
                if (!NetInterest.ShouldSend(near, changed, since)) { NetInterest.Skipped++; continue; }
                e.VHash[vi] = stateHash[i]; e.VTime[vi] = unow; e.VTarget[vi] = e.Target;
                if (near) NetInterest.SentNear++; else NetInterest.SentFar++;
                sendBuf.Add(stateBuf[i]);
            }
            for (int start = 0; start < sendBuf.Count; start += MaxEntitiesPerStatePacket)
            {
                int n = Mathf.Min(MaxEntitiesPerStatePacket, sendBuf.Count - start);
                using (var w = new FastBufferWriter(1200, Allocator.Temp))
                {
                    w.WriteValueSafe(currentSceneSeed != 0 ? currentSceneSeed : NetRunLauncher.ActiveRunSeed);
                    w.WriteValueSafe(now);
                    w.WriteValueSafe((byte)n);
                    for (int i = 0; i < n; i++) WriteState(w, sendBuf[start + i]);
                    NetStats.SendNamed(nm.CustomMessagingManager, MsgState, v.ClientId, w, NetworkDelivery.UnreliableSequenced);
                }
            }
        }
    }

    static int StateHash(State s)
    {
        unchecked
        {
            int h = 17;
            h = h * 31 + Mathf.RoundToInt((float)(s.X * 100.0));
            h = h * 31 + Mathf.RoundToInt(s.Y * 100f);
            h = h * 31 + Mathf.RoundToInt(s.RotZ * 10f);
            h = h * 31 + Mathf.RoundToInt(s.ScaleX * 100f) + Mathf.RoundToInt(s.ScaleY * 1000f);
            h = h * 31 + s.Flags + s.SpriteIdx * 7 + s.Pose * 131 + s.FramesSet * 17 + s.Facing * 3 + s.Windup + s.Attack * 5;
            h = h * 31 + (int)s.Color + (int)s.BaseColor + (int)s.Flash;
            h = h * 31 + Mathf.RoundToInt(s.VisScaleX * 100f) + Mathf.RoundToInt(s.VisScaleY * 1000f) + Mathf.RoundToInt(s.VisRotZ * 10f) + Mathf.RoundToInt(s.VisPosY * 100f);
            h = h * 31 + Mathf.RoundToInt(s.ExtraX * 100f) + Mathf.RoundToInt(s.ExtraY * 1000f) + s.Order;
            h = h * 31 + s.Target + s.Combo * 257 + s.Stagger * 65537;
            return h;
        }
    }

    static uint Pack(Color c) => NetPlayerSnapshot.PackColor(c);
    static Color Unpack(uint v) => NetPlayerSnapshot.UnpackColor(v);

    State Capture(Entity e)
    {
        Transform t = e.Go.transform;
        var s = new State
        {
            Id = e.Id,
            X = t.position.x + FloatingOrigin.Offset,
            Y = t.position.y,
            RotZ = t.eulerAngles.z,
            ScaleX = t.localScale.x,
            ScaleY = t.localScale.y,
        };
        if (e.Visual != null && e.Visual != t)
        {
            s.VisScaleX = e.Visual.localScale.x; s.VisScaleY = e.Visual.localScale.y;
            s.VisRotZ = e.Visual.localEulerAngles.z;
            s.VisPosX = e.Visual.localPosition.x; s.VisPosY = e.Visual.localPosition.y;
        }
        if (e.Enemy != null)
        {
            if (e.Enemy.NetIsReacting) s.Flags |= FlagReacting;
            if (e.Sr != null)
            {
                s.Color = Pack(e.Sr.color);
                if (e.Sr.enabled) s.Flags |= FlagVisible;
                int idx = e.SpriteTable != null ? e.SpriteTable.IndexOf(e.Sr.sprite) : -1;
                if (e.SpriteTable == null) { e.SpriteTable = BuildEnemySpriteTable(e.Go); idx = e.SpriteTable.IndexOf(e.Sr.sprite); }
                s.SpriteIdx = (byte)(idx >= 0 && idx < 255 ? idx : 255);
            }
        }
        else if (e.Wild != null) e.Wild.NetCaptureVisual(ref s);
        else if (e.Dragon != null) e.Dragon.NetCaptureVisual(ref s);
        else if (e.Majin != null) e.Majin.NetCaptureVisual(ref s);
        s.Target = (byte)Mathf.Clamp(e.Target, 0, 255);
        return s;
    }

    // 2026-10-12(同期の版 4): 1体 78B → 多くの雑魚で 20B 前後。値のある欄だけ送る(どの欄があるかを ushort の印で知らせる)。
    //  X = mm(int) / Y = cm(short) / 傾き・大きさ・見た目の姿勢 = 半精度 / 色は白・0 の時は送らない
    const ushort MVis = 1, MColor = 2, MPose = 4, MBase = 8, MExtra = 16, MOrder = 32, MFrames = 64, MFlash = 128, MScale = 256, MRot = 512, MCombo = 1024, MStagger = 2048;
    static ushort H(float v) => Mathf.FloatToHalf(v);
    static float F(ushort v) => Mathf.HalfToFloat(v);

    static void WriteState(FastBufferWriter w, State s)
    {
        ushort m = 0;
        if (s.VisScaleX != 0f || s.VisScaleY != 0f || s.VisRotZ != 0f || s.VisPosX != 0f || s.VisPosY != 0f) m |= MVis;
        if (s.Color != 0xFFFFFFFFu) m |= MColor;
        if (s.Pose != 0 || s.Facing != 0 || s.Windup != 0 || s.Attack != 0) m |= MPose;
        if (s.BaseColor != 0) m |= MBase;
        if (s.ExtraX != 0f || s.ExtraY != 0f) m |= MExtra;
        if (s.Order != 0) m |= MOrder;
        if (s.FramesSet != 0) m |= MFrames;
        if (s.Flash != 0) m |= MFlash;
        if (s.ScaleX != 1f || s.ScaleY != 1f) m |= MScale;
        if (s.RotZ != 0f) m |= MRot;
        if (s.Combo != 0) m |= MCombo;
        if (s.Stagger != 0) m |= MStagger;
        w.WriteValueSafe(m);
        w.WriteValueSafe(s.Id);
        w.WriteValueSafe((int)System.Math.Round(System.Math.Max(-2.1e6, System.Math.Min(2.1e6, s.X)) * 1000.0));
        w.WriteValueSafe((short)Mathf.Clamp(Mathf.RoundToInt(s.Y * 100f), short.MinValue, short.MaxValue));
        w.WriteValueSafe(s.Flags); w.WriteValueSafe(s.SpriteIdx); w.WriteValueSafe(s.Target);
        if ((m & MRot) != 0) w.WriteValueSafe(H(s.RotZ));
        if ((m & MScale) != 0) { w.WriteValueSafe(H(s.ScaleX)); w.WriteValueSafe(H(s.ScaleY)); }
        if ((m & MVis) != 0) { w.WriteValueSafe(H(s.VisScaleX)); w.WriteValueSafe(H(s.VisScaleY)); w.WriteValueSafe(H(s.VisRotZ)); w.WriteValueSafe(H(s.VisPosX)); w.WriteValueSafe(H(s.VisPosY)); }
        if ((m & MColor) != 0) w.WriteValueSafe(s.Color);
        if ((m & MPose) != 0) { w.WriteValueSafe(s.Pose); w.WriteValueSafe(s.Facing); w.WriteValueSafe(s.Windup); w.WriteValueSafe(s.Attack); }
        if ((m & MBase) != 0) w.WriteValueSafe(s.BaseColor);
        if ((m & MExtra) != 0) { w.WriteValueSafe(s.ExtraX); w.WriteValueSafe(s.ExtraY); } // 大きい値もあり得るので float のまま
        if ((m & MOrder) != 0) w.WriteValueSafe(s.Order);
        if ((m & MFrames) != 0) w.WriteValueSafe(s.FramesSet);
        if ((m & MFlash) != 0) w.WriteValueSafe(s.Flash);
        if ((m & MCombo) != 0) w.WriteValueSafe(s.Combo);
        if ((m & MStagger) != 0) w.WriteValueSafe(s.Stagger);
    }

    static State ReadState(FastBufferReader r)
    {
        var s = new State { Color = 0xFFFFFFFFu, ScaleX = 1f, ScaleY = 1f };
        r.ReadValueSafe(out ushort m);
        r.ReadValueSafe(out s.Id);
        r.ReadValueSafe(out int xmm); s.X = xmm / 1000.0;
        r.ReadValueSafe(out short ycm); s.Y = ycm / 100f;
        r.ReadValueSafe(out s.Flags); r.ReadValueSafe(out s.SpriteIdx); r.ReadValueSafe(out s.Target);
        ushort h;
        if ((m & MRot) != 0) { r.ReadValueSafe(out h); s.RotZ = F(h); }
        if ((m & MScale) != 0) { r.ReadValueSafe(out h); s.ScaleX = F(h); r.ReadValueSafe(out h); s.ScaleY = F(h); }
        if ((m & MVis) != 0)
        {
            r.ReadValueSafe(out h); s.VisScaleX = F(h); r.ReadValueSafe(out h); s.VisScaleY = F(h); r.ReadValueSafe(out h); s.VisRotZ = F(h);
            r.ReadValueSafe(out h); s.VisPosX = F(h); r.ReadValueSafe(out h); s.VisPosY = F(h);
        }
        if ((m & MColor) != 0) r.ReadValueSafe(out s.Color);
        if ((m & MPose) != 0) { r.ReadValueSafe(out s.Pose); r.ReadValueSafe(out s.Facing); r.ReadValueSafe(out s.Windup); r.ReadValueSafe(out s.Attack); }
        if ((m & MBase) != 0) r.ReadValueSafe(out s.BaseColor);
        if ((m & MExtra) != 0) { r.ReadValueSafe(out s.ExtraX); r.ReadValueSafe(out s.ExtraY); }
        if ((m & MOrder) != 0) r.ReadValueSafe(out s.Order);
        if ((m & MFrames) != 0) r.ReadValueSafe(out s.FramesSet);
        if ((m & MFlash) != 0) r.ReadValueSafe(out s.Flash);
        if ((m & MCombo) != 0) r.ReadValueSafe(out s.Combo);
        if ((m & MStagger) != 0) r.ReadValueSafe(out s.Stagger);
        return s;
    }

    // ===================================================================== //
    // HOST: ダメージの確定(ローカル/リモートどちらの攻撃もここを通る)
    // ===================================================================== //

    // 攻撃者の番号: 0 = この端末のプレイヤー(HOST自身)。それ以外はプレイヤー番号。
    public static int ResolveAttacker(int attacker) => attacker <= 0 ? (quietAttacker > 0 ? quietAttacker : LocalPlayerNumber) : attacker;
    // 2026-12-03: HOST が JOIN のカードの静かなダメージを掛けている間だけ、「この端末の攻撃(0)」をその JOIN の人として数える(撃破/ラストヒット)
    static int quietAttacker;
    public static int QuietAttackerNow => quietAttacker;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public static System.Action<int, int, bool> QaDamageBy; // (攻撃した人, ダメージ, ボスか)
#endif
    public static void BeginQuietAttacker(int pn) { quietAttacker = pn; }
    public static void EndQuietAttacker() { quietAttacker = 0; }

    // 既存の被弾処理がHPを減らした直後に呼ばれる(敵/ボス共通)。
    public static void AuthorityDamaged(int netId, int attacker, int damage, int hpAfter, byte attackKind, Vector3 contactScene, bool killed)
    {
        ArenaMode.OnEnemyDamaged(damage, killed); // 開発用の闘技場の計測(敵/ボスのダメージは全てここを通る)
        if (!Authority || Instance == null || netId == 0) return;
        if (!Instance.entities.TryGetValue(netId, out Entity e)) return;
        if (e.Dead) return; // 死亡後は何も上書きしない(ロック)
        int who = ResolveAttacker(attacker);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        QaDamageBy?.Invoke(who, damage, e.Kind == Kind.Boss); // 2026-12-05 依頼J: 攻撃した人ごとの与ダメージ(開発版の試験だけ)
#endif
        e.Hp = Mathf.Max(0, hpAfter);
        e.LastDamagedBy = who; e.LastDamagedTime = Time.unscaledTime;
        Instance.StatDamageEvents++;
        double cx = contactScene.x + FloatingOrigin.Offset;
        Log(KindTag(e.Kind), $"Damage id={e.Id} attacker={P(who)} dmg={damage} hp={e.Hp}/{e.MaxHp} kind={attackKind}{(killed ? " (lethal)" : "")}");
        using (var w = new FastBufferWriter(64, Allocator.Temp))
        {
            w.WriteValueSafe(e.RunSeed);
            w.WriteValueSafe(OpDamage);
            w.WriteValueSafe(e.Id); w.WriteValueSafe(e.Hp); w.WriteValueSafe(who); w.WriteValueSafe(damage); w.WriteValueSafe(attackKind);
            w.WriteValueSafe(cx); w.WriteValueSafe(contactScene.y);
            if (e.SpawnSent) SendReliableToClients(w);
        }
        if (killed) Instance.LockDeath(e, who, 0);
    }

    // 死亡の確定(=LastHitPlayerのロック)。攻撃以外(落下等)で死んだ時はlastHit=0、報酬先はLastDamagedBy。
    void LockDeath(Entity e, int lastHit, byte cause)
    {
        if (e.Dead) return;
        e.Dead = true;
        e.Hp = 0;
        e.LastHitPlayer = lastHit;
        e.DeathCause = cause;
        StatDeaths++;
        int rewardee = lastHit > 0 ? lastHit : e.LastDamagedBy;
        if (e.Kind == Kind.Boss) LastBossRewardRecipient = rewardee;
        NetMatch.HostRecordKill(rewardee, e.Kind == Kind.Boss);
        if (e.Kind == Kind.Boss) WorldEffects.NoteBossDefeated(); // 2026-12-05: ボスの報酬の自動取得の直後は、世界カードの Lv の増加を確かめずに受け付ける
        string line = $"{KindTag(e.Kind)} KILL id={e.Id} LastHit={P(lastHit)} LastDamagedBy={P(e.LastDamagedBy)}";
        KillLog.Add(line);
        Log(KindTag(e.Kind), $"Death id={e.Id} type={e.TypeKey} cause={(cause == 0 ? "hit" : cause == 1 ? "fall" : "other")} share=1/{(GameManager.Instance != null ? GameManager.Instance.MileShareCount : 1)} rewardee={P(rewardee)}");
        Log(KindTag(e.Kind), $"LastHit={P(lastHit)} id={e.Id} lastDamagedBy={P(e.LastDamagedBy)}");
        using (var w = new FastBufferWriter(72, Allocator.Temp))
        {
            w.WriteValueSafe(e.RunSeed);
            w.WriteValueSafe(OpDeath);
            w.WriteValueSafe(e.Id); w.WriteValueSafe(lastHit); w.WriteValueSafe(e.LastDamagedBy); w.WriteValueSafe(cause);
            w.WriteValueSafe(RewardMileBase(e)); w.WriteValueSafe(RewardExpMul(e)); // 2026-10-15: 報酬の基本(距離/強さの係数込み、精鋭も)と EXP の倍率(雑魚)/割合(ボス)をHOSTが決めて送る
            w.WriteValueSafe(e.Enemy != null ? e.Enemy.WantedBounty : 0); // 2026-10-15(版6): WANTED の賞金(0 = 賞金首ではない)
            w.WriteValueSafe(e.Enemy != null ? e.Enemy.NetFinishCode : e.Wild != null ? e.Wild.BossFinishCode : e.Dragon != null ? e.Dragon.BossFinishCode : e.Majin != null ? e.Majin.BossFinishCode : (ushort)0); // FINISH: 撃破の向き/種類(見た目は各端末で再生)
            // 通信の版 17(2026-11-28): この撃破の報酬の分配の人数(HOST が撃破を確定した時の人数。退出と重なっても全員が同じ人数で受け取る)
            w.WriteValueSafe((byte)Mathf.Clamp(GameManager.Instance != null ? GameManager.Instance.MileShareCount : 1, 1, 8));
            // 通信の版 25(2026-12-05 世界共有カード): その敵/ボスが出た時に付けた世界の報酬(MILE / 撃破 EXP / ボス MILE)
            var ws = RewardStamp(e);
            w.WriteValueSafe(ws.Mile); w.WriteValueSafe(ws.Exp); w.WriteValueSafe(ws.BossMile);
            if (e.SpawnSent) SendReliableToClients(w);
        }
        if (GameManager.Instance != null && GameManager.Instance.DebugMode)
            NetDebugUI.Toast((e.Kind == Kind.Boss ? "BOSS LAST HIT: " : "ENEMY KILL: ") + P(lastHit > 0 ? lastHit : e.LastDamagedBy));
    }

    // 敵の撃破報酬(撃破EXP/MILE等)の行き先を決める。trueを返したらこの端末では付与しない。
    // 報酬はラストヒットしたプレイヤー(攻撃以外の死因なら最後にダメージを与えたプレイヤー)へ。
    public static bool RouteEnemyKillReward(int netId, bool fallDeath)
    {
        if (!Authority || Instance == null || netId == 0) return false;
        if (!Instance.entities.TryGetValue(netId, out Entity e)) return false;
        if (!e.Dead) Instance.LockDeath(e, 0, fallDeath ? (byte)1 : (byte)2);
        int rewardee = e.LastHitPlayer > 0 ? e.LastHitPlayer : e.LastDamagedBy;
        bool other = rewardee > 0 && rewardee != LocalPlayerNumber; // JOIN側がDeathメッセージで自分で付与する
        // 2026-10-15: 協力マルチは HOST も分け前の MILE を受け取る(EXP はラストヒットの人だけ)
        if (other && CoopShare && GameManager.Instance != null)
        {
            if (e.Kind == Kind.Boss) GameManager.Instance.RegisterBossDefeat(RewardMileBase(e), RewardExpMul(e), false, RewardStamp(e));
            else GameManager.Instance.RegisterEnemyKill(RewardMileBase(e), RewardExpMul(e), false, RewardStamp(e));
            Log("REWARD", $"kill id={e.Id} reward applied share=1/{GameManager.Instance.MileShareCount} mine=False base={RewardMileBase(e):F2} runMile={GameManager.Instance.RunMile} carry={GameManager.Instance.MileCarryDebug:F3} (HOST)");
        }
        return other;
    }

    readonly HashSet<int> bountyPaid = new HashSet<int>(); // 2026-10-15: WANTED の賞金を受け取った敵(二重の知らせで二重にしない)

    // 2026-10-15: 撃破の報酬の基本(人数で割る前)。雑魚は種類の MILE × 距離の係数(精鋭の ×3 も、倒した時の値で)。ボスは出した時に決めた値
    static float RewardMileBase(Entity e) => e.Enemy != null ? e.Enemy.MileRewardBase : e.Wild != null ? e.Wild.mileReward : e.Dragon != null ? e.Dragon.mileReward : e.Majin != null ? e.Majin.mileReward : e.MileReward;
    // 2026-12-05: その敵/ボスが出た時に付けた世界の報酬(HOST)
    static WorldEffects.Stamp RewardStamp(Entity e) => e.Enemy != null ? e.Enemy.WorldStamp
        : e.Wild != null ? WorldEffects.StampOf(e.Wild) : e.Dragon != null ? WorldEffects.StampOf(e.Dragon) : e.Majin != null ? WorldEffects.StampOf(e.Majin) : default;
    // 雑魚 = EXP の倍率(精鋭 ×2)/ ボス = 次のレベルまでの量に対する割合(格ごと)
    static float RewardExpMul(Entity e) => e.Enemy != null ? e.Enemy.KillExpMultiplier
        : e.Wild != null ? RunRewards.BossExpFraction(e.Wild.RewardClass)
        : e.Dragon != null ? RunRewards.BossExpFraction(e.Dragon.rewardClass)
        : RunRewards.BossExpFraction(RunRewards.BossClass.Mid);
    // 協力マルチで、MILE を参加人数で分配する時(対戦は今までどおりラストヒットの人だけ)
    static bool CoopShare => NetMatch.Mode == MultiplayerGameMode.Coop && GameManager.Instance != null && GameManager.Instance.MileShareCount > 1;

    public static bool RouteBossDefeatReward(int netId) => RouteEnemyKillReward(netId, false);

    // HOSTのボス撃破(ボス戦終了/報酬選択の流れは既存どおりHOSTで進む)。
    public static void AuthorityBossDied(int netId, int attacker)
    {
        if (!Authority || Instance == null || netId == 0) return;
        if (Instance.entities.TryGetValue(netId, out Entity e) && !e.Dead) Instance.LockDeath(e, ResolveAttacker(attacker), 0);
    }

    // JOINからのダメージ要求
    void OnHitRequest(ulong senderClientId, FastBufferReader r)
    {
        if (!Authority) return;
        r.ReadValueSafe(out int seed);
        r.ReadValueSafe(out byte op);
        r.ReadValueSafe(out int id);
        r.ReadValueSafe(out int hitSeq);
        r.ReadValueSafe(out int damage);
        r.ReadValueSafe(out byte attackKind);
        r.ReadValueSafe(out double cx);
        r.ReadValueSafe(out float cy);
        r.ReadValueSafe(out float vx);
        r.ReadValueSafe(out float vy);
        r.ReadValueSafe(out float vdur);

        if (!processedHits.TryGetValue(senderClientId, out HashSet<int> seen)) processedHits[senderClientId] = seen = new HashSet<int>();
        if (!seen.Add(hitSeq)) { StatDuplicateHits++; Log("HIT", $"duplicate hitSeq={hitSeq} from client {senderClientId} ignored"); return; }
        if (seen.Count > 4096) seen.Clear();

        int attacker = PlayerNumberOfClient(senderClientId);
        if (attacker <= 0) { StatHitRequestsIgnored++; Log("HIT", $"request id={id} from unknown client {senderClientId} ignored"); return; }
        // 2026-11-25 セキュリティ監査: 有限でない座標/吸い寄せ、1秒の数の上限、倒れて/脱落している人の攻撃は受けない
        if (!NetSecurity.Finite(cx) || !NetSecurity.Finite(cy) || !NetSecurity.Finite(vx) || !NetSecurity.Finite(vy) || !NetSecurity.Finite(vdur)) { StatHitRequestsIgnored++; NetSecurity.Reject("Hit", "non-finite"); return; }
        bool proxyOp = op == HitQuiet || op == HitControl || op == HitPush; // 2026-12-03: カードの効果の結果は命中とは別に数える
        if (proxyOp ? !NetSecurity.RateOk("proxy", senderClientId, NetCardProxy.MaxProxyPerSecond) : !NetSecurity.RateOk("hit", senderClientId, NetSecurity.MaxHitsPerSecond)) { StatHitRequestsIgnored++; if (proxyOp) NetCardProxy.HostRejected++; return; }
        var arec = NetMatch.Get(attacker);
        if (arec != null && arec.State != NetMatch.PState.Alive) { StatHitRequestsIgnored++; if (proxyOp) NetCardProxy.HostFromDown++; NetSecurity.Reject("Hit", $"attacker P{attacker} is {arec.State}"); return; }
        if (seed != NetRunLauncher.ActiveRunSeed || !entities.TryGetValue(id, out Entity e) || e.Go == null)
        {
            StatHitRequestsIgnored++; if (proxyOp) NetCardProxy.HostStale++;
            Log("HIT", $"request id={id} from {P(attacker)} ignored (unknown/old target)");
            return;
        }
        if (e.Dead)
        {
            StatHitRequestsIgnored++; if (proxyOp) NetCardProxy.HostStale++;
            Log(KindTag(e.Kind), $"Damage id={id} from {P(attacker)} ignored - already dead (LastHit={P(e.LastHitPlayer)} locked)");
            return;
        }
        Vector3 contact = new Vector3((float)(cx - FloatingOrigin.Offset), cy, 0f);
        StatHitRequestsApplied++;
        if (proxyOp)
        {
            if (!NetCardProxy.Enabled) { NetCardProxy.HostRejected++; return; }
            Component real = e.Enemy != null ? (Component)e.Enemy : e.Wild != null ? e.Wild : e.Dragon != null ? e.Dragon : (Component)e.Majin;
            if (op == HitQuiet) NetCardProxy.HostApplyQuiet(real, attacker, Mathf.Clamp(damage, 1, 999999), (ElementType)Mathf.Clamp(attackKind, 0, 5));
            else if (op == HitControl) NetCardProxy.HostApplyControl(real, attackKind, vx, vdur);
            else NetCardProxy.HostApplyPush(real, vx);
            return;
        }
        if (op == HitVacuum)
        {
            if (e.Enemy != null) e.Enemy.NetRemoteVacuum(attacker, new Vector2(Mathf.Clamp(vx, -NetSecurity.MaxVacuum, NetSecurity.MaxVacuum), Mathf.Clamp(vy, -NetSecurity.MaxVacuum, NetSecurity.MaxVacuum)), Mathf.Clamp(vdur, 0f, NetSecurity.MaxVacuumSeconds));
            return;
        }
        damage = Mathf.Clamp(damage, 1, 999999); // 2026-10-02: 10倍スケール+Lv9の大きな値
        bool manual = (attackKind & KindNotManual) == 0;
        var hk = (PlayerAttackKind)(attackKind & 0x3F);
        bool air = (attackKind & KindAir) != 0;
        // 2026-11-07: 参加者のキャラの崩しの倍率(双剣士 ×1.5)は HOST がここで掛ける(JOIN は足さない)
        float charStagger = e.Enemy != null ? 1f : BalanceTuning.CharStaggerScaleFor(CharIdOfClient(senderClientId));
        if (charStagger != 1f) StatRemoteCharStagger++;
        // 2026-12-04 依頼H(版 23): JOIN のカードの BREAK の倍率(以前は HOST の端末の AddStagger が「他の人の命中」には掛けず、JOIN の BREAK のカードは効かなかった)
        if (e.Enemy == null && vx > 1f) { charStagger *= Mathf.Min(vx, NetSecurity.MaxBreakGainMul); StatRemoteBreakMul++; }
        if (e.Enemy != null && DecodeKb(vy, out float kbs, out bool noKb, out bool noStop)) { StatRemoteKbFlags++; e.Enemy.NetApplyRemoteHit(attacker, damage, hk, contact, kbs, noKb, noStop); }
        else if (e.Enemy != null) e.Enemy.NetApplyRemoteHit(attacker, damage, hk, contact);
        else if (e.Wild != null) e.Wild.NetApplyRemoteHit(attacker, damage, contact, hk, manual, air, charStagger);
        else if (e.Dragon != null) e.Dragon.NetApplyRemoteHit(attacker, damage, hk, manual, air, charStagger);
        else if (e.Majin != null) e.Majin.NetApplyRemoteHit(attacker, damage, hk, manual, air, charStagger);
    }

    public static int PlayerNumberOfClient(ulong clientId)
    {
        foreach (NetPlayer p in NetPlayer.All) if (p.OwnerClientId == clientId && p.PlayerNumber > 0) { lastNumber[clientId] = p.PlayerNumber; return p.PlayerNumber; }
        // 2026-10-29: 退出した時は NetPlayer が先に消えていることがある(部屋で抜けた時「P?が切断しました」と出ていた)→ 前に見た番号
        if (lastNumber.TryGetValue(clientId, out int n)) return n;
        return 0; // 2026-10-02: 不明(以前は2を返していたため、3人目以降の知らない接続がP2扱いになり得た)
    }
    static readonly Dictionary<ulong, int> lastNumber = new Dictionary<ulong, int>();
    // 接続ごとの番号を覚える(部屋の画面を描くたび・番号を引いた時)
    public static void RememberPlayerNumbers() { foreach (NetPlayer p in NetPlayer.All) if (p != null && p.PlayerNumber > 0) lastNumber[p.OwnerClientId] = p.PlayerNumber; }

    // ===================================================================== //
    // 攻撃者の位置/速度(ノックバック/打ち上げの基準。HOSTのリモートプレイヤーは分身から推定)
    // ===================================================================== //

    readonly Dictionary<int, (float x, float y, float vx, float t)> remotePlayers = new Dictionary<int, (float, float, float, float)>();

    void UpdateRemoteAttackers()
    {
        if (!Authority && !Replica) { remotePlayers.Clear(); return; }
        foreach (NetPlayer p in NetPlayer.All)
        {
            if (p == null || p.IsOwner) continue;
            RemotePlayerAvatar a = p.Avatar;
            if (a == null || !a.HasRecentPosition) { remotePlayers.Remove(p.PlayerNumber); continue; } // 点滅で絵が消えていても位置は有効(3.1)
            Vector3 pos = a.transform.position;
            float now = Time.unscaledTime;
            if (remotePlayers.TryGetValue(p.PlayerNumber, out var prev) && now > prev.t)
            {
                float dx = pos.x - prev.x;
                if (Mathf.Abs(dx) > 50f) dx = 0f; // FloatingOriginのシフト
                float v = dx / (now - prev.t);
                // 自動スロー(2026-09-27): 実時間で測った移動速度はスロー倍率ぶん遅く出るため、相手が報告して
                // くる「スロー適用前の走行速度」を優先する(ノックバック等はゲーム内時間で進むので、こちらが正しい基準)。
                float vx = p.IsRunningRemote(Time.realtimeSinceStartup) ? p.RemoteRunSpeed : Mathf.Lerp(prev.vx, v, 0.2f);
                remotePlayers[p.PlayerNumber] = (pos.x, pos.y, vx, now);
            }
            else remotePlayers[p.PlayerNumber] = (pos.x, pos.y, p.IsRunningRemote(Time.realtimeSinceStartup) ? p.RemoteRunSpeed : PlayerController.RunFrameSpeed, now);
        }
    }

    // attacker: 0 = この端末のプレイヤー
    public static bool TryGetAttacker(int attacker, out Vector3 scenePos, out float forwardSpeed)
    {
        scenePos = Vector3.zero; forwardSpeed = 0f;
        if (CpuParty.TryGetAttacker(attacker, out scenePos, out forwardSpeed)) return true; // CPU サポート(2026-10-14): 仲間の位置
        if (Instance == null || attacker <= 0 || attacker == LocalPlayerNumber)
        {
            PlayerController pc = PlayerController.Instance;
            if (pc == null) return false;
            scenePos = pc.transform.position; forwardSpeed = pc.CurrentAutoRunSpeed;
            return true;
        }
        if (Instance.remotePlayers.TryGetValue(attacker, out var r))
        {
            scenePos = new Vector3(r.x, r.y, 0f); forwardSpeed = Mathf.Max(0f, r.vx);
            return true;
        }
        return TryGetAttacker(0, out scenePos, out forwardSpeed);
    }

    // 活動中(ALIVE)の全プレイヤー(自分+相手の分身)のシーン座標X範囲。敵の片付け/送信頻度の基準。
    // Phase 3: DOWN/脱落/切断した人は基準にしない(後方で倒れた人のせいで敵がいつまでも残らないように)。
    // 活動中が誰もいない時(全員DOWN直後など)は従来どおり全員を使う。
    public static bool AllPlayersRangeSceneX(out float minX, out float maxX)
    {
        if (RangeSceneX(true, out minX, out maxX)) return true;
        return RangeSceneX(false, out minX, out maxX);
    }

    // Phase 3.1: 人数に依存しない一覧(WorldRange)から求める。aliveOnly=false は参加中(ALIVE+DOWN)。
    static bool RangeSceneX(bool aliveOnly, out float minX, out float maxX)
    {
        minX = float.MaxValue; maxX = float.MinValue;
        foreach (var q in aliveOnly ? WorldRange.GetAlivePlayers() : WorldRange.GetActivePlayers())
        {
            minX = Mathf.Min(minX, q.SceneX); maxX = Mathf.Max(maxX, q.SceneX);
        }
        return minX <= maxX;
    }

    public static bool AllPlayersRearmostSceneX(out float rear)
    {
        bool ok = AllPlayersRangeSceneX(out rear, out _);
        return ok;
    }

    // HOSTの地形の破棄で使う基準X(マルチRunのHOSTだけ全プレイヤーを考慮)。
    // Phase 3: CO-OPでDOWNした人の足場は、その地点で復活できるよう残す(脱落/切断した人は考慮しない)。
    public static float RearmostPlayerX(float localX)
    {
        if (!Authority || Instance == null) return localX;
        bool any = false;
        float x = float.MaxValue;
        if (KeepsTerrain(LocalPlayerNumber)) { x = localX; any = true; }
        foreach (var q in WorldRange.GetActivePlayers()) // ALIVE + DOWN(脱落/退出は含まない)
            if (!q.IsLocal) { x = Mathf.Min(x, q.SceneX); any = true; }
        return any ? x : localX;
    }

    static bool KeepsTerrain(int pn)
    {
        var r = NetMatch.Get(pn);
        return r == null || r.State == NetMatch.PState.Alive || r.State == NetMatch.PState.Down;
    }

    // HOSTの地形生成で使う基準X(自分と、活動中の相手の最前)。自分のカメラの先は常に生成しておく。
    public static float ForemostPlayerX(float localX)
    {
        if (!Authority || Instance == null) return localX;
        float x = localX;
        foreach (var q in WorldRange.GetAlivePlayers()) x = Mathf.Max(x, q.SceneX);
        return x;
    }

    // 敵の「追いつけないので諦める」判定の基準X(活動中のプレイヤーの最後尾)。
    public static float RearmostAlivePlayerX(float fallbackX)
    {
        if (!Authority || Instance == null) return fallbackX;
        return AllPlayersRangeSceneX(out float rear, out _) ? rear : fallbackX;
    }

    // ===================================================================== //
    // JOIN: 受信
    // ===================================================================== //

    void OnReliable(ulong sender, FastBufferReader r)
    {
        if (NetSession.Manager == null || NetSession.Manager.IsServer) return;
        // シーン読み込み待ちでも順序を保ったまま処理できるよう、まず丸ごと保存する。
        int start = r.Position;
        int len = r.Length - start;
        var data = new byte[len];
        r.ReadBytesSafe(ref data, len);
        int seed = System.BitConverter.ToInt32(data, 0);
        pendingReliable.Add((seed, data));
        ProcessPendingReliable();
    }

    bool SceneReadyFor(int seed) =>
        NetRunLauncher.IsMultiplayerRun && NetRunLauncher.ActiveRunSeed == seed && TerrainManager.Instance != null && GameManager.Instance != null;

    void ProcessPendingReliable()
    {
        int i = 0;
        while (i < pendingReliable.Count)
        {
            var (seed, data) = pendingReliable[i];
            if (SceneReadyFor(seed))
            {
                pendingReliable.RemoveAt(i);
                using (var reader = new FastBufferReader(data, Allocator.Temp))
                {
                    try { HandleReliable(reader); }
                    catch (System.Exception ex) { Debug.LogWarning("[NET][SYNC] reliable message failed: " + ex.Message); }
                }
                continue;
            }
            // 次のRun(読み込み中)の物は保持、それ以外(終わったRun)の物は捨てる。
            if (seed == NetRunLauncher.PendingRunSeed) { i++; continue; }
            pendingReliable.RemoveAt(i);
        }
        if (pendingReliable.Count > 2000) pendingReliable.RemoveRange(0, pendingReliable.Count - 2000);
    }

    void HandleReliable(FastBufferReader r)
    {
        r.ReadValueSafe(out int seed);
        r.ReadValueSafe(out byte op);
        switch (op)
        {
            case OpEnemySpawn: HandleEnemySpawn(r); break;
            case OpBossSpawn: HandleBossSpawn(r); break;
            case OpDamage: HandleDamage(r); break;
            case OpDeath: HandleDeath(r); break;
            case OpDespawn: HandleDespawn(r); break;
            case OpWanted:
            {
                r.ReadValueSafe(out int wid); r.ReadValueSafe(out int bounty); r.ReadValueSafe(out byte wlv);
                if (entities.TryGetValue(wid, out Entity we) && we.Enemy != null && !we.Dead)
                {
                    we.Enemy.WantedBounty = bounty;
                    ChallengeSystem.MakeElite(we.Enemy, 1f, true); // 見た目(赤み/大きさ)だけ。HP/報酬の基本は HOST の値(撃破の知らせ)
                    Log("WANTED", $"replica id={wid} marked as WANTED (bounty {bounty}, Lv{wlv})");
                }
                break;
            }
            case OpEarlyTele:
            {
                r.ReadValueSafe(out int bid); r.ReadValueSafe(out float fac); r.ReadValueSafe(out double baseStart); r.ReadValueSafe(out byte zn);
                var rects = new Vector4[zn];
                for (int k = 0; k < zn; k++) { r.ReadValueSafe(out float rx); r.ReadValueSafe(out float ry); r.ReadValueSafe(out float sx); r.ReadValueSafe(out float sy); rects[k] = new Vector4(rx, ry, sx, sy); }
                EarlyTeleReceived++;
                var be = Find(bid);
                if (be == null || be.Go == null || be.Dead) break;
                if (NetRunLauncher.NetNow >= baseStart) { EarlyTeleLate++; break; } // もう予兆が始まっている: 出さない
                RemoteForesight.Show(bid, be.Go.transform, rects, fac, baseStart);
                break;
            }
            case OpEarlyCancel:
            {
                r.ReadValueSafe(out int bid);
                RemoteForesight.Cancel(bid);
                break;
            }
            case OpElemFx: NetElementFx.Handle(r); break;
            case OpBossHold:
            {
                r.ReadValueSafe(out bool hold); r.ReadValueSafe(out double ax); r.ReadValueSafe(out double gx); // 通信の版 16: 関門の位置(距離を数えない区間の始まり)
                if (hold != RemoteBossHold) Log("BOSS", $"boss hold {(hold ? "ON" : "off")} anchor={ax:F1} gate={gx:F1}");
                RemoteBossHold = hold; RemoteHoldAnchorLX = ax; BossHoldReceived++;
                if (BossHalt.SharedStop && GameManager.Instance != null && gx != 0.0)
                {
                    if (hold) GameManager.Instance.MpOpenBossSegment(gx);   // ボス戦の間: 関門から先は数えない
                    else GameManager.Instance.MpCloseBossSegment(gx, ax);   // 終わり: HOST が決めた終わりで閉じる(ax = 終わりの位置)
                }
                break;
            }
            case OpBanner:
            {
                r.ReadValueSafe(out FixedString128Bytes text); r.ReadValueSafe(out uint col); r.ReadValueSafe(out float secs);
                BossBattleHud.Banner(text.ToString(), NetPlayerSnapshot.UnpackColor(col), secs);
                break;
            }
        }
    }

    void SendWanted(Entity e)
    {
        NetworkManager nm = NetSession.Manager;
        if (nm == null || nm.CustomMessagingManager == null) return;
        using (var w = new FastBufferWriter(64, Allocator.Temp))
        {
            w.WriteValueSafe(e.RunSeed);
            w.WriteValueSafe(OpWanted);
            w.WriteValueSafe(e.Id); w.WriteValueSafe(e.Enemy.WantedBounty); w.WriteValueSafe((byte)Mathf.Clamp(e.Enemy.WantedLevel, 0, 255));
            SendReliableToClients(w);
        }
        Log("WANTED", $"sent id={e.Id} bounty={e.Enemy.WantedBounty} Lv{e.Enemy.WantedLevel}");
    }

    // 自然洞窟ボス強化(2026-10-04): ボスの大きな表示(段階/必殺技の名前/BREAK/隙)をJOINにも出す(HOSTのBossBattleHud.Bannerから)
    public static void BroadcastBanner(string text, Color color, float seconds)
    {
        if (!Authority || Instance == null || NetSession.Manager == null || NetSession.Manager.CustomMessagingManager == null) return;
        string t = text ?? "";
        while (System.Text.Encoding.UTF8.GetByteCount(t) > 120) t = t.Substring(0, t.Length - 1);
        using (var w = new FastBufferWriter(160, Allocator.Temp))
        {
            w.WriteValueSafe(NetRunLauncher.ActiveRunSeed);
            w.WriteValueSafe(OpBanner);
            w.WriteValueSafe(new FixedString128Bytes(t));
            w.WriteValueSafe(NetPlayerSnapshot.PackColor(color));
            w.WriteValueSafe(seconds);
            SendReliableToClients(w);
        }
    }

    Transform PuppetRoot()
    {
        if (puppetRoot != null) return puppetRoot;
        var go = new GameObject("[NetSharedEnemies]");
        go.AddComponent<FloatingOriginExempt>();
        puppetRoot = go.transform;
        return puppetRoot;
    }

    void HandleEnemySpawn(FastBufferReader r)
    {
        r.ReadValueSafe(out int id);
        r.ReadValueSafe(out FixedString64Bytes defId);
        r.ReadValueSafe(out double x); r.ReadValueSafe(out float y);
        r.ReadValueSafe(out int maxHp); r.ReadValueSafe(out int hp);
        var si = new EnemySpawnInfo { DefId = defId.ToString() };
        r.ReadValueSafe(out si.Flags);
        r.ReadValueSafe(out byte mt); r.ReadValueSafe(out byte bk); r.ReadValueSafe(out byte tier);
        si.MovementType = (EnemyMovementType)mt; si.BehaviorKind = (EnemyBehaviorKind)bk; si.AiTier = (EnemyAiTier)tier;
        r.ReadValueSafe(out si.VisualScale); r.ReadValueSafe(out si.MileReward); r.ReadValueSafe(out si.Tint);
        r.ReadValueSafe(out si.KnockbackDistance); r.ReadValueSafe(out si.KnockbackDuration);
        if (entities.ContainsKey(id)) return;

        EnemyDefinition def = EnemyDatabase.FindById(si.DefId);
        TerrainManager tm = TerrainManager.Instance;
        Vector2 pos = new Vector2((float)(x - FloatingOrigin.Offset), y);
        GameObject go;
        CreatingPuppet = true;
        try
        {
            go = GroundFactory.CreateEnemy(PuppetRoot(), def != null ? def.sprite : tm.squareSprite, pos, Unpack(si.Tint),
                si.Has(EnemySpawnInfo.FHitSpark) ? tm.enemyHitSparkSprite : null,
                si.Has(EnemySpawnInfo.FDeathCloud) ? tm.enemyDeathCloudSprite : null,
                si.MovementType,
                si.Has(EnemySpawnInfo.FShadow) ? tm.enemyGroundShadowSprite : null,
                maxHp, si.BehaviorKind, si.Has(EnemySpawnInfo.FBigKnockback),
                si.Has(EnemySpawnInfo.FProjectile) ? tm.shooterProjectileSprite : null,
                si.Has(EnemySpawnInfo.FVisualFacing), si.Has(EnemySpawnInfo.FFacingRight),
                def != null ? def.runFrames : null, si.MileReward, si.VisualScale, si.AiTier,
                si.Has(EnemySpawnInfo.FMarker) ? tm.squareSprite : null);
            GroundFactory.ApplyAttackSprite(go, def);
        }
        finally { CreatingPuppet = false; }

        var ec = go.GetComponent<EnemyController>();
        ec.hitKnockbackDistance = si.KnockbackDistance;
        ec.hitKnockbackDuration = si.KnockbackDuration;
        ec.NetMakeReplica(id, hp);
        var e = new Entity { Id = id, Kind = Kind.Enemy, Go = go, Enemy = ec, TypeKey = si.DefId, MaxHp = maxHp, Hp = hp, MileReward = si.MileReward, RunSeed = NetRunLauncher.ActiveRunSeed };
        e.Sr = go.GetComponentInChildren<SpriteRenderer>();
        e.Visual = e.Sr != null ? e.Sr.transform : go.transform;
        e.SpriteTable = BuildEnemySpriteTable(go);
        entities[id] = e;
        StatSpawns++;
        Log("ENEMY", $"Spawn id={id} type={e.TypeKey} x={x:F1} y={y:F2} hp={hp}/{maxHp} authority=HOST (puppet)");
    }

    void HandleBossSpawn(FastBufferReader r)
    {
        r.ReadValueSafe(out int id);
        r.ReadValueSafe(out byte method); r.ReadValueSafe(out int kindValue); r.ReadValueSafe(out int index); r.ReadValueSafe(out float standoff);
        r.ReadValueSafe(out double x); r.ReadValueSafe(out float y);
        r.ReadValueSafe(out int maxHp); r.ReadValueSafe(out int hp);
        if (entities.ContainsKey(id)) return;
        BossManager bm = BossManager.Instance;
        if (bm == null) return;

        puppetBuilt = null;
        CreatingPuppet = true;
        try { bm.NetSpawnPuppet((BossMethod)method, kindValue, index, standoff); }
        finally { CreatingPuppet = false; }
        MonoBehaviour boss = puppetBuilt;
        puppetBuilt = null;
        if (boss == null)
        {
            Log("BOSS", $"Spawn id={id} method={(BossMethod)method} could not be rebuilt");
            return;
        }
        var e = new Entity { Id = id, Kind = Kind.Boss, Go = boss.gameObject, TypeKey = boss.GetType().Name, RunSeed = NetRunLauncher.ActiveRunSeed };
        AttachBossComponent(e, boss);
        e.MaxHp = maxHp; e.Hp = hp;
        boss.transform.position = new Vector3((float)(x - FloatingOrigin.Offset), y, 0f);
        if (e.Wild != null) e.Wild.NetMakePuppet(id, hp, maxHp);
        if (e.Dragon != null) e.Dragon.NetMakePuppet(id, hp, maxHp);
        if (e.Majin != null) e.Majin.NetMakePuppet(id, hp, maxHp);
        if (e.Reaper != null) e.Reaper.enabled = false;
        var facing = boss.GetComponent<EnemyFacing>();
        if (facing != null) facing.enabled = false;
        if (boss.transform.parent == null) boss.gameObject.AddComponent<FloatingOriginExempt>();
        entities[id] = e;
        StatSpawns++;
        Log("BOSS", $"Spawn id={id} type={e.TypeKey} method={(BossMethod)method} hp={hp}/{maxHp} authority=HOST (puppet)");
        if (Debug.isDebugBuild) NetDebugUI.Toast("BOSS: " + e.TypeKey.Replace("Boss", "").Replace("Controller", "")); // 開発用(製品版では内部名を見せない)
    }

    void HandleDamage(FastBufferReader r)
    {
        r.ReadValueSafe(out int id); r.ReadValueSafe(out int hp); r.ReadValueSafe(out int who); r.ReadValueSafe(out int damage); r.ReadValueSafe(out byte attackKind);
        r.ReadValueSafe(out double cx); r.ReadValueSafe(out float cy);
        if (!entities.TryGetValue(id, out Entity e)) return;
        if (e.Dead) return;
        e.Hp = hp;
        e.LastDamagedBy = who;
        StatDamageEvents++;
        Vector3 contact = new Vector3((float)(cx - FloatingOrigin.Offset), cy, 0f);
        bool mine = who == LocalPlayerNumber;
        Log(KindTag(e.Kind), $"Damage id={id} attacker={P(who)} dmg={damage} hp={hp}/{e.MaxHp} (from HOST)");
        if (e.Enemy != null) e.Enemy.NetOnAuthoritativeHp(hp, !mine, contact);
        else if (e.Wild != null) e.Wild.NetSetHp(hp, !mine, contact);
        else if (e.Dragon != null) e.Dragon.NetSetHp(hp, !mine);
        else if (e.Majin != null) e.Majin.NetSetHp(hp, !mine);
    }

    void HandleDeath(FastBufferReader r)
    {
        r.ReadValueSafe(out int id); r.ReadValueSafe(out int lastHit); r.ReadValueSafe(out int lastDamagedBy); r.ReadValueSafe(out byte cause);
        r.ReadValueSafe(out float mileBase); r.ReadValueSafe(out float expMul);
        r.ReadValueSafe(out int bounty);
        r.ReadValueSafe(out ushort finishCode);
        r.ReadValueSafe(out byte shareN); // 通信の版 17: この報酬の分配の人数(HOST が確定)
        shareN = (byte)Mathf.Clamp(shareN, 1, 8);
        // 通信の版 25: 世界の報酬(出た時の値)。壊れた/改変した値で増えないよう、世界カードで届き得る範囲だけ
        r.ReadValueSafe(out float wMile); r.ReadValueSafe(out float wExp); r.ReadValueSafe(out float wBoss);
        var wstamp = new WorldEffects.Stamp { Mile = NetSecurity.ClampFinite(wMile, 0f, NetSecurity.MaxWorldBonus), Exp = NetSecurity.ClampFinite(wExp, 0f, NetSecurity.MaxWorldBonus), BossMile = NetSecurity.ClampFinite(wBoss, 0f, NetSecurity.MaxWorldBonus) };
        // 2026-11-25 セキュリティ監査: HOST から届く報酬の値は有限・現実的な範囲だけ(壊れた/改変した HOST の値で MILE が増えない)
        mileBase = NetSecurity.ClampFinite(mileBase, 0f, NetSecurity.MaxMileBase); expMul = NetSecurity.ClampFinite(expMul, 0f, NetSecurity.MaxExpMul);
        bounty = Mathf.Clamp(bounty, 0, NetSecurity.MaxBounty);
        if (!entities.TryGetValue(id, out Entity e)) return;
        if (e.Enemy != null) { e.Enemy.NetFinishCode = cause == 0 ? finishCode : (ushort)0; e.Enemy.NetFinishLocal = lastHit == LocalPlayerNumber; }
        if (e.Wild != null) { e.Wild.NetBossFinishCode = finishCode; e.Wild.NetBossFinishLocal = lastHit == LocalPlayerNumber; }
        if (e.Dragon != null) { e.Dragon.NetBossFinishCode = finishCode; e.Dragon.NetBossFinishLocal = lastHit == LocalPlayerNumber; }
        if (e.Majin != null) { e.Majin.NetBossFinishCode = finishCode; e.Majin.NetBossFinishLocal = lastHit == LocalPlayerNumber; }
        if (e.Dead) return;
        // 2026-10-15: WANTED の賞金首(協力マルチ): 誰が倒しても、全員が同じ賞金を人数で分配して受け取る(HOST は自分の端末の WANTED の処理で受け取る)。
        // 撃破の知らせが二重に届いても1回だけ(上の e.Dead と、受け取った ID の記録の両方で止める)
        if (bounty > 0 && NetMatch.Mode == MultiplayerGameMode.Coop && GameManager.Instance != null && bountyPaid.Add(id))
        {
            float carry0 = GameManager.Instance.MileCarryDebug;
            GameManager.ShareOverride = shareN;
            int got;
            try { got = GameManager.Instance.AddRunBonusMile(bounty); } finally { GameManager.ShareOverride = 0; }
            ChallengeSystem.NoteRemoteBounty();
            BossBattleHud.Banner("BOUNTY!", new Color(1f, 0.85f, 0.3f), 1.2f);
            Log("WANTED", $"bounty id={id} {bounty} MILE -> +{got} (1/{GameManager.Instance.MileShareCount}, MILE x{GameManager.Instance.MileGainMultiplier:F2}, shared carry {carry0:F3} -> {GameManager.Instance.MileCarryDebug:F3})");
        }
        e.Dead = true; e.Hp = 0; e.LastHitPlayer = lastHit; e.LastDamagedBy = lastDamagedBy; e.DeathCause = cause;
        StatDeaths++;
        string line = $"{KindTag(e.Kind)} KILL id={e.Id} LastHit={P(lastHit)} LastDamagedBy={P(lastDamagedBy)}";
        KillLog.Add(line);
        Log(KindTag(e.Kind), $"Death id={id} type={e.TypeKey} cause={(cause == 0 ? "hit" : cause == 1 ? "fall" : "other")} share=1/{shareN} (from HOST)");
        Log(KindTag(e.Kind), $"LastHit={P(lastHit)} id={id} lastDamagedBy={P(lastDamagedBy)}");
        // 2026-12-03: この端末の人の撃破なら、この人のカードの撃破時の効果(CHAIN EXPLOSION / INFERNO / HORDE PATH)を写しの位置で出す(結果は NetCardProxy で HOST へ)
        if (NetCardProxy.Active && lastHit == LocalPlayerNumber && cause == 0 && e.Enemy != null) { CardProcs.OnEnemyKilled(e.Enemy); CardWeapons.OnJoinKill(e.Enemy); }
        if (e.Enemy != null) e.Enemy.NetMarkDead();
        else if (e.Wild != null) e.Wild.NetPuppetDie();
        else if (e.Dragon != null) e.Dragon.NetPuppetDie();
        else if (e.Majin != null) e.Majin.NetPuppetDie();

        // 撃破報酬はラストヒットしたプレイヤー本人の端末で付与する(HOSTは付与しない)。
        // 2026-10-15: 協力マルチは、MILE を参加人数で分配して全員が受け取る(EXP と撃破数はラストヒットの人だけ)
        int rewardee = lastHit > 0 ? lastHit : lastDamagedBy;
        if (GameManager.Instance != null && (rewardee == LocalPlayerNumber || CoopShare))
        {
            bool mine = rewardee == LocalPlayerNumber;
            GameManager.ShareOverride = CoopShare ? shareN : 0; // 協力: HOST が確定した人数で割る(この端末の表がまだ古くても同じ額)
            try
            {
                if (e.Kind == Kind.Boss) GameManager.Instance.RegisterBossDefeat(mileBase, expMul, mine, wstamp);
                else GameManager.Instance.RegisterEnemyKill(mileBase, expMul, mine, wstamp);
            }
            finally { GameManager.ShareOverride = 0; }
            Log("REWARD", $"kill id={id} reward applied share=1/{(CoopShare ? shareN : 1)} mine={mine} base={mileBase:F2} runMile={GameManager.Instance.RunMile} carry={GameManager.Instance.MileCarryDebug:F3}");
            if (CoopShare && shareN != GameManager.Instance.MileShareCount) Log("REWARD", $"kill id={id} shared 1/{shareN} (HOST) while this device has 1/{GameManager.Instance.MileShareCount}");
        }
        // 2026-11-27(4人の通し試験で発見): 脱出の解放は「ボスの撃破 + 報酬の完了」。報酬を受け取らない参加者(ラストヒットでない人)は
        //  報酬の流れを通らないので、ランの最後まで一度も脱出できなかった。HOST は報酬を他の人へ渡した時点で解放している(GameManager の
        //  「handed to remote recipient」)→ 参加者も同じく、ほかの人がボスを倒した時点で解放する(報酬を受け取る本人は今まで通り報酬の後)
        if (e.Kind == Kind.Boss && rewardee != LocalPlayerNumber && GameManager.Instance != null) GameManager.Instance.NetUnlockEscapeAfterSharedBoss();
        if (GameManager.Instance != null && GameManager.Instance.DebugMode)
            NetDebugUI.Toast((e.Kind == Kind.Boss ? "BOSS LAST HIT: " : "ENEMY KILL: ") + P(lastHit > 0 ? lastHit : lastDamagedBy));
    }

    void HandleDespawn(FastBufferReader r)
    {
        r.ReadValueSafe(out int id); r.ReadValueSafe(out bool died);
        if (!entities.TryGetValue(id, out Entity e)) return;
        entities.Remove(id);
        if (e.Go == null) return;
        if (e.Enemy != null && died) e.Enemy.NetPlayDeathVisualAndRemove();
        else if (e.Kind == Kind.Boss && died) { /* ボスは撃破演出(NetPuppetDie)が自分で消える */ if (e.Reaper != null) Destroy(e.Go); }
        else Destroy(e.Go);
    }

    void OnState(ulong sender, FastBufferReader r)
    {
        if (!Replica) return;
        r.ReadValueSafe(out int seed);
        r.ReadValueSafe(out double time);
        r.ReadValueSafe(out byte n);
        bool sameRun = seed == NetRunLauncher.ActiveRunSeed;
        for (int i = 0; i < n; i++)
        {
            State s = ReadState(r);
            s.Time = time;
            if (!sameRun) continue;
            if (!entities.TryGetValue(s.Id, out Entity e)) continue;
            var buf = e.Buffer;
            if (buf.Count > 0 && buf[buf.Count - 1].Time >= time) continue; // 古い/重複
            buf.Add(s);
            if (buf.Count > 24) buf.RemoveAt(0);
        }
    }

    // ===================================================================== //
    // JOIN: パペットの表示(補間)
    // ===================================================================== //

    void ReplicaLateUpdate()
    {
        NetworkManager nm = NetSession.Manager;
        double renderTime = nm.ServerTime.Time - InterpDelay;
        foreach (var e in entities.Values)
        {
            if (e.Go == null) continue;
            if (e.LocalHitCooldown > 0f) e.LocalHitCooldown -= Time.deltaTime;
            if (e.Buffer.Count == 0) continue;
            if (!Sample(e.Buffer, renderTime, out State s, out double x, out float y)) continue;
            Apply(e, s, x, y);
        }
    }

    static bool Sample(List<State> buf, double t, out State s, out double x, out float y)
    {
        s = buf[buf.Count - 1]; x = s.X; y = s.Y;
        if (buf.Count == 1 || t >= s.Time)
        {
            // 最新より先: 直近の速度で短く外挿(最大0.2秒)
            if (buf.Count >= 2)
            {
                State p = buf[buf.Count - 2];
                double dt = s.Time - p.Time;
                if (dt > 0.0001 && t > s.Time)
                {
                    double ahead = System.Math.Min(t - s.Time, 0.2);
                    double vx = (s.X - p.X) / dt; float vy = (float)((s.Y - p.Y) / dt);
                    if (System.Math.Abs(s.X - p.X) < 8.0) { x = s.X + vx * ahead; y = s.Y + vy * (float)ahead; }
                }
            }
            return true;
        }
        if (t <= buf[0].Time) { s = buf[0]; x = s.X; y = s.Y; return true; }
        for (int i = buf.Count - 1; i > 0; i--)
        {
            State a = buf[i - 1], b = buf[i];
            if (t < a.Time) continue;
            double span = b.Time - a.Time;
            float f = span > 0.0001 ? (float)((t - a.Time) / span) : 1f;
            bool teleport = System.Math.Abs(b.X - a.X) > 8.0 || Mathf.Abs(b.Y - a.Y) > 8f;
            if (teleport) { s = f < 0.5f ? a : b; x = s.X; y = s.Y; return true; }
            x = a.X + (b.X - a.X) * f;
            y = Mathf.Lerp(a.Y, b.Y, f);
            s = f < 0.5f ? a : b;
            s.RotZ = Mathf.LerpAngle(a.RotZ, b.RotZ, f);
            s.ScaleX = Mathf.Lerp(a.ScaleX, b.ScaleX, f); s.ScaleY = Mathf.Lerp(a.ScaleY, b.ScaleY, f);
            s.VisRotZ = Mathf.LerpAngle(a.VisRotZ, b.VisRotZ, f);
            s.VisPosX = Mathf.Lerp(a.VisPosX, b.VisPosX, f); s.VisPosY = Mathf.Lerp(a.VisPosY, b.VisPosY, f);
            s.VisScaleY = Mathf.Lerp(a.VisScaleY, b.VisScaleY, f);
            return true;
        }
        return true;
    }

    void Apply(Entity e, State s, double x, float y)
    {
        Transform t = e.Go.transform;
        t.position = new Vector3((float)(x - FloatingOrigin.Offset), y, t.position.z);
        t.rotation = Quaternion.Euler(0f, 0f, s.RotZ);
        if (e.Enemy != null || e.Dragon != null || e.Majin != null || e.Reaper != null)
            t.localScale = new Vector3(s.ScaleX, s.ScaleY, 1f);
        if (!e.Revealed) { e.Revealed = true; e.HasState = true; }
        if (e.Target != s.Target) { e.Target = s.Target; }
        if (e.Enemy != null)
        {
            if (e.Visual != null && e.Visual != t)
            {
                e.Visual.localScale = new Vector3(s.VisScaleX, s.VisScaleY, 1f);
                e.Visual.localRotation = Quaternion.Euler(0f, 0f, s.VisRotZ);
                e.Visual.localPosition = new Vector3(s.VisPosX, s.VisPosY, e.Visual.localPosition.z);
            }
            if (e.Sr != null && !e.Dead)
            {
                if (s.SpriteIdx != 255 && e.SpriteTable != null && s.SpriteIdx < e.SpriteTable.Count) e.Sr.sprite = e.SpriteTable[s.SpriteIdx];
                if (!e.Enemy.NetLocalFlashActive) e.Sr.color = Unpack(s.Color);
            }
            e.Enemy.NetRemoteReacting = (s.Flags & FlagReacting) != 0;
        }
        else if (e.Wild != null) e.Wild.NetApplyVisual(s);
        else if (e.Dragon != null) e.Dragon.NetApplyVisual(s);
        else if (e.Majin != null) e.Majin.NetApplyVisual(s);
        else if (e.Reaper != null && e.Visual != null && e.Visual != t)
        {
            e.Visual.localScale = new Vector3(s.VisScaleX, s.VisScaleY, 1f);
            e.Visual.localPosition = new Vector3(s.VisPosX, s.VisPosY, 0f);
            e.Visual.localRotation = Quaternion.Euler(0f, 0f, s.VisRotZ);
        }
    }

    // ===================================================================== //
    // JOIN: 自分の攻撃がパペットに当たった → HOSTへダメージ要求
    // ===================================================================== //

    // manual = false: カードの追加攻撃/結界/燃える地面など(手動の攻撃ではない)。種類の上位ビットで送る(2026-10-21: HOST が JOIN の打ち上げ/追撃をボスの BREAK コンボに使う)
    public const byte KindNotManual = 0x80;
    // 2026-11-07: 空中の攻撃(HOST の自分の攻撃と同じく、崩しの空中の上乗せを掛けるため)。種類は下位 6 ビット
    public const byte KindAir = 0x40;
    public static int StatRemoteCharStagger; // 確認用: JOIN の攻撃にキャラの崩しの倍率(双剣士など)を掛けた回数
    // 2026-12-04 依頼H(版 23): 命中の要求の空いていた欄(v)に、ボスへの BREAK の倍率(v.x = MapCardRules.BreakGainMul。SKY BREAKER / SONIC EDGE /
    //  FINAL DRIVE / BREAK SEAL 等)と、雑魚へのノックバックの扱い(v.y = KbCode。周回の刃/カードの弾は押さない・弱く押す)を載せる。0 = 以前の版(使わない)
    public static void RequestHit(int netId, int damage, PlayerAttackKind kind, Vector3 contactScene, bool manual = true, bool air = false, float breakMul = 0f, float kbCode = 0f)
        => SendHitRequest(HitDamage, netId, damage, (byte)((byte)kind | (manual ? 0 : KindNotManual) | (air ? KindAir : 0)), contactScene, GameManager.QaLegacyH ? Vector2.zero : new Vector2(breakMul, kbCode), 0f);
    public static float KbCode(PlayerAttackInfo info)
    {
        if (info == null) return 0f;
        int flags = (info.suppressKnockback ? 1 : 0) | (info.suppressHitStop ? 2 : 0);
        return 100f + flags * 10f + Mathf.Clamp(info.knockbackScale, 0f, 5f);
    }
    static bool DecodeKb(float code, out float scale, out bool noKb, out bool noStop)
    {
        scale = 1f; noKb = false; noStop = false;
        if (code < 100f || code > 140f) return false;
        float x = code - 100f; int flags = Mathf.Clamp(Mathf.FloorToInt(x / 10f + 0.0001f), 0, 3);
        scale = Mathf.Clamp(x - flags * 10f, 0f, 5f); noKb = (flags & 1) != 0; noStop = (flags & 2) != 0;
        return true;
    }
    public static int StatRemoteBreakMul, StatRemoteKbFlags; // 確認用(HOST)

    // HOST: 接続ごとのキャラ(NetPlayer.CharacterId)。不明なら空
    public static string CharIdOfClient(ulong clientId)
    {
        foreach (NetPlayer p in NetPlayer.All) if (p != null && p.OwnerClientId == clientId) return p.CharacterId.Value.ToString();
        return "";
    }

    // 2026-12-03 JOIN のカードの効果の結果(NetCardProxy)。命中と同じ封筒(送り手/重複/ランの番号の確認は同じ)
    // 戻り値: 送った(false = この端末で HOST の撃破の確定をもう受けた敵 = 送らない)
    public static bool RequestQuiet(int netId, int damage, byte element) => SendHitRequest(HitQuiet, netId, damage, element, Vector3.zero, Vector2.zero, 0f);
    public static bool RequestControl(int netId, byte kind, float slow, float seconds) => SendHitRequest(HitControl, netId, 0, kind, Vector3.zero, new Vector2(slow, 0f), seconds);
    public static bool RequestPush(int netId, float dx) => SendHitRequest(HitPush, netId, 0, 0, Vector3.zero, new Vector2(dx, 0f), 0f);

    public static void RequestVacuum(int netId, Vector2 offset, float duration)
        => SendHitRequest(HitVacuum, netId, 0, 0, Vector3.zero, offset, duration);

    static bool SendHitRequest(byte op, int netId, int damage, byte kind, Vector3 contactScene, Vector2 v, float vdur)
    {
        if (!Replica || Instance == null) return false;
        if (!Instance.entities.TryGetValue(netId, out Entity e) || e.Dead) return false;
        NetworkManager nm = NetSession.Manager;
        int seq = ++Instance.localHitSeq;
        using (var w = new FastBufferWriter(64, Allocator.Temp))
        {
            w.WriteValueSafe(NetRunLauncher.ActiveRunSeed);
            w.WriteValueSafe(op);
            w.WriteValueSafe(netId); w.WriteValueSafe(seq); w.WriteValueSafe(damage); w.WriteValueSafe(kind);
            w.WriteValueSafe(contactScene.x + FloatingOrigin.Offset); w.WriteValueSafe(contactScene.y);
            w.WriteValueSafe(v.x); w.WriteValueSafe(v.y); w.WriteValueSafe(vdur);
            NetStats.SendNamed(nm.CustomMessagingManager, MsgHit, NetworkManager.ServerClientId, w, NetworkDelivery.ReliableSequenced);
        }
        if (op == HitDamage)
        {
            Instance.StatHitRequestsSent++;
            Log(KindTag(e.Kind), $"Damage request id={netId} attacker={P(LocalPlayerNumber)} dmg={damage} kind={(PlayerAttackKind)kind} hitSeq={seq} -> HOST");
        }
        return true;
    }

    // ===================================================================== //
    // デバッグ表示(Debug Mode時のみ)
    // ===================================================================== //

    GUIStyle labelStyle;

    void OnGUI()
    {
        if (!(Authority || Replica)) return;
        GameManager gm = GameManager.Instance;
        if (gm == null || !gm.DebugMode || !gm.HasStarted) return;
        Camera cam = Camera.main;
        if (cam == null) return;
        if (labelStyle == null)
        {
            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, alignment = TextAnchor.LowerCenter, richText = true };
            labelStyle.normal.textColor = Color.white;
        }
        string role = Authority ? "HOST" : "JOIN";
        foreach (var e in entities.Values)
        {
            if (e.Go == null) continue;
            Vector3 sp = cam.WorldToScreenPoint(e.Go.transform.position + Vector3.up * (e.Kind == Kind.Boss ? 3.2f : 1.6f));
            if (sp.z < 0f || sp.x < -50 || sp.x > Screen.width + 50) continue;
            int hp = Authority ? CurrentHp(e) : e.Hp;
            string text = $"<b>#{e.Id}</b> HP {hp}/{e.MaxHp}  Target={P(e.Target)}\nAuth:HOST  Dmg:{P(e.LastDamagedBy)}" + (e.Dead ? $"\n<color=#ff8080>DEAD LastHit:{P(e.LastHitPlayer)}</color>" : "");
            var rect = new Rect(sp.x - 90f, Screen.height - sp.y - 48f, 180f, 48f);
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(rect.x + 20f, rect.y + 4f, rect.width - 40f, rect.height - 4f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            LocGUI.Label(rect, text, labelStyle);
        }
        var panel = new Rect(10f, Screen.height - 330f, 560f, 310f);
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(panel, Texture2D.whiteTexture);
        GUI.color = Color.white;
        var sb = new System.Text.StringBuilder();
        sb.Append($"NET COMBAT [{role}] me=P{LocalPlayerNumber} shared={entities.Count}\n");
        sb.Append($"spawn={StatSpawns} dmgEv={StatDamageEvents} death={StatDeaths} req sent={StatHitRequestsSent} applied={StatHitRequestsApplied} ignored={StatHitRequestsIgnored} dup={StatDuplicateHits}\n");
        sb.Append(NetStats.PingLine().Replace(" | ", "\n")).Append('\n');
        sb.Append(LoadSummary()).Append('\n');
        for (int i = Mathf.Max(0, KillLog.Count - 5); i < KillLog.Count; i++) sb.Append(KillLog[i]).Append('\n');
        LocGUI.Label(new Rect(panel.x + 8f, panel.y + 4f, panel.width - 16f, panel.height - 8f), sb.ToString());
    }

    // 負荷の目安(2026-10-02、最大8人の予定): 送受信量・フレーム時間・同期している敵/ボス/飛び道具の数。開発用パネルと自動テストのログ。
    public int SharedEnemyCount { get { int n = 0; foreach (var e in entities.Values) if (e.Kind == Kind.Enemy && !e.Dead) n++; return n; } }
    public int SharedBossCount { get { int n = 0; foreach (var e in entities.Values) if (e.Kind == Kind.Boss && !e.Dead) n++; return n; } }
    public static string LoadSummary()
    {
        return NetStats.LoadLine().Replace(" | ", "\n") + $"\nworld {WorldRange.Describe()}";
    }

    // 自動テスト用: 生存中の共有エンティティの要約(両端末で比較する)。
    public string DebugSignature()
    {
        var ids = new List<int>(entities.Keys);
        ids.Sort();
        var sb = new System.Text.StringBuilder();
        int alive = 0;
        foreach (int id in ids)
        {
            var e = entities[id];
            if (e.Dead || e.Go == null) continue;
            alive++;
            int hp = Authority ? CurrentHp(e) : e.Hp;
            sb.Append(id).Append(':').Append(hp).Append(' ');
        }
        return $"alive={alive} [{sb.ToString().TrimEnd()}]";
    }
}

// HOSTで敵を生成した時の引数(JOIN側が同じ見た目のパペットを作るのに使う)。
public class EnemySpawnInfo
{
    public const byte FHitSpark = 1, FDeathCloud = 2, FShadow = 4, FProjectile = 8, FVisualFacing = 16, FFacingRight = 32, FBigKnockback = 64, FMarker = 128;
    public string DefId;
    public byte Flags;
    public EnemyMovementType MovementType;
    public EnemyBehaviorKind BehaviorKind;
    public EnemyAiTier AiTier;
    public float VisualScale = 1f;
    public int MileReward;
    public uint Tint;
    public float KnockbackDistance, KnockbackDuration;
    public bool Has(byte f) => (Flags & f) != 0;
}

public class BossSpawnInfo
{
    public NetCombat.BossMethod Method;
    public int KindValue, Index;
    public float Standoff;
}
