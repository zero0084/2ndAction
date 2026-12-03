using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

// マルチプレイPhase 2.5(2026-09-27) - 敵/ボスの「攻撃」を参加側(JOIN)にも存在させる層。
//
// Phase 2までは敵/ボスのAIはHOSTだけが動かしていたため、弾・近接判定・範囲攻撃・予兆表示は
// HOSTにしか生まれず、JOINのプレイヤーには(体当たり以外)一切当たらなかった。
//
// 方式: HOSTで攻撃オブジェクトが生まれた瞬間に登録(Register)し、
//  - 出現(Reliable): AttackId / 種類 / 持ち主の敵ID(OwnerEnemyId) / 狙った相手(TargetPlayerId) /
//    出現位置 / 方向・速度 / 開始時刻 / 当たり判定の形 / 見た目(SpriteRendererの構成)
//  - 状態(Unreliable 20Hz): 位置・回転・大きさ・判定の有効/無効・発動回数(Activation)・見た目
//  - 消滅(Reliable)
// をJOINへ送る。JOINは「見た目+当たり判定だけのミラー」を作り、自分のプレイヤーに触れたら
// HPを減らさずにHOSTへ被弾申告(NetMatch.ClaimHit)する。HOSTが攻撃の実在・有効時間・無敵・
// 同じ攻撃での重複を検証してHPを確定する(=最終結果は常にHOSTの1本)。VFX/SEは各端末ローカル。
//
// 持ち主(ボス/敵)の子として付いている判定(BossHitbox/近接判定/予兆マーカー)は、持ち主の
// パペットからの相対位置で置く(ボスの補間表示とぴったり重なる)。独立して飛ぶ弾は論理座標で置き、
// 直近の速度で短く外挿する(NetCombatの敵と同じ考え方)。
//
// シングルプレイ/マルチでないRunでは Register は何もしない(既存の挙動は一切変わらない)。
[DefaultExecutionOrder(1160)] // NetCombat(1150)がパペットを置いた後に、持ち主基準の判定を置く
public class NetAttackSync : MonoBehaviour
{
    public static NetAttackSync Instance { get; private set; }

    const string MsgReliable = "OMM.Attack";      // HOST→JOIN: 出現/消滅
    const string MsgState = "OMM.AttackState";    // HOST→JOIN: 状態(非信頼)
    const string MsgRequest = "OMM.AttackReq";    // JOIN→HOST: 弾がプレイヤーに当たって消えた

    const byte OpSpawn = 1, OpDespawn = 2;
    const byte ReqConsume = 1, ReqErase = 2; // 2026-12-03 版 20: ReqErase = JOIN の WARD ORBIT が敵の弾を消す(HOST が確かめる)
    const int MaxVisuals = 6;
    const float StateSendRate = 20f;
    const float ActiveGrace = 0.6f;     // 判定が消えた直後の申告も有効とみなす猶予(通信遅延ぶん)
    const float RemovedGrace = 0.6f;    // 消滅直後の申告も有効とみなす猶予

    public enum AType : byte
    {
        Other = 0, Fireball = 1, BossProjectile = 2, BossHitbox = 3, EnemyMelee = 4, TrackedHazard = 5,
        SkyStrike = 6, FallRock = 7, RisingCrystal = 8, Telegraph = 9, WarnBand = 10,
    }

    public static bool IsDamaging(AType t) =>
        t == AType.Fireball || t == AType.BossProjectile || t == AType.BossHitbox || t == AType.EnemyMelee ||
        t == AType.TrackedHazard || t == AType.SkyStrike;

    public const byte FActive = 1, FCollider = 2;

    public class Tracked
    {
        public int Id;
        public AType Type;
        public int OwnerId;
        public bool Attached;
        public int TargetPn;
        public string Source = "";
        public bool DestroyOnHit;
        public bool NoDamage;
        public float SlowFactor = 1f, SlowDuration;
        public Vector2 Velocity;
        public double SpawnX; public float SpawnY;
        public double StartTime;
        public int Layer;
        public byte ColKind; // 0=なし 1=Box 2=Circle
        public Vector2 ColSize, ColOffset;
        public int NVis;
        public int[] VisSortingLayer = new int[MaxVisuals];
        public string[] VisName = new string[MaxVisuals];
        // HOST
        public GameObject Go;
        public Transform Root, OwnerT;
        public Collider2D Col;
        public SpriteRenderer[] Srs;
        public bool SpawnSent;
        public byte Activation;
        public bool WasColOn;
        public float LastActiveTime = -99f;
        public NetHitSource.Info HitInfo; // 2026-12-05 依頼I: 1人用と同じ量/出どころ(判定が出ている間の最後の値。消えた後の申告にも使う)
        public bool HitInfoSet;
        public int SentHash;
        public float SentTime = -99f;
        // 送り先(プレイヤー番号)ごとの最後の送信(2026-10-11 Interest Range)
        public readonly int[] VHash = new int[NetInterest.MaxPlayers + 1];
        public readonly float[] VTime = { -99f, -99f, -99f, -99f, -99f, -99f, -99f, -99f, -99f };
        public float RemovedTime = -1f;
        public bool ConsumedOnHost;
        // JOIN
        public GameObject Puppet;
        public SpriteRenderer[] PSrs;
        public Collider2D PCol;
        public readonly List<AState> Buffer = new List<AState>(8);
        public bool LocallyConsumed;
        public byte Flags;
        public byte CurActivation;
        public readonly HashSet<int> ClaimedActivations = new HashSet<int>();
    }

    public class AState
    {
        public double Time;
        public double X; public float Y;
        public float RotZ, SX, SY;
        public byte Flags, Activation;
        public readonly VisState[] Vis = new VisState[MaxVisuals];
    }

    public struct VisState
    {
        public bool Enabled;
        public int SpriteKey;
        public uint Color;
        public float PX, PY, Rot, SX, SY;
        public short Order;
    }

    readonly Dictionary<int, Tracked> tracked = new Dictionary<int, Tracked>();
    public int TrackedCount => tracked.Count; // 同期中の飛び道具/攻撃(負荷の目安)
    readonly Dictionary<GameObject, int> byGoInstance = new Dictionary<GameObject, int>();
    readonly Dictionary<int, float> recentlyRemoved = new Dictionary<int, float>();
    readonly Dictionary<int, NetHitSource.Info> removedHitInfo = new Dictionary<int, NetHitSource.Info>(); // 2026-12-05 依頼I
    readonly Dictionary<int, float> removedSlow = new Dictionary<int, float>(); // 依頼I: 消えた攻撃の減速(factor)。duration は removedSlowD
    readonly Dictionary<int, float> removedSlowD = new Dictionary<int, float>();
    public IReadOnlyDictionary<int, Tracked> Tracks => tracked;
    int nextId = 1;
    float stateTimer;
    Transform container;
    bool handlersRegistered;
    NetworkManager registeredManager;

    // 統計(自動テスト/デバッグ用)
    public int StatRegistered, StatSpawnsSent, StatSpawnsReceived, StatTouches, StatConsumed;
    public readonly Dictionary<AType, int> RegisteredByType = new Dictionary<AType, int>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (Instance != null) return;
        var go = new GameObject("[NetAttackSync]");
        DontDestroyOnLoad(go);
        go.AddComponent<NetAttackSync>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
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
        tracked.Clear(); eraseAsked.Clear();
        byGoInstance.Clear();
        recentlyRemoved.Clear(); removedHitInfo.Clear(); removedSlow.Clear(); removedSlowD.Clear();
        container = null;
        StatRegistered = StatSpawnsSent = StatSpawnsReceived = StatTouches = StatConsumed = 0;
        RegisteredByType.Clear();
        spriteCache.Clear();
        spriteKeyCache.Clear();
        if (NetRunLauncher.IsMultiplayerRun) WarmProceduralSprites();
    }

    static void Log(string msg) => Debug.Log($"[NET][ATTACK] {msg}");

    // ===================================================================== //
    // 手続き的に作るSprite(名前が空)に、両端末で同じ名前を付けておく(見た目の対応付け用)。
    // ===================================================================== //

    static void WarmProceduralSprites()
    {
        void N(Sprite s, string name) { if (s != null && string.IsNullOrEmpty(s.name)) s.name = name; }
        try
        {
            N(BossFx.Fang(), "BossFx.Fang"); N(BossFx.Slash(), "BossFx.Slash"); N(BossFx.Ring(), "BossFx.Ring");
            N(BossFx.Block(), "BossFx.Block"); N(BossFx.WarnZone(), "BossFx.WarnZone"); N(BossFx.Orb(), "BossFx.Orb");
            N(CaveBossFx.RockChunk(), "CaveBossFx.RockChunk"); N(CaveBossFx.CrystalShard(), "CaveBossFx.CrystalShard");
            N(SkyBossFx.Bolt(), "SkyBossFx.Bolt"); N(SkyBossFx.GroundGlow(), "SkyBossFx.GroundGlow"); N(SkyBossFx.Fist(), "SkyBossFx.Fist");
            N(SkyBossFx.Beam(), "SkyBossFx.Beam"); N(SkyBossFx.Spear(), "SkyBossFx.Spear"); N(SkyBossFx.Feather(), "SkyBossFx.Feather");
            N(SkyBossFx.Fin(), "SkyBossFx.Fin"); N(SkyBossFx.Tentacle(), "SkyBossFx.Tentacle");
            N(OneShotSpriteEffect.SoftDotSprite(), "OneShot.SoftDot");
            N(SkyBossFx.ProceduralBeam(), "SkyBossFx.ProceduralBeam");
            AttackArt.WarmAll(); // 攻撃の絵のコマ(名前付きの読み込み済み Sprite)をミラーで探せるように
        }
        catch (System.Exception e) { Debug.LogWarning("[NET][ATTACK] sprite warm-up failed: " + e.Message); }
    }

    readonly Dictionary<Sprite, int> spriteKeyCache = new Dictionary<Sprite, int>();
    readonly Dictionary<int, Sprite> spriteCache = new Dictionary<int, Sprite>();
    float lastSpriteScan = -99f;

    static int StableHash(string s)
    {
        unchecked
        {
            int h = (int)2166136261;
            foreach (char c in s) h = (h ^ c) * 16777619;
            return h == 0 ? 1 : h;
        }
    }

    static string SpriteId(Sprite s) =>
        s.name + "|" + (s.texture != null ? s.texture.name : "") + "|" + (int)s.rect.width + "x" + (int)s.rect.height + "|" + Mathf.RoundToInt(s.pixelsPerUnit);

    int KeyOf(Sprite s)
    {
        if (s == null) return 0;
        if (spriteKeyCache.TryGetValue(s, out int k)) return k;
        k = StableHash(SpriteId(s));
        spriteKeyCache[s] = k;
        return k;
    }

    Sprite SpriteOf(int key)
    {
        if (key == 0) return null;
        if (spriteCache.TryGetValue(key, out Sprite s) && s != null) return s;
        // 見つからなければ、読み込み済みの全Spriteから探し直す(頻度を抑える)。
        if (Time.realtimeSinceStartup - lastSpriteScan > 1f)
        {
            lastSpriteScan = Time.realtimeSinceStartup;
            foreach (Sprite sp in Resources.FindObjectsOfTypeAll<Sprite>())
            {
                if (sp == null) continue;
                int k = StableHash(SpriteId(sp));
                if (!spriteCache.ContainsKey(k) || spriteCache[k] == null) spriteCache[k] = sp;
            }
            if (spriteCache.TryGetValue(key, out s) && s != null) return s;
        }
        spriteCache[key] = null;
        return null;
    }

    // ===================================================================== //
    // HOST: 登録
    // ===================================================================== //

    // 攻撃オブジェクトが生まれた時に呼ぶ(マルチRunのHOSTでなければ何もしない)。
    public static void Register(GameObject go, AType type, Vector2 velocity = default, bool destroyOnHit = false,
        float slowFactor = 1f, float slowDuration = 0f, bool noDamage = false)
    {
        if (!NetCombat.Authority || Instance == null || go == null) return;
        Instance.RegisterImpl(go, type, velocity, destroyOnHit, slowFactor, slowDuration, noDamage);
    }

    void RegisterImpl(GameObject go, AType type, Vector2 velocity, bool destroyOnHit, float slowFactor, float slowDuration, bool noDamage)
    {
        GameObject inst = go;
        if (byGoInstance.ContainsKey(inst)) return;
        var t = new Tracked
        {
            Id = nextId++, Type = type, Go = go, Root = go.transform, Velocity = velocity, DestroyOnHit = destroyOnHit,
            SlowFactor = slowFactor, SlowDuration = slowDuration, NoDamage = noDamage, Layer = go.layer,
            StartTime = NetSession.Manager != null ? NetSession.Manager.ServerTime.Time : 0.0,
        };
        // 持ち主: 親をたどって共有エンティティ(敵/ボス)を探す。独立した弾は最寄りの共有エンティティ(記録用)。
        for (Transform p = go.transform.parent; p != null; p = p.parent)
        {
            var e = NetCombat.FindByGo(p.gameObject);
            if (e != null) { t.OwnerId = e.Id; t.Attached = true; t.OwnerT = p; break; }
        }
        if (!t.Attached && NetCombat.Instance != null)
        {
            float best = 25f;
            foreach (var e in NetCombat.Instance.Entities.Values)
            {
                if (e.Go == null) continue;
                float d = Vector2.Distance(e.Go.transform.position, go.transform.position);
                if (d < best) { best = d; t.OwnerId = e.Id; }
            }
        }
        // 狙った相手: 持ち主のターゲット選択 > 出現位置に最も近い活動中プレイヤー
        var ownerEnt = t.OwnerId != 0 ? NetCombat.Find(t.OwnerId) : null;
        var sel = ownerEnt != null && ownerEnt.Go != null ? ownerEnt.Go.GetComponent<EnemyTargetSelector>() : null;
        if (sel != null && sel.TargetPlayer > 0) t.TargetPn = sel.TargetPlayer;
        else if (NetTargets.Nearest(go.transform.position, out NetTargets.Candidate c)) t.TargetPn = c.Player;

        t.Col = go.GetComponent<Collider2D>();
        if (t.Col is BoxCollider2D box) { t.ColKind = 1; t.ColSize = box.size; t.ColOffset = box.offset; }
        else if (t.Col is CircleCollider2D circle) { t.ColKind = 2; t.ColSize = new Vector2(circle.radius, circle.radius); t.ColOffset = circle.offset; }
        else if (t.Col != null) { t.ColKind = 1; Bounds b = t.Col.bounds; Vector3 ls = go.transform.lossyScale; t.ColSize = new Vector2(b.size.x / Mathf.Max(0.001f, Mathf.Abs(ls.x)), b.size.y / Mathf.Max(0.001f, Mathf.Abs(ls.y))); }
        var srs = go.GetComponentsInChildren<SpriteRenderer>(true);
        int n = Mathf.Min(MaxVisuals, srs.Length);
        t.Srs = new SpriteRenderer[n];
        for (int i = 0; i < n; i++) { t.Srs[i] = srs[i]; t.VisSortingLayer[i] = srs[i].sortingLayerID; t.VisName[i] = srs[i].gameObject.name; }
        t.NVis = n;
        Vector3 pos = go.transform.position;
        t.SpawnX = pos.x + FloatingOrigin.Offset; t.SpawnY = pos.y;
        t.Source = go.name;
        tracked[t.Id] = t;
        byGoInstance[inst] = t.Id;
        StatRegistered++;
        RegisteredByType[type] = RegisteredByType.TryGetValue(type, out int cnt) ? cnt + 1 : 1;
    }

    // HOST: JOINの被弾申告の検証用。claimId = AttackId*64 + 発動回数(0〜63)。
    public static bool IsValidAttack(int claimId) => IsValidAttack(claimId, 0f);
    // 2026-12-05 依頼I: extraGrace = 申告した人との往復の時間。遅延 250ms(往復 500ms)だと、短いボスの攻撃(帯 0.45 秒)を JOIN が受けた申告が
    //  消えてから 0.6 秒を過ぎて届き「unknown/expired」で捨てられ、JOIN だけ無傷だった。猶予を往復ぶん延ばす(上限 1 秒。本物の攻撃の申告しか通らない)
    public static bool IsValidAttack(int claimId, float extraGrace)
    {
        if (Instance == null) return false;
        extraGrace = Mathf.Clamp(extraGrace, 0f, 1f);
        float rg = RemovedGrace + extraGrace, ag = ActiveGrace + extraGrace;
        int id = claimId / 64;
        float now = Time.realtimeSinceStartup;
        if (Instance.tracked.TryGetValue(id, out Tracked t))
        {
            if (t.NoDamage || !IsDamaging(t.Type)) return false;
            if (t.Go == null) return now - t.RemovedTime < rg;
            bool on = t.Go.activeInHierarchy && (t.Col == null || t.Col.enabled);
            return on || now - t.LastActiveTime < ag;
        }
        return Instance.recentlyRemoved.TryGetValue(id, out float when) && now - when < rg;
    }

    public static string DescribeAttack(int claimId)
    {
        if (Instance == null) return "?";
        int id = claimId / 64;
        if (Instance.tracked.TryGetValue(id, out Tracked t))
            return $"attackId={id} type={t.Type} owner={t.OwnerId} target=P{t.TargetPn} act={claimId % 64}";
        return $"attackId={id} (removed)";
    }

    // ===== 2026-10-11 マルチ安定化: JOIN の被弾の結果は HOST が攻撃の本物から決める =====
    // 以前: JOIN の被弾は常にハート1つ分、減速は JOIN が自分で掛けていた(HOST の確定を通らない)、突進が当たったことをボスが知らない。
    // いま: HOST が本物の攻撃の部品からダメージ量(必殺技の強い一撃を含む)・減速を読み、確定の返事で JOIN へ渡す。
    //       当たったことは攻撃の持ち主へ知らせる(BossHitbox.onHitPlayer: 突進が当たったらボスの「チャンス」を出さない)。
    public struct HitInfo { public bool Known; public int Damage; public float SlowF, SlowD; public string Reason; public float HpMul; public int ExtraHearts; public bool Reaper; }
    public static int HitInfoFromRemoved, HitInfoUnknown; // 確認用(依頼I)
    public static HitInfo HostHitInfo(int claimId)
    {
        var hi = new HitInfo { Damage = CombatScale.PlayerHit, SlowF = 1f, HpMul = -1f };
        if (Instance == null) return hi;
        int id = claimId / 64;
        if (GameManager.QaLegacyI)
        {
            // 依頼I の前の動き(比較用): 部品が消えていたらハート1つ・出どころは申告の文字
            if (!Instance.tracked.TryGetValue(id, out Tracked lt)) { HitInfoUnknown++; return hi; }
            hi.Known = true; hi.SlowF = lt.SlowFactor; hi.SlowD = lt.SlowDuration;
            int amount = CombatScale.PlayerHit; GameObject lgo = lt.Go;
            if (lgo != null)
            {
                if (lgo.TryGetComponent(out BossHitbox hb)) amount = hb.damageAmount;
                else if (lgo.TryGetComponent(out BossProjectile bp)) amount = bp.damageAmount;
                else if (lgo.TryGetComponent(out FireballController fb)) amount = fb.damageAmount;
                else if (lgo.TryGetComponent(out TrackedHazard th)) amount = th.damageAmount;
                else if (lgo.TryGetComponent(out CaveHazard ch)) { amount = ch.DamageAmount; hi.SlowF = ch.SlowFactor; hi.SlowD = ch.SlowDuration; }
            }
            hi.Damage = BossManager.ScaleDamage(amount);
            return hi;
        }
        NetHitSource.Info info;
        if (Instance.tracked.TryGetValue(id, out Tracked t))
        {
            hi.SlowF = t.SlowFactor; hi.SlowD = t.SlowDuration;
            if (t.Go != null && t.Go.TryGetComponent(out CaveHazard ch)) { hi.SlowF = ch.SlowFactor; hi.SlowD = ch.SlowDuration; }
            // 判定が出ている時は今の値、出ていない(終わった直後)は出ていた時の最後の値
            bool on = t.Go != null && t.Go.activeInHierarchy && t.Col != null && t.Col.enabled;
            info = on || !t.HitInfoSet ? NetHitSource.OfAttack(t.Go) : t.HitInfo;
        }
        else if (Instance.removedHitInfo.TryGetValue(id, out info))
        {
            HitInfoFromRemoved++;
            hi.SlowF = Instance.removedSlow.TryGetValue(id, out float sf) ? sf : 1f;
            hi.SlowD = Instance.removedSlowD.TryGetValue(id, out float sd) ? sd : 0f;
        }
        else { HitInfoUnknown++; return hi; }
        hi.Known = true;
        hi.Damage = Mathf.Max(1, info.Damage);
        hi.Reason = info.Known ? info.Reason : null;
        hi.HpMul = info.HpMul; hi.ExtraHearts = info.ExtraHearts; hi.Reaper = info.Reaper;
        return hi;
    }

    // 2026-11-28 依頼③: HOST: 申告された攻撃の持ち主が死神か(本物の攻撃の部品から。消えた/分からない攻撃は false)
    public static bool HostIsReaperAttack(int claimId)
    {
        if (Instance == null) return false;
        if (!Instance.tracked.TryGetValue(claimId / 64, out Tracked t))
            return !GameManager.QaLegacyI && Instance.removedHitInfo.TryGetValue(claimId / 64, out var ri) && ri.Reaper; // 2026-12-05 依頼I: 消えた後の申告でも死神の攻撃と分かる
        if (t.Go != null && t.Go.GetComponentInParent<ReaperBase>() != null) return true;
        return t.OwnerT != null && t.OwnerT.GetComponentInParent<ReaperBase>() != null;
    }

    public static void HostNotifyHit(int claimId, int pn)
    {
        if (Instance == null || !Instance.tracked.TryGetValue(claimId / 64, out Tracked t) || t.Go == null) return;
        if (t.Go.TryGetComponent(out BossHitbox hb)) hb.NotifyRemoteHit(pn);
    }

    // HOST: 登録の後で減速の値が決まった攻撃(石化の波など)
    public static void UpdateSlow(GameObject go, float factor, float duration)
    {
        if (Instance == null || go == null || !Instance.byGoInstance.TryGetValue(go, out int id) || !Instance.tracked.TryGetValue(id, out Tracked t)) return;
        t.SlowFactor = factor; t.SlowDuration = duration;
    }

    // HOST: 当たったら消える弾(火球/ボス弾)を、HOST側でも消す(=両端末で1発は1回だけ)。
    public static void ConsumeOnHit(int claimId)
    {
        if (Instance == null) return;
        Instance.ConsumeById(claimId / 64, "hit");
    }

    void ConsumeById(int id, string why)
    {
        if (!tracked.TryGetValue(id, out Tracked t) || !t.DestroyOnHit || t.Go == null || t.ConsumedOnHost) return;
        t.ConsumedOnHost = true;
        StatConsumed++;
        Log($"consume attackId={id} type={t.Type} ({why})");
        Destroy(t.Go);
    }

    // ===================================================================== //
    // 毎フレーム
    // ===================================================================== //

    void Update()
    {
        NetworkManager nm = NetSession.Manager;
        bool active = NetSession.IsActive && nm != null && nm.CustomMessagingManager != null;
        if (active && (!handlersRegistered || registeredManager != nm))
        {
            nm.CustomMessagingManager.RegisterNamedMessageHandler(MsgReliable, NetStats.Counted(MsgReliable, OnReliable));
            nm.CustomMessagingManager.RegisterNamedMessageHandler(MsgState, NetStats.Counted(MsgState, OnState));
            nm.CustomMessagingManager.RegisterNamedMessageHandler(MsgRequest, NetStats.Counted(MsgRequest, OnRequest));
            handlersRegistered = true;
            registeredManager = nm;
        }
        else if (!active && handlersRegistered)
        {
            handlersRegistered = false;
            registeredManager = null;
        }
        if (!NetCombat.Authority && !NetCombat.Replica && tracked.Count > 0)
        {
            // 接続が切れた: JOINのミラーは片付ける(HOSTの本物はそのまま)。
            foreach (var t in tracked.Values) if (t.Puppet != null) Destroy(t.Puppet);
            tracked.Clear(); byGoInstance.Clear();
        }
    }

    void LateUpdate()
    {
        if (NetCombat.Authority) AuthorityLateUpdate();
        else if (NetCombat.Replica) ReplicaLateUpdate();
    }

    // ---------------- HOST ----------------

    readonly List<int> goneBuf = new List<int>();

    void AuthorityLateUpdate()
    {
        NetworkManager nm = NetSession.Manager;
        if (nm == null || nm.CustomMessagingManager == null) return;
        float now = Time.realtimeSinceStartup;
        goneBuf.Clear();
        foreach (var t in tracked.Values)
        {
            if (t.Go == null)
            {
                goneBuf.Add(t.Id);
                continue;
            }
            bool colOn = t.Go.activeInHierarchy && t.Col != null && t.Col.enabled;
            if (colOn && !t.WasColOn) t.Activation++;
            if (colOn) t.LastActiveTime = now;
            if (colOn || !t.HitInfoSet) { t.HitInfo = NetHitSource.OfAttack(t.Go); t.HitInfoSet = true; } // 2026-12-05 依頼I
            t.WasColOn = colOn;
            if (!t.SpawnSent) { SendSpawn(t); t.SpawnSent = true; }
        }
        foreach (int id in goneBuf)
        {
            Tracked t = tracked[id];
            if (t.SpawnSent) SendDespawn(t);
            tracked.Remove(id);
            recentlyRemoved[id] = now;
            if (t.HitInfoSet) { removedHitInfo[id] = t.HitInfo; removedSlow[id] = t.SlowFactor; removedSlowD[id] = t.SlowDuration; } // 2026-12-05 依頼I: 消えた後に届いた申告にも同じ量

        }
        if (recentlyRemoved.Count > 256)
        {
            var old = new List<int>();
            foreach (var kv in recentlyRemoved) if (now - kv.Value > 5f) old.Add(kv.Key);
            foreach (int k in old) { recentlyRemoved.Remove(k); removedHitInfo.Remove(k); removedSlow.Remove(k); removedSlowD.Remove(k); }
        }
        // byGoInstanceの掃除(消えたGOのinstanceIdは再利用され得るため)
        if (goneBuf.Count > 0)
        {
            var dead = new List<GameObject>();
            foreach (var kv in byGoInstance) if (!tracked.ContainsKey(kv.Value)) dead.Add(kv.Key);
            foreach (GameObject k in dead) byGoInstance.Remove(k);
        }

        stateTimer += Time.unscaledDeltaTime;
        float interval = 1f / StateSendRate;
        if (stateTimer < interval) return;
        stateTimer = Mathf.Min(stateTimer - interval, interval);
        SendStates(nm);
    }

    void SendSpawn(Tracked t)
    {
        using (var w = new FastBufferWriter(512, Allocator.Temp))
        {
            w.WriteValueSafe(NetRunLauncher.ActiveRunSeed);
            w.WriteValueSafe(OpSpawn);
            w.WriteValueSafe(t.Id); w.WriteValueSafe((byte)t.Type); w.WriteValueSafe(t.OwnerId); w.WriteValueSafe(t.Attached);
            w.WriteValueSafe(t.TargetPn);
            w.WriteValueSafe(t.SpawnX); w.WriteValueSafe(t.SpawnY); w.WriteValueSafe(t.Velocity.x); w.WriteValueSafe(t.Velocity.y);
            w.WriteValueSafe(t.StartTime);
            w.WriteValueSafe(t.DestroyOnHit); w.WriteValueSafe(t.NoDamage); w.WriteValueSafe(t.SlowFactor); w.WriteValueSafe(t.SlowDuration);
            w.WriteValueSafe(t.Layer); w.WriteValueSafe(t.ColKind);
            w.WriteValueSafe(t.ColSize.x); w.WriteValueSafe(t.ColSize.y); w.WriteValueSafe(t.ColOffset.x); w.WriteValueSafe(t.ColOffset.y);
            // 2026-12-05 依頼I(版 24): 1人用の出どころ(WildBoss:… / CaveBoss:… 等)が分かる攻撃はそれを送る。JOIN はこの文字で自分の守りのカードの種類
            //  (体当たり/飛び道具/近接)を 1人用と同じに決める(以前は「NetTrackedHazard#」で、ボスの帯に ARCANE ARMOR / VANGUARD 等が効かなかった)。量は HOST が決める
            string src = t.Source;
            if (!GameManager.QaLegacyI && t.Go != null) { var hi = NetHitSource.OfAttack(t.Go); if (hi.Known && !string.IsNullOrEmpty(hi.Reason)) src = hi.Reason; }
            w.WriteValueSafe(new FixedString32Bytes(Fit29(src)));
            w.WriteValueSafe((byte)t.NVis);
            for (int i = 0; i < t.NVis; i++) w.WriteValueSafe(t.VisSortingLayer[i]);
            SendToClients(MsgReliable, w, NetworkDelivery.ReliableSequenced);
        }
        StatSpawnsSent++;
        Log($"Spawn attackId={t.Id} type={t.Type} owner={t.OwnerId} attached={t.Attached} target=P{t.TargetPn} x={t.SpawnX:F1} y={t.SpawnY:F2} v=({t.Velocity.x:F1},{t.Velocity.y:F1}) t0={t.StartTime:F2} src={t.Source}");
    }

    void SendDespawn(Tracked t)
    {
        using (var w = new FastBufferWriter(32, Allocator.Temp))
        {
            w.WriteValueSafe(NetRunLauncher.ActiveRunSeed);
            w.WriteValueSafe(OpDespawn);
            w.WriteValueSafe(t.Id);
            SendToClients(MsgReliable, w, NetworkDelivery.ReliableSequenced);
        }
    }

    static void SendToClients(string msg, FastBufferWriter w, NetworkDelivery delivery)
    {
        NetworkManager nm = NetSession.Manager;
        foreach (ulong clientId in nm.ConnectedClientsIds)
        {
            if (clientId == NetworkManager.ServerClientId) continue;
            NetStats.SendNamed(nm.CustomMessagingManager, msg, clientId, w, delivery);
        }
    }

    readonly List<AState> sendList = new List<AState>();
    readonly List<int> sendIds = new List<int>();

    // 2026-10-11 Interest Range: 送り先(JOIN)ごとに、その人の近く/その人を狙う攻撃は高頻度、遠い攻撃は低頻度(NetInterest)
    readonly List<AState> capList = new List<AState>();
    readonly List<Tracked> capT = new List<Tracked>();
    readonly List<int> capHash = new List<int>();

    void SendStates(NetworkManager nm)
    {
        double now = nm.ServerTime.Time;
        float unow = Time.unscaledTime;
        capList.Clear(); capT.Clear(); capHash.Clear();
        foreach (var t in tracked.Values)
        {
            if (!t.SpawnSent || t.Go == null) continue;
            if (t.Attached && t.OwnerT == null) continue;
            AState s = Capture(t);
            s.Time = now;
            capList.Add(s); capT.Add(t); capHash.Add(Hash(s));
        }
        foreach (var v in NetInterest.Viewers())
        {
            int vi = Mathf.Clamp(v.Pn, 0, NetInterest.MaxPlayers);
            sendList.Clear(); sendIds.Clear();
            for (int i = 0; i < capList.Count; i++)
            {
                var t = capT[i];
                bool visible = (capList[i].Flags & FActive) != 0;
                float x = (t.Root != null ? t.Root : t.Go.transform).position.x;
                bool near = NetInterest.InRange(v, x) || (v.Pn > 0 && t.TargetPn == v.Pn);
                bool changed = capHash[i] != t.VHash[vi];
                float since = unow - t.VTime[vi];
                // 近い: 変化があれば毎回 / 見えている物は0.5秒・見えない物は2秒ごと。遠い: 2秒ごと
                bool send = near ? (changed || since >= (visible ? NetInterest.NearResend : NetInterest.FarKeepalive)) : since >= NetInterest.FarKeepalive;
                if (!send) { NetInterest.Skipped++; continue; }
                t.VHash[vi] = capHash[i]; t.VTime[vi] = unow;
                if (near) NetInterest.SentNear++; else NetInterest.SentFar++;
                sendList.Add(capList[i]); sendIds.Add(t.Id);
            }
            // 2026-10-02: 1件の大きさは見た目の数で変わる。大きさを積み上げて1200Bまでで区切る(最大8件)。
            const int perPacket = 8, budget = 1200, header = 4 + 8 + 1;
            int startIdx = 0;
            while (startIdx < sendList.Count)
            {
                int start = startIdx, n = 0, size = header;
                while (start + n < sendList.Count && n < perPacket)
                {
                    int est = 48 + 52 * Mathf.Max(0, tracked[sendIds[start + n]].NVis); // 多めの見積もり(書き込み枠は伸びるので溢れない)
                    if (n > 0 && size + est > budget) break;
                    size += est; n++;
                }
                startIdx += n;
                using (var w = new FastBufferWriter(1300, Allocator.Temp, 16384))
                {
                    w.WriteValueSafe(NetRunLauncher.ActiveRunSeed);
                    w.WriteValueSafe(now);
                    w.WriteValueSafe((byte)n);
                    for (int i = 0; i < n; i++)
                    {
                        int id = sendIds[start + i];
                        WriteState(w, id, sendList[start + i], tracked[id].NVis);
                    }
                    NetStats.SendNamed(nm.CustomMessagingManager, MsgState, v.ClientId, w, NetworkDelivery.UnreliableSequenced);
                }
            }
        }
    }

    AState Capture(Tracked t)
    {
        var s = new AState();
        Transform r = t.Root;
        Vector3 p = r.position;
        if (t.Attached) { s.X = p.x - t.OwnerT.position.x; s.Y = p.y - t.OwnerT.position.y; }
        else { s.X = p.x + FloatingOrigin.Offset; s.Y = p.y; }
        s.RotZ = r.eulerAngles.z;
        Vector3 ls = r.lossyScale;
        s.SX = ls.x; s.SY = ls.y;
        bool active = t.Go.activeInHierarchy;
        if (active) s.Flags |= FActive;
        if (active && t.Col != null && t.Col.enabled) s.Flags |= FCollider;
        s.Activation = t.Activation;
        for (int i = 0; i < t.NVis; i++)
        {
            SpriteRenderer sr = t.Srs[i];
            var v = new VisState();
            if (sr != null)
            {
                Transform st = sr.transform;
                v.Enabled = sr.enabled && sr.gameObject.activeInHierarchy;
                v.SpriteKey = KeyOf(sr.sprite);
                v.Color = NetPlayerSnapshot.PackColor(sr.color);
                Vector3 lp = st == r ? Vector3.zero : r.InverseTransformPoint(st.position);
                v.PX = lp.x; v.PY = lp.y;
                v.Rot = st == r ? 0f : Mathf.DeltaAngle(r.eulerAngles.z, st.eulerAngles.z);
                Vector3 sl = st.lossyScale;
                v.SX = st == r ? 1f : sl.x / (Mathf.Abs(ls.x) > 1e-4f ? ls.x : 1f);
                v.SY = st == r ? 1f : sl.y / (Mathf.Abs(ls.y) > 1e-4f ? ls.y : 1f);
                v.Order = (short)Mathf.Clamp(sr.sortingOrder, short.MinValue, short.MaxValue);
            }
            s.Vis[i] = v;
        }
        return s;
    }

    static int Hash(AState s)
    {
        unchecked
        {
            int h = 17;
            h = h * 31 + Mathf.RoundToInt((float)(s.X * 50.0));
            h = h * 31 + Mathf.RoundToInt(s.Y * 50f);
            h = h * 31 + Mathf.RoundToInt(s.RotZ * 2f) + Mathf.RoundToInt(s.SX * 100f) * 3 + Mathf.RoundToInt(s.SY * 100f) * 7;
            h = h * 31 + s.Flags * 131 + s.Activation;
            foreach (var v in s.Vis)
            {
                h = h * 31 + (v.Enabled ? 1 : 0) + v.SpriteKey + (int)v.Color;
                h = h * 31 + Mathf.RoundToInt(v.PX * 50f) + Mathf.RoundToInt(v.PY * 50f) * 3 + Mathf.RoundToInt(v.SX * 50f) * 7 + Mathf.RoundToInt(v.SY * 50f) * 11 + Mathf.RoundToInt(v.Rot) + v.Order;
            }
            return h;
        }
    }

    static void WriteState(FastBufferWriter w, int id, AState s, int nVis)
    {
        w.WriteValueSafe(id);
        w.WriteValueSafe(s.X); w.WriteValueSafe(s.Y); w.WriteValueSafe(s.RotZ); w.WriteValueSafe(s.SX); w.WriteValueSafe(s.SY);
        w.WriteValueSafe(s.Flags); w.WriteValueSafe(s.Activation);
        w.WriteValueSafe((byte)nVis);
        for (int i = 0; i < nVis; i++)
        {
            var v = s.Vis[i];
            w.WriteValueSafe(v.Enabled); w.WriteValueSafe(v.SpriteKey); w.WriteValueSafe(v.Color);
            w.WriteValueSafe(v.PX); w.WriteValueSafe(v.PY); w.WriteValueSafe(v.Rot); w.WriteValueSafe(v.SX); w.WriteValueSafe(v.SY);
            w.WriteValueSafe(v.Order);
        }
    }

    static AState ReadState(FastBufferReader r, out int id)
    {
        var s = new AState();
        r.ReadValueSafe(out id);
        r.ReadValueSafe(out s.X); r.ReadValueSafe(out s.Y); r.ReadValueSafe(out s.RotZ); r.ReadValueSafe(out s.SX); r.ReadValueSafe(out s.SY);
        r.ReadValueSafe(out s.Flags); r.ReadValueSafe(out s.Activation);
        r.ReadValueSafe(out byte n);
        for (int i = 0; i < n; i++)
        {
            var v = new VisState();
            r.ReadValueSafe(out v.Enabled); r.ReadValueSafe(out v.SpriteKey); r.ReadValueSafe(out v.Color);
            r.ReadValueSafe(out v.PX); r.ReadValueSafe(out v.PY); r.ReadValueSafe(out v.Rot); r.ReadValueSafe(out v.SX); r.ReadValueSafe(out v.SY);
            r.ReadValueSafe(out v.Order);
            if (i < MaxVisuals) s.Vis[i] = v;
        }
        return s;
    }

    // JOINから: 弾がプレイヤーに当たって消えた(HPの確定とは別。単発の弾をHOST側でも消すだけ)。
    void OnRequest(ulong sender, FastBufferReader r)
    {
        if (!NetCombat.Authority) return;
        r.ReadValueSafe(out int seed);
        r.ReadValueSafe(out byte op);
        r.ReadValueSafe(out int id);
        if (seed != NetRunLauncher.ActiveRunSeed) return;
        if (op == ReqConsume) { Log($"consume request attackId={id} from JOIN (alive on host={(tracked.TryGetValue(id, out Tracked t) && t.Go != null)})"); ConsumeById(id, "touched JOIN player"); }
        else if (op == ReqErase) HostErase(sender, id);
    }

    // 2026-12-03 HOST: JOIN の WARD ORBIT の弾消し。消せる弾(敵の火球、跳ね返った物は除く = 1人用と同じ)で、その人の分身の近くの物だけ
    void HostErase(ulong sender, int id)
    {
        if (!NetSecurity.RateOk("erase", sender, 6)) { NetCardProxy.HostRejected++; Log($"erase attackId={id} from client {sender} rejected (rate)"); return; }
        if (!NetCardProxy.Enabled || !tracked.TryGetValue(id, out Tracked t) || t.Go == null || t.ConsumedOnHost || t.Type != AType.Fireball) { NetCardProxy.HostRejected++; Log($"erase attackId={id} from client {sender} rejected (gone/not erasable)"); return; }
        var fb = t.Go.GetComponent<FireballController>();
        if (fb == null || fb.reflected) { NetCardProxy.HostRejected++; Log($"erase attackId={id} from client {sender} rejected (already reflected)"); return; }
        Vector3 avatar = Vector3.zero; bool found = false;
        foreach (NetPlayer p in NetPlayer.All) if (p != null && !p.IsOwner && p.OwnerClientId == sender && p.Avatar != null) { avatar = p.Avatar.transform.position + Vector3.up * 0.9f; found = true; break; }
        float d = found ? Vector2.Distance(avatar, t.Go.transform.position) : float.MaxValue;
        if (d > NewCards.WardOrbitReach + NetCardProxy.EraseReachSlack) { NetCardProxy.HostRejected++; Log($"erase attackId={id} rejected: {d:F1}m from the sender's avatar"); return; }
        t.ConsumedOnHost = true;
        NetCardProxy.HostErase++;
        Log($"erase attackId={id} by WARD ORBIT of client {sender} ({d:F1}m)");
        Destroy(t.Go);
    }

    // 2026-12-03 JOIN: WARD ORBIT が消す弾を写しから選んで HOST へ頼む(消えるのは HOST の確定 = 消滅の知らせで。断られたら弾は残る)
    readonly HashSet<int> eraseAsked = new HashSet<int>();
    public static bool JoinRequestErase(Vector3 center, float reach, out Vector3 at)
    {
        at = center;
        var s = Instance;
        if (s == null || !NetCombat.Replica || NetSession.Manager == null) return false;
        Tracked best = null; float bd = reach;
        foreach (var t in s.tracked.Values)
        {
            if (t.Type != AType.Fireball || t.Puppet == null || !t.Puppet.activeInHierarchy || t.LocallyConsumed || s.eraseAsked.Contains(t.Id)) continue;
            float d = Vector2.Distance(t.Puppet.transform.position, center);
            if (d < bd) { bd = d; best = t; }
        }
        if (best == null) return false;
        if (s.eraseAsked.Count > 256) s.eraseAsked.Clear();
        s.eraseAsked.Add(best.Id);
        at = best.Puppet.transform.position;
        using (var w = new FastBufferWriter(16, Allocator.Temp))
        {
            w.WriteValueSafe(NetRunLauncher.ActiveRunSeed);
            w.WriteValueSafe(ReqErase);
            w.WriteValueSafe(best.Id);
            NetStats.SendNamed(NetSession.Manager.CustomMessagingManager, MsgRequest, NetworkManager.ServerClientId, w, NetworkDelivery.ReliableSequenced);
        }
        Log($"erase request attackId={best.Id} ({bd:F1}m) -> HOST");
        return true;
    }

    // ---------------- JOIN ----------------

    readonly List<(int seed, byte[] data)> pending = new List<(int, byte[])>();

    void OnReliable(ulong sender, FastBufferReader r)
    {
        if (NetSession.Manager == null || NetSession.Manager.IsServer) return;
        int start = r.Position;
        int len = r.Length - start;
        var data = new byte[len];
        r.ReadBytesSafe(ref data, len);
        int seed = System.BitConverter.ToInt32(data, 0);
        pending.Add((seed, data));
        ProcessPending();
    }

    bool SceneReady(int seed) => NetRunLauncher.IsMultiplayerRun && NetRunLauncher.ActiveRunSeed == seed && GameManager.Instance != null && TerrainManager.Instance != null;

    void ProcessPending()
    {
        int i = 0;
        while (i < pending.Count)
        {
            var (seed, data) = pending[i];
            if (SceneReady(seed))
            {
                pending.RemoveAt(i);
                using (var reader = new FastBufferReader(data, Allocator.Temp))
                {
                    try { HandleReliable(reader); }
                    catch (System.Exception ex) { Debug.LogWarning("[NET][ATTACK] reliable message failed: " + ex.Message); }
                }
                continue;
            }
            if (seed == NetRunLauncher.PendingRunSeed) { i++; continue; }
            pending.RemoveAt(i);
        }
        if (pending.Count > 1000) pending.RemoveRange(0, pending.Count - 1000);
    }

    void HandleReliable(FastBufferReader r)
    {
        r.ReadValueSafe(out int seed);
        r.ReadValueSafe(out byte op);
        if (op == OpSpawn) HandleSpawn(r);
        else if (op == OpDespawn)
        {
            r.ReadValueSafe(out int id);
            if (tracked.TryGetValue(id, out Tracked t))
            {
                if (t.Puppet != null) Destroy(t.Puppet);
                tracked.Remove(id);
            }
        }
    }

    Transform Container()
    {
        if (container != null) return container;
        var go = new GameObject("[NetSharedAttacks]");
        go.AddComponent<FloatingOriginExempt>();
        container = go.transform;
        return container;
    }

    // FixedString32Bytes に入る長さ(UTF-8 で 29 バイトまで)
    static string Fit29(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        if (s.Length > 28) s = s.Substring(0, 28);
        while (s.Length > 0 && System.Text.Encoding.UTF8.GetByteCount(s) > 29) s = s.Substring(0, s.Length - 1);
        return s;
    }

    // JOIN: いま触れた HOST の攻撃の 1人用の出どころ(守りのカードの種類を決める間だけ。CardDefense.ClaimMul が読む)
    public static string TouchSoloReason { get; private set; }

    void HandleSpawn(FastBufferReader r)
    {
        var t = new Tracked();
        r.ReadValueSafe(out t.Id); r.ReadValueSafe(out byte type); t.Type = (AType)type; r.ReadValueSafe(out t.OwnerId); r.ReadValueSafe(out t.Attached);
        r.ReadValueSafe(out t.TargetPn);
        r.ReadValueSafe(out t.SpawnX); r.ReadValueSafe(out t.SpawnY); r.ReadValueSafe(out float vx); r.ReadValueSafe(out float vy); t.Velocity = new Vector2(vx, vy);
        r.ReadValueSafe(out t.StartTime);
        r.ReadValueSafe(out t.DestroyOnHit); r.ReadValueSafe(out t.NoDamage); r.ReadValueSafe(out t.SlowFactor); r.ReadValueSafe(out t.SlowDuration);
        r.ReadValueSafe(out t.Layer); r.ReadValueSafe(out t.ColKind);
        r.ReadValueSafe(out float sx); r.ReadValueSafe(out float sy); r.ReadValueSafe(out float ox); r.ReadValueSafe(out float oy);
        t.ColSize = new Vector2(sx, sy); t.ColOffset = new Vector2(ox, oy);
        r.ReadValueSafe(out FixedString32Bytes src); t.Source = src.ToString();
        r.ReadValueSafe(out byte nv); t.NVis = Mathf.Min(nv, MaxVisuals);
        for (int i = 0; i < nv; i++) { r.ReadValueSafe(out int layerId); if (i < MaxVisuals) t.VisSortingLayer[i] = layerId; }
        if (tracked.ContainsKey(t.Id)) return;

        var go = new GameObject($"NetAttack_{t.Type}_{t.Id}");
        go.transform.SetParent(Container(), false);
        go.layer = t.Layer;
        t.Puppet = go;
        t.PSrs = new SpriteRenderer[t.NVis];
        for (int i = 0; i < t.NVis; i++)
        {
            var v = new GameObject("Vis" + i);
            v.transform.SetParent(go.transform, false);
            var sr = v.AddComponent<SpriteRenderer>();
            sr.sortingLayerID = t.VisSortingLayer[i];
            sr.enabled = false;
            t.PSrs[i] = sr;
        }
        if (IsDamaging(t.Type) && (!t.NoDamage || t.SlowFactor < 1f) && t.ColKind != 0)
        {
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0f;
            if (t.ColKind == 2)
            {
                var c = go.AddComponent<CircleCollider2D>();
                c.radius = t.ColSize.x; c.offset = t.ColOffset; c.isTrigger = true;
                t.PCol = c;
            }
            else
            {
                var b = go.AddComponent<BoxCollider2D>();
                b.size = t.ColSize; b.offset = t.ColOffset; b.isTrigger = true;
                t.PCol = b;
            }
            t.PCol.enabled = false;
            var p = go.AddComponent<NetAttackPuppet>();
            p.Id = t.Id;
        }
        go.SetActive(false); // 最初の状態が届くまで出さない
        tracked[t.Id] = t;
        StatSpawnsReceived++;
        Log($"Spawn attackId={t.Id} type={t.Type} owner={t.OwnerId} attached={t.Attached} target=P{t.TargetPn} x={t.SpawnX:F1} y={t.SpawnY:F2} v=({vx:F1},{vy:F2}) t0={t.StartTime:F2} (mirror)");
    }

    void OnState(ulong sender, FastBufferReader r)
    {
        if (!NetCombat.Replica) return;
        r.ReadValueSafe(out int seed);
        r.ReadValueSafe(out double time);
        r.ReadValueSafe(out byte n);
        bool same = seed == NetRunLauncher.ActiveRunSeed;
        for (int i = 0; i < n; i++)
        {
            AState s = ReadState(r, out int id);
            s.Time = time;
            if (!same || !tracked.TryGetValue(id, out Tracked t)) continue;
            var buf = t.Buffer;
            if (buf.Count > 0 && buf[buf.Count - 1].Time >= time) continue;
            buf.Add(s);
            if (buf.Count > 6) buf.RemoveAt(0);
        }
    }

    void ReplicaLateUpdate()
    {
        if (pending.Count > 0) ProcessPending();
        NetworkManager nm = NetSession.Manager;
        double renderTime = nm.ServerTime.Time - NetCombat.InterpDelay;
        foreach (var t in tracked.Values)
        {
            if (t.Puppet == null || t.Buffer.Count == 0) continue;
            AState s = t.Buffer[t.Buffer.Count - 1];
            Vector3 pos;
            if (t.Attached)
            {
                var owner = NetCombat.Find(t.OwnerId);
                if (owner == null || owner.Go == null || !owner.Go.activeInHierarchy) { if (t.Puppet.activeSelf) t.Puppet.SetActive(false); continue; }
                Vector3 op = owner.Go.transform.position;
                pos = new Vector3(op.x + (float)s.X, op.y + s.Y, 0f);
            }
            else
            {
                double x = s.X; float y = s.Y;
                if (t.Buffer.Count >= 2 && renderTime > s.Time)
                {
                    AState p = t.Buffer[t.Buffer.Count - 2];
                    double dt = s.Time - p.Time;
                    if (dt > 0.0001 && System.Math.Abs(s.X - p.X) < 8.0)
                    {
                        double ahead = System.Math.Min(renderTime - s.Time, 0.2);
                        x += (s.X - p.X) / dt * ahead;
                        y += (float)((s.Y - p.Y) / dt * ahead);
                    }
                }
                pos = new Vector3((float)(x - FloatingOrigin.Offset), y, 0f);
            }
            bool active = (s.Flags & FActive) != 0 && !t.LocallyConsumed;
            if (t.Puppet.activeSelf != active) t.Puppet.SetActive(active);
            if (!active) continue;
            Transform tr = t.Puppet.transform;
            tr.position = pos;
            tr.rotation = Quaternion.Euler(0f, 0f, s.RotZ);
            tr.localScale = new Vector3(s.SX, s.SY, 1f);
            t.Flags = s.Flags;
            t.CurActivation = s.Activation;
            if (t.PCol != null) t.PCol.enabled = (s.Flags & FCollider) != 0;
            for (int i = 0; i < t.NVis; i++)
            {
                var v = s.Vis[i];
                SpriteRenderer sr = t.PSrs[i];
                if (sr == null) continue;
                Sprite sp = v.Enabled ? SpriteOf(v.SpriteKey) : null;
                if (v.Enabled && sp == null && v.SpriteKey != 0) sp = BossFx.Orb(); // 見つからない絵は仮の丸で出す(判定は正しい)
                sr.enabled = v.Enabled && sp != null;
                if (!sr.enabled) continue;
                sr.sprite = sp;
                sr.color = NetPlayerSnapshot.UnpackColor(v.Color);
                sr.sortingOrder = v.Order;
                Transform st = sr.transform;
                st.localPosition = new Vector3(v.PX, v.PY, 0f);
                st.localRotation = Quaternion.Euler(0f, 0f, v.Rot);
                st.localScale = new Vector3(v.SX, v.SY, 1f);
            }
        }
    }

    // JOIN: ミラーの判定が自分のプレイヤーに触れた。
    public void OnPuppetTouch(int id, Collider2D other)
    {
        if (!tracked.TryGetValue(id, out Tracked t) || t.Puppet == null) return;
        if ((t.Flags & FCollider) == 0 || t.LocallyConsumed) return;
        PlayerController pc = PlayerController.Instance;
        if (pc == null) return;
        int act = t.CurActivation % 64;
        if (!t.ClaimedActivations.Add(act)) return; // 1回の発動で当たるのは最大1回(元の各攻撃と同じ)
        StatTouches++;
        Log($"touch attackId={id} type={t.Type} act={act} owner={t.OwnerId} target=P{t.TargetPn} -> claim");
        if (t.DestroyOnHit)
        {
            // 元の弾と同じく、プレイヤーに触れたら(無敵中でも)消える。HOSTの本物も消してもらう。
            t.LocallyConsumed = true;
            t.Puppet.SetActive(false);
            using (var w = new FastBufferWriter(16, Allocator.Temp))
            {
                w.WriteValueSafe(NetRunLauncher.ActiveRunSeed);
                w.WriteValueSafe(ReqConsume);
                w.WriteValueSafe(id);
                NetStats.SendNamed(NetSession.Manager.CustomMessagingManager, MsgRequest, NetworkManager.ServerClientId, w, NetworkDelivery.ReliableSequenced);
            }
        }
        // 2026-10-11: ダメージのある攻撃の減速は HOST の確定(NetConfirmHit)で掛ける(二重に掛けない)。
        // ダメージの無い減速だけの攻撃(蜘蛛の巣など)は HOST が何も掛けないので、ここで掛ける
        if (t.NoDamage) { if (t.SlowFactor < 1f) pc.ApplyMoveSlow(t.SlowFactor, t.SlowDuration); return; }
        int sentBefore = NetMatch.Instance != null ? NetMatch.Instance.StatClaimsSent : 0;
        NetMatch.SetClaimContext(NetMatch.ClaimKind.Attack, id * 64 + act);
        TouchSoloReason = !GameManager.QaLegacyI && t.Source != null && t.Source.IndexOf(':') > 0 ? t.Source : null;
        try { pc.TakeDamage(source: $"Net{t.Type}#{id}"); }
        finally { NetMatch.ClearClaimContext(); TouchSoloReason = null; }
        bool sent = NetMatch.Instance != null && NetMatch.Instance.StatClaimsSent > sentBefore;
        if (!sent) Log($"touch attackId={id} no claim (local: invincible={pc.IsHitInvincible} reacting={pc.IsReacting} shield/lock/pending) - same as single player; why={pc.NetNoClaimReason()}");
    }

    public string DebugSummary()
    {
        var sb = new System.Text.StringBuilder();
        foreach (var kv in RegisteredByType) sb.Append(kv.Key).Append('=').Append(kv.Value).Append(' ');
        return $"tracked={tracked.Count} registered={StatRegistered} sent={StatSpawnsSent} recv={StatSpawnsReceived} touches={StatTouches} consumed={StatConsumed} [{sb.ToString().TrimEnd()}]";
    }
}

// JOIN側のミラーの判定(自分のプレイヤーに触れたらNetAttackSyncへ知らせるだけ)。
public class NetAttackPuppet : MonoBehaviour
{
    public int Id;
    void OnTriggerEnter2D(Collider2D other) => Touch(other);
    void OnTriggerStay2D(Collider2D other) => Touch(other);
    void Touch(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        PlayerController pc = PlayerController.Instance;
        if (pc == null || other.GetComponentInParent<PlayerController>() != pc) return;
        if (NetAttackSync.Instance != null) NetAttackSync.Instance.OnPuppetTouch(Id, other);
    }
}
