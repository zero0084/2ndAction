using System.Collections.Generic;
using System.Text;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

// マルチプレイPhase 2.5(2026-09-27) - プレイヤーのHP/状態/カード選択を「ネットワーク上で1つの結果」に
// するための層。敵HP(NetCombat)と同じく、プレイヤーHPの最終的な権威もHOSTに一本化する。
//
// ダメージの流れ(1Hitは必ず1Damage、二重処理しない):
//  - HOSTのプレイヤー: 既存のPlayerController.TakeDamage → GameManager.TryDamagePlayer がそのまま
//    HOST上でHPを確定する(HOST=権威)。結果の表はここから全員へ配る。
//  - JOINのプレイヤー: JOIN端末が「自分の画面で起きた当たり」(敵パペットとの接触/共有された攻撃/
//    穴・壁などの環境)を検出したら、HPは減らさずに「被弾申告」をHOSTへ送る。HOSTが検証して
//    (生存中か/無敵時間中でないか/同じ攻撃で既に当たっていないか/攻撃が実在するか)HPを確定し、
//    結果(HitResult)と最新の表を配る。JOINは確定を受け取ってから被弾リアクションを行う。
//    落下だけは位置の復帰を待てないので即座に復帰し、HPはHOSTの確定に従う。
//  - HOST上でしか判定できない範囲攻撃(落石/せり上がる結晶など)は、HOSTが相手の分身の位置で
//    直接判定して確定する(HostDamageRemoteInRange)。
//  - 回復/最大HP変更(レベルアップの全回復/カード/吸収)も、JOINは要求を送りHOSTが適用する。
//
// カード選択(レベルアップ/ボス報酬)はマルチでは世界を止めない(TimeControl.Pauseを使わない)。
// 選んでいる人の端末にだけUIが出て、その人の IsChoosingCard がHOSTへ伝わる。ボス報酬は
// ボスのラストヒットを取った人(RewardRecipient)の端末にだけ出る。
[DefaultExecutionOrder(1160)]
public partial class NetMatch : MonoBehaviour
{
    public static NetMatch Instance { get; private set; }

    const string MsgToHost = "OMM.MatchReq";     // JOIN→HOST(Reliable)
    const string MsgToClients = "OMM.MatchSync"; // HOST→JOIN(Reliable)

    const byte ReqHello = 1, ReqClaim = 2, ReqHeal = 3, ReqSetMax = 4, ReqChoosing = 5, ReqDebugSetHp = 6, ReqRevive = 7, ReqDebugForceOut = 8;
    const byte SyncTable = 1, SyncHitResult = 2, SyncBossReward = 3, SyncRunOver = 4, SyncRevived = 5, SyncPlayerFx = 6, SyncRushReward = 7;

    public enum ClaimKind : byte { Environment = 0, EnemyContact = 1, Attack = 2 }
    public enum PState : byte { Alive = 0, Down = 1, Eliminated = 2, Out = 3, Escaped = 4 } // Escaped(2026-11-05): 脱出した(生存者/FRONT から外れる)

    public class Rec
    {
        public int Pn;
        public ulong ClientId;
        public int Hp, MaxHp;
        public PState State;
        public bool Choosing;
        public double Distance;
        public double DownDistance, DownX; public float DownY;
        public double FinalDistance;
        public int Kills, BossLastHits;
        public float InvulnUntil = -99f;
        public float PhoenixBlockUntil = -99f; // 2026-12-04 依頼H: JOIN の PHOENIX を HOST が使った直後(二重に使わない)      // HOSTの実時間
        public float ChoiceEndedAt = -99f;    // 2026-10-16: カード選択を閉じた時刻(HOSTの実時間)。閉じた直後 ChoiceExitGrace 秒は被弾しない(協力)
        public readonly Dictionary<int, float> ChoiceStartX = new Dictionary<int, float>(); // 2026-10-16 第6弾: 選び始めた時の各プレイヤーの論理 X(復帰の判断)
        public readonly HashSet<long> HitKeys = new HashSet<long>();
        public int HitsTaken, ClaimsRejected;
        public bool Known;                    // HOSTがこの人の初期HPを受け取った
        public bool ReaperReached;            // 2026-11-05 VERSUS: 死神の乱入の時に生き残っていた(REAPER BONUS)
        public float LastCatchupAt = -99f;    // 2026-11-28: 大きく遅れた人の合流補助(HOST の実時間)
        public int Catchups;                  // 確認用: 合流補助で移した回数
        public double CatchupFightId = double.NaN; // 2026-11-28 第2: ボス戦の合流で移した戦闘(関門の位置)。同じ戦闘で2回移さない
        public bool ReaperFatal;              // 2026-11-28 依頼③: 死神の攻撃で HP 0(通常の3マップ)= 復活できない脱落
        public float ChoosingSince = -99f;    // 2026-12-06: カードを選び始めた時刻(HOST の実時間)。死神の捕捉の保護は選び始めから数秒だけ
        public int FinalRank;                 // 2026-12-06 VERSUS(B 案): 脱落/切断した時に決まった順位(0 = まだ決まっていない)。版 26 で表に載る
    }

    readonly Dictionary<int, Rec> recs = new Dictionary<int, Rec>();
    public IReadOnlyDictionary<int, Rec> Records => recs;

    // ---- 設定(テスト用) ----
    // 旧テスト用フラグ(-netChoiceInvincible)。2026-09-28からカード選択中の本人は常に被弾しない
    // (選択中はその場で一時停止するため)ので、現在は判定には使っていない。
    public static bool ChoiceInvincible;

    // ---- 役割 ----
    public static bool Active => NetCombat.Authority || NetCombat.Replica;
    // JOIN: 自分のHPはHOSTが決める(ローカルで減らさず申告する)。
    public static bool ClientRoutesHp => NetCombat.Replica;

    public static bool IsPlayerActive(int pn)
    {
        if (Instance == null || !Active) return true;
        return !Instance.recs.TryGetValue(pn, out Rec r) || r.State == PState.Alive;
    }

    public static bool IsLocalAlive => IsPlayerActive(NetCombat.LocalPlayerNumber);

    // 2026-10-16 第5弾(マスター): カード選択を閉じた直後に、閉じた時に重なっていた攻撃を避けられずに受けない(落下は除く)。
    // 第6弾: 協力だけ(対戦は今までどおり選択中の保護だけ)。復帰で戻した時は、戻し終わった時から数える(NetMatch.Rejoin)。
    // 見た目の無敵(点滅)は付けない
    public const float ChoiceExitGrace = 1.0f;
    public static int ChoiceExitGraceRejects { get; private set; } // 確認用

    // カード選択中(その場で一時停止中)か。敵/ボスの狙いと被弾の対象から外すのに使う(2026-09-28)。
    public static bool IsPlayerChoosing(int pn)
    {
        if (Instance == null || !Active) return false;
        return Instance.recs.TryGetValue(pn, out Rec r) && r.Choosing && r.State == PState.Alive;
    }

    public static Rec Get(int pn) => Instance != null && Instance.recs.TryGetValue(pn, out Rec r) ? r : null;

    // 統計(自動テスト/デバッグ用)
    public int StatClaimsSent, StatClaimsAccepted, StatClaimsRejected, StatHitsConfirmed, StatHostRemoteHits;
    public readonly List<string> EventLog = new List<string>();

    bool handlersRegistered;
    NetworkManager registeredManager;
    int helloSeed;
    int claimSeq;
    float syncTimer;
    int lastSyncHash;
    bool dirty;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (Instance != null) return;
        var go = new GameObject("[NetMatch]");
        DontDestroyOnLoad(go);
        go.AddComponent<NetMatch>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => ResetForScene();
        string[] args = System.Environment.GetCommandLineArgs();
        if (Debug.isDebugBuild) foreach (string a in args) if (a == "-netChoiceInvincible") ChoiceInvincible = true; // 2026-11-14 製品版では起動引数を読まない
    }

    void ResetForScene()
    {
        recs.Clear();
        ResetBossRewardSerials(); // 2026-11-24: ランごとに番号を数え直す
        helloSeed = 0;
        EventLog.Clear();
        StatClaimsSent = StatClaimsAccepted = StatClaimsRejected = StatHitsConfirmed = StatHostRemoteHits = 0;
        OnSceneResetPhase3();
        OnSceneResetRules2();
        OnSceneResetTimeLimit();
    }

    void Log(string msg)
    {
        string line = $"[NET][PLAYER] {msg}";
        Debug.Log(line);
        if (EventLog.Count < 400) EventLog.Add(msg);
    }

    // ===================================================================== //
    // 毎フレーム
    // ===================================================================== //

    void Update()
    {
        RegisterHandlers();
        if (!Active) return;
        GameManager gm = GameManager.Instance;
        PlayerController pc = PlayerController.Instance;
        if (gm == null || pc == null || !gm.HasStarted) return;

        int local = NetCombat.LocalPlayerNumber;
        UpdateRules2(gm); // 2026-11-05: 脱出の通知・死神の乱入時間・予告
        UpdateTimeLimit(gm, pc); // 2026-12-03: VERSUS の試合時間の上限(12分)
        TickCoopShare(gm);   // 2026-11-28: 退出/切断が確定した人を分配の人数から外す
        UpdateCoopCatchup(); // 2026-11-28: 大きく遅れた人の合流補助(HOST)
        if (NetCombat.Authority)
        {
            // HOST自身の記録はHOSTのGameManagerが持つ値そのもの(HOSTが権威)。
            Rec me = GetOrCreate(local, NetworkManager.ServerClientId);
            if (!me.Known) { me.Known = true; me.Hp = gm.Lives; me.MaxHp = gm.MaxLives; dirty = true; }
            if (me.State == PState.Alive && (me.Hp != gm.Lives || me.MaxHp != gm.MaxLives)) { me.Hp = gm.Lives; me.MaxHp = gm.MaxLives; dirty = true; }
            bool choosing = gm.IsLocalNetHoldOpen; // 2026-11-24: 一時停止のメニューの間も「選択中」と同じ(自分だけ止まり、狙われない)
            if (me.Choosing != choosing) { if (!choosing) me.ChoiceEndedAt = Time.realtimeSinceStartup; else me.ChoosingSince = Time.realtimeSinceStartup; me.Choosing = choosing; dirty = true; Log($"P{local} IsChoosingCard={choosing}"); HostOnChoosingChanged(me, choosing); }
            if (me.State == PState.Alive && !DistanceFrozenByTime) me.Distance = OwnDistance(pc); // 2026-12-03: 時間切れの後は動かさない / 依頼G: VERSUS はゲームの距離(OwnDistance)
            foreach (NetPlayer p in NetPlayer.All)
            {
                if (p == null || p.IsOwner) continue;
                if (recs.TryGetValue(p.PlayerNumber, out Rec r) && r.State == PState.Alive && !DistanceFrozenByTime) r.Distance = p.RemoteDistance;
            }
            UpdatePhase3Host(gm, pc);
            syncTimer += Time.unscaledDeltaTime;
            int h = TableHash();
            if (dirty || h != lastSyncHash || syncTimer > 1f) { SendTable(); lastSyncHash = h; dirty = false; syncTimer = 0f; }
        }
        else if (NetCombat.Replica)
        {
            helloRetry -= Time.unscaledDeltaTime;
            bool acked = Get(local) != null && Get(local).Known;
            if (NetPlayer.Local != null && (helloSeed != NetRunLauncher.ActiveRunSeed || (!acked && helloRetry <= 0f)))
            {
                helloSeed = NetRunLauncher.ActiveRunSeed;
                helloRetry = 1.5f;
                SendToHost(w => { w.WriteValueSafe(ReqHello); w.WriteValueSafe(gm.Lives); w.WriteValueSafe(gm.MaxLives); });
                Log($"P{local} hello hp={gm.Lives}/{gm.MaxLives}");
            }
            bool choosing = gm.IsLocalNetHoldOpen; // 2026-11-24: 一時停止のメニューの間も「選択中」と同じ(自分だけ止まり、狙われない)
            Rec me = Get(local);
            if (me != null && me.Choosing != choosing) { me.Choosing = choosing; SendToHost(w => { w.WriteValueSafe(ReqChoosing); w.WriteValueSafe(choosing); }); Log($"P{local} IsChoosingCard={choosing}"); }
            UpdatePhase3Client(gm, pc);
        }
    }

    float helloRetry;

    Rec GetOrCreate(int pn, ulong clientId)
    {
        if (!recs.TryGetValue(pn, out Rec r))
        {
            r = new Rec { Pn = pn, ClientId = clientId, Hp = 3 * CombatScale.HpPerHeart, MaxHp = 3 * CombatScale.HpPerHeart };
            recs[pn] = r;
        }
        // 2026-10-16 修正: 「分からない(0)」で渡された時は、分かっている相手の端末の番号を上書きしない。
        // 以前は撃破の記録(HostRecordKill)が JOIN の番号を 0(= HOST 自身)で上書きしていた。生きている JOIN は申告のたびに
        // 正しい番号へ戻るが、DOWN の JOIN は何も送らないので戻らず、HOST からの知らせ(ボスの報酬/被弾の結果/復活 等)が届かなかった
        if (clientId != NetworkManager.ServerClientId || pn == NetCombat.LocalPlayerNumber) r.ClientId = clientId;
        return r;
    }

    int TableHash()
    {
        unchecked
        {
            int h = 17;
            foreach (var r in recs.Values)
                h = h * 31 + r.Pn * 7 + r.Hp * 131 + r.MaxHp * 17 + (int)r.State * 1009 + (r.Choosing ? 3 : 0) + r.Kills * 13 + r.BossLastHits * 29 + Mathf.RoundToInt((float)r.DownDistance) + Mathf.RoundToInt((float)r.FinalDistance) * 3;
            return h;
        }
    }

    // ===================================================================== //
    // 送受信
    // ===================================================================== //

    void RegisterHandlers()
    {
        NetworkManager nm = NetSession.Manager;
        bool active = NetSession.IsActive && nm != null && nm.CustomMessagingManager != null;
        if (active && (!handlersRegistered || registeredManager != nm))
        {
            nm.CustomMessagingManager.RegisterNamedMessageHandler(MsgToHost, NetStats.Counted(MsgToHost, OnToHost));
            nm.CustomMessagingManager.RegisterNamedMessageHandler(MsgToClients, NetStats.Counted(MsgToClients, OnToClient));
            handlersRegistered = true;
            registeredManager = nm;
        }
        else if (!active && handlersRegistered)
        {
            handlersRegistered = false;
            registeredManager = null;
        }
    }

    static void SendToHost(System.Action<FastBufferWriter> write)
    {
        NetworkManager nm = NetSession.Manager;
        if (nm == null || nm.CustomMessagingManager == null) return;
        using (var w = new FastBufferWriter(256, Allocator.Temp))
        {
            w.WriteValueSafe(NetRunLauncher.ActiveRunSeed);
            write(w);
            NetStats.SendNamed(nm.CustomMessagingManager, MsgToHost, NetworkManager.ServerClientId, w, NetworkDelivery.ReliableSequenced);
        }
    }

    // HOST → その人の端末: 風で押す/減速などの効果(2026-10-11 マルチ安定化。NetPlayerFx から)
    public static int StatPlayerFxSent, StatPlayerFxReceived;
    public static void SendPlayerFx(int pn, NetPlayerFx.Kind kind, float a, float b, string source)
    {
        if (Instance == null || !NetCombat.Authority) return;
        Rec rec = Get(pn);
        if (rec == null) return;
        StatPlayerFxSent++;
        Instance.Log($"PlayerFx P{pn} {kind} a={a:F2} b={b:F2} src={source} -> client {rec.ClientId}");
        SendToClients(w =>
        {
            w.WriteValueSafe(SyncPlayerFx);
            w.WriteValueSafe((byte)pn); w.WriteValueSafe((byte)kind); w.WriteValueSafe(a); w.WriteValueSafe(b);
            w.WriteValueSafe(new FixedString64Bytes(source ?? ""));
        }, rec.ClientId);
    }

    static void SendToClients(System.Action<FastBufferWriter> write, ulong onlyClient = ulong.MaxValue)
    {
        NetworkManager nm = NetSession.Manager;
        if (nm == null || nm.CustomMessagingManager == null) return;
        using (var w = new FastBufferWriter(1024, Allocator.Temp))
        {
            w.WriteValueSafe(NetRunLauncher.ActiveRunSeed);
            write(w);
            foreach (ulong clientId in nm.ConnectedClientsIds)
            {
                if (clientId == NetworkManager.ServerClientId) continue;
                if (onlyClient != ulong.MaxValue && clientId != onlyClient) continue;
                NetStats.SendNamed(nm.CustomMessagingManager, MsgToClients, clientId, w, NetworkDelivery.ReliableSequenced);
            }
        }
    }

    // 2026-11-25: 確定の時(ボスに致命の一撃/撃破)に表をすぐ送る(チーム走行距離を両方の画面でそろえる)
    public static void MarkDirty() { if (Instance != null && NetCombat.Authority) Instance.dirty = true; }

    void SendTable()
    {
        SendToClients(w =>
        {
            w.WriteValueSafe(SyncTable);
            w.WriteValueSafe((byte)recs.Count);
            foreach (var r in recs.Values) WriteRec(w, r);
            WritePhase3Header(w);
        });
    }

    static void WriteRec(FastBufferWriter w, Rec r)
    {
        w.WriteValueSafe((byte)r.Pn); w.WriteValueSafe(r.Hp); w.WriteValueSafe(r.MaxHp); w.WriteValueSafe((byte)r.State);
        w.WriteValueSafe(r.Choosing); w.WriteValueSafe(r.Distance); w.WriteValueSafe(r.DownDistance); w.WriteValueSafe(r.DownX); w.WriteValueSafe(r.DownY);
        w.WriteValueSafe(r.FinalDistance); w.WriteValueSafe(r.Kills); w.WriteValueSafe(r.BossLastHits);
        w.WriteValueSafe((byte)Mathf.Clamp(r.FinalRank, 0, 255)); // 2026-12-06 版 26
    }

    Rec ReadRec(FastBufferReader rd)
    {
        rd.ReadValueSafe(out byte pn);
        Rec r = GetOrCreate(pn, 0);
        rd.ReadValueSafe(out r.Hp); rd.ReadValueSafe(out r.MaxHp); rd.ReadValueSafe(out byte st); r.State = (PState)st;
        rd.ReadValueSafe(out bool ch);
        if (pn != NetCombat.LocalPlayerNumber) r.Choosing = ch; // 自分の選択状態は自分の端末が正
        rd.ReadValueSafe(out r.Distance); rd.ReadValueSafe(out r.DownDistance); rd.ReadValueSafe(out r.DownX); rd.ReadValueSafe(out r.DownY);
        rd.ReadValueSafe(out r.FinalDistance); rd.ReadValueSafe(out r.Kills); rd.ReadValueSafe(out r.BossLastHits);
        rd.ReadValueSafe(out byte fr); r.FinalRank = fr; // 2026-12-06 版 26
        r.Known = true;
        return r;
    }

    // ---------------- HOST: JOINからの要求 ----------------

    void OnToHost(ulong sender, FastBufferReader r)
    {
        if (!NetCombat.Authority) return;
        r.ReadValueSafe(out int seed);
        if (seed != NetRunLauncher.ActiveRunSeed) return;
        r.ReadValueSafe(out byte op);
        int pn = NetCombat.PlayerNumberOfClient(sender);
        if (pn <= 0) { Log($"message op={op} from unknown client {sender} ignored (player not spawned yet)"); return; } // helloは届くまで送り直される
        Rec rec = GetOrCreate(pn, sender);
        switch (op)
        {
            case ReqHello:
            {
                r.ReadValueSafe(out int hp); r.ReadValueSafe(out int max);
                if (!rec.Known) { rec.MaxHp = Mathf.Clamp(max, 1, NetSecurity.MaxHp); rec.Hp = Mathf.Clamp(hp, 1, rec.MaxHp); rec.Known = true; rec.State = PState.Alive; } // 2026-11-25: 上限
                Log($"P{pn} joined run hp={rec.Hp}/{rec.MaxHp}");
                dirty = true;
                break;
            }
            case ReqClaim:
            {
                r.ReadValueSafe(out int seq); r.ReadValueSafe(out byte kind); r.ReadValueSafe(out int id); r.ReadValueSafe(out bool isFall);
                r.ReadValueSafe(out float invuln); r.ReadValueSafe(out float slowF); r.ReadValueSafe(out float slowD);
                r.ReadValueSafe(out FixedString64Bytes src);
                float defMul = 1f;
                if (r.Position + sizeof(float) <= r.Length) r.ReadValueSafe(out defMul); // 2026-12-02 版 19
                byte heartFlags = 0, stakes = 0;
                if (r.Position + 2 <= r.Length) { r.ReadValueSafe(out heartFlags); r.ReadValueSafe(out stakes); } // 2026-12-04 依頼H 版 23
                float claimKmh = 0f;
                if (r.Position + sizeof(float) <= r.Length) r.ReadValueSafe(out claimKmh); // 2026-12-05 依頼I 版 24: 本人の走行速度(事故の段階。HOST が見た速さより下げられない)
                HostResolveClaim(rec, seq, (ClaimKind)kind, id, isFall, invuln, slowF, slowD, src.ToString(), defMul, heartFlags, stakes, claimKmh);
                break;
            }
            case ReqHeal:
            {
                r.ReadValueSafe(out int amount);
                if (rec.State == PState.Alive) { rec.Hp = Mathf.Min(rec.MaxHp, rec.Hp + Mathf.Clamp(amount, 0, NetSecurity.MaxHp)); dirty = true; Log($"P{pn} heal +{amount} -> hp={rec.Hp}/{rec.MaxHp}"); }
                break;
            }
            case ReqSetMax:
            {
                r.ReadValueSafe(out int max); r.ReadValueSafe(out bool restore);
                if (rec.State == PState.Alive)
                {
                    rec.MaxHp = Mathf.Clamp(max, 1, NetSecurity.MaxHp); // 2026-11-25: 上限
                    rec.Hp = restore ? rec.MaxHp : Mathf.Min(rec.Hp, rec.MaxHp);
                    dirty = true;
                    Log($"P{pn} maxHp={rec.MaxHp} restore={restore} -> hp={rec.Hp}");
                }
                break;
            }
            case ReqRejoinDone:
                OnRejoinDoneRequest(rec, r);
                break;
            case ReqChoosing:
            {
                r.ReadValueSafe(out bool ch);
                if (rec.Choosing && !ch) rec.ChoiceEndedAt = Time.realtimeSinceStartup;
                if (!rec.Choosing && ch) rec.ChoosingSince = Time.realtimeSinceStartup; // 2026-12-06
                bool changed = rec.Choosing != ch;
                rec.Choosing = ch; dirty = true;
                Log($"P{pn} IsChoosingCard={ch}");
                if (changed) HostOnChoosingChanged(rec, ch);
                break;
            }
            case ReqDebugSetHp:
            {
                r.ReadValueSafe(out int hp);
                if (!Debug.isDebugBuild) break; // テスト/デバッグ用(リリースビルドでは受け付けない)
                if (rec.State == PState.Alive) { rec.Hp = Mathf.Clamp(hp, 1, 999); rec.MaxHp = Mathf.Max(rec.MaxHp, rec.Hp); dirty = true; Log($"P{pn} debug hp={rec.Hp}"); }
                break;
            }
            case ReqDebugForceOut:
            {
                if (!Debug.isDebugBuild) break; // テスト用(リリースビルドでは受け付けない)
                HostDebugForceOut(rec);
                break;
            }
            case ReqRevive:
            {
                r.ReadValueSafe(out byte downPn);
                HostHandleReviveRequest(pn, downPn);
                break;
            }
            case ReqTimeUp: // 2026-12-03 版 20
                OnTimeUpReport(rec, r);
                break;
            case ReqEscaped:
            {
                r.ReadValueSafe(out double ed);
                HostMarkEscaped(rec, ed);
                break;
            }
        }
    }

    void HostResolveClaim(Rec rec, int seq, ClaimKind kind, int id, bool isFall, float invuln, float slowF, float slowD, string source, float defMul = 1f, byte heartFlags = 0, byte stakes = 0, float claimKmh = 0f)
    {
        float now = Time.realtimeSinceStartup;
        string reject = null;
        long key = ((long)kind << 32) | (uint)id;
        if (rec.State != PState.Alive) reject = $"not alive ({rec.State})";
        else if (TimeUpFrozen) reject = "VERSUS time up (results pending)"; // 2026-12-03
        else if (!isFall && rec.Choosing) reject = "choosing card (paused in place)";
        else if (!isFall && Mode == MultiplayerGameMode.Coop && now < rec.ChoiceEndedAt + ChoiceExitGrace) { reject = $"just closed the card choice ({now - rec.ChoiceEndedAt:F2}s ago)"; ChoiceExitGraceRejects++; }
        else if (!isFall && now < rec.InvulnUntil) reject = $"invulnerable {rec.InvulnUntil - now:F2}s";
        else if (kind != ClaimKind.Environment && rec.HitKeys.Contains(key)) reject = "same attack already hit";
        else if (kind == ClaimKind.EnemyContact)
        {
            var e = NetCombat.Find(id);
            if (e == null || e.Dead || e.Go == null) reject = $"enemy {id} not alive";
        }
        else if (kind == ClaimKind.Attack && !NetAttackSync.IsValidAttack(id, GameManager.QaLegacyI ? 0f : NetPing.RttMsOf(rec.ClientId) / 1000f)) reject = $"attack {id} unknown/expired";

        if (reject != null)
        {
            rec.ClaimsRejected++; StatClaimsRejected++;
            Log($"Damage claim P{rec.Pn} src={source} kind={kind} id={id} REJECTED: {reject}");
            SendHitResult(rec, seq, false, isFall, slowF, slowD, source);
            return;
        }
        if (kind != ClaimKind.Environment) rec.HitKeys.Add(key);
        // 2026-10-11: ダメージ量・減速は HOST が本物の攻撃から決める(JOIN の申告の値は使わない)。消える弾は読み取ってから消す
        var hi = kind == ClaimKind.Attack ? NetAttackSync.HostHitInfo(id) : default;
        int dmg = hi.Known ? hi.Damage : CombatScale.PlayerHit;
        float sf = hi.Known ? hi.SlowF : 1f, sd = hi.Known ? hi.SlowD : 0f;
        if (kind == ClaimKind.Attack) { NetAttackSync.HostNotifyHit(id, rec.Pn); NetAttackSync.ConsumeOnHit(id); }
        if (kind == ClaimKind.EnemyContact) rec.HitKeys.Remove(key); // 同じ敵への接触は無敵明けに再び当たり得る(元の挙動と同じ)
        // 2026-11-28 依頼③: 死神の攻撃か(JOIN の申告の文字ではなく、HOST の本物の攻撃の持ち主で決める)
        var ce = kind == ClaimKind.EnemyContact ? NetCombat.Find(id) : null;
        bool fromReaper = !isFall && (kind == ClaimKind.Attack ? NetAttackSync.HostIsReaperAttack(id) : ce != null && ce.Reaper != null);
        // 2026-12-05 依頼I(版 24): 量・出どころ・大型の雑魚・高火力敵を 1人用と同じに(NetHitSource)。申告の文字は使わない
        float hpMul = -1f; int extra = 0; string reason = source;
        if (!GameManager.QaLegacyI && !isFall)
        {
            if (kind == ClaimKind.Attack && hi.Known && hi.Reason != null) { reason = "HPZero:" + hi.Reason; hpMul = hi.HpMul; extra = hi.ExtraHearts; }
            else if (kind == ClaimKind.EnemyContact && ce != null && ce.Go != null)
            {
                var ci = NetHitSource.OfContact(ce.Go);
                if (ci.Known) { reason = "HPZero:" + ci.Reason; dmg = ci.Damage; hpMul = ci.HpMul; extra = ci.ExtraHearts; }
            }
        }
        float kmh = -1f;
        if (!GameManager.QaLegacyI)
        {
            var np = NetPlayer.OfNumber(rec.Pn);
            float seen = np != null ? GameManager.SpeedKmh(np.RemoteRunSpeed) : 0f;
            kmh = Mathf.Max(seen, float.IsNaN(claimKmh) ? 0f : Mathf.Clamp(claimKmh, 0f, GameManager.SpeedKmh(NetSecurity.MaxRunSpeedMps)));
        }
        ApplyHostDamage(rec, isFall, invuln, reason, dmg, fromReaper, defMul, heartFlags, stakes, hpMul, extra, kmh);
        StatClaimsAccepted++;
        SendHitResult(rec, seq, true, isFall, sf, sd, source);
    }

    public static int JoinAccidentApplied, JoinFallTiered; // 確認用(依頼I)
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // 2026-12-05 依頼I 試験用(開発版だけ): HOST が他の人の HP を決めた(番号, 出どころ, 量, 前, 後)/ 全員の HP を揃える
    public static System.Action<int, string, int, int, int> QaHostDamageEvent;
    public static void QaSetRemoteHp(int hp)
    {
        if (Instance == null || !NetCombat.Authority) return;
        foreach (var r in Instance.recs.Values)
        {
            if (r.Pn == NetCombat.LocalPlayerNumber || r.State != PState.Alive) continue;
            r.Hp = hp <= 0 ? r.MaxHp : Mathf.Clamp(hp, 1, r.MaxHp);
            r.InvulnUntil = -99f; r.HitKeys.Clear();
        }
        Instance.dirty = true; Instance.SendTable(); Instance.dirty = false;
    }
#endif
    void ApplyHostDamage(Rec rec, bool isFall, float invuln, string source, int amount = CombatScale.PlayerHit, bool fromReaper = false, float defMul = 1f, byte heartFlags = 0, byte stakes = 0,
        float hpMul = -1f, int extraHearts = 0, float accidentKmh = -1f)
    {
        float now = Time.realtimeSinceStartup;
        int before = rec.Hp;
        bool legacyI = GameManager.QaLegacyI;
        // 2026-12-05 依頼I: 距離の帯は「被弾した人の距離」で(1人用は自分の距離。以前は HOST の距離で、VERSUS で離れていると違った)
        float bandDist = legacyI ? (GameManager.Instance != null ? GameManager.Instance.MaxDistance : 0f) : Mathf.Max(0f, (float)rec.Distance);
        if (!legacyI && !isFall) { DifficultyTuning.NextAttackerHpMul = hpMul; DifficultyTuning.NextAttackerExtraHearts = extraHearts; } // 大型の雑魚/高火力敵(1人用は敵が TakeDamage の直前に書く)
        if (!isFall) amount = DifficultyTuning.Adjust(amount, source, bandDist); // 2026-11-03: 通常マップの距離の帯の被ダメージ(1人用と同じ)
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // 開発版の試験だけ(-netAutoHFix): JOIN の申告は量を持たない(HOST が出どころと距離で決める)ので、出どころ "QaHFixN<ハート>" で量を決める
        if (!isFall && source != null) { int qi = source.IndexOf("QaHFixN", System.StringComparison.Ordinal); if (qi >= 0 && qi + 7 < source.Length && char.IsDigit(source[qi + 7])) amount = (source[qi + 7] - '0') * CombatScale.HpPerHeart; }
#endif
        // 2026-12-04 依頼H(版 23): JOIN のハート単位のカード。1人用の TryDamagePlayer と同じ順(HIGH STAKES → HEAVY ARMOR → REVENGE ARMOR)。
        //  以前は HOST が掛けず、JOIN の HEAVY ARMOR / REVENGE ARMOR は効かず、HIGH STAKES は代償なしだった
        //  2026-12-05 依頼I: 落下も 1人用と同じく事故の段階と HEAVY ARMOR を通す(以前の HOST は落下を常にハート1つ)。REVENGE ARMOR は 1人用と同じく落下を外す
        if (!GameManager.QaLegacyH && (!isFall || !legacyI))
        {
            int per = CombatScale.HpPerHeart, raw = amount;
            if (!isFall && stakes > 0) amount = CardRewards.ApplyBossRiskLv(amount, source, Mathf.Min(stakes, 9));
            // 2026-12-05 依頼I: 高速時の事故(接触/障害物/壁/落下)。1人用と同じく HEAVY ARMOR の前。速さはその人の速さ
            if (!legacyI && accidentKmh >= 0f)
            {
                int a0 = amount;
                amount = AccidentDamage.Apply(amount, isFall ? "DeathY" : source, accidentKmh, bandDist);
                if (amount != a0) { JoinAccidentApplied++; if (isFall) JoinFallTiered++; Log($"P{rec.Pn} accident {(isFall ? "fall" : source)} {accidentKmh:F0}km/h {a0} -> {amount}"); }
                if (amount <= 0) { Log($"P{rec.Pn} accident -> 0 (dev -qaNoTerrain)"); return; }
            }
            if ((heartFlags & 1) != 0 && amount >= 2 * per) amount = Mathf.Max(CombatScale.PlayerHit, amount - per);
            if (!isFall && (heartFlags & 2) != 0 && amount > CombatScale.PlayerHit) amount = Mathf.Max(CombatScale.PlayerHit, amount - per);
            if (amount != raw) { JoinHeartCardsApplied++; Log($"P{rec.Pn} heart cards flags={heartFlags} stakes={stakes} {raw} -> {amount}"); }
        }
        if (!isFall) amount = CardDefense.ApplyHostClaim(amount, defMul, source); // 2026-12-02: JOIN の新しいカードの軽減(範囲は HOST が抑える: 最大 -60% / 代償 +20%)
        if (!isFall) amount = LastDungeonDamage.Apply(amount, source); // 2026-12-01: ラスダンの敵の攻撃(1人用の TryDamagePlayer と同じ。JOIN の被弾はここだけを通る)
        // 2026-12-04 依頼H: 1人用/HOST と同じく「満タンからの強い一撃(ハート2つ分以上)だけでは倒れない」(以前は JOIN だけ 1発で倒れ得た)
        if ((!isFall || !legacyI) && !GameManager.QaLegacyH && amount > CombatScale.PlayerHit && rec.Hp >= rec.MaxHp && amount >= rec.Hp) amount = Mathf.Max(CombatScale.PlayerHit, rec.Hp - CombatScale.PlayerHit);
        rec.Hp = Mathf.Max(0, rec.Hp - Mathf.Max(1, amount)); // 2026-10-11: 攻撃ごとの量(必殺技の強い一撃を含む)。以前は常にハート1つ分
        rec.HitsTaken++;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        QaHostDamageEvent?.Invoke(rec.Pn, source, amount, before, rec.Hp); // 2026-12-05 依頼I 確認用(開発版だけ。挙動は変えない)
#endif
        rec.InvulnUntil = now + Mathf.Clamp(invuln, 0.2f, 4f);
        Log($"Damage P{rec.Pn} src={source} fall={isFall} amount={amount} hp {before} -> {rec.Hp} (authority=HOST){(rec.Choosing ? " [while choosing card]" : "")}");
        if (rec.Hp <= 0 && fromReaper && ReaperNoReviveApplies) rec.ReaperFatal = true; // HP が残る被弾では付けない
        if (rec.Hp <= 0 && !rec.ReaperFatal && HostRemotePhoenix(rec, source)) { dirty = true; SendTable(); dirty = false; return; }
        if (rec.Hp <= 0) OnPlayerHpZero(rec, rec.ReaperFatal ? source + "(reaper)" : source);
        dirty = true;
        SendTable();
        dirty = false;
    }

    // 2026-12-04 依頼H(版 23): JOIN の PHOENIX。以前は HOST 自身の被弾だけ TryPhoenix を通り、JOIN は PHOENIX を持っていても DOWN/脱落した。
    //  JOIN の持っている数は NetPlayer.CardStateVar(本人が書く)。HOST が HP を戻し、本人の端末へ「使った」と知らせる(数を 0 へ・無敵・演出)
    public static int JoinPhoenixRevives, JoinHeartCardsApplied, HostJudgedShieldBlocks, HostJudgedInvincibleSkips; // 確認用
    bool HostRemotePhoenix(Rec rec, string source)
    {
        if (GameManager.QaLegacyH || rec.Pn == NetCombat.LocalPlayerNumber) return false;
        var p = NetPlayer.OfNumber(rec.Pn);
        if (p == null) return false;
        int hearts = p.CardStateVar.Value >> 2;
        float now = Time.realtimeSinceStartup;
        if (hearts <= 0 || now < rec.PhoenixBlockUntil) return false;
        rec.PhoenixBlockUntil = now + 3f; // 本人の端末が数を 0 にした知らせ(CardStateVar)が届くまでの間に二重に使わない
        rec.Hp = Mathf.Clamp(hearts * CombatScale.HpPerHeart, 1, Mathf.Max(1, rec.MaxHp));
        rec.InvulnUntil = Mathf.Max(rec.InvulnUntil, now + CardRules.PhoenixInvincibleSeconds);
        JoinPhoenixRevives++;
        Log($"P{rec.Pn} PHOENIX (JOIN's card) revived hp={rec.Hp}/{rec.MaxHp} src={source}");
        SendPlayerFx(rec.Pn, NetPlayerFx.Kind.Phoenix, hearts, 0f, source);
        return true;
    }

    // 2026-12-04 依頼H(版 23): HOST が直接決める被弾(落石 / 死神の大鎌)でも、その人のカードの無敵と Shield を守る(1人用/HOST 自身と同じ)。
    //  true = 当てない(Shield を使った時は本人の端末へ知らせ、短い無敵を付ける)
    static bool HostJudgedProtected(Rec rec, NetPlayer p, string source)
    {
        if (GameManager.QaLegacyH || p == null) return false;
        byte s = p.CardStateVar.Value;
        if ((s & 1) != 0) { HostJudgedInvincibleSkips++; return true; }
        if ((s & 2) != 0)
        {
            rec.InvulnUntil = Time.realtimeSinceStartup + 1.0f;
            HostJudgedShieldBlocks++;
            SendPlayerFx(rec.Pn, NetPlayerFx.Kind.ShieldHit, 0f, 0f, source);
            return true;
        }
        return false;
    }

    // 2026-12-05 依頼I(版 24): HOST が直接決める被弾に、その人の防御のカード(NetPlayer.DefenseVar)。以前は何も掛からなかった
    public static int HostJudgedDefenseApplied; // 確認用
    static void HostJudgedDefense(NetPlayer p, string source, out float defMul, out byte heartFlags, out byte stakes)
    {
        defMul = 1f; heartFlags = 0; stakes = 0;
        if (GameManager.QaLegacyI || p == null) return;
        GameManager.DecodeDefenseWord(p.DefenseVar.Value, source, out defMul, out heartFlags, out stakes);
        if (!Mathf.Approximately(defMul, 1f) || heartFlags != 0 || stakes != 0) HostJudgedDefenseApplied++;
    }

    void SendHitResult(Rec rec, int seq, bool accepted, bool isFall, float slowF, float slowD, string source)
    {
        SendToClients(w =>
        {
            w.WriteValueSafe(SyncHitResult);
            w.WriteValueSafe((byte)rec.Pn); w.WriteValueSafe(seq); w.WriteValueSafe(accepted); w.WriteValueSafe(isFall);
            w.WriteValueSafe(rec.Hp); w.WriteValueSafe(slowF); w.WriteValueSafe(slowD);
            w.WriteValueSafe(new FixedString64Bytes(source ?? ""));
        }, rec.ClientId);
    }

    static int hostAttackKeySeq;
    public static int NewHostAttackKey() => ++hostAttackKeySeq;

    // HOST上でしか判定できない範囲攻撃(落石など): 相手の分身の位置で判定し、HOSTが直接確定する。
    public static void HostDamageRemoteInRange(float sceneX0, float sceneX1, float sceneYMin, float sceneYMax, string source, int attackKey = 0, int amount = CombatScale.PlayerHit)
    {
        if (Instance == null || !NetCombat.Authority) return;
        foreach (NetPlayer p in NetPlayer.All)
        {
            if (p == null || p.IsOwner || p.Avatar == null) continue;
            Rec rec = Get(p.PlayerNumber);
            if (rec == null || rec.State != PState.Alive) continue;
            if (rec.Choosing) continue; // カード選択中の人は被弾しない(2026-09-28)
            if (TimeUpFrozen) continue;  // 2026-12-03: VERSUS の時間切れの後
            Vector3 pos = p.Avatar.transform.position;
            if (pos.x < sceneX0 || pos.x > sceneX1 || pos.y < sceneYMin || pos.y > sceneYMax) continue;
            float now = Time.realtimeSinceStartup;
            if (now < rec.InvulnUntil) continue;
            long key = (3L << 32) | (uint)attackKey; // HOST判定の範囲攻撃専用の番号空間
            if (attackKey != 0 && rec.HitKeys.Contains(key)) continue;
            if (attackKey != 0) rec.HitKeys.Add(key);
            if (HostJudgedProtected(rec, p, source)) continue;
            Instance.StatHostRemoteHits++;
            HostJudgedDefense(p, source, out float dm, out byte hf, out byte st);
            Instance.ApplyHostDamage(rec, false, 1.5f, source + "(host-judged)", GameManager.QaLegacyI ? CombatScale.PlayerHit : Mathf.Max(1, amount), false, dm, hf, st);
            Instance.SendHitResult(rec, -1, true, false, 1f, 0f, source);
        }
    }

    // ---------------- JOIN: HOSTからの通知 ----------------

    void OnToClient(ulong sender, FastBufferReader r)
    {
        if (sender != NetworkManager.ServerClientId) return;
        r.ReadValueSafe(out int seed);
        if (seed != NetRunLauncher.ActiveRunSeed) return;
        r.ReadValueSafe(out byte op);
        GameManager gm = GameManager.Instance;
        PlayerController pc = PlayerController.Instance;
        int local = NetCombat.LocalPlayerNumber;
        switch (op)
        {
            case SyncTable:
            {
                r.ReadValueSafe(out byte n);
                for (int i = 0; i < n; i++) ReadRec(r);
                ReadPhase3Header(r);
                Rec me = Get(local);
                if (me != null && gm != null) gm.NetApplyAuthoritativeLives(me.Hp, me.MaxHp);
                ApplyLocalStateFromTable(gm, pc);
                break;
            }
            case SyncHitResult:
            {
                r.ReadValueSafe(out byte pn); r.ReadValueSafe(out int seq); r.ReadValueSafe(out bool accepted); r.ReadValueSafe(out bool isFall);
                r.ReadValueSafe(out int hp); r.ReadValueSafe(out float slowF); r.ReadValueSafe(out float slowD);
                r.ReadValueSafe(out FixedString64Bytes src);
                if (pn != local) break;
                if (accepted)
                {
                    StatHitsConfirmed++;
                    Log($"Damage P{pn} confirmed by HOST src={src} fall={isFall} hp={hp}");
                    if (gm != null) gm.NetApplyAuthoritativeLives(hp, Get(local) != null ? Get(local).MaxHp : gm.MaxLives, fromHit: true);
                    if (pc != null && hp > 0) pc.NetConfirmHit(isFall, slowF, slowD);
                    if (seq < 0 && !isFall && !GameManager.QaLegacyI) CardDefense.ConsumeForHostJudged("HPZero:" + src.ToString()); // 2026-12-05 依頼I: HOST 判定の被弾で使い切りの軽減(AEGIS/装甲)を使う
                }
                else
                {
                    if (pc != null) pc.NetClaimRejected(seq);
                }
                break;
            }
            case SyncBossReward:
            {
                r.ReadValueSafe(out byte pn);
                r.ReadValueSafe(out int serial); // 2026-11-24(版14): 同じ報酬を2回受け取らない
                if (pn == local && gm != null)
                {
                    if (serial <= lastBossRewardSerial) { BossRewardOffersIgnored++; Log($"Boss reward offer #{serial} ignored (already received #{lastBossRewardSerial})"); break; }
                    lastBossRewardSerial = serial;
                    Log($"Boss reward offered to P{pn} (this device, #{serial})");
                    gm.NetOfferBossReward();
                }
                break;
            }
            case SyncRejoin:
                OnRejoinOrder(r);
                break;
            case SyncRushReward:
            {
                r.ReadValueSafe(out byte rpn); r.ReadValueSafe(out int serial);
                if (rpn == local && gm != null)
                {
                    bool fresh = gm.NetOfferRushReward(serial);
                    Log($"Rush completion reward serial {serial} for P{rpn} (this device) {(fresh ? "-> choice" : "-> already received, ignored")}");
                }
                break;
            }
            case SyncRunOver:
                ReadRunOver(r);
                break;
            case SyncHostClear: // 2026-11-28 依頼④
                ApplyHostClearLocal("message");
                break;
            case SyncLdFinale: case SyncLdClear: case SyncLdChoice: case SyncReaperOut: // 2026-11-28 ラスダン / 死神による脱落
                OnLastDungeonMessage(op, r);
                break;
            case SyncRevived:
            {
                r.ReadValueSafe(out byte downPn); r.ReadValueSafe(out byte donorPn);
                OnRevivedClient(downPn, donorPn);
                break;
            }
            case SyncReviveRejected:
                OnReviveRejectedClient(r);
                break;
            case SyncVersusFinal: // 2026-12-06 版 26: VERSUS で自分の順位が決まった(脱落の時点)
                OnVersusFinalClient(r);
                break;
            case SyncPlayerFx:
            {
                r.ReadValueSafe(out byte pn); r.ReadValueSafe(out byte kind); r.ReadValueSafe(out float a); r.ReadValueSafe(out float b);
                r.ReadValueSafe(out FixedString64Bytes src);
                if (pn != local) break;
                Log($"PlayerFx P{pn} {(NetPlayerFx.Kind)kind} a={a:F2} b={b:F2} src={src} (from HOST)");
                NetPlayerFx.ApplyLocal((NetPlayerFx.Kind)kind, a, b);
                StatPlayerFxReceived++;
                break;
            }
        }
    }

    // ===================================================================== //
    // この端末からの呼び出し口
    // ===================================================================== //

    // ---- 被弾の出どころ(JOINのPlayerController.TakeDamageが申告の種類として使う) ----
    // 攻撃ミラー/敵パペットの接触はTakeDamageを呼ぶ直前にセットする。セットされていなければ
    // 環境(穴/壁/障害物など、各端末に同じ地形がある物)として申告する。
    static bool ctxSet;
    static ClaimKind ctxKind;
    static int ctxId;
    public static void SetClaimContext(ClaimKind kind, int id) { ctxSet = true; ctxKind = kind; ctxId = id; }
    public static void ClearClaimContext() { ctxSet = false; }

    // JOIN: PlayerController.TakeDamageの既存の事前チェック(無敵/リアクション中/シールド等)を通った
    // 被弾を、ローカルでHPを減らさずにHOSTへ申告する。
    public static int RouteLocalDamage(bool isFall, float expectedInvuln, string source, float defMul = 1f)
    {
        ClaimKind kind = ctxSet ? ctxKind : ClaimKind.Environment;
        int id = ctxSet ? ctxId : 0;
        string desc = kind == ClaimKind.Attack ? NetAttackSync.DescribeAttack(id) : kind == ClaimKind.EnemyContact ? $"enemyId={id}" : "environment";
        if (Instance != null) Instance.Log($"Damage claim P{NetCombat.LocalPlayerNumber} src={source} kind={kind} {desc} fall={isFall} -> HOST");
        return ClaimHit(kind, id, isFall, expectedInvuln, source, 1f, 0f, defMul);
    }

    // JOIN: 被弾を申告する(HPはHOSTが確定)。戻り値=申告したか。
    public static int ClaimHit(ClaimKind kind, int id, bool isFall, float invulnSeconds, string source, float slowFactor = 1f, float slowDuration = 0f, float defMul = 1f)
    {
        if (Instance == null || !NetCombat.Replica) return -1;
        int seq = ++Instance.claimSeq;
        Instance.StatClaimsSent++;
        SendToHost(w =>
        {
            w.WriteValueSafe(ReqClaim); w.WriteValueSafe(seq); w.WriteValueSafe((byte)kind); w.WriteValueSafe(id); w.WriteValueSafe(isFall);
            w.WriteValueSafe(invulnSeconds); w.WriteValueSafe(slowFactor); w.WriteValueSafe(slowDuration);
            w.WriteValueSafe(new FixedString64Bytes(source ?? ""));
            w.WriteValueSafe(defMul); // 2026-12-02 版 19: JOIN の新しいカードの被ダメージの倍率(HOST が範囲を抑える)
            byte hf = 0, hs = 0;
            if (!isFall && GameManager.Instance != null) GameManager.Instance.NetClaimHeartCards(out hf, out hs);
            w.WriteValueSafe(hf); w.WriteValueSafe(hs); // 2026-12-04 依頼H 版 23: ハート単位のカード
            w.WriteValueSafe(PlayerController.Instance != null ? PlayerController.Instance.CurrentRunKmh : 0f); // 2026-12-05 依頼I 版 24: 事故の段階の速さ
        });
        return seq;
    }

    public static void RequestHeal(int amount)
    {
        if (!ClientRoutesHp || amount <= 0) return;
        if (GameManager.Instance != null) GameManager.Instance.NetNoteLocalHpRequest();
        SendToHost(w => { w.WriteValueSafe(ReqHeal); w.WriteValueSafe(amount); });
    }

    public static void RequestSetMax(int max, bool restoreFull)
    {
        if (!ClientRoutesHp) return;
        if (GameManager.Instance != null) GameManager.Instance.NetNoteLocalHpRequest();
        SendToHost(w => { w.WriteValueSafe(ReqSetMax); w.WriteValueSafe(max); w.WriteValueSafe(restoreFull); });
    }

    // 自動テスト用(開発ビルドのみ): 自分をその場でHP0扱いにする(カード選択中でも)。
    // 「選択中に脱落/DOWN」「最後の1人が選択中に倒れる」の競合をテストで再現するための入口。
    public static void RequestDebugForceOut()
    {
        if (Instance == null || !Active || !Debug.isDebugBuild) return;
        if (NetCombat.Authority) Instance.HostDebugForceOut(Get(NetCombat.LocalPlayerNumber));
        else SendToHost(w => w.WriteValueSafe(ReqDebugForceOut));
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // 2026-12-11 初回アップデートの試験(開発版だけ): HOST が同じフレームで複数の人を脱落させる(「同じ瞬間の脱落は距離の順」「全員同時は WIN なし」の確認)。
    //  各端末からの要求では同じフレームにそろわないため HOST で行う。遠くの人へは死神の捕捉と同じ形(SendHitResult)で知らせる
    public static int DebugHostForceOutMany(int[] pns)
    {
        if (Instance == null || !Active || !NetCombat.Authority || pns == null) return 0;
        int n = 0;
        foreach (int pn in pns)
        {
            Rec rec = Get(pn);
            if (rec == null || rec.State != PState.Alive) continue;
            if (pn == NetCombat.LocalPlayerNumber) { Instance.HostDebugForceOut(rec); n++; continue; }
            Instance.Log($"P{rec.Pn} debug FORCE OUT (host, same frame)");
            rec.Hp = 0;
            Instance.SendHitResult(rec, -1, true, false, 1f, 0f, "DebugForceOutMany");
            Instance.OnPlayerHpZero(rec, "DebugForceOutMany");
            n++;
        }
        Instance.dirty = true;
        Instance.SendTable();
        return n;
    }
#endif

    void HostDebugForceOut(Rec rec)
    {
        if (rec == null || rec.State != PState.Alive) return;
        Log($"P{rec.Pn} debug FORCE OUT (choosing={rec.Choosing})");
        rec.Hp = 0;
        if (rec.Pn == NetCombat.LocalPlayerNumber && GameManager.Instance != null) GameManager.Instance.NetSetLocalLives(0);
        OnPlayerHpZero(rec, "DebugForceOut");
        dirty = true;
    }

    public static void RequestDebugSetHp(int hp)
    {
        if (!ClientRoutesHp) return;
        if (GameManager.Instance != null) GameManager.Instance.NetNoteLocalHpRequest();
        SendToHost(w => { w.WriteValueSafe(ReqDebugSetHp); w.WriteValueSafe(hp); });
    }

    // HOST: HOST自身がHPを変えた(被弾/回復)ことを記録へ反映する(Updateでも同期されるが即時に配る)。
    public static void HostLocalHpChanged(string reason)
    {
        if (Instance == null || !NetCombat.Authority) return;
        GameManager gm = GameManager.Instance;
        if (gm == null) return;
        Rec me = Instance.GetOrCreate(NetCombat.LocalPlayerNumber, NetworkManager.ServerClientId);
        if (me.State != PState.Alive) return;
        int before = me.Hp;
        me.Known = true; me.Hp = gm.Lives; me.MaxHp = gm.MaxLives;
        if (before != me.Hp)
        {
            me.HitsTaken += before > me.Hp ? 1 : 0;
            Instance.Log($"Damage P{me.Pn} src={reason} hp {before} -> {me.Hp} (authority=HOST, local){(me.Choosing ? " [while choosing card]" : "")}");
        }
        Instance.dirty = true;
    }

    // HOST: HOST自身のHPが0になった。trueなら(Phase 3のダウン/脱落として)既存のRun終了を行わない。
    public static bool HostLocalHpZero(string reason, bool fromReaper = false)
    {
        if (Instance == null || !NetCombat.Authority) return false;
        Rec me = Instance.GetOrCreate(NetCombat.LocalPlayerNumber, NetworkManager.ServerClientId);
        if (me.State != PState.Alive) return me.State == PState.Down || me.State == PState.Eliminated;
        me.Hp = 0;
        if (fromReaper && ReaperNoReviveApplies) me.ReaperFatal = true;
        Instance.OnPlayerHpZero(me, reason);
        Instance.dirty = true;
        Instance.SendTable();
        return me.State == PState.Down || me.State == PState.Eliminated;
    }

    // HOST: ボス報酬のカード選択を受け取る人(ラストヒットの本人)へ知らせる。
    public static void SendBossRewardOffer(int pn)
    {
        if (Instance == null || !NetCombat.Authority) return;
        Rec rec = Get(pn);
        Instance.Log($"Boss reward recipient = P{pn}");
        if (rec == null) return;
        int serial = ++bossRewardSerialSent;
        SendToClients(w => { w.WriteValueSafe(SyncBossReward); w.WriteValueSafe((byte)pn); w.WriteValueSafe(serial); }, rec.ClientId);
    }
    // 2026-11-24: ボス報酬の知らせの番号(HOST が送るたびに +1。受け取る側は前と同じか古い番号を捨てる)。ランごとに NetMatch が作り直される
    static int bossRewardSerialSent, lastBossRewardSerial;
    public static int BossRewardOffersIgnored { get; private set; } // 確認用
    public static void ResetBossRewardSerials() { bossRewardSerialSent = 0; lastBossRewardSerial = 0; }

    // 2026-10-16 第5弾(マスター): 協力の各マップのラッシュの完走報酬は、完走した時にランへ参加している人(DOWN の人も)が1回ずつ選ぶ。
    // HOST が参加者全員へ(自分以外)知らせる。serial = そのランのラッシュの番号(受け取る側は同じ番号を2回受け取らない)。戻り値 = 送った人数
    public static int SendRushRewardOffers(int serial)
    {
        if (Instance == null || !NetCombat.Authority) return 0;
        int sent = 0;
        foreach (var rec in Instance.recs.Values)
        {
            if (rec == null || rec.Pn == NetCombat.LocalPlayerNumber) continue;
            if (rec.State != PState.Alive && rec.State != PState.Down) continue; // 抜けた人/脱落した人には出さない
            byte pn = (byte)rec.Pn;
            SendToClients(w => { w.WriteValueSafe(SyncRushReward); w.WriteValueSafe(pn); w.WriteValueSafe(serial); }, rec.ClientId);
            sent++;
            Instance.Log($"Rush completion reward offered to P{rec.Pn} ({rec.State}) serial {serial}");
        }
        return sent;
    }
    // この端末の人がランへ参加中か(生きている / DOWN)
    public static bool LocalParticipating()
    {
        var me = Get(NetCombat.LocalPlayerNumber);
        return me == null || me.State == PState.Alive || me.State == PState.Down;
    }

    // HOST: 撃破の記録(Kill数/ボスのラストヒット数)。
    public static void HostRecordKill(int pn, bool boss)
    {
        if (Instance == null || !NetCombat.Authority || pn <= 0) return;
        Rec rec = Instance.GetOrCreate(pn, pn == NetCombat.LocalPlayerNumber ? NetworkManager.ServerClientId : 0);
        if (boss) rec.BossLastHits++; else rec.Kills++;
        Instance.dirty = true;
    }

    // ===================================================================== //
    // HP 0 の扱い(Phase 2.5の既定: その人のRunだけが終わる。Phase 3のルールで上書き)
    // ===================================================================== //

    void OnPlayerHpZero(Rec rec, string source)
    {
        if (HandleHpZeroPhase3(rec, source)) return;
        rec.State = PState.Out;
        rec.FinalDistance = rec.Distance;
        Log($"P{rec.Pn} HP 0 -> Out (src={source}) distance={rec.Distance:F1}");
    }

    void ApplyLocalStateFromTable(GameManager gm, PlayerController pc)
    {
        if (ApplyLocalStatePhase3(gm, pc)) return;
        Rec me = Get(NetCombat.LocalPlayerNumber);
        if (me != null && me.State == PState.Out && gm != null && !gm.IsGameOver) gm.NetForceGameOver("HP0(HOST)");
    }

    public string DebugDescribe()
    {
        var sb = new StringBuilder();
        foreach (var r in recs.Values)
            sb.Append($"P{r.Pn}:hp={r.Hp}/{r.MaxHp},{r.State}{(r.Choosing ? ",choosing" : "")},d={r.Distance:F0} ");
        return sb.ToString();
    }
}
