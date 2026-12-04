using System.Collections;
using UnityEngine;

// A larger, tougher boss than the dragon - no charge/dive attack, just 5
// fireball patterns, and it wanders up/down/left/right around its tracked
// standoff spot instead of holding a fixed line (see ComputeHomePosition).
[RequireComponent(typeof(SpriteRenderer))]
[RequireComponent(typeof(BoxCollider2D))]
public partial class MajinController : MonoBehaviour
{
    enum State { Entering, Idle, Telegraphing, Firing, Dead, Exposed, Special } // Special: 天空ボス強化(2026-10-05)の瞬間移動/必殺技(追従の代わりに自分で位置を決める)

    // 近接キャラの反撃の時間(2026-10-03)。以前は常にプレイヤーの約10〜18m前を漂い、近接キャラは跳ね返した火球でしか
    // 攻撃できなかった(カードなしで撃破まで10〜33分の見込み)。exposeEveryAttacks 回の攻撃ごとに、攻撃の後で
    // 体の手前の端がプレイヤーの exposeReach m先に来る所・地面近くまで降りてきて exposeHoldTime 秒とどまる(暗い色=今は撃ってこない)。HPは変えていない。
    [Header("近接の反撃の時間(2026-10-03)")]
    public int exposeEveryAttacks = 2;
    public float exposeReach = 0.8f; // 体の手前の端までの距離(間合いの短いお嬢様騎士でも届く)
    public float exposeClearance = 0.25f;
    public float exposeDescendTime = 0.7f;
    [Tooltip("BREAK の時に届く位置まで降りる時間(秒)")] public float breakDescendTime = 0.35f;
    public float exposeHoldTime = 2.8f;
    public float exposeReturnTime = 0.8f;
    int attacksSinceExpose;
    public int ExposeCount { get; private set; } // 確認用
    public bool IsExposed => state == State.Exposed;

    [Header("Animation")]
    public Sprite[] idleFrames;
    public Sprite[] attackFrames;
    public float animFps = 10f;

    [Header("Health / Damage")]
    public int maxHp = 1200;
    public int playerAttackDamage = 20; // 10倍スケール
    public int fireballDamage = 20; // 10倍スケール
    // Reward/MILE System Ver.1 - "ボスMILE: Demon/魔人 100".
    public int mileReward = 100;

    [Header("Behaviour Timing")]
    public float attackIntervalMin = 1.8f;
    public float attackIntervalMax = 3.5f;

    [Header("Attack Telegraph")]
    public float telegraphDuration = 3f;
    public float telegraphBlinkInterval = 0.3f;

    public Color recoveryTint = new Color(0.72f, 0.66f, 0.8f, 1f);

    [Header("Fire Attack")]
    public float fireWindupDuration = 0.5f;
    public float fireRecoverDuration = 0.6f;
    // 弾速の走行補正(2026-09-26) - 弾は走行速度で流れる座標系の中を飛ぶようになったため(PlayerController.
    // RunFrameSpeed)、正面から迫る見た目の速さが従来(=走行速度ぶん上乗せ)より遅くならないよう底上げ。
    public float fireballSpeed = 9f;
    public Vector2 fireballSpawnOffset = new Vector2(-1.4f, 0.2f);
    public float fireballInterval = 0.2f;

    [Header("Fire Attack Patterns")]
    // 5 patterns, picked uniformly at random each attack: a straight line of
    // 5, a straight line of 10, a 12-fireball ring that pauses then flies at
    // the player, a 12-fireball ring that pauses then scatters outward, and
    // a 24-fireball ring that pauses then scatters outward.
    public int lineCountSmall = 5;
    public int lineCountLarge = 10;
    public int ringCountSmall = 12;
    public int ringCountLarge = 24;
    public float ringRadius = 2.5f;
    public float ringHoldDuration = 1f;

    [Header("Positioning")]
    public float groundClearance = 0.8f;
    public float standoffDistance = 14f;
    public float maxAheadOfPlayer = 24f;
    public float maxBehindPlayer = 12f;

    [Header("Idle Bob (vertical)")]
    public float bobAmplitude = 1.2f;
    public float bobSpeedMin = 0.4f;
    public float bobSpeedMax = 1.1f;

    [Header("Roaming (horizontal drift on top of the tracked standoff spot)")]
    // Together with the vertical bob above, this is what makes the majin
    // wander up/down/left/right around its spot instead of holding a flat
    // line like the dragon does - the underlying distance-tracking
    // (AdvanceTrackedX/standoffDistance) is otherwise identical to it.
    public float roamAmplitudeX = 3.5f;
    public float roamSpeedXMin = 0.25f;
    public float roamSpeedXMax = 0.6f;

    [Header("Entrance")]
    public float entranceDuration = 1.4f;
    public float entranceOffscreenMargin = 3f;

    // Boss Milestone Presentation pass - see DragonController's matching
    // fields/comment (Scale Emphasis deliberately skipped - no separate
    // Root/Visual split on this GameObject either).
    [Header("Boss Milestone Presentation - Arrival")]
    public float hpBarRevealDuration = 0.25f;
    public float arrivalShakeMagnitude = 0.06f;
    public float arrivalShakeDuration = 0.15f;

    // Boss Defeat Presentation pass - see DragonController's matching
    // fields/comments.
    [Header("Boss Defeat Presentation - Final Hit")]
    public float finalHitStopDuration = 0.14f;
    public float finalHitShakeStrength = 0.14f;
    public float finalHitShakeDuration = 0.16f;
    public Sprite finalHitSparkSprite;
    public float finalHitSparkScale = 0.85f;
    public AudioClip finalHitSe;

    [Header("Boss Defeat Presentation - Death")]
    public float bossDeathFlashDuration = 0.08f;
    public Color bossDeathFlashColor = new Color(0.7f, 0.9f, 1f, 1f);
    public float bossDeathDuration = 0.6f;
    public float bossDeathPunchScale = 1.05f;
    public float bossDeathFinalScale = 0.9f;
    public Sprite bossDeathSmokeSprite;
    public float bossDeathSmokeScale = 1.2f;
    public AudioClip bossDefeatSe;
    // ボス撃破時の飛散パーティクル(2026-09-10) - 魔人は紫。数/サイズ/速度は
    // ExplosionEffect.CreateForDefeatが実寸から算出。
    public bool defeatBurstEnabled = true;
    public Color defeatBurstColor = new Color(0.7f, 0.35f, 1f, 1f);

    [Header("Boss Defeat Presentation - HP Bar")]
    public float hpBarEmptyHoldDuration = 0.15f;
    public float bossHpBarFadeDuration = 0.25f;

    [Header("Refs")]
    public Sprite squareSprite;
    public Transform player;
    public Color explosionColor = new Color(0.6f, 0.1f, 0.7f);

    public int Hp { get; private set; }
    public bool IsDead => state == State.Dead;

    State state = State.Idle;
    SpriteRenderer sr;
    SpriteRenderer flashOverlay;
    SpriteRenderer hitFlashOverlay;
    PlayerController playerController;
    Vector3 homePos;
    float hoverHeight;
    float nextAttackTime;
    int frameIndex;
    float frameTimer;
    Sprite[] currentFrames;
    DragonHealthBar hpBar;
    float bobSeed;
    float bobSpeed;
    float roamSeedX;
    float roamSpeedX;

    float trackedX;

    // Floating Origin: 座標を戻した分、追従基準X/待機位置も戻す。
    // 2026-10-13 第3弾: 戦っているボスの一覧(BossBattle.Living)に入れる。以前は入っておらず、補助が魔人を狙えなかった
    // (飛び道具のキャラは 150秒撃っても一度も当たらず、ボス戦の回避/攻撃の判断も働いていなかった)
    void OnEnable() { FloatingOrigin.Shifted += OnOriginShifted; BossBattle.Living.Add(this); }
    void OnDisable() { FloatingOrigin.Shifted -= OnOriginShifted; BossBattle.Living.Remove(this); if (juggle != null) juggle.CloseBreak(); }
    void OnOriginShifted(float s) { trackedX -= s; homePos.x -= s; }

    public void Init(Transform playerTransform)
    {
        player = playerTransform;
        playerController = player != null ? player.GetComponent<PlayerController>() : null;
        if (playerController == null) playerController = PlayerController.Instance; // マルチ: 相手の分身の前に出した時(速度は狙いの相手から取る)
        sr = GetComponent<SpriteRenderer>();
        SetFrames(idleFrames);

        CreateFlashOverlay();
        CreateHitFlashOverlay();
        RecomputeVerticalOffsets();

        trackedX = player.position.x;
        bobSeed = Random.Range(0f, 1000f);
        bobSpeed = Random.Range(bobSpeedMin, bobSpeedMax);
        roamSeedX = Random.Range(0f, 1000f);
        roamSpeedX = Random.Range(roamSpeedXMin, roamSpeedXMax);

        homePos = ComputeHomePosition();
        transform.position = ComputeOffscreenEntryPosition(homePos);

        Hp = maxHp;

        hpBar = DragonHealthBar.Create(squareSprite, transform, 3.2f, 0.28f);
        hpBar.offset = new Vector3(0f, hoverHeight * 0.5f + 0.7f, 0f);
        hpBar.SetHidden();

        state = State.Entering;
        // マルチプレイPhase 2 - HOSTでは共有ボスとして登録。JOINでパペットとして作っている時はAIを始めない。
        if (NetCombat.OnBossInit(this)) return;
        StartCoroutine(EnterThenSchedule());
    }

    Vector3 ComputeOffscreenEntryPosition(Vector3 target)
    {
        Camera cam = Camera.main;
        float rightEdge = cam != null
            ? GameView.Right(cam)
            : target.x + 6f;
        float startX = Mathf.Max(target.x, rightEdge) + entranceOffscreenMargin;
        return new Vector3(startX, target.y, 0f);
    }

    IEnumerator EnterThenSchedule()
    {
        yield return ReturnToHome(entranceDuration);
        yield return ArrivalPresentation();
        state = State.Idle;
        ScheduleNextAttack();
    }

    // Boss Milestone Presentation pass - see DragonController's matching
    // method comment.
    IEnumerator ArrivalPresentation()
    {
        BossVoice.Arrive(this, "Majin"); // 2026-10-14: 登場のうなり声
        if (hpBar != null) StartCoroutine(hpBar.RevealRoutine(hpBarRevealDuration));

        var camFollow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
        if (camFollow != null) camFollow.Shake(arrivalShakeMagnitude, arrivalShakeDuration);

        yield return null;
    }

    void CreateFlashOverlay()
    {
        GameObject go = new GameObject("FlashOverlay");
        go.transform.SetParent(transform, false);
        flashOverlay = go.AddComponent<SpriteRenderer>();
        flashOverlay.color = Color.white;
        flashOverlay.sortingOrder = sr.sortingOrder + 1;
        flashOverlay.enabled = false;
    }

    void CreateHitFlashOverlay()
    {
        GameObject go = new GameObject("HitFlashOverlay");
        go.transform.SetParent(transform, false);
        hitFlashOverlay = go.AddComponent<SpriteRenderer>();
        hitFlashOverlay.color = new Color(1f, 0.15f, 0.15f, 0.85f);
        hitFlashOverlay.sortingOrder = sr.sortingOrder + 1;
        hitFlashOverlay.enabled = false;
    }

    void RecomputeVerticalOffsets()
    {
        float halfHeight = 1.8f;
        if (sr != null && sr.sprite != null)
        {
            halfHeight = sr.sprite.bounds.extents.y * transform.lossyScale.y;
        }
        hoverHeight = groundClearance + halfHeight;
    }

    void Update()
    {
        if (NetPuppet) { MapCardRules.PuppetBreakTick(ref mapPuppetBroken, juggle); if (state != State.Dead) AnimateSprite(); return; } // 2026-11-06 BREAK FEAST(JOIN)
        if (state == State.Dead) return;

        AnimateSprite();
        AdvanceTrackedX();
        BattleTick(); // 天空ボス強化: 崩しの回復/ゲージ

        if (state == State.Idle || state == State.Telegraphing || state == State.Firing)
        {
            ApplyHomePosition();
        }

        if (state == State.Idle && Time.time >= nextAttackTime)
        {
            // 天空回廊ボス追加(2026-09-25) - 複数体の魔人が同時に火球を撃たないようずらす。
            if (Time.time < BossStaggerGate.NextMajinTime)
            {
                nextAttackTime = BossStaggerGate.NextMajinTime + Random.Range(0.1f, 0.6f);
                return;
            }
            BossStaggerGate.NextMajinTime = Time.time + BossStaggerGate.MajinInterval;
            if (BattleTryStart()) return; // 天空ボス強化: 必殺技/第2段階の技
            StartCoroutine(TelegraphAndAttack());
        }
    }

    void AdvanceTrackedX()
    {
        float runSpeed = TargetBaseSpeed();
        float baseSpeed = runSpeed;
        // マルチ Phase 3.1: 置き去り防止(BossLeash)。シングル/JOINでは何もしない
        bool leashOn = BossLeash.Enabled;
        BossLeash.Result leash = default;
        if (leashOn)
        {
            leash = BossLeash.Evaluate(transform.position.x, player, netTarget != null ? netTarget.TargetPlayer : 0, ref leashTime);
            if (netTarget != null) netTarget.SetPreferred(leash.PreferTarget);
            if (leash.Active) baseSpeed *= leash.SpeedFactor;
        }
        trackedX += baseSpeed * Time.deltaTime;
        // 2026-10-11(攻略の再検証): 基本の速さだけで進むので、踏み込みの大きいキャラ(忍者の突進斬り等)や穴からの戻りで
        // 間合いが少しずつずれ、プレイヤーの後ろに張り付いて前攻撃が数分 当たらないことがあった → ずれた分をゆっくり戻す
        if (BalanceTuning.BossFrontReturn && player != null && !(leashOn && leash.Active))
        {
            float drift = player.position.x - trackedX; // 0 = 本来の間合い(home = trackedX + standoffDistance)
            float over = Mathf.Abs(drift) - BalanceTuning.FlyerDriftDeadZone;
            if (over > 0f) trackedX += Mathf.Sign(drift) * over * Mathf.Clamp01(BalanceTuning.FlyerDriftRate * Time.deltaTime);
        }

        // Repeated attack lunges in the same direction can push the home spot
        // off-screen; clamp every frame, symmetrically, against the player's
        // CURRENT actual position.
        if (player != null)
        {
            float minTrackedX = player.position.x - maxBehindPlayer - standoffDistance;
            float maxTrackedX = player.position.x + maxAheadOfPlayer - standoffDistance;
            if (leashOn && leash.AllowBehindTarget) minTrackedX = float.MinValue;
            float clamped = Mathf.Clamp(trackedX, minTrackedX, maxTrackedX);
            if (leashOn && Mathf.Abs(clamped - trackedX) > 6f)
                trackedX = BossLeash.Approach(trackedX, player.position.x - standoffDistance, -maxBehindPlayer, maxAheadOfPlayer, runSpeed, Time.deltaTime, leash.AllowBehindTarget, maxAheadOfPlayer + 20f);
            else trackedX = clamped;
        }
    }

    // 2026-10-10(全体点検): 浮いている間の基準の地面の高さをなめらかに追う(地面の段差で 0.5m 以上いっぺんに上下していた)。
    // 同じフレームで何度呼ばれても1回だけ進める。大きく離れた時(ワープ/位置の付け替え)はすぐ合わせる。
    float hoverGroundY = float.NaN, hoverGroundVel; int hoverGroundFrame = -1;
    float SmoothHoverGround(float target)
    {
        if (float.IsNaN(hoverGroundY) || Mathf.Abs(target - hoverGroundY) > 8f) { hoverGroundY = target; hoverGroundVel = 0f; }
        else if (hoverGroundFrame != Time.frameCount) hoverGroundY = Mathf.SmoothDamp(hoverGroundY, target, ref hoverGroundVel, 0.2f, Mathf.Infinity, Mathf.Max(0f, Time.deltaTime));
        hoverGroundFrame = Time.frameCount;
        return hoverGroundY;
    }

    public static float HaltStandoff = 5.5f;
    Vector3 ComputeHomePosition()
    {
        float roamOffsetX = (Mathf.PerlinNoise(Time.time * roamSpeedX + roamSeedX, 0f) * 2f - 1f) * roamAmplitudeX;
        // 2026-10-29 ボス戦の停止戦: 止まって戦う間は、浮いて待つ間合いを縮め(14m → HaltStandoff)、揺れも小さくする(近接のキャラにも届く時間を作る)
        float so = standoffDistance, roam = roamOffsetX;
        var lpc = PlayerController.Instance;
        if (lpc != null && !NetPuppet) { float k = 1f - lpc.HaltFactor; so = Mathf.Lerp(so, Mathf.Min(so, HaltStandoff), k); roam *= Mathf.Lerp(1f, 0.45f, k); }
        float x = trackedX + so + roam;
        float groundY = SmoothHoverGround(GroundYAt(x));
        float bobOffset = (Mathf.PerlinNoise(Time.time * bobSpeed + bobSeed, 0f) * 2f - 1f) * bobAmplitude;
        return new Vector3(x, groundY + hoverHeight + bobOffset, 0f);
    }

    void ApplyHomePosition()
    {
        homePos = ComputeHomePosition();
        transform.position = homePos;
    }

    // 2026-10-28 第2段(マスターの依頼「構え・攻撃・戻りが本体の動きで分かるように」): エステルが描いた技ごとの1枚絵
    //  (Resources/BossPose/Majin/。今の攻撃のコマと同じキャンバス・大きさ・PPU)。無ければ今のコマへ戻す
    static System.Collections.Generic.Dictionary<string, Sprite[]> poseArt;
    Sprite[] Pose(string name, Sprite[] fallback)
    {
        if (BossPoseStats.DevDisabled) return fallback;
        if (poseArt == null) poseArt = new System.Collections.Generic.Dictionary<string, Sprite[]>();
        if (!poseArt.TryGetValue(name, out var a)) { var s = Resources.Load<Sprite>("BossPose/Majin/" + name); a = s != null ? new[] { s } : null; poseArt[name] = a; }
        if (a != null) BossPoseStats.Note("Majin/" + name);
        return a ?? fallback;
    }

    void SetFrames(Sprite[] frames)
    {
        currentFrames = frames;
        if (BossPoseStats.DevTrace) BossPoseStats.Trace("Majin", "set" + CurrentFramesSet());
        frameIndex = 0;
        frameTimer = 0f;
        leadEndsAt = -1f;
        if (frames != null && frames.Length > 0 && (linkPlayer == null || state == State.Dead)) sr.sprite = frames[0]; // つなぎのコマがあるボスは次の AnimateSprite で(ここで直に入れると、つなぎの前に1フレームだけ次の絵が出る)
    }

    // 2026-11-02 ボス戦のアニメーションの見直し: 絵が変わる瞬間のつなぎのコマ(見た目だけ。Resources/BossPose/Majin/links.txt)。
    //  leadEndsAt = 今の溜めの終わる時刻(溜めの最後に構えのコマを出す。SetFrames の後で入れる。-1 = 溜めではない)
    BossLinkPlayer linkPlayer; bool linkLoaded;
    float leadEndsAt = -1f;

    void AnimateSprite()
    {
        if (currentFrames == null || currentFrames.Length == 0) return;

        frameTimer += Time.deltaTime;
        if (frameTimer >= 1f / animFps)
        {
            frameTimer = 0f;
            frameIndex = (frameIndex + 1) % currentFrames.Length;
        }
        if (!linkLoaded) { linkLoaded = true; var ls = BossLinkSet.Load("Majin"); if (ls != null) linkPlayer = new BossLinkPlayer(ls); }
        var pick = currentFrames[Mathf.Min(frameIndex, currentFrames.Length - 1)];
        sr.sprite = linkPlayer != null && state != State.Dead ? linkPlayer.Filter(pick, leadEndsAt >= Time.time ? leadEndsAt - Time.time : -1f, Time.deltaTime) : pick;

        if (flashOverlay != null) flashOverlay.sprite = sr.sprite;
        if (hitFlashOverlay != null) hitFlashOverlay.sprite = sr.sprite;
    }

    void ScheduleNextAttack()
    {
        nextAttackTime = Time.time + Random.Range(attackIntervalMin, attackIntervalMax);
    }

    float GroundYAt(float x)
    {
        if (TerrainManager.Instance == null) return 0f;
        return TerrainManager.Instance.GetSupportHeightAt(x); // 2026-10-10: 穴の上を 0 にしない(上下に跳んでいた原因)
    }

    public int AttacksStarted { get; private set; } // 2026-11-28 依頼⑥ 確認用
    float majinSpawnAt = -1f;
    IEnumerator TelegraphAndAttack()
    {
        AttacksStarted++;
        if (majinSpawnAt < 0f) majinSpawnAt = Time.time;
        state = State.Telegraphing;
        if (AudioManager.Instance != null && !NetPuppet) AudioManager.Instance.PlaySeAt(SeId.BossCharge, transform.position); // 2026-10-06: 魔法の溜め
        SetFrames(Pose("cast", idleFrames)); // 2026-10-28: 予告の間は両手に魔力を溜める(以前は待機のコマ+点滅だけ)

        float t = 0f;
        bool flash = false;
        while (t < telegraphDuration)
        {
            flash = !flash;
            if (flashOverlay != null) flashOverlay.enabled = flash;
            yield return new WaitForSeconds(telegraphBlinkInterval);
            t += telegraphBlinkInterval;
        }
        if (flashOverlay != null) flashOverlay.enabled = false;

        if (state != State.Telegraphing) yield break; // died mid-telegraph

        yield return FireAttack();
    }

    IEnumerator ReturnToHome(float duration)
    {
        // 出発点はプレイヤーに対する位置で持つ(2026-10-07): 世界の位置のままだと高速時に出発点が後ろへ置き去りになる
        Vector3 startRel = transform.position - PlayerXOffset();
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.01f, duration);
            Vector3 target = ComputeHomePosition();
            transform.position = Vector3.Lerp(startRel + PlayerXOffset(), target, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t)));
            yield return null;
        }
    }
    Vector3 PlayerXOffset() => new Vector3(player != null ? player.position.x : 0f, 0f, 0f);

    enum FirePattern { Line5, Line10, Ring12ToPlayer, Ring12Scatter, Ring24Scatter }

    IEnumerator FireAttack()
    {
        state = State.Firing;
        SetFrames(Pose("cast", attackFrames)); // 溜め

        yield return new WaitForSeconds(fireWindupDuration);
        SetFrames(attackFrames); // 撃つ: 両腕を広げる

        FirePattern pattern = (FirePattern)Random.Range(0, 5);
        switch (pattern)
        {
            case FirePattern.Line5:
                yield return FireLine(lineCountSmall);
                break;
            case FirePattern.Line10:
                yield return FireLine(lineCountLarge);
                break;
            case FirePattern.Ring12ToPlayer:
                SpawnRing(ringCountSmall, towardPlayer: true);
                yield return new WaitForSeconds(ringHoldDuration + 0.15f);
                break;
            case FirePattern.Ring12Scatter:
                SpawnRing(ringCountSmall, towardPlayer: false);
                yield return new WaitForSeconds(ringHoldDuration + 0.15f);
                break;
            case FirePattern.Ring24Scatter:
                SpawnRing(ringCountLarge, towardPlayer: false);
                yield return new WaitForSeconds(ringHoldDuration + 0.15f);
                break;
        }

        // 天空回廊ボス追加(2026-09-25) - Recovery(攻撃後の隙)を視覚的に区別する:
        // 待機コマへ戻し、少し暗く沈んだ色で「今は撃ってこない」ことを見せる。
        SetFrames(Pose("recover", idleFrames)); // 戻り: 前かがみで息をつく
        if (sr != null && state == State.Firing) sr.color = recoveryTint;
        yield return new WaitForSeconds(fireRecoverDuration);
        if (sr != null && state == State.Firing) sr.color = Color.white;
        if (state != State.Firing) yield break; // 撃破された

        attacksSinceExpose++;
        if (exposeEveryAttacks > 0 && attacksSinceExpose >= exposeEveryAttacks && player != null)
        {
            attacksSinceExpose = 0;
            yield return DescendExposed();
            if (state == State.Dead) yield break;
        }

        state = State.Idle;
        SetFrames(idleFrames);
        ScheduleNextAttack();
    }

    Vector3 ExposedPosition()
    {
        var box = GetComponent<BoxCollider2D>();
        float halfW = box != null ? box.bounds.extents.x : 1.2f;
        Transform focus = BossJuggle.BreakFocus(player);
        float x = ((Broken || breakRecovering) && focus != null ? focus.position.x : player.position.x) + exposeReach + halfW;
        float halfHeight = Mathf.Max(0.3f, hoverHeight - groundClearance);
        return new Vector3(x, GroundYAt(x) + exposeClearance + halfHeight, 0f);
    }

    IEnumerator DescendExposed()
    {
        state = State.Exposed;
        ExposeCount++;
        SetFrames(Pose("recover", idleFrames)); // 2026-10-28: 降りてくる隙は戻りの姿勢
        if (sr != null) sr.color = recoveryTint;
        Vector3 startRel = transform.position - PlayerXOffset(); // 2026-10-07: プレイヤーに対する位置で(高速で後ろへ流れない)
        float descend = Broken ? breakDescendTime : exposeDescendTime;
        float t = 0f;
        while (t < 1f && state == State.Exposed && player != null)
        {
            t += Time.deltaTime / Mathf.Max(0.05f, descend);
            transform.position = Vector3.Lerp(startRel + PlayerXOffset(), ExposedPosition(), Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t)));
            yield return null;
        }
        float h = 0f;
        while (h < exposeHoldTime && state == State.Exposed && player != null)
        {
            transform.position = ExposedPosition();
            h += Time.deltaTime;
            yield return null;
        }
        if (state != State.Exposed) yield break;
        if (sr != null) sr.color = Color.white;
        if (Broken) yield break; // BREAK: 戻りは BREAK が終わってから(BREAK 扱いのまま元の高さへ飛び去らない、2026-10-07)
        yield return ReturnToHome(exposeReturnTime);
    }

    IEnumerator FireLine(int count)
    {
        for (int i = 0; i < count; i++)
        {
            if (state != State.Firing) yield break;
            SpawnFireball(0f, 0f);
            if (i < count - 1) yield return new WaitForSeconds(fireballInterval);
        }
    }

    // A ring of `count` fireballs placed evenly around the majin, held in
    // place for ringHoldDuration, then launched either all straight at the
    // player (towardPlayer) or scattered outward radially from the ring.
    void SpawnRing(int count, bool towardPlayer)
    {
        if (squareSprite == null || count <= 0) return;

        Vector3 center = transform.position;
        for (int i = 0; i < count; i++)
        {
            float angle = (360f / count) * i * Mathf.Deg2Rad;
            Vector2 offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * ringRadius;
            Vector3 spawnPos = center + (Vector3)offset;

            Vector2 dir = towardPlayer && player != null
                ? ((Vector2)player.position - (Vector2)spawnPos).normalized
                : offset.normalized;

            FireballController.Create(squareSprite, spawnPos, dir * fireballSpeed, ringHoldDuration).GetComponent<FireballController>().bossOwned = true;
        }
    }

    void SpawnFireball(float angleOffsetDegrees, float holdDuration)
    {
        if (player == null || squareSprite == null) return;

        Vector3 scaledOffset = Vector3.Scale((Vector3)fireballSpawnOffset, transform.lossyScale);
        Vector3 spawnPos = transform.position + scaledOffset;
        Vector2 dir = ((Vector2)player.position - (Vector2)spawnPos).normalized;

        if (Mathf.Abs(angleOffsetDegrees) > 0.01f)
        {
            float rad = angleOffsetDegrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);
            dir = new Vector2(dir.x * cos - dir.y * sin, dir.x * sin + dir.y * cos);
        }

        FireballController.Create(squareSprite, spawnPos, dir * fireballSpeed, holdDuration).GetComponent<FireballController>().bossOwned = true;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (state == State.Dead) return;

        if (other.CompareTag("PlayerAttack") && PlayerAttackInfo.AlreadyHit(other, this)) return; // one hit per attack instance (2026-10-03)
        if (other.CompareTag("PlayerAttack") && NetPuppet)
        {
            NetPuppetHit(other);
            return;
        }

        if (other.CompareTag("PlayerAttack"))
        {
            int damage = PlayerAttackInfo.ScaleDamage(other, this, PlayerController.Instance != null ? PlayerController.Instance.EffectiveBossAttackPower : playerAttackDamage);
            var info = other.GetComponent<PlayerAttackInfo>();
            bool air = PlayerController.Instance != null && !PlayerController.Instance.IsGrounded;
            pendingStagger = BossBattleTuning.I.StaggerFor(info != null ? info.kind : PlayerAttackKind.Normal, air) * BalanceTuning.CharBossStaggerScale(PlayerController.Instance); // 天空ボス強化: 崩し(2026-11-07: キャラごとの倍率 = 双剣士)
            pendingKind = info != null ? info.kind : PlayerAttackKind.Normal; // 2026-10-18: BREAK のコンボ用
            pendingManual = info == null || (!info.elementProc && !info.suppressHitStop);
            NoteFinalAttack(other, info); // BOSS FINISH
            TakeDamage(damage);
            return;
        }

        FireballController fb = other.GetComponent<FireballController>();
        if (fb != null && fb.reflected)
        {
            pendingStagger = BossBattleTuning.I.staggerReflect;
            TakeDamage(fireballDamage);
            Destroy(fb.gameObject);
        }
    }

    public void TakeDamage(int amount)
    {
        if (state == State.Dead || NetPuppet) return;
        if (AudioManager.Instance != null) AudioManager.Instance.PlaySe(SeId.BossHit); // ボス被弾(共通、連打は間引き)
        amount = ScaleIncoming(amount); // 天空ボス強化: BREAK/硬直中は大きく入る
        PlayerAttackKind hitKind = pendingKind; bool manualHit = pendingManual && netAttacker == 0;
        bool remoteManual = !ComboRevision.Legacy && pendingManual && netAttacker > 0; // 2026-10-21: 協力の相手(人)の手動の攻撃(HOST の端末)。改修前は HOST だけ
        pendingKind = PlayerAttackKind.Normal; pendingManual = false;
        // 2026-10-18: この端末のプレイヤーの手動の攻撃は、空中の滞空とコンボ数へ(荒野/洞窟/天空のボスと同じ)
        if (manualHit && PlayerController.Instance != null) PlayerController.Instance.NotifyAerialHit();
        if (netAttacker == 0 && ComboCounterUI.Instance != null) ComboCounterUI.Instance.RegisterHit();
        if (manualHit) QaNoteHit(hitKind);

        Hp = Mathf.Max(0, Hp - amount);
        if (hpBar != null) hpBar.SetFraction((float)Hp / maxHp);
        if (Hp <= 0) BossFinishCode = BossDeathAdapter.Decide(pendingFinal, pendingFinalSet, netAttacker, transform).Pack(); // BOSS FINISH(OpDeath に載せる)
        NetCombat.AuthorityDamaged(NetId, netAttacker, amount, Hp, 0, transform.position, Hp <= 0);

        if (Hp <= 0)
        {
            state = State.Dead;
            if (juggle != null) juggle.CloseBreak(); // 打ち上げ中でも寄せをやめる
            if (UltimateRunning) { UltimateRunning = false; BossBattle.EndUltimate(this); }
            if (hpBar != null) hpBar.SetSub(0f, false);
            Debug.Log($"[BossBattle] Majin defeated phase={phase} breaks={BreakCount} attacks={AttacksStarted} t={(majinSpawnAt > 0f ? Time.time - majinSpawnAt : -1f):F1}s(from 1st attack) rageLock={BreakRules.RageLock}"); // 2026-11-28 依頼⑥
            if (BossFinish.Enabled) BeginBossFinish(false); else StartCoroutine(FinalHitAndDie());
            return;
        }
        BattleOnDamaged();
        if (manualHit) BreakComboOnHit(hitKind); // BREAK 中の打ち上げ/追撃/叩きつけ(2026-10-18)
        else if (remoteManual) BreakComboOnHit(hitKind, netAttacker); // 2026-10-21: JOIN の人も(位置は HOST が決める)

        // Game Feel pass, section 19 - see DragonController.TakeDamage's
        // matching comment.
        var camFollow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
        if (camFollow != null) camFollow.Shake(0.08f, 0.1f);
        StartCoroutine(HitFlash());
    }

    IEnumerator HitFlash()
    {
        if (hitFlashOverlay == null) yield break;
        hitFlashOverlay.enabled = true;
        yield return new WaitForSeconds(0.15f);
        hitFlashOverlay.enabled = false;
    }

    // Boss Defeat Presentation pass - see DragonController.FinalHitAndDie's
    // matching comment.
    // Bugfix 2026-09-07 (Bug #001, root cause) - see DragonController.
    // FinalHitAndDie's matching comment for the full reasoning (identical
    // gap existed here too - no exception/early-exit protection around the
    // reward-pipeline calls at the end, and scaled WaitForSeconds/
    // Time.deltaTime that an unrelated external pause could stall
    // indefinitely before the reward pipeline even starts).
    bool bossDefeatRegistered;
    void RegisterDefeatOnce()
    {
        if (bossDefeatRegistered) return;
        bossDefeatRegistered = true;
        if (NetPuppet) return; // JOINのパペット: 撃破報酬/ボス戦終了はHOSTとラストヒットの本人が処理する
        RewardLedger.BossTag = RewardLedger.Tag(this, name);
        if (!NetCombat.RouteBossDefeatReward(NetId) && GameManager.Instance != null) GameManager.Instance.RegisterBossDefeat(mileReward, RunRewards.BossExpFraction(RunRewards.BossClass.Mid), true, WorldEffects.StampOf(this));
        if (BossManager.Instance != null) BossManager.Instance.OnMajinDefeated();
    }

    IEnumerator FinalHitAndDie()
    {
        try
        {
            if (flashOverlay != null) flashOverlay.enabled = false;
            if (hitFlashOverlay != null) hitFlashOverlay.enabled = false;

            if (AudioManager.Instance != null) AudioManager.Instance.PlaySfx(finalHitSe);
            var camFollow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
            if (camFollow != null) camFollow.Shake(finalHitShakeStrength, finalHitShakeDuration);
            Sprite spark = finalHitSparkSprite != null ? finalHitSparkSprite : OneShotSpriteEffect.SoftDotSprite();
            OneShotSpriteEffect.CreateTweened(spark, transform.position, Color.white, duration: 0.18f, startScale: finalHitSparkScale * 0.7f, endScale: finalHitSparkScale, sortingOrder: RenderOrder.CombatFx, holdFraction: 0.2f);

            if (GameManager.Instance != null && GameManager.Instance.DebugMode) Debug.Log("[BossDefeat] Boss defeated");

            yield return HitStop.Run(finalHitStopDuration);

            if (GameManager.Instance != null && GameManager.Instance.DebugMode) Debug.Log("[BossDefeat] Final hit presentation");

            if (flashOverlay != null)
            {
                flashOverlay.sprite = sr.sprite;
                flashOverlay.color = bossDeathFlashColor;
                flashOverlay.enabled = true;
            }
            yield return new WaitForSecondsRealtime(bossDeathFlashDuration);
            if (flashOverlay != null) flashOverlay.enabled = false;

            Vector3 baseScale = transform.localScale;
            Color startColor = sr.color;
            float punchDuration = bossDeathDuration * 0.3f;
            float settleDuration = Mathf.Max(0.05f, bossDeathDuration - punchDuration);

            float t = 0f;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime / Mathf.Max(0.001f, punchDuration);
                transform.localScale = baseScale * Mathf.Lerp(1f, bossDeathPunchScale, Mathf.Clamp01(t));
                yield return null;
            }

            t = 0f;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime / Mathf.Max(0.001f, settleDuration);
                float f = Mathf.Clamp01(t);
                transform.localScale = baseScale * Mathf.Lerp(bossDeathPunchScale, bossDeathFinalScale, f);
                Color c = startColor; c.a = Mathf.Lerp(startColor.a, 0f, f);
                sr.color = c;
                yield return null;
            }

            if (bossDeathSmokeSprite != null)
            {
                OneShotSpriteEffect.CreateTweened(bossDeathSmokeSprite, transform.position, Color.white, duration: 0.4f, startScale: bossDeathSmokeScale * 0.7f, endScale: bossDeathSmokeScale, sortingOrder: RenderOrder.CombatFx, holdFraction: 0.3f);
            }

            // ボス撃破時の飛散パーティクル(2026-09-10) - 魔人は紫
            // (defeatBurstColor)。数/粒サイズ/速度は魔人のワールド高さで
            // スケール。
            if (defeatBurstEnabled)
            {
                float subjectHeight = sr != null ? sr.bounds.size.y : 6f;
                ExplosionEffect.CreateForDefeat(transform.position, defeatBurstColor, subjectHeight, sortingOrder: RenderOrder.CombatFx);
            }

            if (AudioManager.Instance != null) AudioManager.Instance.PlaySfx(bossDefeatSe);

            if (GameManager.Instance != null && GameManager.Instance.DebugMode) Debug.Log("[BossDefeat] Death presentation");

            if (hpBar != null)
            {
                yield return new WaitForSecondsRealtime(hpBarEmptyHoldDuration);
                yield return hpBar.FadeOutRoutine(bossHpBarFadeDuration);
                Destroy(hpBar.gameObject);
            }

            gameObject.SetActive(false);
            RegisterDefeatOnce();
            Destroy(gameObject, WildBossBase.DefeatedBodyLifetime); // 2026-10-08(メモリの修正): 非表示のまま溜まらないように
        }
        finally
        {
            RegisterDefeatOnce(); // no-op if already done above - guarantees the Boss Reward pipeline is always reached even on an early exit/exception
        }
    }

    // ===================================================================== //
    // マルチプレイPhase 2(共有ボス)
    // ===================================================================== //
    [System.NonSerialized] public int NetId;
    [System.NonSerialized] public bool NetPuppet;
    bool mapPuppetBroken; // 2026-11-06 BREAK FEAST(JOIN): HOST の BREAK が始まったか

    // マルチプレイPhase 2.5: HOSTのAIが狙う相手(全ての活動中プレイヤーから選ばれる)。並走の基準速度もその相手。
    EnemyTargetSelector netTarget;
    float leashTime; // マルチ Phase 3.1: 置き去り防止の減速が続いている秒数(BossLeash)
    public void NetSetTarget(Transform t, EnemyTargetSelector selector) { if (t != null) player = t; netTarget = selector; }
    float TargetBaseSpeed() => netTarget != null ? netTarget.TargetRunSpeed() : (playerController != null ? playerController.CurrentAutoRunSpeed : 0f);
    int netAttacker; // 0 = この端末のプレイヤー
    int netFramesSet = -1;
    Collider2D netLastHitCollider;
    float netHitCooldown;

    // 2026-10-28(同期の版 11): 技ごとの1枚絵は FramesSet = 10 + 番号で JOIN へ
    static readonly string[] NetPoseNames = { "cast", "claw_windup", "claw", "claw_follow", "recover", "stun" }; // stun(2026-11-02)は末尾に足す
    byte CurrentFramesSet()
    {
        if (poseArt != null && currentFrames != null)
            for (int i = 0; i < NetPoseNames.Length; i++)
                if (poseArt.TryGetValue(NetPoseNames[i], out var pa) && pa != null && pa == currentFrames) return (byte)(10 + i);
        if (currentFrames == idleFrames) return 0;
        if (currentFrames == attackFrames) return 1;
        return 0;
    }

    // HOST: JOINのプレイヤーの攻撃を、この端末の攻撃と同じ被弾処理へ流す。
    public void NetApplyRemoteHit(int attacker, int damage, PlayerAttackKind kind = PlayerAttackKind.Normal, bool manual = true, bool air = false, float charStagger = 1f)
    {
        if (state == State.Dead || NetPuppet) return;
        netAttacker = attacker;
        pendingKind = kind;
        pendingManual = manual && PlayerController.AllyContext <= 0; // 2026-10-21: 人の手動の攻撃だけ BREAK のコンボへ
        // 2026-10-18: 他の参加者/仲間の攻撃でも崩しが溜まる(以前は溜まらなかった)。CPU の仲間は通常の量
        // 2026-11-07: 参加者の攻撃も、HOST 自身の攻撃と同じく空中の上乗せとキャラの倍率(双剣士)を掛ける(以前は空中でも地上の量)
        pendingStagger = PlayerController.AllyContext > 0 ? BossBattleTuning.I.staggerNormal : BossBattleTuning.I.StaggerFor(kind, air) * charStagger;
        try { TakeDamage(damage); }
        finally { netAttacker = 0; }
    }

    public void NetMakePuppet(int id, int hp, int maxHpValue)
    {
        NetId = id;
        NetPuppet = true;
        maxHp = Mathf.Max(1, maxHpValue);
        Hp = hp;
        StopAllCoroutines();
        if (hpBar != null) { hpBar.SetFraction((float)Hp / maxHp); hpBar.SetHidden(); }
    }

    void NetPuppetHit(Collider2D other)
    {
        if (other == netLastHitCollider && netHitCooldown > Time.time) return;
        netLastHitCollider = other;
        netHitCooldown = Time.time + 0.18f;
        int damage = PlayerAttackInfo.ScaleDamage(other, this, PlayerController.Instance != null ? PlayerController.Instance.EffectiveBossAttackPower : playerAttackDamage);
        PlayerAttackKind kind = PlayerAttackKind.Normal;
        var info = other.GetComponent<PlayerAttackInfo>();
        if (info != null) kind = info.kind;
        bool manual = info == null || (!info.elementProc && !info.suppressHitStop);
        NetCombat.RequestHit(NetId, damage, kind, transform.position, manual, PlayerController.Instance != null && !PlayerController.Instance.IsGrounded, MapCardRules.BreakGainMul);
        if (manual && juggle != null) juggle.NoteReplicaLocalHit(); // 2026-10-21: 空中の補助の相手として覚える
        var camFollow = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
        if (camFollow != null) camFollow.Shake(0.08f, 0.1f);
        StartCoroutine(HitFlash());
    }

    public void NetSetHp(int hp, bool showHitFx)
    {
        if (state == State.Dead) return;
        Hp = Mathf.Max(0, hp);
        if (hpBar != null) hpBar.SetFraction((float)Hp / Mathf.Max(1, maxHp));
        if (showHitFx && isActiveAndEnabled) StartCoroutine(HitFlash());
    }

    public void NetPuppetDie()
    {
        if (state == State.Dead) return;
        Hp = 0;
        if (hpBar != null) hpBar.SetFraction(0f);
        StopAllCoroutines();
        state = State.Dead;
        if (BossFinish.Enabled) { BeginBossFinish(true); return; }
        StartCoroutine(FinalHitAndDie());
    }

    public void NetCaptureVisual(ref NetCombat.State s)
    {
        s.FramesSet = CurrentFramesSet();
        s.Pose = (byte)state;
        if (state != State.Entering) s.Flags |= NetCombat.FlagHpBar;
        if (sr != null) s.Color = NetPlayerSnapshot.PackColor(sr.color);
        if (flashOverlay != null && flashOverlay.enabled) { s.Flags |= NetCombat.FlagFlash; s.Flash = NetPlayerSnapshot.PackColor(flashOverlay.color); }
        if (hitFlashOverlay != null && hitFlashOverlay.enabled) s.Flags |= NetCombat.FlagHitFlash;
        s.Combo = juggle != null ? juggle.NetPack() : (byte)0; // 2026-10-21: BREAK コンボの状態(JOIN の空中の補助)
        if (battle != null && battle.staggerMax > 0f) s.Stagger = NetCombat.PackStagger(StaggerFraction, Broken, BreakRules.Locked(phase) && !Broken); // 2026-11-07: 崩しのゲージは HOST の値
    }
    bool netStaggerSeen;

    bool netHpRevealed;
    public void NetApplyVisual(NetCombat.State s)
    {
        if (state == State.Dead) return;
        if (s.FramesSet != netFramesSet)
        {
            netFramesSet = s.FramesSet;
            switch (s.FramesSet)
            {
            case 0: SetFrames(idleFrames); break;
            case 1: SetFrames(attackFrames); break;
            default:
                if (s.FramesSet >= 10 && s.FramesSet - 10 < NetPoseNames.Length) SetFrames(Pose(NetPoseNames[s.FramesSet - 10], idleFrames));
                break;
            }
        }
        if (sr != null) sr.color = NetPlayerSnapshot.UnpackColor(s.Color);
        if (s.Stagger != 0 || netStaggerSeen) { netStaggerSeen = true; float sf = NetCombat.UnpackStagger(s.Stagger, out bool sb, out bool sl); if (hpBar != null) hpBar.SetSub(sf, sb, sl); } // 2026-11-07: HOST の崩しのゲージ
        if (flashOverlay != null)
        {
            bool on = (s.Flags & NetCombat.FlagFlash) != 0;
            flashOverlay.enabled = on;
            if (on) { flashOverlay.color = NetPlayerSnapshot.UnpackColor(s.Flash); flashOverlay.sprite = sr.sprite; }
        }
        if (!netHpRevealed && (s.Flags & NetCombat.FlagHpBar) != 0)
        {
            netHpRevealed = true;
            if (hpBar != null) StartCoroutine(hpBar.RevealRoutine(0.25f));
        }
        if (s.Combo != 0 || (juggle != null && juggle.Open)) EnsureJuggle().NetApplyReplica(s.Combo); // 2026-10-21
    }
}
