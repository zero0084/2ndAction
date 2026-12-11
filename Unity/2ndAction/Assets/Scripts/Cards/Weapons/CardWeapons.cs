using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// 2026-12-01 カード200枚化: 新しい50枚の動き(NewCards の数値)。この端末のプレイヤー(ソロ/HOST/JOIN それぞれ自分のカード)だけ。
//  ・自動で撃つ: CRUISE SHOT / CROSSFIRE / CRESCENT GUN / ECHO CRYSTAL / BLOODFROST / FAMILIAR PACT / RETURN BLADE / STAR RAIN / ARCANE LANTERN /
//    SWORD ARRAY(撃ち出し)。前方に敵がいる時だけ撃つ。待ちは「準備できた」で止まり、溜まらない。
//  ・主攻撃に連動: FOLLOW BLADE / GUIDING LIGHT / SEEKER WINGS(空中) … PlayerController.OnMainAttackPress から(自動の操作補助の攻撃も同じ道)
//  ・主攻撃の命中: 印(FOCUS MARK / SHADOW SPIKE / VANGUARD CHARM)・連携(SYNERGY BLADE)・撃破の押しのけ(HERD SPLITTER)・BREAK
//  ・回る刃: GUARD RING / STEEL CAGE / WARD ORBIT / CRYSTAL MOON / SWORD ARRAY
//  ・被ダメージ: CardDefense(GameManager.TryDamagePlayer から)
//  マルチ: 弾/刃は既存の飛び道具と同じく、JOIN ではパペットに当たると HOST へダメージの要求(RequestHit)。
//   状態異常(冷え/出血/属性織り)・押しのけ・敵の弾を消す は位置/状態を持つ端末(ソロ/HOST)だけ(JOIN では起きない)。
public class CardWeapons : MonoBehaviour
{
    public static CardWeapons Instance { get; private set; }
    // 確認用
    public static int Marks;
    public static int Fired, FollowUps, Copies, Bounces, Pushes, BulletsErased, Reflects, ArmorCharges, ArmorUses, SynergyCharges, MoonCharges, Converges, Spikes, RecastHelps, WeaveApplied;
    public static readonly Dictionary<string, int> FiredBy = new Dictionary<string, int>();
    public static readonly Dictionary<string, int> HitsBy = new Dictionary<string, int>();
    public static readonly Dictionary<string, long> DamageBy = new Dictionary<string, long>();
    public static void ResetCounters()
    {
        Marks = 0;
        Fired = FollowUps = Copies = Bounces = Pushes = BulletsErased = Reflects = ArmorCharges = ArmorUses = SynergyCharges = MoonCharges = Converges = Spikes = RecastHelps = WeaveApplied = 0;
        FiredBy.Clear(); HitsBy.Clear(); DamageBy.Clear();
        CardShot.Spawned = CardShot.Expired = CardShot.Missed = CardShot.Retargeted = CardShot.PierceHits = 0; CardOrbit.HitsTotal = 0;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Instance != null) return;
        var go = new GameObject("[CardWeapons]");
        DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideInHierarchy;
        Instance = go.AddComponent<CardWeapons>();
        // 浮動原点の移動(世界ごと -s 動く): 山なり/降る矢が覚えている着地点も同じだけ動かす(軌跡は FloatingOrigin が消す)
        FloatingOrigin.Shifted += s =>
        {
            foreach (var sh in CardShot.Live) if (sh != null) sh.OnOriginShift(s);
            foreach (var o in CardOrbit.All) if (o != null) o.ClearTrails();
        };
    }

    static GameManager GM => GameManager.Instance;
    static int Lv(EffectType t) => NewCards.Lv(t);
    static bool Fe(string id) => NewCards.Fe(id);
    static bool JoinSide => NetRunLauncher.IsMultiplayerRun && NetSession.IsActive && !NetCombat.Authority;

    // 2026-12-02 狙える敵: 生きている敵 + JOIN では HOST の敵の写し(ElementSystem.IsAlive は写しを除く = 状態異常は HOST/ソロだけ、のまま)
    public static bool Targetable(Component c)
    {
        if (ElementSystem.IsAlive(c)) return true;
        if (!JoinSide || c == null || !c.gameObject.activeInHierarchy) return false;
        switch (c)
        {
            case EnemyController e: return e.NetReplica && !e.IsDying;
            case WildBossBase b: return b.NetPuppet && !b.IsDead;
            case DragonController d: return d.NetPuppet && !d.IsDead;
            case MajinController m: return m.NetPuppet && !m.IsDead;
        }
        return false;
    }

    // ================================================================ ランの状態
    static readonly Dictionary<string, float> timers = new Dictionary<string, float>();   // 自動のカード: 準備の進み(秒)
    static readonly Dictionary<string, float> lastFire = new Dictionary<string, float>(); // 最後に撃った時刻(下限 0.6 秒)
    static float followReady, guidingReady, seekerReady, mirrorReady, spikeReady, wardTimer, armorReadyAt;
    static int armorHits; static bool armorCharged;
    static bool moonCharged, synergyCharged, aegisArmed = true, airHitThisAirtime, landingArmed; static float landingUntil;
    static readonly Dictionary<Component, float> focusUntil = new Dictionary<Component, float>();
    static readonly Dictionary<Component, float> vanguardUntil = new Dictionary<Component, float>();
    static readonly Dictionary<Component, float> lastMainHitOn = new Dictionary<Component, float>();
    static readonly Dictionary<Component, float> lastCardHitOn = new Dictionary<Component, float>();
    static readonly Dictionary<Component, Dictionary<string, float>> convergeHits = new Dictionary<Component, Dictionary<string, float>>();
    static readonly Dictionary<Component, float> convergeReady = new Dictionary<Component, float>();
    static readonly List<(Component victim, int frame)> pendingKills = new List<(Component, int)>();
    static int arrayOut; static float arrayBackAt;
    static float pendingBreakBonus; static int pendingBreakFrame = -1;
    static bool wasGrounded = true;

    public static void ResetRun()
    {
        timers.Clear(); lastFire.Clear();
        followReady = guidingReady = seekerReady = mirrorReady = spikeReady = 0f; wardTimer = 0f; armorReadyAt = 0f;
        armorHits = 0; armorCharged = false; moonCharged = false; synergyCharged = false; aegisArmed = true; airHitThisAirtime = false; landingArmed = false; landingUntil = 0f;
        focusUntil.Clear(); vanguardUntil.Clear(); lastMainHitOn.Clear(); lastCardHitOn.Clear(); convergeHits.Clear(); convergeReady.Clear(); pendingKills.Clear();
        arrayOut = 0; arrayBackAt = 0f; pendingBreakBonus = 0f; pendingBreakFrame = -1;
        var p0 = PlayerController.Instance;
        if (p0 != null && p0 == airRangePc && !Mathf.Approximately(airRangeApplied, 1f)) p0.ApplyFinalEvolutionRange(1f / airRangeApplied);
        airRangeApplied = 1f;
        CardOrbit.ClearAll();
        for (int i = CardShot.Live.Count - 1; i >= 0; i--) if (CardShot.Live[i] != null) Destroy(CardShot.Live[i].gameObject);
        CardShot.Live.Clear();
    }

    static bool RunLive(out PlayerController pc)
    {
        pc = PlayerController.Instance;
        var gm = GM;
        if (gm == null || pc == null || !gm.HasStarted || gm.IsGameOver) return false;
        if (NetMatch.Active && !NetMatch.IsLocalAlive) return false;
        return true;
    }

    // ================================================================ 毎フレーム
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // 開発用(マルチの試験): -c2Cards id:lv,id:lv … ランが始まったらこの端末のプレイヤーへカードを足す / 30秒ごとに数を記録([C2NET])
    static string devCards; static bool devApplied; static float devLogAt, devProbeAt;
    // 2026-12-02 マルチ総合試験: -c2NoProbe 1(JOIN の20秒ごとの試しの被弾を止める)/ -c2Log 秒(記録の間隔)
    static bool devNoProbe; static float devLogEvery = 30f;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void DevArgs()
    {
        var a = QaArgs.All;
        for (int i = 0; i < a.Length - 1; i++)
        {
            if (a[i] == "-c2Cards") devCards = a[i + 1];
            if (a[i] == "-c2NoProbe") devNoProbe = a[i + 1] != "0";
            if (a[i] == "-c2Log" && float.TryParse(a[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float s)) devLogEvery = Mathf.Max(2f, s);
        }
    }
    // 回る刃の「当たる機会」: 刃の届く所(半径 + 体の分)に入った敵(別々の数)/ 刃が当たった敵(別々の数)
    static readonly HashSet<Component> devOrbitChance = new HashSet<Component>(), devOrbitHitSet = new HashSet<Component>();
    static readonly List<Component> devBuf = new List<Component>();
    static int devFrames; static float devDtSum, devDtMax; static int devSlow;
    public static void DevNoteOrbitHit(Component v) { if (v != null) devOrbitHitSet.Add(v); }
    void DevSample()
    {
        devFrames++; float dt = Time.unscaledDeltaTime; devDtSum += dt; if (dt > devDtMax) devDtMax = dt; if (dt > 0.05f) devSlow++;
        var pc = PlayerController.Instance;
        if (pc == null || CardOrbit.All.Count == 0 || GM == null || !GM.HasStarted) return;
        float r = 0f; foreach (var o in CardOrbit.All) if (o != null) r = Mathf.Max(r, o.radius);
        devBuf.Clear();
        CardProcs.CollectTargets(pc.transform.position + Vector3.up * 0.9f, r + 0.9f, devBuf, true);
        foreach (var c in devBuf) if (c != null && Targetable(c)) devOrbitChance.Add(c);
    }
    void DevTick()
    {
        var gm = GM;
        if (devCards == null || gm == null) return;
        DevSample();
        if (!gm.HasStarted) { if (devApplied) { devOrbitChance.Clear(); devOrbitHitSet.Clear(); } devApplied = false; return; }
        if (!devApplied && gm.HasStarted && Time.timeSinceLevelLoad > 3f)
        {
            devApplied = true;
            foreach (var part in devCards.Split(','))
            {
                var kv = part.Split(':');
                var c = CardDatabase.FindBaseById(kv[0]);
                int lv = kv.Length > 1 && int.TryParse(kv[1], out int l) ? l : 9;
                if (c != null) gm.ApplyCardEffectsStacked(c, lv);
            }
            Debug.Log($"[C2NET] cards applied {devCards} authority={NetCombat.Authority} multi={NetRunLauncher.IsMultiplayerRun}");
        }
        // JOIN の防御カードの確かめ: 20秒ごとに敵の弾の被弾を1回(本当の被弾と同じ入口 → 軽減の倍率が HOST への申告に乗る)
        if (!devNoProbe && JoinSide && devApplied && Time.time >= devProbeAt && PlayerController.Instance != null)
        {
            devProbeAt = Time.time + 20f;
            if (devProbeAt > 25f) { PlayerController.Instance.TakeDamage(false, "Fireball:C2Probe", CombatScale.PlayerHit); Debug.Log($"[C2NET] join probe Fireball (TakeDamage -> HOST へ申告) claimMul={CardDefense.ClaimMul("HPZero:Fireball:C2Probe"):0.###}"); }
        }
        if (Time.time >= devLogAt)
        {
            devLogAt = Time.time + devLogEvery;
            Debug.Log($"[C2NET] fired={Fired} hits={HitsBy.Values.Sum()} dmg={DamageBy.Values.Sum()} live={CardShot.Live.Count} orbits={CardOrbit.All.Count} orbitHits={CardOrbit.HitsTotal} join={JoinSide} defReduced={CardDefense.Reduced} hostJoinReduced={CardDefense.JoinClaimsReduced}");
            // 2026-12-02 マルチ総合試験: カードごと・回る刃の機会・防御/反射/属性・敵の同期の数・フレーム時間・メモリ
            var nc = NetCombat.Instance;
            int blades = 0; foreach (var o in CardOrbit.All) if (o != null) blades += o.Count;
            Debug.Log($"[C2MP] t={Time.time:0} dist={gm.MaxDistance:0} join={JoinSide} " +
                $"by=[{string.Join(" ", FiredBy.OrderBy(k => k.Key).Select(k => k.Key + ":" + k.Value + "/" + (HitsBy.TryGetValue(k.Key, out int h) ? h : 0)))}] " +
                $"orbitBy=[{string.Join(" ", HitsBy.Where(k => !FiredBy.ContainsKey(k.Key)).OrderBy(k => k.Key).Select(k => k.Key + ":" + k.Value))}] " +
                $"orbitChance={devOrbitChance.Count} orbitHitEnemies={devOrbitHitSet.Count} blades={blades} live={CardShot.Live.Count} " +
                $"def={CardDefense.Reduced} shieldBlocks={GameManager.ShieldBlocks} reflects={Reflects} erased={BulletsErased} armorUses={ArmorUses} moon={MoonCharges} synergy={SynergyCharges} " +
                $"copies={Copies} converge={Converges} marks={Marks} spikes={Spikes} weave={WeaveApplied} recast={RecastHelps} pushes={Pushes} " +
                $"burn={ElementSystem.BurnProcs} chill={ElementSystem.ChillProcs} bolt={ElementSystem.LightningProcs} bleed={ElementSystem.BleedProcs} lifesteal={ElementTelemetry.LifestealHeals} " +
                $"proxy[{NetCardProxy.Summary()}] freeze={ElementSystem.FreezeProcs} wind={ElementSystem.WindBlades} elemDmg={ElementSystem.ElementDamage} " +
                $"net[{(nc != null ? $"spawns={nc.StatSpawns} dmgEvents={nc.StatDamageEvents} deaths={nc.StatDeaths} reqSent={nc.StatHitRequestsSent} reqApplied={nc.StatHitRequestsApplied} reqIgnored={nc.StatHitRequestsIgnored} dup={nc.StatDuplicateHits} sig={nc.DebugSignature()}" : "-")}] " +
                $"fps={(devDtSum > 0f ? devFrames / devDtSum : 0f):0.0} worstMs={devDtMax * 1000f:0} slow50={devSlow} monoMB={System.GC.GetTotalMemory(false) / 1048576} unityMB={UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576} lives={gm.Lives}/{gm.maxLives}");
            devFrames = 0; devDtSum = 0f; devDtMax = 0f; devSlow = 0;
        }
    }
#endif

    void Update()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        DevTick();
#endif
        if (!RunLive(out var pc)) { if (CardOrbit.All.Count > 0 && (GM == null || !GM.HasStarted || GM.IsGameOver)) CardOrbit.ClearAll(); return; }
        float dt = Time.deltaTime;
        if (dt <= 0f) return; // 一時停止/カード選択/ヒットストップ: 待ちも進まない
        TickOrbits(pc);
        TickAir(pc);
        CardDefense.Tick(pc);
        TickPendingKills();
        TickAuto(pc, dt);
        TickWard(pc, dt);
        CleanMarks();
    }

    // ---------------------------------------------------------------- 自動で撃つカード
    struct Auto { public string id; public EffectType t; public float baseInterval; public bool family; }
    static float BaseIntervalOf(string id, int lv)
    {
        switch (id)
        {
            case "cruise_shot": return NewCards.CruiseInterval(lv);
            case "crossfire": return NewCards.CrossInterval(lv);
            case "crescent_gun": return NewCards.ArcInterval(lv);
            case "echo_crystal": return NewCards.EchoInterval(lv);
            case "bloodfrost": return NewCards.LanceInterval(lv);
            case "familiar_pact": return NewCards.FamiliarInterval(lv);
            case "return_blade": return NewCards.ReturnInterval(lv);
            case "star_rain": return NewCards.StarInterval(lv);
            case "arcane_lantern": return NewCards.LanternInterval(lv);
            case "sword_array": return NewCards.ArrayInterval(lv);
        }
        return 2f;
    }
    // SIEGE PACT の間隔の代償が掛かるカード(直進/砲弾/往復)
    static bool SiegeFamily(string id) => id == "cruise_shot" || id == "crossfire" || id == "crescent_gun" || id == "bloodfrost" || id == "return_blade" || id == "follow_blade" || id == "echo_crystal";
    static readonly (string id, EffectType t)[] AutoCards =
    {
        ("cruise_shot", EffectType.CruiseShotLevel), ("crossfire", EffectType.CrossFireLevel), ("crescent_gun", EffectType.ArcCannonLevel),
        ("echo_crystal", EffectType.EchoCrystalLevel), ("bloodfrost", EffectType.BloodFrostLanceLevel), ("familiar_pact", EffectType.FamiliarPactLevel),
        ("return_blade", EffectType.ReturnBladeLevel), ("star_rain", EffectType.StardustRainLevel), ("arcane_lantern", EffectType.ArcaneLampLevel),
        ("sword_array", EffectType.SwordArrayLevel),
    };

    // 自動のカードの間隔(短縮の合計は元の 55% まで・0.6 秒より短くしない。SIEGE PACT の代償は短縮とは別に掛ける)
    public static float IntervalOf(string id)
    {
        var c = NewCards.Find(id);
        int lv = Lv(c.type);
        if (lv <= 0) return 0f;
        float b = BaseIntervalOf(id, lv);
        if (id == "cruise_shot" && Fe(id)) b *= 0.85f;
        float cut = 0f; int l2;
        if ((l2 = Lv(EffectType.CruiseChantLevel)) > 0) cut += NewCards.CruiseCastInterval(l2);
        if ((l2 = Lv(EffectType.PriceChantLevel)) > 0) cut += NewCards.CastingInterval(l2);
        float mul = Mathf.Max(NewCards.IntervalMinScale, 1f - cut);
        if (SiegeFamily(id) && Lv(EffectType.HeavyGunPactLevel) > 0) mul *= NewCards.SiegeIntervalMul;
        return Mathf.Max(NewCards.IntervalFloorSeconds, b * mul);
    }

    void TickAuto(PlayerController pc, float dt)
    {
        float facing = pc.FacingSign;
        foreach (var (id, t) in AutoCards)
        {
            int lv = Lv(t);
            if (lv <= 0) { timers.Remove(id); continue; }
            float iv = IntervalOf(id);
            timers.TryGetValue(id, out float tm);
            tm = Mathf.Min(iv, tm + dt); // 溜めない(準備できたら止まる)
            timers[id] = tm;
            if (tm < iv) continue;
            if (lastFire.TryGetValue(id, out float lf) && Time.time - lf < NewCards.IntervalFloorSeconds) continue;
            if (id == "sword_array" && (arrayOut > 0 || CardOrbit.All.Find(o => o != null && o.cardId == id) == null)) continue;
            var target = FindTarget(pc.transform.position + Vector3.up * 0.8f, NewCards.SeekAhead, facing, null, true);
            if (target == null) continue; // 敵がいない時は撃たない(待ちは溜まらない)
            if (CardShot.Live.Count >= NewCards.LiveShotCap) continue;
            FireAuto(pc, id, lv, target, facing);
            timers[id] = 0f; lastFire[id] = Time.time;
        }
    }

    static void Count(string id) { Fired++; FiredBy.TryGetValue(id, out int n); FiredBy[id] = n + 1; }

    void FireAuto(PlayerController pc, string id, int lv, Component target, float facing)
    {
        Vector3 muzzle = pc.transform.position + new Vector3(facing * 0.7f, 0.9f, 0f);
        Count(id);
        switch (id)
        {
            case "cruise_shot":
                if (Fe(id)) { float k = NewCards.CruisePower(lv) * 0.75f; Straight(id, muzzle + Vector3.up * 0.18f, facing, k, Art.Bullet, new Color(1f, 0.75f, 0.35f), true); Straight(id, muzzle - Vector3.up * 0.18f, facing, k, Art.Bullet, new Color(1f, 0.75f, 0.35f), true); }
                else Straight(id, muzzle, facing, NewCards.CruisePower(lv), Art.Bullet, new Color(1f, 0.75f, 0.35f), true);
                break;
            case "crossfire":
                {
                    var s = Straight(id, muzzle, facing, NewCards.CrossStraight(lv), Art.Bullet, new Color(1f, 0.55f, 0.3f), true);
                    if (s != null && Fe(id)) s.pierce = Mathf.Min(NewCards.PierceCap, s.pierce + 1);
                    Homing(id, muzzle + Vector3.up * 0.3f, new Vector2(facing, 0.8f), NewCards.CrossHoming(lv), target, Art.Orb, new Color(1f, 0.5f, 0.85f), true);
                    break;
                }
            case "crescent_gun": ArcShell(pc, id, lv, target); break;
            case "echo_crystal":
                {
                    var s = Straight(id, muzzle, facing, NewCards.EchoPower(lv), Art.Crystal, new Color(0.55f, 1f, 0.95f), true, false);
                    if (s != null) { int bounces = NewCards.EchoBounces(Fe(id)); s.onHitVictim = (shot, v) => Bounce(shot, v, bounces); }
                    break;
                }
            case "bloodfrost":
                {
                    var s = Straight(id, muzzle, facing, NewCards.LancePower(lv), Art.Lance, new Color(0.75f, 0.85f, 1f), true);
                    if (s != null) { s.pierce = Mathf.Min(NewCards.PierceCap, s.pierce + 1); s.onHitVictim = (shot, v) => BloodFrost(v, lv); }
                    break;
                }
            case "familiar_pact":
                {
                    int n = Fe(id) ? 3 : 2;
                    Vector3 fam = pc.transform.position + new Vector3(-facing * 0.6f, 1.9f, 0f);
                    if (TakeFx()) OneShotSpriteEffect.CreateTweened(KitProjectile.Ring != null ? KitProjectile.Ring : KitArt.WhiteSprite(), fam, new Color(0.8f, 0.6f, 1f, 0.85f), 0.2f, 0.3f, 0.8f, -1f, 0f);
                    for (int i = 0; i < n; i++) Homing(id, fam, new Vector2(facing, 0.6f - 0.6f * i), NewCards.FamiliarPower(lv), target, Art.Orb, new Color(0.8f, 0.55f, 1f), true);
                    break;
                }
            case "return_blade":
                {
                    float size = Fe(id) ? 1.4f : 1f;
                    var s = CardShot.Create(id, ShotMotion.Return, Art.Blade, muzzle, new Vector2(facing, 0f), 15f, 0.85f * RangeMul(true), new Vector2(0.9f, 0.9f) * size, new Vector2(0.8f, 0.8f) * size, new Color(0.6f, 0.95f, 1f), Want(id, NewCards.ReturnPower(lv), true));
                    s.autoFire = true; s.pierce = 99;
                    if (Fe(id)) s.onHitVictim = (shot, v) => { }; // 帰りの強化は VictimScale(往路/復路)で
                    break;
                }
            case "star_rain": StarRain(pc, id, lv, target); break;
            case "arcane_lantern":
                {
                    Vector3 lamp = pc.transform.position + new Vector3(facing * 0.3f, 2.0f, 0f);
                    // 2026-12-11 初回アップデート(依頼J の未解決): 狙う敵へ向けて撃つ。前は斜め上へ撃っていたので、
                    //  曲がれる半径(15m/s・300度/秒 ≒ 2.9m)より近い敵の周りを回って当たらなかった(1.6m で命中 0 / 6m では当たる)
                    Vector2 aim = new Vector2(facing, 0.5f);
                    if (target != null) { Vector2 to = (Vector2)(CardProcs.CenterOf(target) - lamp); if (to.sqrMagnitude > 0.01f) aim = to.normalized; }
                    if (Fe(id)) { float k = NewCards.LanternPower(lv) * 0.75f; Homing(id, lamp, Quaternion.Euler(0f, 0f, 20f) * aim, k, target, Art.Orb, new Color(0.7f, 0.6f, 1f), true); Homing(id, lamp, Quaternion.Euler(0f, 0f, -20f) * aim, k, target, Art.Orb, new Color(0.7f, 0.6f, 1f), true); }
                    else Homing(id, lamp, aim, NewCards.LanternPower(lv), target, Art.Orb, new Color(0.7f, 0.6f, 1f), true);
                    break;
                }
            case "sword_array":
                {
                    var ring = CardOrbit.All.Find(o => o != null && o.cardId == id);
                    int n = Mathf.Min(ring.Count, Fe(id) ? 2 : 1);
                    for (int i = 0; i < n; i++) Homing(id, ring.BladePosition(i), new Vector2(facing, 0.3f), NewCards.ArrayLaunchPower(lv), target, Art.Blade, new Color(0.85f, 0.7f, 1f), true);
                    arrayOut = n; arrayBackAt = Time.time + 1f; ring.SetHidden(n);
                    break;
                }
        }
    }

    // ---------------------------------------------------------------- 主攻撃の1押し(PlayerController.OnMainAttackPress)
    public static void OnMainAttackPress(PlayerController pc)
    {
        if (pc == null || pc != PlayerController.Instance || !RunLive(out _)) return;
        float facing = pc.FacingSign;
        Vector3 muzzle = pc.transform.position + new Vector3(facing * 0.8f, 0.95f, 0f);
        int lv;
        if ((lv = Lv(EffectType.ChaseSwordLevel)) > 0 && Time.time >= followReady)
        {
            followReady = Time.time + NewCards.FollowCooldown * (Lv(EffectType.HeavyGunPactLevel) > 0 ? NewCards.SiegeIntervalMul : 1f);
            Count("follow_blade");
            float k = NewCards.FollowPower(lv);
            Straight("follow_blade", muzzle, facing, k, Art.Sword, new Color(0.9f, 0.95f, 1f), false);
            if (Fe("follow_blade"))
                for (int s = -1; s <= 1; s += 2) Straight("follow_blade", muzzle + new Vector3(0f, 0.3f * s, 0f), facing, k * 0.25f, Art.Sword, new Color(0.8f, 0.9f, 1f, 0.85f), false, true, 0.7f, 6f * s);
        }
        if ((lv = Lv(EffectType.GuidingArrowLevel)) > 0 && Time.time >= guidingReady)
        {
            guidingReady = Time.time + NewCards.GuidingCooldown;
            var target = FindTarget(muzzle, NewCards.HomingRange, facing, null, true);
            Count("guiding_light");
            if (Fe("guiding_light")) { float k = NewCards.GuidingPower(lv) * 0.75f; Homing("guiding_light", muzzle, new Vector2(facing, 0.6f), k, target, Art.Arrow, new Color(1f, 0.95f, 0.55f), false); Homing("guiding_light", muzzle, new Vector2(facing, -0.4f), k, target, Art.Arrow, new Color(1f, 0.95f, 0.55f), false); }
            else Homing("guiding_light", muzzle, new Vector2(facing, 0.4f), NewCards.GuidingPower(lv), target, Art.Arrow, new Color(1f, 0.95f, 0.55f), false);
        }
        if ((lv = Lv(EffectType.GuidingWingsLevel)) > 0 && !pc.IsGrounded && Time.time >= seekerReady)
        {
            seekerReady = Time.time + NewCards.SeekerCooldown;
            var target = FindTarget(muzzle, NewCards.HomingRange, facing, null, true);
            Count("seeker_wings");
            int n = Fe("seeker_wings") ? 2 : 1;
            for (int i = 0; i < n; i++) Homing("seeker_wings", muzzle, new Vector2(facing, 0.2f - 0.6f * i), NewCards.SeekerPower(lv), target, Art.Orb, new Color(0.6f, 0.9f, 1f), false);
        }
    }

    // ---------------------------------------------------------------- 弾の作り方(共通)
    static class Art
    {
        public static Sprite Sword => KitProjectile.Slash != null ? KitProjectile.Slash : KitArt.WhiteSprite();
        public static Sprite Bullet => KitProjectile.SkyBolt != null ? KitProjectile.SkyBolt : KitArt.WhiteSprite();
        public static Sprite Orb => KitProjectile.Orb != null ? KitProjectile.Orb : KitArt.WhiteSprite();
        public static Sprite Arrow => KitProjectile.Arrow != null ? KitProjectile.Arrow : KitArt.WhiteSprite();
        public static Sprite Lance => KitProjectile.ThunderSpear != null ? KitProjectile.ThunderSpear : KitArt.WhiteSprite();
        public static Sprite Crystal => KitProjectile.Orb != null ? KitProjectile.Orb : KitArt.WhiteSprite();
        public static Sprite Blade => KitProjectile.ShurikenSprite();
        public static Sprite Burst => KitProjectile.Burst != null ? KitProjectile.Burst : KitArt.WhiteSprite();
        public static Sprite Ring => KitProjectile.Ring != null ? KitProjectile.Ring : KitArt.WhiteSprite();
    }

    // 欲しいダメージ = 追加攻撃の基準 × 係数 × (1 + 系統の補助)
    static float Want(string id, float coef, bool auto, bool straightFamily = false)
    {
        float add = 0f; int lv;
        if ((lv = Lv(EffectType.HeavyGunPactLevel)) > 0 && (straightFamily || SiegeFamily(id))) add += NewCards.SiegePower(lv);
        if (auto && (lv = Lv(EffectType.PriceChantLevel)) > 0) add += NewCards.CastingPower(lv);
        return CardProcs.ProcBase * coef * (1f + add);
    }
    static float RangeMul(bool auto)
    {
        float r = 0f; int lv;
        if ((lv = Lv(EffectType.TailwindRangeLevel)) > 0) r += NewCards.Tailwind(lv);
        if (auto && (lv = Lv(EffectType.CruiseChantLevel)) > 0) r += NewCards.CruiseCastRange(lv);
        return 1f + Mathf.Min(0.9f, r);
    }
    static int StraightPierce(string id)
    {
        int p = 0, lv;
        if ((lv = Lv(EffectType.PierceKitLevel)) > 0) p += NewCards.PierceTuning(lv) + (Fe("pierce_tuning") ? 1 : 0);
        if ((lv = Lv(EffectType.HeavyGunPactLevel)) > 0) p += NewCards.SiegePierce(lv);
        return Mathf.Min(NewCards.PierceCap, p);
    }
    static float Falloff => Fe("siege_pact") ? 0.1f : 0.25f;

    static CardShot Straight(string id, Vector3 pos, float facing, float coef, Sprite art, Color tint, bool auto, bool tuned = true, float scale = 1f, float angleDeg = 0f, bool copy = false)
    {
        if (CardShot.Live.Count >= NewCards.LiveShotCap) return null;
        float a = angleDeg * Mathf.Deg2Rad;
        Vector2 d = new Vector2(facing * Mathf.Cos(a), Mathf.Sin(a));
        const float speed = 22f;
        float life = NewCards.StraightRange / speed * RangeMul(auto);
        var s = CardShot.Create(id, ShotMotion.Straight, art, pos, d, speed, life, new Vector2(0.7f, 0.22f) * scale, new Vector2(0.75f, 0.4f) * scale, tint, Want(id, coef, auto), Color.Lerp(tint, Color.white, 0.45f) * new Color(1f, 1f, 1f, 0.75f), 0.09f, 0.1f * scale); // 直進弾: 鋭く短い光の筋(主攻撃の斬撃と見分ける)
        s.autoFire = auto; s.isCopy = copy; s.pierceFalloff = Falloff;
        if (tuned) s.pierce = StraightPierce(id);
        else if (Lv(EffectType.HeavyGunPactLevel) > 0 && SiegeFamily(id)) s.pierce = NewCards.SiegePierce(Lv(EffectType.HeavyGunPactLevel));
        if (!copy) TrySplit(s, facing);
        return s;
    }

    static CardShot Homing(string id, Vector3 pos, Vector2 dir, float coef, Component target, Sprite art, Color tint, bool auto, bool copy = false, bool followUp = false)
    {
        if (CardShot.Live.Count >= NewCards.LiveShotCap) return null;
        float life = NewCards.HomingRange / 15f * RangeMul(auto);
        var s = CardShot.Create(id, ShotMotion.Homing, art, pos, dir, 15f, life, new Vector2(0.45f, 0.45f), new Vector2(0.5f, 0.5f), tint, Want(id, coef, auto), new Color(tint.r, tint.g, tint.b, 0.55f), 0.3f, 0.2f, Art.Orb); // 追尾魔法: 光球 + 曲がる軌跡を長めに
        s.autoFire = auto; s.isCopy = copy; s.isFollowUp = followUp; s.target = target;
        float turn = 300f; int lv;
        if ((lv = Lv(EffectType.WindReadingLevel)) > 0) turn *= 1f + NewCards.WindReader(lv);
        s.turnDegPerSec = turn;
        if ((lv = Lv(EffectType.RecallMarkLevel)) > 0) s.retargets = Mathf.Min(NewCards.RetargetCap, NewCards.Retargets(lv) + (Fe("retarget_seal") ? 1 : 0));
        if (!copy && !followUp) TrySplit(s, dir.x >= 0f ? 1f : -1f);
        return s;
    }

    // SPLIT PACT: 直進/追尾の弾に小さな分身(分身/追撃/回る刃からは出ない。1発の分身の合計は元の 120% まで)
    static void TrySplit(CardShot s, float facing)
    {
        int lv = Lv(EffectType.SplitPactLevel);
        if (lv <= 0 || s == null || s.isCopy || s.isFollowUp) return;
        int n = Fe("split_pact") ? 2 : 1;
        float k = Mathf.Min(NewCards.SplitPower(lv), 1.2f / n);
        for (int i = 0; i < n; i++)
        {
            float ang = (i == 0 ? 9f : -9f);
            CardShot c;
            if (s.motion == ShotMotion.Homing)
                c = Homing(s.cardId, s.transform.position, Quaternion.Euler(0f, 0f, ang) * s.dir, 1f, s.target, KitProjectile.Orb, new Color(1f, 1f, 1f, 0.7f), s.autoFire, true);
            else
                c = Straight(s.cardId, s.transform.position, facing, 1f, KitProjectile.SkyBolt, new Color(1f, 1f, 1f, 0.7f), s.autoFire, false, 0.7f, ang, true);
            if (c == null) continue;
            c.want = s.want * k; c.pierce = 0;
            c.ResyncDamage(); // 2026-12-11: 以前は最初の Update まで 1 発分(want 20 前後)のまま → 生まれた直後に当たると分身が本体並みに強かった(依頼J の実測 64/65/49 の原因)
            c.transform.localScale = Vector3.one * 0.7f;
            Copies++;
        }
    }

    void ArcShell(PlayerController pc, string id, int lv, Component target)
    {
        Vector3 from = pc.transform.position + new Vector3(pc.FacingSign * 0.5f, 1.2f, 0f);
        Vector3 to = CardProcs.CenterOf(target);
        float r = NewCards.ArcRadius(lv), power = NewCards.ArcPower(lv);
        var s = CardShot.Create(id, ShotMotion.Arc, Art.Orb, from, Vector2.right, 0f, 0.75f * Mathf.Lerp(1f, RangeMul(true), 0.3f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Color(1f, 0.85f, 0.4f), Want(id, power, true));
        s.arcTo = to; s.arcHeight = 2.6f; s.autoFire = true; s.target = target;
        float want = s.want;
        s.onLand = (shot, at) => Blast(id, at, r, want, new Color(1f, 0.75f, 0.3f, 0.9f), shot.Hits == 0 && !BlastWillHit(at, r) ? shot : null);
    }

    static bool BlastWillHit(Vector3 at, float r) { areaBuf.Clear(); CardProcs.CollectTargets(at, r, areaBuf, true); return areaBuf.Count > 0; }

    // 範囲の一撃: 止まった弾(短い寿命・何体でも)。missOf: 何にも当たらなかった時に RECAST に数える元の弾
    static CardShot Blast(string id, Vector3 at, float radius, float want, Color fx, CardShot missOf = null)
    {
        if (TakeFx()) OneShotSpriteEffect.CreateTweened(Art.Burst, at, Dim(fx), 0.22f, radius * 0.35f, radius * 0.95f, -1f, 0f);
        if (missOf != null) OnShotMissed(missOf);
        var s = CardShot.Create(id, ShotMotion.Straight, Art.Burst, at, Vector2.right, 0f, 0.12f, Vector2.zero, new Vector2(radius * 1.8f, radius * 1.8f), Color.clear, want);
        s.pierce = 99; s.isFollowUp = true; s.pierceFalloff = 0f;
        return s;
    }

    void StarRain(PlayerController pc, string id, int lv, Component target)
    {
        int n = NewCards.StarCount(lv);
        float width = 3f * (Fe(id) ? 1.4f : 1f);
        Vector3 c = CardProcs.CenterOf(target);
        float ground = c.y - 0.6f;
        float want = Want(id, NewCards.StarPower(lv), true);
        for (int i = 0; i < n; i++)
        {
            float x = c.x + Mathf.Lerp(-width * 0.5f, width * 0.5f, n == 1 ? 0.5f : i / (float)(n - 1)) + Random.Range(-0.2f, 0.2f);
            var s = CardShot.Create(id, ShotMotion.Fall, Art.Arrow, new Vector3(x - 1.2f, c.y + 6f, 0f), Vector2.down, 0f, 0.32f + 0.05f * i, new Vector2(0.55f, 0.16f), new Vector2(0.35f, 0.7f), new Color(1f, 0.95f, 0.6f), want, new Color(1f, 0.95f, 0.6f, 0.4f));
            s.arcTo = new Vector3(x, ground, 0f); s.autoFire = true; s.pierce = 1;
            if (i > 0) s.isCopy = true; // 1本の外れでだけ RECAST に数える
        }
    }

    static void Bounce(CardShot shot, Component from, int left)
    {
        if (left <= 0 || shot == null) return;
        var next = FindTarget(CardProcs.CenterOf(from), NewCards.EchoBounceRange, 0f, from, false);
        if (next == null) return;
        var b = Homing(shot.cardId, CardProcs.CenterOf(from), (CardProcs.CenterOf(next) - CardProcs.CenterOf(from)).normalized, 1f, next, Art.Crystal, new Color(0.55f, 1f, 0.95f), shot.autoFire, false, true);
        if (b == null) return;
        b.want = shot.want * NewCards.EchoBounceMul; b.turnDegPerSec = 900f; b.speed = 18f;
        b.onHitVictim = (s2, v2) => Bounce(s2, v2, left - 1);
        Bounces++;
    }

    static void BloodFrost(Component v, int lv)
    {
        if ((JoinSide && !NetCardProxy.Active) || v == null || !ElementSystem.IsAlive(v)) return; // 2026-12-03: JOIN も(状態は NetCardProxy で HOST へ)
        var st = ElementStatus.For(v);
        if (st == null) return;
        float scale = ElementSystem.DamageScale;
        bool fe = Fe("bloodfrost");
        st.AddChill(NewCards.LanceChill(lv) * (fe ? 1.3f : 1f), 2f, 0, 0f);
        st.AddBleed(NewCards.LanceBleedDps(lv) * scale * (fe ? 1.3f : 1f), 3f, 0f);
        ElementVfx.ChillApplied(v, false);
    }

    // ---------------------------------------------------------------- 回る刃
    void TickOrbits(PlayerController pc)
    {
        int lv;
        float tightDmg = (lv = Lv(EffectType.TightRingPactLevel)) > 0 ? NewCards.TightPower(lv) : 0f;
        bool tight = lv > 0;
        float rMul = tight ? NewCards.TightRadiusMul : 1f, iMul = tight ? NewCards.TightIntervalMul : 1f;
        float k = 1f + tightDmg;
        // GUARD RING
        if ((lv = Lv(EffectType.GuardRingLevel)) > 0)
        {
            bool fe = Fe("guard_ring");
            var o = Ring("guard_ring", fe ? 4 : NewCards.RingBlades(lv), NewCards.OrbitRadius * rMul, 230f, Art.Blade, new Color(0.7f, 1f, 0.8f), new Vector2(0.55f, 0.55f), true);
            o.want = CardProcs.ProcBase * NewCards.RingPower(lv) * k; o.hitInterval = NewCards.OrbitHitInterval * iMul;
        }
        else CardOrbit.Remove("guard_ring");
        if ((lv = Lv(EffectType.SteelCagePactLevel)) > 0)
        {
            var o = Ring("steel_cage", Fe("steel_cage") ? 5 : 3, (NewCards.OrbitRadius + 0.35f) * rMul, -170f, Art.Sword, new Color(0.85f, 0.85f, 0.95f), new Vector2(0.9f, 0.32f), false);
            o.want = CardProcs.ProcBase * NewCards.CagePower(lv) * k; o.hitInterval = NewCards.OrbitHitInterval * iMul;
        }
        else CardOrbit.Remove("steel_cage");
        if ((lv = Lv(EffectType.GuardOrbitLevel)) > 0)
        {
            var o = Ring("ward_orbit", 2, (NewCards.OrbitRadius + 0.15f) * rMul, 260f, Art.Blade, new Color(0.6f, 0.85f, 1f), new Vector2(0.5f, 0.5f), true);
            o.want = CardProcs.ProcBase * NewCards.WardOrbitPower(lv) * k; o.hitInterval = NewCards.OrbitHitInterval * iMul;
        }
        else CardOrbit.Remove("ward_orbit");
        if ((lv = Lv(EffectType.CrystalSatelliteLevel)) > 0)
        {
            var o = Ring("crystal_moon", 1, (NewCards.OrbitRadius - 0.3f) * rMul, 150f, Art.Crystal, moonCharged ? new Color(1f, 1f, 0.7f) : new Color(0.75f, 0.85f, 1f), new Vector2(0.38f, 0.38f), false);
            o.want = CardProcs.ProcBase * NewCards.MoonPower(lv) * k; o.hitInterval = NewCards.OrbitHitInterval * iMul;
        }
        else CardOrbit.Remove("crystal_moon");
        if ((lv = Lv(EffectType.SwordArrayLevel)) > 0)
        {
            var o = Ring("sword_array", Fe("sword_array") ? 4 : 2, (NewCards.OrbitRadius + 0.55f) * rMul, 120f, Art.Sword, new Color(0.85f, 0.7f, 1f), new Vector2(0.8f, 0.26f), false);
            o.want = CardProcs.ProcBase * NewCards.ArrayOrbitPower(lv) * k; o.hitInterval = NewCards.OrbitHitInterval * iMul;
            if (arrayOut > 0 && Time.time >= arrayBackAt) { arrayOut = 0; o.SetHidden(0); }
        }
        else { CardOrbit.Remove("sword_array"); arrayOut = 0; }
    }

    static CardOrbit Ring(string id, int count, float radius, float speed, Sprite art, Color tint, Vector2 vis, bool spin)
    {
        var o = CardOrbit.Ensure(id);
        bool restyle = o.sprite != art || o.tint != tint;
        o.sprite = art; o.tint = tint; o.visualScale = vis; o.colliderSize = new Vector2(Mathf.Max(0.45f, vis.x * 0.9f), Mathf.Max(0.45f, vis.y * 1.4f));
        o.radius = radius; o.degPerSec = speed; o.spinVisual = spin;
        if (o.Count != count) o.SetCount(count); else if (restyle) o.Restyle();
        return o;
    }

    public static float OrbitVictimMul(CardOrbit o, Component victim) => FocusMul(victim);
    public static void OnOrbitHit(CardOrbit o, Component victim, int dmg)
    {
        Tally(o.cardId, dmg);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        DevNoteOrbitHit(victim);
#endif
        NoteCardHit(o.cardId, victim, dmg, false);
    }

    // WARD ORBIT: 一定の間隔で近くの壊せる敵の弾を1発消す(Shield とは別。消せない弾・死神の特別な弾は FireballController ではない)
    void TickWard(PlayerController pc, float dt)
    {
        int lv = Lv(EffectType.GuardOrbitLevel);
        if (lv <= 0) { wardTimer = 0f; return; }
        float iv = Fe("ward_orbit") ? 3f : NewCards.WardOrbitInterval(lv);
        wardTimer = Mathf.Min(iv, wardTimer + dt);
        if (wardTimer < iv) return;
        Vector3 c = pc.transform.position + Vector3.up * 0.9f;
        if (JoinSide)
        {
            // 2026-12-03: 敵の弾は HOST の物。JOIN は写しの中から一番近い消せる弾を選んで HOST へ頼む(HOST が種類と距離を確かめて消す)
            if (!NetCardProxy.Active) return;
            Vector3 at0;
            if (!NetAttackSync.JoinRequestErase(c, NewCards.WardOrbitReach, out at0)) return;
            wardTimer = 0f; BulletsErased++; NetCardProxy.EraseSent++;
            if (TakeFx()) OneShotSpriteEffect.CreateTweened(Art.Ring, at0, Dim(new Color(0.6f, 0.9f, 1f, 0.95f)), 0.25f, 0.2f, 1.1f, -1f, 0f);
            if (Fe("ward_orbit"))
            {
                var t0 = FindTarget(at0, NewCards.HomingRange, pc.FacingSign, null, true);
                if (t0 != null) Homing("ward_orbit", at0, Vector2.up, 0.3f, t0, Art.Crystal, new Color(0.6f, 0.9f, 1f), false, false, true);
            }
            return;
        }
        FireballController best = null; float bd = NewCards.WardOrbitReach;
        foreach (var f in FindObjectsByType<FireballController>(FindObjectsSortMode.None))
        {
            if (f == null || f.reflected) continue;
            float d = Vector2.Distance(f.transform.position, c);
            if (d < bd) { bd = d; best = f; }
        }
        if (best == null) return;
        wardTimer = 0f; BulletsErased++;
        Vector3 at = best.transform.position;
        if (TakeFx()) OneShotSpriteEffect.CreateTweened(Art.Ring, at, Dim(new Color(0.6f, 0.9f, 1f, 0.95f)), 0.25f, 0.2f, 1.1f, -1f, 0f);
        Destroy(best.gameObject);
        if (Fe("ward_orbit"))
        {
            var t = FindTarget(at, NewCards.HomingRange, pc.FacingSign, null, true);
            if (t != null) Homing("ward_orbit", at, Vector2.up, 0.3f, t, Art.Crystal, new Color(0.6f, 0.9f, 1f), false, false, true);
        }
    }

    // ---------------------------------------------------------------- 狙い
    static readonly List<Component> areaBuf = new List<Component>();
    public static Component FindTarget(Vector3 from, float range, float facing, Component exclude, bool preferMark)
    {
        areaBuf.Clear();
        CardProcs.CollectTargets(from, range, areaBuf, true);
        Component best = null; float bestScore = float.MaxValue;
        foreach (var c in areaBuf)
        {
            if (c == null || c == exclude || !Targetable(c)) continue;
            Vector3 p = CardProcs.CenterOf(c);
            float dx = p.x - from.x;
            if (facing != 0f && dx * facing < -1.5f) continue; // 後ろの敵は狙わない(少しだけ許す)
            float score = (p - from).sqrMagnitude;
            if (preferMark && focusUntil.TryGetValue(c, out float fu) && fu > Time.time) score *= 0.1f; // FOCUS MARK の印を先に
            if (score < bestScore) { bestScore = score; best = c; }
        }
        return best;
    }

    // ---------------------------------------------------------------- 当たった時
    static void Tally(string id, int dmg)
    {
        HitsBy.TryGetValue(id, out int n); HitsBy[id] = n + 1;
        DamageBy.TryGetValue(id, out long d); DamageBy[id] = d + dmg;
    }

    static float FocusMul(Component victim)
    {
        int lv = Lv(EffectType.FocusMarkLevel);
        if (lv > 0 && victim != null && focusUntil.TryGetValue(victim, out float u) && u > Time.time) return 1f + NewCards.FocusPct(lv);
        return 1f;
    }

    public static float ShotVictimMul(CardShot s, Component victim)
    {
        float m = FocusMul(victim);
        if (s.motion == ShotMotion.Return && s.Returning && Fe("return_blade")) m *= 1.5f; // RETURN BLADE の FE: 帰りを強く
        int lv;
        var pc = PlayerController.Instance;
        if ((lv = Lv(EffectType.FarStrikeLevel)) > 0 && pc != null && Mathf.Abs(CardProcs.CenterOf(victim).x - pc.transform.position.x) >= NewCards.RangeMarkMeters) m *= 1f + NewCards.RangeMark(lv);
        return m;
    }

    public static void OnShotHit(CardShot s, Component victim, int dmg)
    {
        Tally(s.cardId, dmg);
        NoteCardHit(s.cardId, victim, dmg, s.isFollowUp && s.cardId == "convergence");
        TryWeave(victim);
    }

    // カードの追加攻撃が当たった(弾/刃): 装甲・連携・集中砲火
    static void NoteCardHit(string cardId, Component victim, int dmg, bool convergeSelf)
    {
        int lv;
        if ((lv = Lv(EffectType.ArcaneArmorLevel)) > 0 && !armorCharged && Time.time >= armorReadyAt)
        {
            if (++armorHits >= NewCards.ArmorHits(lv)) { armorHits = 0; armorCharged = true; ArmorCharges++; }
        }
        if (victim == null) return;
        lastCardHitOn[victim] = Time.time;
        if ((lv = Lv(EffectType.SynergyEdgeLevel)) > 0 && !synergyCharged && lastMainHitOn.TryGetValue(victim, out float mt) && Time.time - mt <= NewCards.SynergyWindow) { synergyCharged = true; SynergyCharges++; }
        if (!convergeSelf && (lv = Lv(EffectType.FocusFireLevel)) > 0 && Targetable(victim)) Converge(cardId, victim, lv);
    }

    static void Converge(string cardId, Component victim, int lv)
    {
        if (!convergeHits.TryGetValue(victim, out var m)) convergeHits[victim] = m = new Dictionary<string, float>();
        m[cardId] = Time.time;
        int kinds = 0;
        foreach (var kv in m) if (Time.time - kv.Value <= NewCards.ConvergeWindow) kinds++;
        if (kinds < 2) return;
        if (convergeReady.TryGetValue(victim, out float r) && Time.time < r) return;
        convergeReady[victim] = Time.time + NewCards.ConvergeCooldown;
        m.Clear();
        Converges++; FollowUps++;
        Vector3 at = CardProcs.CenterOf(victim);
        float want = CardProcs.ProcBase * NewCards.ConvergePower(lv);
        if (Fe("convergence")) Blast("convergence", at, 1.5f, want, new Color(1f, 0.85f, 0.5f, 0.9f));
        else
        {
            var s = CardShot.Create("convergence", ShotMotion.Fall, Art.Lance, at + new Vector3(-0.4f, 2.5f, 0f), Vector2.down, 0f, 0.12f, new Vector2(0.7f, 0.2f), new Vector2(0.5f, 0.6f), new Color(1f, 0.9f, 0.55f), want);
            s.arcTo = at; s.isFollowUp = true; s.pierce = 0;
        }
    }

    // ELEMENT WEAVE: デッキで前にある属性カードの属性を、カードの弾に弱く乗せる(状態は HOST/ソロだけ)
    static ElementType weaveCache = ElementType.None; static int weaveFrame = -1;
    public static ElementType WeaveElement()
    {
        if (weaveFrame == Time.frameCount) return weaveCache;
        weaveFrame = Time.frameCount; weaveCache = ElementType.None;
        var gm = GM;
        if (gm == null) return weaveCache;
        foreach (var id in gm.CardLevelOrder)
        {
            var c = CardDatabase.FindBaseById(id);
            if (c == null || gm.CardLevel(id) <= 0) continue;
            if (c.element == ElementType.Fire || c.element == ElementType.Ice || c.element == ElementType.Thunder || c.element == ElementType.Wind || c.element == ElementType.Blood) { weaveCache = c.element; break; }
        }
        return weaveCache;
    }
    public static string WeaveElementName()
    {
        switch (GM != null && GM.HasStarted ? WeaveElement() : ElementType.None)
        {
            case ElementType.Fire: return "炎の属性"; case ElementType.Ice: return "氷の属性"; case ElementType.Thunder: return "雷の属性";
            case ElementType.Wind: return "風の属性"; case ElementType.Blood: return "血の属性";
            default: return "持っている属性";
        }
    }
    public static Color WeaveColor(ElementType e)
    {
        switch (e)
        {
            case ElementType.Fire: return new Color(1f, 0.45f, 0.15f); case ElementType.Ice: return new Color(0.6f, 0.9f, 1f);
            case ElementType.Thunder: return new Color(1f, 0.95f, 0.35f); case ElementType.Wind: return new Color(0.6f, 1f, 0.75f);
            case ElementType.Blood: return new Color(0.9f, 0.15f, 0.25f); default: return Color.white;
        }
    }
    static void TryWeave(Component v)
    {
        int lv = Lv(EffectType.ElementWeaveLevel);
        if (lv <= 0 || (JoinSide && !NetCardProxy.Active) || v == null || !ElementSystem.IsAlive(v)) return; // 2026-12-03: JOIN も
        var el = WeaveElement();
        if (el == ElementType.None) return;
        float ch = NewCards.WeaveChance(lv) + (Fe("element_weave") ? 0.15f : 0f);
        if (ElementSystem.Roll() >= Mathf.Min(0.85f, ch)) return;
        var st = ElementStatus.For(v);
        if (st == null) return;
        var e = GM.Elements;
        float scale = ElementSystem.DamageScale;
        switch (el) // どれも通常の属性より弱く(半分)。ここから他の属性・追加攻撃は出ない
        {
            case ElementType.Fire: st.AddBurn(Mathf.Max(2f * scale, e.BurnDps * 0.5f), Mathf.Max(2f, e.BurnDuration * 0.5f)); ElementVfx.BurnApplied(v); break;
            case ElementType.Ice: st.AddChill(Mathf.Max(0.15f, e.ChillSlow * 0.5f), 1.5f, 0, 0f); ElementVfx.ChillApplied(v, false); break;
            case ElementType.Thunder: st.AddShock(0.15f); st.MarkCharged(0.8f); break;
            case ElementType.Wind: st.MarkWind(); break;
            case ElementType.Blood: st.AddBleed(Mathf.Max(2f * scale, e.BleedPower * scale * 0.5f), 2f, 0f); break;
        }
        WeaveApplied++;
    }

    // RECAST: 外れて消えた弾 → そのカードの次の発射の待ちを短く(分身/追撃は数えない・溜めない・下限 0.6 秒は lastFire で守る)
    public static void OnShotMissed(CardShot s)
    {
        if (s == null || s.isCopy || s.isFollowUp || !s.autoFire) return;
        int lv = Lv(EffectType.RecastLevel);
        if (lv <= 0) return;
        float iv = IntervalOf(s.cardId);
        if (iv <= 0f) return;
        timers.TryGetValue(s.cardId, out float tm);
        float r = NewCards.Recast(lv) + (Fe("recast") ? 0.1f : 0f);
        timers[s.cardId] = Mathf.Min(iv, tm + iv * Mathf.Min(0.5f, r));
        RecastHelps++;
    }

    // ---------------------------------------------------------------- 主攻撃の命中
    // ダメージを決める直前(PlayerAttackInfo.ScaleDamage の条件の後): 主攻撃だけの代償と、貯めた一撃
    public static float MainAttackMul => Lv(EffectType.SplitPactLevel) > 0 ? NewCards.SplitMainMul : 1f;
    public static int MainHitDamage(PlayerAttackInfo info, Component victim, int damage)
    {
        if (info == null || info.elementProc || info.suppressHitStop) return damage;
        float m = MainAttackMul;
        int lv;
        if (moonCharged && (lv = Lv(EffectType.CrystalSatelliteLevel)) > 0)
        {
            moonCharged = false; MoonCharges++;
            m *= 1f + NewCards.MoonCharge(lv);
            Vector3 at = CardProcs.CenterOf(victim);
            Blast("crystal_moon", at, NewCards.MoonShockRadius, CardProcs.ProcBase * NewCards.MoonShockPower * (Fe("crystal_moon") ? 1.3f : 1f), new Color(0.8f, 0.9f, 1f, 0.9f));
        }
        if (synergyCharged && (lv = Lv(EffectType.SynergyEdgeLevel)) > 0) { synergyCharged = false; m *= 1f + NewCards.SynergyPct(lv); if (Fe("synergy_blade")) AddBreakBonus(0.2f); }
        return Mathf.Approximately(m, 1f) ? damage : Mathf.Max(1, Mathf.RoundToInt(damage * m));
    }

    // 条件の枠(PlayerController.CardTargetCondition): FINISH MARK / INTERCEPT SEAL / RANGE MARK
    public static float TargetCondition(PlayerAttackInfo info, Component victim)
    {
        if (victim == null || info == null || info.elementProc) return 0f;
        float c = 0f; int lv;
        if ((lv = Lv(EffectType.PursuitMarkLevel)) > 0 && HpFraction(victim) <= NewCards.FinishHp(lv)) c += NewCards.FinishPct(lv);
        if ((lv = Lv(EffectType.InterceptMarkLevel)) > 0 && IsAttacking(victim)) { c += NewCards.InterceptPct(lv); if (Fe("intercept_seal") && !(victim is EnemyController)) AddBreakBonus(0.1f); }
        var pc = PlayerController.Instance;
        if ((lv = Lv(EffectType.FarStrikeLevel)) > 0 && pc != null && Mathf.Abs(CardProcs.CenterOf(victim).x - pc.transform.position.x) >= NewCards.RangeMarkMeters) c += NewCards.RangeMark(lv);
        return c;
    }

    // BREAK の溜まり(MapCardRules.BreakGainMul → PlayerController.MapBreakBonus): 主攻撃の命中のこのフレームだけ
    static void AddBreakBonus(float v) { if (pendingBreakFrame != Time.frameCount) { pendingBreakFrame = Time.frameCount; pendingBreakBonus = 0f; } pendingBreakBonus += v; }
    public static float MainBreakBonus => pendingBreakFrame == Time.frameCount ? pendingBreakBonus : 0f;

    // 主攻撃が当たった後(ダメージが決まった後)
    public static void OnMainHitLanded(Component victim, PlayerAttackInfo info, int dmg)
    {
        var pc = PlayerController.Instance;
        if (victim == null || info == null || pc == null || info.suppressHitStop) return;
        float now = Time.time;
        int lv;
        lastMainHitOn[victim] = now;
        if (!pc.IsGrounded) airHitThisAirtime = true;
        // BREAK SEAL(地上の主攻撃)/ LANDING WINGS(空中で当てて着地 → 次の地上の主攻撃)
        if (!(victim is EnemyController))
        {
            if ((lv = Lv(EffectType.BreakSealLevel)) > 0 && pc.IsGrounded) AddBreakBonus(NewCards.BreakSeal(lv));
            if ((lv = Lv(EffectType.HomecomingWingsLevel)) > 0 && pc.IsGrounded && landingArmed && now <= landingUntil)
            {
                landingArmed = false; AddBreakBonus(NewCards.LandingBreak(lv));
                if (Fe("landing_wings")) Blast("landing_wings", CardProcs.CenterOf(victim), 1.6f, CardProcs.ProcBase * 0.5f, new Color(0.7f, 0.9f, 1f, 0.9f));
            }
        }
        else if ((lv = Lv(EffectType.HomecomingWingsLevel)) > 0 && pc.IsGrounded && landingArmed && now <= landingUntil && Fe("landing_wings"))
        { landingArmed = false; Blast("landing_wings", CardProcs.CenterOf(victim), 1.6f, CardProcs.ProcBase * 0.5f, new Color(0.7f, 0.9f, 1f, 0.9f)); }
        // 印
        if ((lv = Lv(EffectType.FocusMarkLevel)) > 0) { focusUntil[victim] = now + NewCards.FocusSeconds(lv) + (Fe("focus_mark") ? 1.5f : 0f); Marks++; }
        if ((lv = Lv(EffectType.VanguardCharmLevel)) > 0) { vanguardUntil[victim] = now + NewCards.VanguardSeconds(lv); Marks++; }
        // SYNERGY BLADE: 主攻撃の側から(カードの弾が先に当たっていた)
        if ((lv = Lv(EffectType.SynergyEdgeLevel)) > 0 && !synergyCharged && lastCardHitOn.TryGetValue(victim, out float ct) && now - ct <= NewCards.SynergyWindow) { synergyCharged = true; SynergyCharges++; }
        // SHADOW SPIKE
        if ((lv = Lv(EffectType.ShadowStakeLevel)) > 0 && now >= spikeReady && Targetable(victim) && Instance != null)
        {
            spikeReady = now + NewCards.SpikeCooldown(lv);
            Instance.StartCoroutine(Instance.Spike(victim, lv));
        }
        // HERD SPLITTER: 倒したかは次のフレームで見る(ここではまだ HP が減っていない)
        if (Lv(EffectType.HordePathLevel) > 0 && victim is EnemyController) pendingKills.Add((victim, Time.frameCount));
    }

    System.Collections.IEnumerator Spike(Component victim, int lv)
    {
        Vector3 at = CardProcs.CenterOf(victim);
        if (TakeFx()) OneShotSpriteEffect.CreateTweened(Art.Ring, new Vector3(at.x, at.y - 0.6f, 0f), new Color(0.25f, 0.1f, 0.35f, 0.9f), 0.5f, 0.3f, 0.9f, -1f, 0f);
        yield return new WaitForSeconds(0.45f);
        if (!RunLive(out _)) yield break;
        if (victim != null && Targetable(victim)) at = CardProcs.CenterOf(victim);
        bool fe = Fe("shadow_spike");
        float want = CardProcs.ProcBase * NewCards.SpikePower(lv);
        var s = CardShot.Create("shadow_spike", ShotMotion.Fall, Art.Sword, at + new Vector3(0f, 4.5f, 0f), Vector2.down, 0f, 0.16f, new Vector2(1.2f, 0.4f) * (fe ? 1.5f : 1f), new Vector2(0.6f, 1.2f) * (fe ? 1.4f : 1f), new Color(0.3f, 0.12f, 0.45f), want);
        s.arcTo = at; s.isFollowUp = true; s.pierce = 2;
        if (fe) s.onLand = (shot, p) => Blast("shadow_spike", p, 1.4f, CardProcs.ProcBase * 0.4f, new Color(0.4f, 0.2f, 0.6f, 0.9f));
        Spikes++; FollowUps++;
    }

    void TickPendingKills()
    {
        for (int i = pendingKills.Count - 1; i >= 0; i--)
        {
            var (v, f) = pendingKills[i];
            if (Time.frameCount == f) continue;
            pendingKills.RemoveAt(i);
            if (v == null || ElementSystem.IsAlive(v)) continue;
            Herd(CardProcs.CenterOf(v));
        }
    }

    static void Herd(Vector3 at)
    {
        int lv = Lv(EffectType.HordePathLevel);
        if (lv <= 0 || (JoinSide && !NetCardProxy.Active)) return; // 雑魚の位置は HOST/ソロの物(2026-12-03: JOIN は押す量を HOST へ送る)
        float r = NewCards.HerdRadius(lv) * (Fe("herd_splitter") ? 1.2f : 1f);
        int max = NewCards.HerdCount(lv) + (Fe("herd_splitter") ? 1 : 0);
        areaBuf.Clear();
        CardProcs.CollectTargets(at, r, areaBuf);
        int n = 0;
        foreach (var c in areaBuf)
        {
            if (n >= max) break;
            if (!(c is EnemyController e) || !ElementSystem.IsAlive(e)) continue;
            if (e.bonus != null || e.WantedBounty > 0 || !e.hitKnockbackEnabled || e.GetComponent<DecisionEnemy>() != null) continue; // イベント/押されない敵
            float dx = e.transform.position.x - at.x;
            float sgn = Mathf.Abs(dx) < 0.05f ? 1f : Mathf.Sign(dx);
            if (NetCardProxy.Routes(e)) NetCardProxy.Push(e, sgn * NewCards.HerdPush); else e.transform.position += new Vector3(sgn * NewCards.HerdPush, 0f, 0f);
            n++; Pushes++;
        }
        if (n > 0 && TakeFx()) OneShotSpriteEffect.CreateTweened(Art.Ring, at, new Color(1f, 0.85f, 0.5f, 0.7f), 0.25f, 0.3f, r, -1f, 0f);
    }

    // 2026-12-03 JOIN: HOST がこの人の撃破を確定した(写し)。カードの弾で倒した時の HORDE PATH(1人用は次のフレームで倒れたかを見る)
    public static void OnJoinKill(Component v)
    {
        if (v == null || Lv(EffectType.HordePathLevel) <= 0 || !(v is EnemyController)) return;
        // 2026-12-04 依頼H: 主攻撃で倒した時も(1人用と同じ)。JOIN では次のフレームの「倒れたか」の確かめの時に写しがまだ生きているので、
        //  主攻撃の撃破はそちらで落ちていた(カードの弾の撃破だけで出ていた)
        // 2026-12-05 依頼I: 説明・1人用(OnMainHitLanded だけが数える)どおり「主攻撃で倒した時だけ」。以前は JOIN だけカードの弾の撃破でも押していた(HOST/1人用との差)
        bool card = (GameManager.QaLegacyH || GameManager.QaLegacyI) && lastCardHitOn.TryGetValue(v, out float t) && Time.time - t <= 1.0f;
        bool main = !GameManager.QaLegacyH && lastMainHitOn.TryGetValue(v, out float mt) && Time.time - mt <= 1.0f;
        if (!card && !main) return;
        Herd(CardProcs.CenterOf(v));
    }

    // ---------------------------------------------------------------- 空中/着地(AEGIS WINGS / LANDING WINGS)
    void TickAir(PlayerController pc)
    {
        bool g = pc.IsGrounded;
        if (g && !wasGrounded)
        {
            aegisArmed = true;
            if (airHitThisAirtime && Lv(EffectType.HomecomingWingsLevel) > 0) { landingArmed = true; landingUntil = Time.time + NewCards.LandingWindow; }
            airHitThisAirtime = false;
        }
        if (g) aegisArmed = true;
        wasGrounded = g;
        // LEAP PACT: 空中の間だけ攻撃範囲(前の倍率との比で。地上/カードが外れたら戻す)
        if (airRangePc != pc) { airRangePc = pc; airRangeApplied = 1f; } // シーンを読み直した(新しいプレイヤーは倍率を作り直している)
        float want = g ? 1f : 1f + AirRangeBonus;
        if (!Mathf.Approximately(want, airRangeApplied)) { pc.ApplyFinalEvolutionRange(want / airRangeApplied); airRangeApplied = want; }
    }
    static float airRangeApplied = 1f;
    static PlayerController airRangePc;
    // ランの始め(ResetCardFactors の後)は範囲の倍率が作り直されるので、こちらの記録も戻す
    public static void ForgetAirRange() { airRangeApplied = 1f; }

    void CleanMarks()
    {
        if (Time.frameCount % 120 != 0) return;
        float now = Time.time;
        Prune(focusUntil, k => k == null || focusUntil[k] < now);
        Prune(vanguardUntil, k => k == null || vanguardUntil[k] < now);
        Prune(lastMainHitOn, k => k == null || now - lastMainHitOn[k] > 5f);
        Prune(lastCardHitOn, k => k == null || now - lastCardHitOn[k] > 5f);
        Prune(convergeReady, k => k == null || now > convergeReady[k] + 5f);
        var dead = new List<Component>(); foreach (var k in convergeHits.Keys) if (k == null || !Targetable(k)) dead.Add(k); foreach (var k in dead) convergeHits.Remove(k);
    }
    static void Prune<T>(Dictionary<Component, T> d, System.Func<Component, bool> drop)
    {
        var l = new List<Component>(); foreach (var k in d.Keys) if (drop(k)) l.Add(k); foreach (var k in l) d.Remove(k);
    }

    // ---------------------------------------------------------------- Shield で防いだ(GameManager.OnShieldBlocked → CardProcs.OnShieldBlock)
    public static FireballController IncomingProjectile; // 今の被弾の元の敵の弾(FireballController が TakeDamage の直前に入れる)
    public static string IncomingReason;
    public static void OnShieldBlock(PlayerController pc)
    {
        if (pc == null) return;
        int lv;
        if ((lv = Lv(EffectType.CrystalSatelliteLevel)) > 0 && !moonCharged) moonCharged = true;
        bool projectile = IncomingReason != null && CardDefense.IsProjectile(IncomingReason);
        if ((lv = Lv(EffectType.MirrorShieldLevel)) > 0 && projectile && Time.time >= mirrorReady)
        {
            mirrorReady = Time.time + 1f;
            Vector3 from = pc.transform.position + Vector3.up * 0.9f;
            var t = FindTarget(from, NewCards.HomingRange, 0f, null, true);
            if (TakeFx()) OneShotSpriteEffect.CreateTweened(Art.Ring, from, Dim(new Color(0.85f, 0.95f, 1f, 0.95f)), 0.2f, 0.4f, 1.2f, -1f, 0f);
            if (t != null)
            {
                var s = Homing("mirror_shield", from, (CardProcs.CenterOf(t) - from).normalized, NewCards.MirrorPower(lv), t, Art.Orb, new Color(0.85f, 0.95f, 1f), false, false, true);
                if (s != null && Fe("mirror_shield")) { s.want *= 1.25f; s.turnDegPerSec *= 1.6f; }
                Reflects++;
            }
        }
    }

    // ARCANE ARMOR: 被弾の時に使う
    public static bool ConsumeArmor(out float reduce)
    {
        reduce = 0f;
        int lv = Lv(EffectType.ArcaneArmorLevel);
        if (lv <= 0 || !armorCharged) return false;
        armorCharged = false; armorReadyAt = Time.time + NewCards.ArmorCooldown; ArmorUses++;
        reduce = NewCards.ArmorReduce(lv) + (Fe("arcane_armor") ? 0.1f : 0f);
        return true;
    }
    public static bool ArmorCharged => armorCharged;
    public static float ArmorWaitLeft => Mathf.Max(0f, armorReadyAt - Time.time); // 2026-12-05 依頼K: 表示用(読むだけ)
    public static float ArmorHitProgress { get { int lv = Lv(EffectType.ArcaneArmorLevel); return lv > 0 ? Mathf.Clamp01(armorHits / (float)Mathf.Max(1, NewCards.ArmorHits(lv))) : 0f; } }
    // 2026-12-05 依頼I: 使わずに見るだけ(マルチの JOIN が HOST 判定の被弾の軽減を前もって知らせる NetPlayer.DefenseVar)
    public static bool ArmorReady(out float reduce)
    {
        reduce = 0f;
        int lv = Lv(EffectType.ArcaneArmorLevel);
        if (lv <= 0 || !armorCharged) return false;
        reduce = NewCards.ArmorReduce(lv) + (Fe("arcane_armor") ? 0.1f : 0f);
        return true;
    }
    public static bool AegisReady(PlayerController pc) => pc != null && !pc.IsGrounded && aegisArmed;
    public static bool ConsumeAegis(PlayerController pc)
    {
        if (pc == null || pc.IsGrounded || !aegisArmed) return false;
        aegisArmed = false; return true;
    }
    public static bool VanguardNear(PlayerController pc)
    {
        if (pc == null) return false;
        float now = Time.time;
        foreach (var kv in vanguardUntil)
            if (kv.Key != null && kv.Value >= now && Mathf.Abs(CardProcs.CenterOf(kv.Key).x - pc.transform.position.x) <= 3.5f) return true;
        return false;
    }
    public static bool MoonCharged => moonCharged;
    public static bool SynergyCharged => synergyCharged;

    // ---------------------------------------------------------------- 敵の状態
    public static float HpFraction(Component v)
    {
        if (v is EnemyController e) return e.maxHp > 0 ? Mathf.Clamp01(e.CurrentHpForUltimate / (float)e.maxHp) : 1f;
        if (v is WildBossBase w) return w.maxHp > 0 ? Mathf.Clamp01(w.Hp / (float)w.maxHp) : 1f;
        return 1f;
    }
    public static bool IsAttacking(Component v)
    {
        if (v == null) return false;
        foreach (var h in v.GetComponentsInChildren<EnemyMeleeHitbox>(false)) { var c = h.GetComponent<Collider2D>(); if (c != null && c.enabled) return true; }
        foreach (var h in v.GetComponentsInChildren<BossHitbox>(false)) { var c = h.GetComponent<Collider2D>(); if (c != null && c.enabled) return true; }
        return false;
    }

    // ---------------------------------------------------------------- 見た目の予算(ダメージ/回数は減らさない)
    static float fxWindow; static int fxCount;
    public static bool TakeFx()
    {
        if (Time.time - fxWindow >= 0.5f) { fxWindow = Time.time; fxCount = 0; }
        if (fxCount >= 8) return false;
        fxCount++; return true;
    }
    // 2026-12-02(エステルの確認): 短い間に重なった光は薄くする(着弾が重なって白く飛び、敵が見えなくなっていた)
    static Color Dim(Color c) { c.a *= 1f / (1f + 0.22f * Mathf.Max(0, fxCount - 1)); return c; }
    public static bool AllowTrail() => CardShot.Live.Count < 16;

    // COMBO ECHO(ComboCounterUI.RegisterHit)
    public static float ComboWindowBonus { get { int lv = Lv(EffectType.ComboLingerLevel); return lv > 0 ? NewCards.ComboEcho(lv) : 0f; } }
    // LEAP PACT(空中の攻撃範囲)
    public static float AirRangeBonus { get { int lv = Lv(EffectType.LeapPactLevel); return lv > 0 ? NewCards.LeapRange(lv) : 0f; } }
    // GROUND ANCHOR(地上の被弾の押し戻し / 立て直し)
    public static float AnchorKnockMul(bool grounded) { int lv = Lv(EffectType.BraceLevel); return lv > 0 && grounded ? 1f - NewCards.AnchorKnock(lv) : 1f; }
    public static float AnchorRecoverMul(bool grounded) { int lv = Lv(EffectType.BraceLevel); return lv > 0 && grounded ? 1f - NewCards.AnchorRecover(lv) : 1f; }
}
