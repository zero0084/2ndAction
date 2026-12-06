using System.Collections;
using UnityEngine;

// 死神三姉妹の共通部分(2026-09-29)。旧GrimReaperController(1体の死神)の置き換え。
// 構造: ReaperBase ├ ReaperEldest(長女/荒野街道/歩く) ├ ReaperSecond(次女/自然洞窟/低空浮遊) └ ReaperYoungest(三女/天空回廊/スキップ)
// それぞれ独立したPrefab(Resources/Reapers/ReaperEldest.prefab 等)。今回は100,000m以降の「追跡モード」だけを持つ。
// 将来のラストダンジョン(三人同時の通常ボス)は、このクラスにモードを足して各サブクラスへ戦闘AIを書く想定
// (UpdateCombatの入口だけ用意してある)。
//
// 追跡(HOST/シングルのみ。JOINのパペットはNetCombatが位置を配り、このコンポーネントは止まる):
//  ・死神の位置は自分の論理X(FloatingOriginの影響を受けない)で持ち、毎フレーム自分の速さで進める。プレイヤーの位置に貼り付けない。
//  ・自分の速さ = プレイヤーの実際の速さを「遅れて」なぞった速さ(加速には遅く、減速には速く追従)
//                + じわじわ詰める速さ(登場からの時間で少しずつ増える)
//                + 再追跡(画面左端より後ろへ下がって一定時間たつと、落ち着く位置までの残り距離に比例した速さで戻る)
//    → 急加速すると一時的に引き離せる(画面外へ出ることもある)が、数秒すると滑らかに画面左へ戻ってきて、また詰めてくる。
//  ・距離の基準は画面(カメラ): 「プレイヤーから画面左端までの距離」に対する割合で、落ち着く位置/引き離された判定を決める。
//  ・瞬間移動はしない(ワープ/原点移動は同じ量だけずらす、標的の切り替えは今の位置のまま追い直す)。
//  ・歩き/浮遊/スキップのアニメーションは速さと無関係(ReaperAnimator)。
//  ・捕捉: 距離がcaptureGap以下 → 予告 → 大鎌(既存のBossHitbox)。シングルは一撃でRun終了(既存のGameOver処理)。
//    マルチは既存どおり大鎌の被弾(HOSTのHP表/JOINの被弾申告)で、CO-OPのダウン/VERSUSの脱落は既存の仕組みに任せる。
public abstract class ReaperBase : MonoBehaviour
{
    public ReaperSisterData data;
    public enum Phase { Waiting, Appear, Chase, Captured }

    // ---- 状態(デバッグ/自動テスト用) ----
    public Phase CurrentPhase { get; private set; } = Phase.Waiting;
    public float Gap { get; private set; }               // プレイヤーとの距離(m)
    public float LeftEdgeGap { get; private set; }       // プレイヤーから画面左端までの距離(m)
    public float FollowSpeed { get; private set; }       // 追従している速さ(m/s)
    public float ReaperSpeed { get; private set; }       // 死神自身の速さ(m/s)
    public float PlayerSpeed { get; private set; }       // 測ったプレイヤーの速さ(m/s)
    public float Reacquire { get; private set; }         // 再追跡の強さ(0..1)
    public bool Stunned { get; private set; }            // プレイヤーが被弾で止まっている
    public bool OffScreen => Gap > LeftEdgeGap + 0.6f;
    public int Strikes { get; private set; }
    public int Reappears { get; private set; }            // 標的が後ろへ戻って現れ直した回数
    public float SinceSpawn { get; private set; }
    public static ReaperBase Active { get; private set; }
    // 自動テスト用: trueの間は捕捉の一撃でRunを終えない(追跡の挙動だけを測る)。通常は常にfalse。
    public static bool DebugNoReap;

    protected Transform player;
    protected Transform visual;
    protected ReaperAnimator anim;
    BossHitbox scythe;
    BossTelegraphMarker scytheMark;
    double reaperX, lastPlayerX;
    bool haveLast;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    float devChaseLogAt;
#endif
    float escapedTimer, groundY, rootY, nextStrike;
    bool groundKnown, striking;

    public void NetSetTarget(Transform t)
    {
        if (t == null || t == player) return;
        player = t;
        haveLast = false; // 今の位置のまま、新しい標的を追い直す(ワープしない)
        predOn = false; predCruise = 0f; RemoteStale = false;
        fwdExtra = 0f;
    }

    // 2026-12-05 依頼L: 追っている相手が他の端末の人なら、その人の端末が送ってくる巡航の速さ(走っている時だけ)
    bool TryRemoteCruise(out float v)
    {
        v = 0f;
        if (player == null || !NetRunLauncher.IsMultiplayerRun) return false;
        float now = Time.realtimeSinceStartup;
        foreach (var p in NetPlayer.All)
        {
            if (p == null || p.IsOwner || p.Avatar == null || p.Avatar.transform != player) continue;
            if (!p.IsRunningRemote(now)) return false;
            // 2026-12-05 エステルの追加検証 5: 走っているのに巡航 0 が届いた(偽り/異常)時も、従来の粗い分身の動きへ戻さない。
            //  巡航が実際より低くても、実際の移動との差は上乗せの平均(fwdExtra)が拾う(-netAutoReaperLLie 0 で以前は届かなかった)
            v = Mathf.Max(0f, p.RemoteRunSpeed);
            return true;
        }
        return false;
    }

    // 2026-12-05 依頼L(位置同期の一時停止): 他の端末の人の位置が StaleAfter 秒以上届いていない間は、分身が止まって見えても
    //  「最後に届いた巡航で走り続けている」とみなして予測の位置を追う。修正前は、止まった分身を「被弾で止まった」と見て死神が減速し、
    //  再開時に分身の補間が後ろへ戻る(外挿の行き過ぎの戻し)のを「後ろへ戻った」と見て画面左端の外から出直していた
    //  (試験 mp_stall: 8 秒ごとに 1.5 秒止めると 100km/h でも 20 秒で一度も届かなかった)。
    //  届いていない間は大鎌を振らない(予測の位置で被弾を確定しない)。届き始めてから ResumeBlend 秒は予測と分身の前の方を使う。
    //  StaleMax 秒を超えて届かない時は従来どおり(分身の位置だけ)
    const float StaleAfter = 0.25f, StaleMax = 3f, ResumeBlend = 0.75f;
    double predPx; bool predOn; float predCruise, resumeLeft;
    public bool RemoteStale { get; private set; }
    NetPlayer TargetNetPlayer()
    {
        if (player == null || !NetRunLauncher.IsMultiplayerRun) return null;
        foreach (var p in NetPlayer.All) if (p != null && !p.IsOwner && p.Avatar != null && p.Avatar.transform == player) return p;
        return null;
    }
    double PredictRemote(double px, float dt)
    {
        RemoteStale = false;
        var np = LegacyCruiseBasis ? null : TargetNetPlayer();
        if (np == null) { predOn = false; return px; }
        float age = Time.realtimeSinceStartup - np.LastSnapshotRealtime;
        if (age < StaleAfter)
        {
            // 予測に使う速さ = 届いた巡航と、実際の動きから見た速さ(巡航+上乗せの平均)の大きい方(巡航を偽っても予測が止まらない)
            if (np.IsRunningRemote(Time.realtimeSinceStartup)) { float pv = Mathf.Max(np.RemoteRunSpeed, RemoteBasis && !Stunned ? PlayerSpeed : 0f); if (pv > 0.01f) predCruise = pv; }
            if (!predOn) return px;
            predPx += predCruise * dt;
            resumeLeft -= dt;
            if (resumeLeft <= 0f || px >= predPx) { predOn = false; return px; }
            return System.Math.Max(px, predPx);
        }
        if (age < StaleMax && predCruise > 0.01f && haveLast && CurrentPhase != Phase.Waiting)
        {
            if (!predOn) { predOn = true; predPx = System.Math.Max(px, lastPlayerX); }
            else predPx += predCruise * dt;
            resumeLeft = ResumeBlend;
            RemoteStale = true;
            return predPx;
        }
        predOn = false;
        return px;
    }

    // 2026-12-05 依頼L: 走行以外の前進(踏み込み/突進/走行に入らない加速)の平均(m/s)。符号付きで平均し、基準へは正の分だけ足す
    float fwdExtra;
    public float ForwardExtra => fwdExtra;
    public bool RemoteBasis { get; private set; } // 確認用: 他の端末の人を「送られてきた巡航+上乗せ」で追っている
    const float ForwardExtraAvgTime = 1.5f; // 平均の時間(加速への追従の遅れ accelFollowTime と同じ)
    const float ForwardJumpIgnore = 15f;    // 1 フレームでこれ以上(巡航の分を除く)前へ飛んだら位置の置き直しとみなして数えない
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // 開発版の試験だけ: true で修正前の基準(巡航の速さだけ)に戻す(修正前後の比較用、-rpLegacy / -netAutoReaperLLegacy)
    public static bool LegacyCruiseBasis;
#else
    const bool LegacyCruiseBasis = false;
#endif

    // ===================================================================== //
    // 出現
    // ===================================================================== //
    public static string PrefabNameFor(string stageId) =>
        stageId == "natural_cave" ? "ReaperSecond" : stageId == "sky_corridor" ? "ReaperYoungest" : "ReaperEldest";

    // 担当ステージの姉妹を出す(Prefab: Resources/Reapers/<名前>)。Prefabが無ければ既存の死神の絵で仮に組む。
    public static ReaperBase Spawn(string stageId, Transform player, Sprite fallbackSprite, Vector3 nearPos)
    {
        string name = PrefabNameFor(stageId);
        GameObject go;
        var prefab = Resources.Load<GameObject>("Reapers/" + name);
        if (prefab != null) go = Instantiate(prefab, nearPos, Quaternion.identity);
        else
        {
            go = new GameObject(name);
            go.transform.position = nearPos;
            switch (name)
            {
                case "ReaperSecond": go.AddComponent<ReaperSecond>(); break;
                case "ReaperYoungest": go.AddComponent<ReaperYoungest>(); break;
                default: go.AddComponent<ReaperEldest>(); break;
            }
        }
        go.name = name;
        var r = go.GetComponent<ReaperBase>();
        if (r.data == null) r.data = Resources.Load<ReaperSisterData>("Reapers/" + name + "Data");
        if (r.data == null) r.data = ScriptableObject.CreateInstance<ReaperSisterData>();
        r.player = player != null ? player : (PlayerController.Instance != null ? PlayerController.Instance.transform : null);
        r.Build(fallbackSprite);
        Active = r;
        // 進行(2026-10-01): 死神三姉妹と「遭遇」した記録(倒したかどうかは問わない。この後死んでも残る)
        ProgressStats.MarkReaperMet(name == "ReaperSecond" ? ReaperSister.Second : name == "ReaperYoungest" ? ReaperSister.Youngest : ReaperSister.Eldest);
        UnlockRules.OnReaperMet(stageId); // 2026-10-07: マップ別の遭遇(ラスダンの解放条件)
        // マルチ: HOSTでは共有ボスとして登録(JOINのパペットはNetCombat側でこのAIを止める)。
        NetCombat.OnBossInit(r);
        return r;
    }

    void Build(Sprite fallbackSprite)
    {
        visual = transform.Find("Visual");
        if (visual == null)
        {
            visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);
        }
        anim = GetComponent<ReaperAnimator>();
        if (anim == null) anim = gameObject.AddComponent<ReaperAnimator>();
        anim.Setup(data, visual, fallbackSprite, MotionOf());

        var ch = data.chase;
        Vector2 sc = new Vector2(ch.captureGap * 0.85f, 1.0f), ss = new Vector2(2.8f, 2.6f);
        scythe = BossHitbox.Create(transform, BossFx.Slash(), new Color(0.8f, 0.45f, 0.95f, 0.95f), "ReaperScythe", RenderOrder.Boss + 1);
        scythe.Configure(sc, ss);
        // シングルは一撃で終わり(下のReap)。大鎌の判定そのものは見た目だけ(二重に被弾させない)。
        // 2026-12-06 マスター依頼: マルチもシングルと同じく捕まったら終わり(HOST が NetMatch.HostReaperCapture で脱落を確定)→ 大鎌は見た目だけ
        //  (開発版の -vsLegacyRules の時だけ前の決まり = 大鎌が普通の被弾)
        if (ch.captureLethalSolo && (!NetRunLauncher.IsMultiplayerRun || !NetMatch.LegacyVersusRules)) scythe.damagesPlayer = false;
        scytheMark = BossTelegraphMarker.Create(transform, RenderOrder.Boss - 1);
        scytheMark.Configure(sc, ss);
    }

    protected abstract ReaperMotion MotionOf();

    // 足元の高さ(浮遊の高さは種類ごと。上下のゆれ/跳ねる動きはReaperAnimatorが見た目だけに付ける)
    protected virtual float BaseHeight => 0f;

    // 将来の戦闘AI用(今回は使わない)。
    protected virtual void UpdateCombat(float dt) { }

    void OnEnable() { FloatingOrigin.Warped += OnWarped; }
    void OnDisable() { FloatingOrigin.Warped -= OnWarped; }
    void OnDestroy() { if (Active == this) Active = null; }

    // Runが終わった(死亡/正常終了/帰還): 追跡・大鎌の予告と判定・攻撃のCoroutineを止める(2026-10-01)。
    // 死亡後に大鎌が当たり続けて死亡処理をもう一度起こす、を無くす。見た目はその場に残す。
    public bool RunEnded { get; private set; }
    public static void StopAllForRunEnd()
    {
        foreach (var r in FindObjectsByType<ReaperBase>(FindObjectsSortMode.None)) r.StopForRunEnd();
        ReaperBullet.ClearAll(); // 2026-10-20: 三姉妹の正式戦の弾も残さない
    }
    void StopForRunEnd()
    {
        if (RunEnded) return;
        RunEnded = true;
        StopAllCoroutines();
        striking = false;
        if (scytheMark != null) scytheMark.Hide();
        if (anim != null) anim.SetStrikeWindup(false);
        if (scythe != null) { scythe.damagesPlayer = false; scythe.gameObject.SetActive(false); }
        foreach (var c in GetComponentsInChildren<Collider2D>()) c.enabled = false;
        FreezeDiagnostics.LogEvent($"[Reaper] {(data != null ? data.sister.ToString() : name)} stopped (run ended) phase={CurrentPhase} strikes={Strikes}");
    }
    void OnWarped(float d) { reaperX += d; lastPlayerX += d; predPx += d; }

    // ===================================================================== //
    // 追跡
    // ===================================================================== //
    void Update()
    {
        if (player == null || data == null || RunEnded) return;
        var gm = GameManager.Instance;
        if (gm != null && (!gm.HasStarted || gm.IsGameOver)) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        var ch = data.chase;
        double px = player.position.x + FloatingOrigin.Offset;
        px = PredictRemote(px, dt); // 他の端末の人の位置が届いていない間だけ予測(上の説明)
        LeftEdgeGap = MeasureLeftEdgeGap();
        // 2026-10-29: 通常のボス戦の間は戦闘範囲の外(画面左端の外)へ退避し、追跡を一時停止する(登場からの時間=詰める速さの強化も進めない)
        if (haveLast && BossFightHolds()) { UpdateRetreat(px, dt); return; }
        if (Retreated && UpdateReturn(px, dt)) return;
        SinceSpawn += dt;
        if (!haveLast)
        {
            // 初回/標的の切り替え: まだ位置が無ければ画面左端の外側に置く。標的を替えた時は今の位置のまま。
            if (CurrentPhase == Phase.Waiting)
            {
                reaperX = px - (LeftEdgeGap + ch.appearOffscreenMargin);
                FollowSpeed = PlayerController.Instance != null ? PlayerController.Instance.CurrentAutoRunSpeed : 0f;
            }
            // 2026-12-06(マルチの即脱落の不具合の修正): 標的を替えた時(1人を捕まえた後など)、新しい標的が死神より後ろ/同じ位置、
            //  または画面の外より遠く後ろなら、その人の画面の左端の外から現れ直す(出現の流れをもう一度)。
            //  修正前は今の位置のまま追い直したため、約 600m 後ろの人を「距離の差が負 = 届いた」とみなして 1.8 秒後に捕まえていた(real5)
            else if (CurrentPhase == Phase.Captured || reaperX > px - ch.captureGap || px - reaperX > LeftEdgeGap + ch.appearOffscreenMargin + 5f)
            {
                double before = px - reaperX;
                reaperX = px - (LeftEdgeGap + ch.appearOffscreenMargin);
                CurrentPhase = Phase.Appear;
                escapedTimer = 0f;
                Reappears++;
                anim.Reappear();
                FreezeDiagnostics.LogEvent($"[Reaper] {data.sister} new target (gap {before:F1}m) -> reappear from the left");
            }
            lastPlayerX = px;
            haveLast = true;
        }
        // 標的が安全地点への復帰などで大きく後ろへ戻った: 死神を一緒に引き戻す(=瞬間移動)代わりに、
        // いったん姿を消して画面左端の外から現れ直す(出現の流れをもう一度)。
        if (CurrentPhase != Phase.Waiting && px - lastPlayerX < -ch.reappearBackDistance && reaperX > px - LeftEdgeGap)
        {
            reaperX = px - (LeftEdgeGap + ch.appearOffscreenMargin);
            CurrentPhase = Phase.Appear;
            escapedTimer = 0f;
            Reappears++;
            anim.Reappear();
            FreezeDiagnostics.LogEvent($"[Reaper] {data.sister} target moved back {px - lastPlayerX:F1}m -> reappear from the left");
        }
        double moved = px - lastPlayerX;
        float actual = Mathf.Clamp((float)(moved / dt), 0f, 600f); // 実際の移動(ノックバック/復帰で後ろへ戻る分は0)
        lastPlayerX = px;
        // 追う速さの基準: 自分の端末のプレイヤーなら「巡航の走行速度」(被弾の停止/ノックバック/復帰の移動を含まない)。
        // 他の端末のプレイヤーは実際の移動から測る(急に遅くなったら被弾で止まったとみなす)。
        var localPc = PlayerController.Instance;
        bool local = localPc != null && player == localPc.transform;
        float cruise = local ? localPc.CurrentAutoRunSpeed : actual;
        // 被弾で止まっている間: 追従の速さはそのまま保ち(止まった分だけ遅れて再加速で置いていかれる、を防ぐ)、
        // 死神は「プレイヤーの実際の速さ+stunCloseSpeed」で詰める(高速でも被弾1回で一気に捕まらない)。
        Stunned = local ? localPc.IsReacting : (FollowSpeed > 3f && actual < FollowSpeed * 0.35f);
        // 2026-12-05 依頼L: 自分の端末のプレイヤーは、走行以外で前へ進んだ分(攻撃の踏み込み・突進・吸血鬼の Blood Rush・
        //  DIVE BOOST / FINAL DRIVE 等の CurrentAutoRunSpeed に入らない加速)の 1.5 秒の平均を、追従(FollowSpeed)の後で死神の速さへ足す
        //  (追従の加速/減速の遅れが違うため、先に足すと揺れる上乗せが低めに均されて約 0.4m/s 遅れ続けた = 試験 solo_fix1)。
        //  修正前は巡航だけを追っていたため、前攻撃を続けると死神が画面左端あたりに留まり、一度も届かなかった(全キャラ)。
        //  平均なので一度の突進では引き離せる(数秒で戻る)。巡航より遅い分は引かない(止まる技で死神が急に迫らない)。
        //  1 フレームで巡航より ForwardJumpIgnore m 以上前へ飛んだ分(復帰/位置の置き直し)は数えない。
        //  他の端末の人(HOST から見た JOIN)も同じ基準にする: 本人の端末が送ってくる巡航(NetPlayer.RemoteRunSpeed = その人の
        //  CurrentAutoRunSpeed)+ 同じ上乗せの平均。修正前は分身の 1 フレームごとの移動(通信で粗い)をそのまま追従へ入れていたため、
        //  加速/減速の遅れの違いで低めに均され、900km/h では JOIN がただ走るだけで捕まらなかった(mp_chk3)。巡航が届いていない時は従来どおり
        float extraNow = 0f;
        float remoteCruise = 0f;
        bool remoteBase = !local && !LegacyCruiseBasis && TryRemoteCruise(out remoteCruise);
        if (remoteBase) cruise = remoteCruise;
        if ((local || remoteBase) && !LegacyCruiseBasis)
        {
            float excess = (float)moved - cruise * dt;
            if (!Stunned && excess < ForwardJumpIgnore)
                fwdExtra += (excess / dt - fwdExtra) * (1f - Mathf.Exp(-dt / ForwardExtraAvgTime));
            extraNow = Mathf.Max(0f, fwdExtra);
        }
        else fwdExtra = 0f;
        RemoteBasis = remoteBase;
        PlayerSpeed = Stunned ? actual : cruise + extraNow;
        if (!Stunned)
        {
            float tau = cruise > FollowSpeed ? ch.accelFollowTime : ch.decelFollowTime;
            FollowSpeed += (cruise - FollowSpeed) * (1f - Mathf.Exp(-dt / Mathf.Max(0.01f, tau)));
        }

        Gap = (float)(px - reaperX);
        float target = LeftEdgeGap * ch.targetScreenFraction;
        float escapeLine = LeftEdgeGap * ch.escapeScreenFraction;
        float approach = 0f, catchup = 0f;

        switch (CurrentPhase)
        {
            case Phase.Waiting:
                // 既存の死神の開始(BGM/警告)の後、少し間を置いてから姿を見せ始める
                approach = 0f;
                if (SinceSpawn >= ch.appearDelay) { CurrentPhase = Phase.Appear; anim.BeginAppear(); ReaperAppearFx.Play(); }
                break;
            case Phase.Appear:
                // 画面左端の外から、ゆっくり落ち着く位置まで(遠く離れていれば、まず画面左端の外まで再追跡と同じ要領で追いつく)
                approach = ch.appearApproachSpeed + Mathf.Min(ch.maxCatchupSpeed, ch.reacquireStrength * Mathf.Max(0f, Gap - (LeftEdgeGap + ch.appearOffscreenMargin)));
                if (Gap <= target) CurrentPhase = Phase.Chase;
                break;
            default:
                approach = ch.closeSpeed * (1f + ch.closeSpeedGrowthPerMinute * SinceSpawn / 60f);
                if (Gap > escapeLine) escapedTimer += dt;
                else escapedTimer = Mathf.Max(0f, escapedTimer - dt * 2f);
                float r = Mathf.Clamp01((escapedTimer - ch.reacquireDelay) / Mathf.Max(0.01f, ch.reacquireRampTime));
                if (Gap > ch.hardLeashDistance) r = 1f;
                Reacquire = r;
                catchup = Mathf.Min(ch.maxCatchupSpeed, r * ch.reacquireStrength * Mathf.Max(0f, Gap - target));
                break;
        }

        ReaperSpeed = Stunned && CurrentPhase != Phase.Waiting ? actual + ch.stunCloseSpeed : FollowSpeed + extraNow + approach + catchup;
        double xBeforeMove = reaperX;
        reaperX += ReaperSpeed * dt;
        // プレイヤーを追い越さない(捕捉の距離で止まる)。ノックバックでプレイヤーが少し下がった時は、一気に引き戻さず
        // ゆっくり下がる(1フレームで後ろへ跳ぶ=瞬間移動に見せない。その間は捕捉の距離の内側でも捕捉扱い)。
        double minX = px - ch.captureGap;
        if (reaperX > minX) reaperX = System.Math.Min(reaperX, System.Math.Max(minX, xBeforeMove - 20.0 * dt));
        Gap = (float)(px - reaperX);
        if (CurrentPhase == Phase.Chase || CurrentPhase == Phase.Captured)
            CurrentPhase = Gap <= ch.captureGap + 0.05f ? Phase.Captured : Phase.Chase;

        // 高さ: 足元の地面(穴の上では直前の地面の高さのまま歩く/浮く)をなめらかに追う
        float x = (float)(reaperX - FloatingOrigin.Offset);
        float? h = TerrainManager.Instance != null ? TerrainManager.Instance.GetHeightAt(x) : null;
        if (h.HasValue) { groundY = h.Value; if (!groundKnown) { rootY = groundY; groundKnown = true; } }
        else if (!groundKnown) { groundY = player.position.y; rootY = groundY; groundKnown = true; }
        rootY = Mathf.Lerp(rootY, groundY + BaseHeight, 1f - Mathf.Exp(-dt * 10f));
        transform.position = new Vector3(x, rootY, 0f);

        if (CurrentPhase == Phase.Captured && !striking && !RemoteStale && Time.time >= nextStrike) StartCoroutine(CaptureStrike());
        UpdateCombat(dt);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // 2026-12-02 マルチ総合試験: 追う相手(自分の端末/他の端末)ごとの詰まり方の記録(1秒ごと、マルチだけ)
        if (NetRunLauncher.IsMultiplayerRun && Time.time >= devChaseLogAt)
        {
            devChaseLogAt = Time.time + 1f;
            Debug.Log($"[ReaperChase] t={Time.time:F1} target={(local ? "local" : "remote")} phase={CurrentPhase} gap={Gap:F1} targetGap={target:F1} actual={actual:F1} cruise={cruise:F1} follow={FollowSpeed:F1} reaper={ReaperSpeed:F1} stunned={Stunned} strikes={Strikes}");
        }
#endif
    }

    // ===================================================================== //
    // ボス戦の間の退避(2026-10-29)
    // ===================================================================== //
    //  ・通常のボス戦が始まったら(BossManager.IsBossPhase。関門の警告から報酬の選択が終わるまで)、大鎌の予告/攻撃を止めて判定を消し、
    //    画面左端の外(戦闘範囲の外)まで歩いて下がり、そこで待つ。接触・攻撃・被弾は起きない(死神に体の判定は無く、大鎌の判定を切る)
    //  ・追跡の状態は一時停止: 登場からの時間(詰める速さの強化)・引き離された時間・再追跡の強さ・追う速さはそのまま残す(リセットしない)
    //  ・報酬の選択が終わって通常の走りに戻ったら、退避の前と同じ間合い(画面左端までの距離に対する割合)へ戻ってから追跡を続ける。
    //    ただし落ち着く位置(targetScreenFraction)より近くへは戻さない(戻った瞬間に捕まる配置にしない)。それ以上は前と同じ
    //  ・脱出/ゲームオーバーは RunEnded で止まったまま(再開しない)。三姉妹との最終戦は別のクラス(ReaperSisterBoss)で対象外
    //  ・マルチは HOST がこの位置を決めて配る(JOIN のパペットはこのコンポーネントが止まっていて、位置だけが届く)
    public bool Retreated { get; private set; }
    public bool Returning { get; private set; }
    public static int Retreats, ReturnsDone; // 確認用
    public float RetreatSavedFrac { get; private set; } = -1f;
    public float RetreatRestoreGap { get; private set; }
    Phase retreatPhase;
    public const float RetreatSpeed = 9f;     // 退避で下がる速さ(プレイヤーに対して、m/s)
    public const float RetreatOutMargin = 3f; // 画面左端からさらに外へ

    public static bool BossFightHolds()
    {
        var bm = BossManager.Instance;
        return bm != null && bm.IsBossPhase;
    }

    void UpdateRetreat(double px, float dt)
    {
        var ch = data.chase;
        if (!Retreated)
        {
            Retreated = true; Returning = false; Retreats++;
            retreatPhase = CurrentPhase;
            float gapNow = (float)(px - reaperX);
            RetreatSavedFrac = gapNow / Mathf.Max(3f, LeftEdgeGap);
            StopAllCoroutines(); striking = false;
            if (scytheMark != null) scytheMark.Hide();
            if (anim != null) anim.SetStrikeWindup(false);
            if (scythe != null) scythe.gameObject.SetActive(false);
            foreach (var c in GetComponentsInChildren<Collider2D>()) c.enabled = false;
            FreezeDiagnostics.LogEvent($"[Reaper] {data.sister} retreats for the boss fight (gap {gapNow:F1}m = {RetreatSavedFrac:F2} of the left edge, phase {CurrentPhase}, since spawn {SinceSpawn:F0}s)");
        }
        // 画面左端の外まで下がる(瞬間移動しない)。プレイヤーが止まっている間はそこで待つ
        double outX = px - (LeftEdgeGap + ch.appearOffscreenMargin + RetreatOutMargin);
        double wantX = System.Math.Min(reaperX, outX);
        if (reaperX > outX) wantX = System.Math.Max(outX, reaperX - RetreatSpeed * dt);
        double move = (px - lastPlayerX); // プレイヤーが前へ動いた分は一緒に動く(画面の外のまま)
        if (move > 0 && reaperX <= outX + 0.01) wantX = System.Math.Min(outX, reaperX + move);
        reaperX = wantX;
        lastPlayerX = px;
        Gap = (float)(px - reaperX);
        ReaperSpeed = 0f; Stunned = false;
        PlaceAtGround(dt);
    }

    // 戻る: 退避の前の間合いへ近づく。着いたら true を返さなくなり、元の追跡へ
    bool UpdateReturn(double px, float dt)
    {
        var ch = data.chase;
        var localPc = PlayerController.Instance;
        bool local = localPc != null && player == localPc.transform;
        float actual = Mathf.Clamp((float)((px - lastPlayerX) / dt), 0f, 600f);
        float cruise = local ? localPc.CurrentAutoRunSpeed : actual;
        if (!Returning)
        {
            Returning = true;
            float frac = Mathf.Max(RetreatSavedFrac, ch.targetScreenFraction);
            RetreatRestoreGap = Mathf.Min(frac * LeftEdgeGap, ch.hardLeashDistance);
            FreezeDiagnostics.LogEvent($"[Reaper] {data.sister} resumes the chase -> gap {RetreatRestoreGap:F1}m (saved {RetreatSavedFrac:F2}, settle {ch.targetScreenFraction:F2})");
        }
        // 追う速さはプレイヤーの今の走り(止まった所から加速する)に合わせる(退避の前の速さで一気に詰めない)
        FollowSpeed = cruise;
        Gap = (float)(px - reaperX);
        float over = Gap - RetreatRestoreGap;
        float approach = over > 0f ? Mathf.Min(ch.maxCatchupSpeed, ch.appearApproachSpeed + ch.reacquireStrength * over) : 0f;
        reaperX += (cruise + approach) * dt;
        if (px - reaperX < RetreatRestoreGap) reaperX = px - RetreatRestoreGap;
        lastPlayerX = px;
        Gap = (float)(px - reaperX);
        ReaperSpeed = cruise + approach;
        PlaceAtGround(dt);
        if (Gap > RetreatRestoreGap + 0.05f) return true;
        // 着いた: 追跡を続ける(大鎌を戻す)
        Retreated = false; Returning = false; ReturnsDone++;
        CurrentPhase = retreatPhase == Phase.Captured ? Phase.Chase : retreatPhase;
        if (scythe != null) scythe.gameObject.SetActive(true);
        nextStrike = Time.time + ch.captureRetry;
        FreezeDiagnostics.LogEvent($"[Reaper] {data.sister} back on the chase at gap {Gap:F1}m phase={CurrentPhase}");
        return false;
    }

    void PlaceAtGround(float dt)
    {
        float x = (float)(reaperX - FloatingOrigin.Offset);
        float? h = TerrainManager.Instance != null ? TerrainManager.Instance.GetHeightAt(x) : null;
        if (h.HasValue) { groundY = h.Value; if (!groundKnown) { rootY = groundY; groundKnown = true; } }
        rootY = Mathf.Lerp(rootY, groundY + BaseHeight, 1f - Mathf.Exp(-dt * 10f));
        transform.position = new Vector3(x, rootY, 0f);
    }

    // プレイヤーから画面左端までの距離(このカメラが追っているのが標的なら実測、別のプレイヤーなら既定の視野から)
    float MeasureLeftEdgeGap()
    {
        Camera cam = Camera.main;
        var local = PlayerController.Instance;
        if (cam != null && cam.orthographic && local != null && player == local.transform)
        {
            float half = GameView.HalfWidth(cam);
            return Mathf.Max(3f, player.position.x - (cam.transform.position.x - half));
        }
        var cf = cam != null ? cam.GetComponent<CameraFollow>() : null;
        return cf != null ? Mathf.Max(3f, cf.targetHorizontalHalfWidth - cf.offsetX) : 14f;
    }

    // ===================================================================== //
    // 捕捉
    // ===================================================================== //
    IEnumerator CaptureStrike()
    {
        striking = true;
        var ch = data.chase;
        scytheMark.Show(1f);
        anim.SetStrikeWindup(true);
        float w = 0f;
        while (w < ch.captureWindup)
        {
            w += Time.deltaTime;
            scytheMark.SetProgress(w / ch.captureWindup);
            yield return null;
        }
        scytheMark.Hide();
        anim.SetStrikeWindup(false);
        Strikes++;
        if (RunEnded || GameManager.Instance == null || GameManager.Instance.IsGameOver) { striking = false; yield break; }
        // 2026-12-06: 距離の差が負(死神が標的より前)は届いていない。修正前は負なら必ず「届いた」になっていた(マルチで標的を替えた直後)
        bool reached = Gap <= ch.captureGap + 0.6f && Gap >= -(ch.captureGap + 0.6f) && !RemoteStale; // 位置が届いていない間(予測)は確定しない
        FreezeDiagnostics.LogEvent($"[Reaper] {data.sister} strike gap={Gap:F2} reached={reached}");
        if (reached && !DebugNoReap && !NetRunLauncher.IsMultiplayerRun && ch.captureLethalSolo && player == (PlayerController.Instance != null ? PlayerController.Instance.transform : null))
            GameManager.Instance.ReapPlayer("Reaper:" + data.sister);
        // 2026-12-02: マルチで HOST の死神が他の端末の人(分身)を捕まえた時は、HOST がその人への被弾を確定する(NetMatch.HostReaperStrikeRemote)。
        //  自分の端末の人は今までどおり大鎌の判定(BossHitbox)で当たる
        //  (DebugNoReap = 開発版の追跡の測定だけ: マルチでも被弾を確定しない。通常は常に false)
        // 2026-12-06 マスター依頼: マルチも捕まったら終わり。HOST の死神が届かせた標的(HOST 自身 / 他の端末の人)を、HP・シールド・復活に関係なく脱落させる
        bool lethalMulti = ch.captureLethalSolo && !NetMatch.LegacyVersusRules;
        if (reached && !DebugNoReap && NetRunLauncher.IsMultiplayerRun && NetCombat.Authority && lethalMulti && player != null)
        {
            bool cap = NetMatch.HostReaperCapture(player, "Reaper:" + data.sister);
            FreezeDiagnostics.LogEvent($"[Reaper] {data.sister} capture (multi) out={cap}");
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.Log($"[ReaperChase] capture (multi) gap={Gap:F2} out={cap}");
#endif
        }
        else if (reached && !DebugNoReap && NetRunLauncher.IsMultiplayerRun && NetCombat.Authority && player != null && (PlayerController.Instance == null || player != PlayerController.Instance.transform))
        {
            bool hit = NetMatch.HostReaperStrikeRemote(player, BossManager.ScaleDamage(scythe.damageAmount), "BossCombatPart:" + scythe.gameObject.name);
            FreezeDiagnostics.LogEvent($"[Reaper] {data.sister} remote strike host-judged hit={hit}");
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.Log($"[ReaperChase] remote strike gap={Gap:F2} host-judged hit={hit}");
#endif
        }
        yield return scythe.Strike(1f, 0.28f);
        nextStrike = Time.time + ch.captureRetry;
        striking = false;
    }
}
