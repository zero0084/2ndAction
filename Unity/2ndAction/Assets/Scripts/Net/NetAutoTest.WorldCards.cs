#if UNITY_EDITOR || DEVELOPMENT_BUILD
// 開発版(Editor / Development Build)だけ(NetAutoTest 本体と同じ)
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// 2026-12-05 世界共有カード(Docs/WorldCards_2026-12-05)のマルチ試験。全端末に同じ引数を渡し、各端末は自分の番号の出来事だけ行う。
//  -netAutoWC "t@pn=card:lv[:now|choice|raw];..."   t 秒(共通時計、GO から)に P<pn> がカードを Lv にする
//        now    = そのまま(ランの始めの 30 秒は「ランの始め」として確かめられる)
//        choice = 1 秒前からカード選択を開いた状態にして、選択中に取る(確かめられる増加)
//        raw    = 何の出来事も無く Lv を上げる(改造した端末の申告と同じ。HOST は 1 Lv ずつ間を空けて受け付けるはず)
//  -wcKill "t,t"        HOST が各プレイヤーの前に雑魚を出し、各端末が自分の雑魚を倒す → WCKILL(各端末の EXP/MILE と世界の報酬)
//  -wcProbe "t,t"       HOST が先頭の前に HP を見る雑魚を置く(出た時の HP がその後の世界の変化で変わらないか)
//  -wcBoss "出す,倒す,倒す人"  荒野のオオカミ(本物の HP)→ 倒す人が倒す → WCBOSS(ボスの HP/ボスの MILE/世界の報酬/扉)
//  -wcCap t             HOST: 雑魚の上限(先頭の周り 36 / 全体 60)の確認 → WCCAP
//  -wcFe "t,id"        全端末: id を Lv9 → 資格から 6,000m 走ったことにする → マルチで READY/候補/発動が無いこと → WCFE(2026-12-05)
//  -wcEnd t             終わり / -wcLogEvery 2 / -wcRun 8(最初の秒数だけ走る。後ろに地面を作る)
public partial class NetAutoTest
{
    string wcArg = "", wcKillArg = "", wcProbeArg = "", wcBossArg = "";
    float wcCapAt = -1f, wcEnd = 90f, wcLogEvery = 2f, wcRunFor = 8f;
    string wcShotArg = "", wcShotDir = "", wcLang = "", wcFeArg = "";
    bool wcNatural; // -wcNatural 1: 走り続け、通常の出現(EncounterDirector)で敵が出る。前へ攻撃し続ける(高速・負荷の試験)
    int wcFrames; float wcFrameTime, wcLastFlick; int wcMaxId; // -wcShot "t,t" -wcShotDir <フォルダ>: その時の画面(1 行)と、1 秒後に詳細を開いた画面
    bool wcOn => wcArg != "";
    bool wcInit; float wcNextLog;
    readonly HashSet<string> wcDone = new HashSet<string>();
    struct WcEv { public float T; public int Pn; public string Card; public int Lv; public string Mode; }
    List<WcEv> wcEvents;
    float[] wcKills = new float[0], wcProbes = new float[0];
    float wcBossSpawn = -1f, wcBossKill = -1f; int wcBossKiller = 1;
    readonly Dictionary<int, int> wcKillTarget = new Dictionary<int, int>(); // HOST: pn → 雑魚の NetId
    struct WcSnap { public float exp, mileX, mileB, bossX, bossB; public int kills, mile, bossMile, wKills, wBoss; public float wMile, wExp; }
    WcSnap wcK0, wcB0;
    readonly List<EnemyController> wcCapSpawned = new List<EnemyController>();

    bool ParseWcArg(string a, string next)
    {
        if (a == "-netAutoWC") { wcArg = next ?? ""; return true; }
        if (a == "-wcKill") { wcKillArg = next ?? ""; return true; }
        if (a == "-wcProbe") { wcProbeArg = next ?? ""; return true; }
        if (a == "-wcBoss") { wcBossArg = next ?? ""; return true; }
        if (a == "-wcCap") { float.TryParse(next, out wcCapAt); return true; }
        if (a == "-wcEnd") { float.TryParse(next, out wcEnd); return true; }
        if (a == "-wcLogEvery") { float.TryParse(next, out wcLogEvery); return true; }
        if (a == "-wcRun") { float.TryParse(next, out wcRunFor); return true; }
        if (a == "-wcShot") { wcShotArg = next ?? ""; return true; }
        if (a == "-wcNatural") { wcNatural = next == "1"; return true; }
        if (a == "-wcShotDir") { wcShotDir = next ?? ""; return true; }
        if (a == "-wcFe") { wcFeArg = next ?? ""; return true; }
        if (a == "-wcLang") { wcLang = next ?? ""; return true; } // 画面の言語(撮影の確認用。-fileSave の試験用の保存に残るだけ)
        return false;
    }

    static float[] WcTimes(string s) => string.IsNullOrEmpty(s) ? new float[0] : s.Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();

    void WcSetup(GameManager gm)
    {
        wcEvents = new List<WcEv>();
        if (wcArg != "none")
            foreach (var part in wcArg.Split(';'))
            {
                if (string.IsNullOrWhiteSpace(part)) continue;
                // t@pn=card:lv[:mode]
                int at = part.IndexOf('@'), eq = part.IndexOf('=');
                var rest = part.Substring(eq + 1).Split(':');
                wcEvents.Add(new WcEv
                {
                    T = float.Parse(part.Substring(0, at), System.Globalization.CultureInfo.InvariantCulture),
                    Pn = int.Parse(part.Substring(at + 1, eq - at - 1)),
                    Card = rest[0], Lv = int.Parse(rest[1]), Mode = rest.Length > 2 ? rest[2] : "now",
                });
            }
        wcKills = WcTimes(wcKillArg); wcProbes = WcTimes(wcProbeArg);
        var b = WcTimes(wcBossArg);
        if (b.Length >= 2) { wcBossSpawn = b[0]; wcBossKill = b[1]; wcBossKiller = b.Length > 2 ? Mathf.RoundToInt(b[2]) : 1; }
        // 敵は試験が出す(通常の出現は止める)。世界の EXP の扉はボス戦などの通常の条件で開け閉めする
        var tm = TerrainManager.Instance;
        var os = FindFirstObjectByType<ObstacleSpawner>(); if (os != null) os.enabled = false;
        BossManager.SuppressGates = true;
        BossManager.NetTestBossHpOverride = 0;
        if (wcNatural) WcFlatKeepSpawns();
        else
        {
            if (tm != null) { tm.enemySpawnChance = 0f; tm.pitChanceBase = 0f; tm.pitChanceMax = 0f; tm.pitChanceRampPer1000m = 0f; }
            EncounterDirector.QaGateWhenStopped = true;
            CjFlat();
        }
        L($"WC init role={role} me=P{NetCombat.LocalPlayerNumber} events={wcEvents.Count} kills={wcKills.Length} probes={wcProbes.Length} boss={wcBossSpawn}/{wcBossKill}/P{wcBossKiller} cap={wcCapAt} end={wcEnd} mode={NetMatch.Mode} spec=\"{wcArg}\"");
    }

    bool Wc(float t, string key) => CjNow >= t && wcDone.Add(key);

    void WcTick(GameManager gm)
    {
        if (!wcOn || gm == null || !gm.HasStarted) return;
        var pc = PlayerController.Instance; if (pc == null) return;
        if (!wcInit) { if (CjNow < 0.3f) return; wcInit = true; WcSetup(gm); if (wcLang != "") { Loc.Set(wcLang); L($"WCLANG {Loc.Current}"); } }
        bool host = NetCombat.Authority;
        int me = NetCombat.LocalPlayerNumber;
        float now = CjNow;
        SetPrivateProperty(gm, "InvincibleMode", true);
        wcFrames++; wcFrameTime += Time.unscaledDeltaTime;
        if (wcNatural)
        {
            // 走り続けて前へ攻撃(撃破の報酬・出現の数・高速の同期を見る)。穴は平らに、障害物は無し
            if (Time.unscaledTime - wcLastFlick > 0.15f) { wcLastFlick = Time.unscaledTime; pc.debugInjectFlick = PlayerController.FlickDirection.Forward; }
            else if (pc.debugInjectFlick != null && Time.unscaledTime - wcLastFlick > 0.04f) pc.debugInjectFlick = null;
            if (Time.frameCount % 120 == 0) WcFlatKeepSpawns();
        }
        else if (now >= wcRunFor) PlayerController.DebugRunOnlyScale = 0.0001f; // 走った後はその場に立つ
        else if (Wc(0.5f, "flatAgain")) CjFlat();
        if (!wcNatural && Wc(wcRunFor, "stand")) CjFlat();
        // レベルアップを起こさない(自動の選択で別のカードが入らないように)。合計の EXP(TotalExpEarned)は増える
        if (gm.Level < 99) typeof(GameManager).GetProperty("Exp").GetSetMethod(true).Invoke(gm, new object[] { 0f });
        gm.expPerMeter = 0f;

        // ---- カードの出来事
        foreach (var ev in wcEvents)
        {
            if (ev.Pn != me) continue;
            string key = $"ev:{ev.T}:{ev.Card}:{ev.Lv}";
            if (ev.Mode == "choice" && now >= ev.T - 1f && now < ev.T + 0.4f && !wcDone.Contains(key + ":closed")) SetPrivateField(gm, "levelUpPending", true);
            if (ev.Mode == "choice" && now >= ev.T + 0.4f && wcDone.Add(key + ":closed")) SetPrivateField(gm, "levelUpPending", false);
            if (!Wc(ev.T, key)) continue;
            var c = CardDatabase.FindBaseById(ev.Card);
            int from = gm.CardLevel(ev.Card);
            if (c != null && ev.Lv > from) gm.ApplyCardEffectsStacked(c, ev.Lv - from);
            L($"WCEV t={now:0.00} role={role} me=P{me} {ev.Card} {from}->{gm.CardLevel(ev.Card)} mode={ev.Mode} choosing={gm.IsLocalNetHoldOpen} packed={WorldEffects.Pack(gm):X}");
            wcNextLog = 0f; // すぐ後の状態も残す
        }

        // ---- 状態の記録
        if (now >= wcNextLog) { wcNextLog = now + wcLogEvery; WcState(gm, now); }

        // ---- HP を見る雑魚
        for (int i = 0; i < wcProbes.Length; i++)
            if (host && Wc(wcProbes[i], "probe" + i))
            {
                var en = WcSpawn(pc.transform.position.x + 14f + i * 1.3f, pc.transform.position.y, true);
                if (en != null) L($"WCPROBE i={i} t={now:0.00} id={en.NetId} maxHp={en.maxHp} elite={en.IsElite} goblinHpNow={DistanceTierManager.Instance?.EnemyHpFor(1f)} hpMul={WorldEffects.EnemyHpMul:0.####} stamp={WcStamp(en.WorldStamp)} seq={WorldEffects.AppliedSeq}");
            }

        // ---- 撃破
        for (int i = 0; i < wcKills.Length; i++)
        {
            float t = wcKills[i];
            if (host && Wc(t, "kspawn" + i))
            {
                wcKillTarget.Clear();
                foreach (var p in NetPlayer.All)
                {
                    if (p == null || !p.IsSpawned) continue;
                    float px = p.IsOwner ? pc.transform.position.x : p.Avatar != null ? p.Avatar.transform.position.x : float.NaN;
                    float py = p.IsOwner ? pc.transform.position.y : p.Avatar != null ? p.Avatar.transform.position.y : 0f;
                    if (float.IsNaN(px)) continue;
                    var en = WcSpawn(px + 2f + 0.8f * p.PlayerNumber, py, false);
                    if (en == null) continue;
                    wcKillTarget[p.PlayerNumber] = en.NetId;
                    L($"WCKSPAWN i={i} t={now:0.00} for=P{p.PlayerNumber} id={en.NetId} maxHp={en.maxHp} elite={en.IsElite} base={en.MileRewardBase:0.###} expMul={en.KillExpMultiplier:0.###} stamp={WcStamp(en.WorldStamp)} seq={WorldEffects.AppliedSeq}");
                }
            }
            if (Wc(t + 0.6f, "kill" + i))
            {
                wcK0 = WcSnapNow(gm);
                float want = pc.transform.position.x + 2f + 0.8f * me;
                var target = FindObjectsByType<EnemyController>(FindObjectsSortMode.None)
                    .Where(x => x != null && x.isActiveAndEnabled && x.NetId != 0 && !x.IsDyingOrDead && !x.ArenaDummy && x.bonus == null)
                    .OrderBy(x => Mathf.Abs(x.transform.position.x - want)).FirstOrDefault();
                if (target == null) L($"WCKILL0 i={i} role={role} me=P{me} no target");
                else
                {
                    L($"WCKILL0 i={i} role={role} me=P{me} target={target.NetId} dx={target.transform.position.x - want:0.00} bucketKill={gm.ExpBucketKill:0.####} mileMul={gm.MileGainMultiplier:0.####} expGainMul={GetPrivateField(gm, "expGainMultiplier")} gate={(WorldEffects.GateOpen ? 1 : 0)} expGainNow={WorldEffects.ExpGainNow:0.####}");
                    if (host) target.NetApplyRemoteHit(me, 9999999, PlayerAttackKind.Normal, target.transform.position);
                    else NetCombat.RequestHit(target.NetId, 9999999, PlayerAttackKind.Normal, target.transform.position);
                }
            }
            if (Wc(t + 2.0f, "klog" + i))
            {
                var s = WcSnapNow(gm);
                L($"WCKILL i={i} role={role} me=P{me} kills={s.kills - wcK0.kills} exp={s.exp - wcK0.exp:0.####} mileExact={s.mileX - wcK0.mileX:0.####} mileBase={s.mileB - wcK0.mileB:0.####} mile={s.mile - wcK0.mile} worldKills={s.wKills - wcK0.wKills} worldMile={s.wMile - wcK0.wMile:0.####} worldExpBucket={s.wExp - wcK0.wExp:0.####} share={gm.MileShareCount}");
            }
        }

        // ---- ボス
        if (wcBossSpawn > 0f)
        {
            var bm = BossManager.Instance;
            if (host && bm != null && Wc(wcBossSpawn, "bspawn"))
            {
                BossManager.NetTestBossHpOverride = 0;
                bm.NetTestSpawnWild(WildBossKind.Wolf, 1);
                var b = WcBoss();
                L($"WCBOSSSPAWN t={now:0.00} id={(b != null ? b.NetId : 0)} maxHp={(b != null ? b.maxHp : 0)} bossHpMul={WorldEffects.BossHpMul:0.####} mileReward={(b != null ? b.mileReward : 0)} stamp={(b != null ? WcStamp(WorldEffects.StampOf(b)) : "-")} seq={WorldEffects.AppliedSeq}");
            }
            if (Wc(wcBossKill - 0.3f, "bblock")) { GameManager.BlockExpGain = true; wcB0 = WcSnapNow(gm); }
            if (me == wcBossKiller && Wc(wcBossKill, "bkill"))
            {
                var b = WcBoss();
                if (b == null) L($"WCBOSSKILL0 role={role} me=P{me} no boss");
                else
                {
                    L($"WCBOSSKILL0 role={role} me=P{me} id={b.NetId} maxHp={b.maxHp} hp={b.Hp} bossMileMul={gm.BossMileGainMultiplier:0.####}");
                    if (host) b.NetApplyRemoteHit(me, 9999999, b.CenterWorld);
                    else NetCombat.RequestHit(b.NetId, 9999999, PlayerAttackKind.Normal, b.CenterWorld);
                }
            }
            if (Wc(wcBossKill + 2.5f, "blog"))
            {
                var s = WcSnapNow(gm);
                GameManager.BlockExpGain = false;
                L($"WCBOSS role={role} me=P{me} bossMile={s.bossMile - wcB0.bossMile} bossExact={s.bossX - wcB0.bossX:0.####} bossBase={s.bossB - wcB0.bossB:0.####} worldBoss={s.wBoss - wcB0.wBoss} bossMileMul={gm.BossMileGainMultiplier:0.####} bossKills={gm.BossKillCount}");
            }
        }

        // ---- 画面(WORLD EFFECT の 1 行 / 詳細)
        var shots = WcTimes(wcShotArg);
        for (int i = 0; i < shots.Length && wcShotDir != ""; i++)
        {
            if (Wc(shots[i], "shot" + i))
            {
                L($"WCHUD i={i} role={role} me=P{me} line=\"{NetMatch.WorldLineText()}\" lineRect={NetMatch.LastWorldLineRect} party={NetMatch.LastPartyHudRect} screen={Screen.width}x{Screen.height} drawn={NetMatch.WorldLinesDrawn}");
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(wcShotDir, $"wc_{role}_P{me}_{i}_line.png"));
            }
            if (Wc(shots[i] + 0.3f, "shotOpen" + i)) NetMatch.DebugSetWorldDetail(true);
            if (Wc(shots[i] + 1.0f, "shotD" + i))
            {
                L($"WCHUDD i={i} role={role} me=P{me} detail={NetMatch.LastWorldDetailRect} open={NetMatch.WorldDetailOpen} hintHidden={GameManager.LastControlHintHidden}");
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(wcShotDir, $"wc_{role}_P{me}_{i}_detail.png"));
                if (wcLang != "") { LocDebug.WriteReport(System.IO.Path.Combine(wcShotDir, $"loc_{wcLang}_{role}_P{me}_{i}.txt")); L($"WCLOC lang={wcLang} untranslated={LocDebug.UntranslatedShown.Count} partial={LocDebug.JapaneseShown.Count}"); }
            }
            if (Wc(shots[i] + 1.5f, "shotClose" + i)) NetMatch.DebugSetWorldDetail(false);
        }

        // ---- FINAL EVOLUTION はマルチで READY/候補/発動にならない(2026-12-05)
        if (wcFeArg != "") WcFeTick(gm, now, me);

        // ---- 雑魚の上限
        if (host && wcCapAt > 0f) WcCapTick(pc, now);

        if (Wc(wcEnd, "end")) { WcState(gm, now); L($"WC finished role={role} me=P{me}"); Finish("wc done"); }
    }

    void WcFeTick(GameManager gm, float now, int me)
    {
        var p = wcFeArg.Split(',');
        float t = float.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture);
        string id = p.Length > 1 ? p[1] : "attack_up";
        if (Wc(t, "fe9"))
        {
            var c = CardDatabase.FindBaseById(id);
            int from = gm.CardLevel(id);
            // 本物の取得と同じ口(能力ごとの Lv を数える ApplyRunCardCapped)。FE の資格は能力の Lv で決まる
            if (c != null && from < 9) typeof(GameManager).GetMethod("ApplyRunCardCapped", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(gm, new object[] { c, 9 - from, "wcFe" });
            L($"WCFE0 role={role} me=P{me} {id} Lv{from}->{gm.CardLevel(id)} stack={gm.GetAbilityRunStack(id)} stage={FinalEvolution.StageOf(id)} offersAllowed={FinalEvolution.OffersAllowed} mp={NetRunLauncher.IsMultiplayerRun}");
        }
        if (Wc(t + 0.5f, "feAge")) { FinalEvolution.DebugAgeEligibility(id, 6000f); L($"WCFEAGE role={role} me=P{me} {id} stage={FinalEvolution.StageOf(id)} eligibleAt={FinalEvolution.EligibleAt(id):0} d={gm.MaxDistance:0}"); }
        if (Wc(t + 1.5f, "feChk"))
        {
            int offered0 = GameManager.ChoiceFeOffered;
            int cand = FinalEvolution.CandidateCount, picked = FinalEvolution.PickCandidates(3).Count;
            // 本物の3択の組み立て(LEVEL UP / ボス報酬と同じ ComposeChoice)に通常の候補 3 枚を渡す
            var pool = new List<CardDefinition>();
            foreach (var cid in new[] { "speed_up", "heart_up", "exp_up", "attack_range_up" }) { var cd = CardDatabase.FindBaseById(cid); if (cd != null) pool.Add(cd); }
            var res = (CardDefinition[])typeof(GameManager).GetMethod("ComposeChoice", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(gm, new object[] { pool, "wcFe" });
            int feInChoice = res.Count(x => x != null && FinalEvolution.IsChoiceId(x.cardId));
            bool viaChoice = FinalEvolution.ActivateFromChoice(FinalEvolution.ChoicePrefix + id); // 候補以外の経路から fe| が届いた時
            L($"WCFE role={role} me=P{me} {id} stage={FinalEvolution.StageOf(id)} offersAllowed={FinalEvolution.OffersAllowed} candidates={cand} picked={picked} choice={res.Length} feInChoice={feInChoice} offeredDelta={GameManager.ChoiceFeOffered - offered0} choiceActivate={viaChoice} active={FinalEvolution.IsActive(id)} anyActive={FinalEvolution.AnyActive}");
        }
    }

    // 穴を平らに・障害物を消す(敵の出現はそのまま)
    void WcFlatKeepSpawns()
    {
        var tm = TerrainManager.Instance; var pcf = PlayerController.Instance;
        if (tm != null) { tm.pitChanceBase = 0f; tm.pitChanceMax = 0f; tm.pitChanceRampPer1000m = 0f; }
        if (tm != null && pcf != null) { float lx0 = FloatingOrigin.ToLogical(pcf.transform.position.x); tm.SetResumeFlatZone(lx0 - 50f, lx0 + 300000f); }
        foreach (var ob in FindObjectsByType<ObstacleController>(FindObjectsSortMode.None)) Destroy(ob.gameObject);
    }

    WildBossBase WcBoss() => FindObjectsByType<WildBossBase>(FindObjectsSortMode.None).FirstOrDefault(x => x != null && !x.IsDead && x.NetId != 0);

    static string WcStamp(WorldEffects.Stamp s) => $"{s.Mile:0.####}/{s.Exp:0.####}/{s.BossMile:0.####}";

    WcSnap WcSnapNow(GameManager gm) => new WcSnap
    {
        exp = gm.TotalExpEarned, mileX = gm.MileExactDbg[1], mileB = gm.MileBaseDbg[1], bossX = gm.MileExactDbg[2], bossB = gm.MileBaseDbg[2],
        kills = gm.EnemyKillCount, mile = gm.RunEnemyMile, bossMile = gm.RunBossMile,
        wKills = GameManager.WorldRewardKills, wBoss = GameManager.WorldRewardBosses, wMile = GameManager.WorldMileAdded, wExp = GameManager.WorldExpBucketAdded,
    };

    // HOST: 本物の出現の経路(SpawnEncounterEnemy → 敵HP/精鋭/世界の報酬)で雑魚を出し、動かないようにする
    EnemyController WcSpawn(float x, float y, bool dummy)
    {
        var tm = TerrainManager.Instance; var def = EnemyDatabase.FindById("goblin");
        if (tm == null || def == null) return null;
        var go = tm.SpawnEncounterEnemy(def, new Vector2(x, y + 0.6f), EnemyAiTier.T0, EnemyBehaviorKind.None);
        var en = go != null ? go.GetComponent<EnemyController>() : null;
        if (en == null) return null;
        en.ArenaDummy = dummy;
        var sb = go.GetComponent<EnemySpecialBehavior>(); if (sb != null) sb.enabled = false;
        return en;
    }

    void WcState(GameManager gm, float now)
    {
        bool host = NetCombat.Authority;
        var r = WorldEffects.Current;
        var mine = string.Join(",", WorldCards.Ids.Take(WorldCards.CardCount).Where(id => gm.CardLevel(id) > 0).Select(id => id + gm.CardLevel(id)));
        var lv = string.Join(",", Enumerable.Range(0, WorldCards.CardCount).Where(i => r.CardLv[i] > 0).Select(i => WorldCards.Ids[i] + r.CardLv[i]));
        var dir = EncounterDirector.Instance; var dtm = DistanceTierManager.Instance;
        var ens = FindObjectsByType<EnemyController>(FindObjectsSortMode.None).Where(x => x != null && x.isActiveAndEnabled && x.NetId != 0 && !x.IsDyingOrDead)
            .OrderBy(x => x.NetId).Take(14).Select(x => $"{x.NetId}:{x.maxHp}{(x.IsElite ? "e" : "")}{(host ? ":" + WcStamp(x.WorldStamp) : "")}");
        var boss = WcBoss();
        foreach (var x in FindObjectsByType<EnemyController>(FindObjectsSortMode.None)) if (x != null && x.NetId > wcMaxId) wcMaxId = x.NetId;
        float fps = wcFrameTime > 0f ? wcFrames / wcFrameTime : 0f; wcFrames = 0; wcFrameTime = 0f;
        var pcs = PlayerController.Instance;
        string perf = $"fps={fps:0.0} gcMB={System.GC.GetTotalMemory(false) / 1048576f:0.0} monoMB={UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() / 1048576f:0.0} netOut={NetStats.SentBytesPerSec / 1024f:0.0} netIn={NetStats.RecvBytesPerSec / 1024f:0.0} ping={NetStats.CurPingMs:0} maxId={wcMaxId} kmh={(pcs != null ? pcs.CurrentAutoRunSpeed * 3.6f : 0f):0} dist={gm.MaxDistance:0} heldCap={ChallengeSystem.SpawnsHeldByCap} heldHard={ChallengeSystem.SpawnsHeldByHardCap} allowFront={ChallengeSystem.SpawnsAllowedByFrontCount}";
        var recs = string.Join(",", Enumerable.Range(1, 8).Select(NetMatch.Get).Where(x => x != null).Select(x => $"P{x.Pn}:{x.State}{(x.Choosing ? "+c" : "")}"));
        L($"WCSTATE t={now:0.00} role={role} me=P{NetCombat.LocalPlayerNumber} seq={WorldEffects.AppliedSeq} pend={(WorldEffects.PendingApply ? 1 : 0)} mine=[{mine}] sum=[{lv}] " +
          $"hpMul={WorldEffects.EnemyHpMul:0.####} spawnMul={WorldEffects.SpawnMul:0.####} spawnFreq={(dir != null ? dir.SpawnFrequency : -1f):0.####} act={ChallengeSystem.EnemyActionScale:0.####} elite={ChallengeSystem.EliteChance:0.####} bossHpMul={WorldEffects.BossHpMul:0.####} " +
          $"rushLv={WorldEffects.LevelOf(EffectType.BossRushLevel, -1f):0.##} heavy={CardRewards.HeavyChanceBonus:0.####} air={CardRewards.AirChanceBonus:0.####} airF={CardRewards.AirFormationMul:0.####} decKm={CardRewards.DecisionFromKm(50f):0.##} decGap={CardRewards.DecisionGapMul:0.####} " +
          $"gate={(WorldEffects.GateOpen ? 1 : 0)} expGainNow={WorldEffects.ExpGainNow:0.####} contrib={r.Contributors} " +
          $"raw=[{string.Join(",", r.Raw.Select(v => v.ToString("0.####")))}] eff=[{string.Join(",", r.Eff.Select(v => v.ToString("0.####")))}] " +
          $"rew={r.KillMile:0.####}/{r.KillExp:0.####}/{r.BossMile:0.####}/{r.ExpGain:0.####} nom={r.NominalKillMile:0.####}/{r.NominalKillExp:0.####}/{r.NominalBossMile:0.####}/{r.NominalExpGain:0.####} " +
          $"goblinHp={(dtm != null ? dtm.EnemyHpFor(1f) : -1)} living={ChallengeSystem.LivingEnemies} boss={(boss != null ? $"{boss.NetId}:{boss.maxHp}" : "-")} " +
          $"cnt=rej{WorldEffects.Rejected}/def{WorldEffects.Deferred}/ver{WorldEffects.Verified}/rem{WorldEffects.Removed}/stamped{WorldEffects.Stamped} recs=[{recs}] " +
          $"tracks=[{(host ? WorldEffects.DescribeTracks() : "-")}] {perf} enemies=[{string.Join(" ", ens)}]");
    }

    // HOST: 先頭の周り 36 体 / 全体 60 体
    //  a) 先頭より 45m 後ろに 40 体 → 全体 40 でも先頭の周りは 0 → 出してよい
    //  b) 後ろの 20 体を消し、先頭の前に 36 体 → 全体 56 / 先頭の周り 36 → 止める
    //  c) 後ろに 6 体足す → 全体 62 → 全体の上限で止める
    void WcCapTick(PlayerController pc, float now)
    {
        float t = wcCapAt;
        if (Wc(t, "capA"))
        {
            for (int i = 0; i < 40; i++) { var e = WcSpawn(pc.transform.position.x - 45f - i * 0.4f, pc.transform.position.y, true); if (e != null) wcCapSpawned.Add(e); }
        }
        if (Wc(t + 1.0f, "capAchk")) WcCapLog("a", 40, 0);
        if (Wc(t + 1.5f, "capB"))
        {
            for (int i = 0; i < 20 && i < wcCapSpawned.Count; i++) if (wcCapSpawned[i] != null) Destroy(wcCapSpawned[i].gameObject);
            for (int i = 0; i < 36; i++) { var e = WcSpawn(pc.transform.position.x + 6f + i * 0.4f, pc.transform.position.y, true); if (e != null) wcCapSpawned.Add(e); }
        }
        if (Wc(t + 2.5f, "capBchk")) WcCapLog("b", 56, 36);
        if (Wc(t + 3.0f, "capC"))
        {
            for (int i = 0; i < 6; i++) { var e = WcSpawn(pc.transform.position.x - 50f - i * 0.4f, pc.transform.position.y, true); if (e != null) wcCapSpawned.Add(e); }
        }
        if (Wc(t + 4.0f, "capCchk")) WcCapLog("c", 62, 36);
        if (Wc(t + 4.5f, "capClear")) { foreach (var e in wcCapSpawned) if (e != null) Destroy(e.gameObject); wcCapSpawned.Clear(); }
    }

    void WcCapLog(string step, int wantLiving, int wantNear)
    {
        int held0 = ChallengeSystem.SpawnsHeldByCap, hard0 = ChallengeSystem.SpawnsHeldByHardCap, front0 = ChallengeSystem.SpawnsAllowedByFrontCount;
        bool held = ChallengeSystem.SpawnHeldByCap();
        int behind = wcCapSpawned.Count(e => e != null && e.transform.position.x < WorldRange.WorldFrontSceneX - ChallengeSystem.MpFrontCountBehind);
        L($"WCCAP {step} living={ChallengeSystem.LivingEnemies} nearFront={ChallengeSystem.EnemiesNearFront()} behindOurs={behind} expectLiving~{wantLiving} expectNear~{wantNear} held={held} byHard={ChallengeSystem.SpawnsHeldByHardCap - hard0} byFrontAllowed={ChallengeSystem.SpawnsAllowedByFrontCount - front0} heldCnt={ChallengeSystem.SpawnsHeldByCap - held0} cap36={CardRules.MaxLivingEnemiesForSpawn} hard={ChallengeSystem.MpHardCapLiving}");
    }

    // 自動の選択(レベルアップ/ボス報酬): 世界の試験の間は世界カード以外を選ぶ
    int WcPickIndex(GameManager gm)
    {
        if (!wcOn) return 0;
        var ch = GetPrivateField(gm, "pendingChoices") as CardDefinition[];
        if (ch == null) return 0;
        for (int i = 0; i < ch.Length; i++) if (ch[i] != null && !WorldCards.IsWorldCard(ch[i].cardId)) return i;
        return 0;
    }
}
#endif
