#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

// ビルド検証(2026-10-08、依頼F): 1つのキャラ×ステージ×ビルド×育成×シードを、実際のゲームの自動補助だけで走らせて記録する。
//  検証側がするのは 出発 / カード選択(ビルドの優先順位で、実際に出た候補から)/ 記録 だけ。攻撃・回避・無敵・HP の補充・ワープはしない。
//  保存は -memSave(MemorySaveStore)必須: 通常のセーブを読まず書かない。開発用の解放(全キャラ/全マップ/全カード)はそのメモリの中だけ。
//  起動: -memSave -qaBuildLab <outDir> -blBuilds <builds.json> -blBuild <name> -blStage <id> -blGrowth 0|9 -blSeed N -encounterSeed N
//        [-blDepart normal|sprint] [-blSprintDest 50000] [-blRing none|all] [-blEngage 100] [-blBossLimit 240] [-blReaperLimit 300]
//        [-blMaxMin 240] [-blFast 1] [-blCommit hash] [-blTrial id]
//  出力: <outDir>/result.json(1試行=1行の JSON)/ events.tsv(取得・ボス・被弾・死亡の時系列)
public partial class QaSweep
{
    bool blVideoStarted; // 撃破の動画を書き出したか(1回だけ)
    int blHitchMs = -1, blHitchEvery = 0, blPrevSwing = -1;
    [System.Serializable] public class BlBuild { public string name, character, type, note; public string[] deck, charCards, priority; public bool takeFinalEvolution = true; }
    [System.Serializable] public class BlBuildFile { public BlBuild[] builds; }

    [System.Serializable] public class BlPick { public float dist, t; public string kind; public string[] offered; public string picked, why; public int level; }
    [System.Serializable] public class BlBoss
    {
        public float dist, t0, seconds; public string names; public bool defeated, timedOut; public float hpLeftFrac; public int hitsTaken, terrainHits;
        // 2026-10-11(再検証): 当てた回数(ボスの HP が減ったフレーム)/攻撃判定の回数/開始・終了の HP/最後に HP が減ってからの秒数
        public int hpDrops, swings, playerHpStart, playerHpEnd; public float hpStartFrac = -1f, lastDropT = -1f, firstDropT = -1f;
    }
    [System.Serializable] public class BlHit { public float dist, t; public string reason, near; public int dmg, after; public bool boss; }
    [System.Serializable]
    public class BlResult
    {
        public string trial, commit, platform, build, buildType, character, stage, depart, ringPolicy;
        public int seed, growth, deckSize;
        public float engageKmh, bossLimit;
        public string assistMode = "setting"; // setting = 設定の開始速度どおり / always = この検証の間だけ速度に関係なく常に補助(マスター指示 2026-10-08)
        public bool autoInBoss = true, autoAttack = true, autoAvoid = true;
        public string[] deck, charCards;
        public string outcome;          // success / dead / boss_timeout / stuck / time_limit / setup_error
        public bool success;
        public float maxDistance, gameSeconds, realSeconds, successGameSeconds = -1f;
        public float reaperSurvivedMeters = -1f, reaperSurvivedSeconds = -1f; public string reaperEnd = "";
        public int level, bossesDefeated, hitsTaken, shieldBlocks;
        public float assistFirstActiveDist = -1f, maxKmh;
        public string cause = "", causeDetail = "";
        public string deathSnapshot = "";
        public string finalAbilities = "";
        public BlPick[] picks; public BlBoss[] bosses; public BlHit[] lastHits;
        public string notes = "";
        public float avgFps; public int slowFrames;
        public float memStartMB = -1f, memEndMB = -1f, memPeakMB = -1f; // プロセスのメモリ(Private Bytes)。長い試行で増え続けるかの確認 // 実行の負荷の確認(並列で 60fps を保てたか。slowFrames = 1/30 秒より長いフレーム)
        // 2026-10-11(再検証): DEBUG 設定の確認 / 補助の状態ごとの秒数 / 攻撃と命中 / 補助の最後の判断 / 版
        public string debugCheck = ""; public bool debugClean;
        public string assistSeconds = ""; public float assistActiveFrac = -1f;
        public int swings, zakoHits, zakoKills, lv9Abilities, abilityCount;
        public string assistLast = "", exe = "";
        public string assistCounters = ""; // 2026-10-13 第3弾: 補助の判断の回数(fps の比較用)
        public int maxSwingsInFrame, maxSwingsInHitch, hitchMs;
        public int fpsTarget;
        public string stopEnemy = "";   // 止まった時の近くの敵/ボス
        public string category = "";    // 止まった理由の区分(依頼の分類)
    }

    BlResult bl;
    readonly List<BlPick> blPicks = new List<BlPick>();
    readonly List<BlBoss> blBosses = new List<BlBoss>();
    readonly List<BlHit> blHits = new List<BlHit>();
    readonly StringBuilder blEvents = new StringBuilder("t\tdist\tkind\tdetail\n");
    float blT, blReal0, blRunReal0; int blFrames;
    BlBoss blCurBoss;
    float blCurBossLastFrac = -1f; int blCurBossSwing0;
    int blSwing0; readonly Dictionary<HighSpeedAssist.Status, float> blAssistT = new Dictionary<HighSpeedAssist.Status, float>();
    System.Action<EnemyController, PlayerAttackKind, bool, bool> blHitTap;
    HighSpeedAssist blAlwaysApplied;
    string blSnapshot = "";

    void BlEvent(string kind, string detail) => blEvents.Append($"{blT:F1}\t{(gm != null ? gm.MaxDistance : 0f):F0}\t{kind}\t{detail}\n");

    float blDiagNext;
    IEnumerator BuildLabMode()
    {
        autoPickHold = true; stopKeepAlive = true;
        bl = new BlResult
        {
            trial = Arg("-blTrial", ""), commit = Arg("-blCommit", ""), platform = $"{Platform.Name} {SystemInfo.processorType} x{SystemInfo.processorCount} / Unity {Application.unityVersion} / build {Application.version}",
            stage = Arg("-blStage", "wasteland_road"), growth = int.Parse(Arg("-blGrowth", "0")), seed = int.Parse(Arg("-blSeed", "1")),
            depart = Arg("-blDepart", "normal"), ringPolicy = Arg("-blRing", "none"),
            engageKmh = float.Parse(Arg("-blEngage", "100"), System.Globalization.CultureInfo.InvariantCulture),
            bossLimit = float.Parse(Arg("-blBossLimit", "240"), System.Globalization.CultureInfo.InvariantCulture),
        };
        float reaperLimit = float.Parse(Arg("-blReaperLimit", "300"), System.Globalization.CultureInfo.InvariantCulture);
        float maxMin = float.Parse(Arg("-blMaxMin", "240"), System.Globalization.CultureInfo.InvariantCulture);
        int sprintDest = int.Parse(Arg("-blSprintDest", "50000"));
        bool assistAlways = Arg("-blAssistAlways", "0") == "1";
        if (assistAlways) bl.assistMode = "always";
        // 部分試験(通し攻略とは別): 完成ビルド(デッキの各能力を Lv9)を再現し、開発用ワープで関門の手前から1つのボス戦/難所だけを試す
        float partialAt = float.Parse(Arg("-blPartialAt", "0"), System.Globalization.CultureInfo.InvariantCulture);
        BossManager.DevForceRematch = Arg("-blForceBoss", ""); // 例 Cave/Scorpion: 再戦の関門をこのボスに(5km ごとの関門も含める)
        BossManager.DevForceRematchAll = BossManager.DevForceRematch != "";
        blHitchMs = int.Parse(Arg("-blHitchMs", "0")); blHitchEvery = int.Parse(Arg("-blHitchEvery", "0"));
        bool fast = Arg("-blFast", "0") == "1"; // 既定は通常速度(固定刻みの早送りは実時間で進む処理とずれるため使わない)
        blReal0 = Time.realtimeSinceStartup;

        // ---- ビルド
        BlBuild b = null;
        try
        {
            var file = JsonUtility.FromJson<BlBuildFile>(System.IO.File.ReadAllText(Arg("-blBuilds", "")));
            string want = Arg("-blBuild", "");
            b = file.builds.FirstOrDefault(x => x.name == want);
        }
        catch (System.Exception e) { bl.notes = "build file: " + e.Message; }
        if (b == null || !MemorySaveStore.Active) { bl.outcome = "setup_error"; bl.notes += MemorySaveStore.Active ? " build not found" : " -memSave is required"; BlWrite(); yield break; }
        bl.build = b.name; bl.buildType = b.type; bl.character = b.character;

        // ---- 検証用のデータ(メモリの中だけ)
        float w = 0f;
        while (GameManager.Instance == null && w < 15f) { yield return null; w += Time.unscaledDeltaTime; }
        gm = GameManager.Instance;
        UnlockRules.DevUnlockAll = true; GachaStage.DevAllCardsOpen = true; SprintRecords.DevUnlockAll = true;
        SaveStore.SetInt(SaveKeys.DevFinalDungeonAlwaysOpen, 1);
        TutorialProgress.MarkOffered(); TutorialProgress.MarkEscapeGuideShown();
        SaveStore.SetInt("HighSpeedAssistEnabled", 1);
        SaveStore.SetFloat("HighSpeedAssistEngageKmh", bl.engageKmh);
        SaveStore.SetInt(HighSpeedAssist.BossPrefKey, 1); SaveStore.SetInt(HighSpeedAssist.AttackPrefKey, 1); SaveStore.SetInt(HighSpeedAssist.AvoidPrefKey, 1);
        int lv = Mathf.Clamp(bl.growth, 1, 9); // 2026-12-01: 育成の途中(例 -blGrowth 5 = 所持 Lv5)も。0 は Lv1(従来どおり)
        string Key(string id) => string.IsNullOrEmpty(id) ? "" : lv > 1 ? CardDataMigration.LegacyToKey(id, lv) : id;
        var deckKeys = (b.deck ?? new string[0]).Select(Key).ToList();
        foreach (var id in (b.deck ?? new string[0]).Concat(b.charCards ?? new string[0]).Where(x => !string.IsNullOrEmpty(x)).Distinct())
            CardInventory.AddCard(id, lv, 16);
        // 2026-10-13 第3弾: -blMastery 5 = デッキ/キャラカードの能力を MASTERY ★5(AWAKENED)にする(通常のプレイで届く最大。メモリの中だけ)
        int mastery = Mathf.Clamp(int.Parse(Arg("-blMastery", "0")), 0, CardMastery.MaxStars);
        if (mastery > 0)
        {
            var mw = new CardMastery.SaveWrapper();
            foreach (var id in (b.deck ?? new string[0]).Concat(b.charCards ?? new string[0]).Where(x => !string.IsNullOrEmpty(x)).Distinct())
                mw.cards.Add(new CardMastery.Entry { cardId = id, level = mastery, awakened = mastery >= CardMastery.MaxStars, maxReached = true });
            SaveStore.SetString(CardMastery.SaveKey, JsonUtility.ToJson(mw));
            CardMastery.ReloadFromPrefs();
            bl.notes += $" mastery★{mastery}";
        }
        SaveStore.Save();

        // ---- 乱数: 地形(WorldRng)を固定してからシーンを読み直す(地形はシーンの最初に作られる)。出現は -encounterSeed、他は Random.InitState
        WorldRng.BeginDeterministic(bl.seed);
        yield return ReloadHome();
        gm.SetSelectedCharacter(b.character);
        gm.SetCharacterCardOwner(b.character);
        var cc = b.charCards ?? new string[0];
        var ccSet = new List<string>();
        for (int s = 0; s < GameManager.CharacterCardSlotCount; s++)
        {
            string id = s < cc.Length ? cc[s] : "";
            bool ok = string.IsNullOrEmpty(id) ? gm.EquipCharacterCard(s, null, 1) : gm.EquipCharacterCard(s, Key(id), lv);
            ccSet.Add(string.IsNullOrEmpty(id) ? "" : (ok ? Key(id) : "FAILED:" + id));
        }
        gm.SetDeck(deckKeys);
        bl.deck = gm.DeckCards.ToArray(); bl.deckSize = bl.deck.Length; bl.charCards = ccSet.ToArray();
        if (bl.deckSize != deckKeys.Count) bl.notes += $" deck set {bl.deckSize}/{deckKeys.Count}";
        gm.SetSelectedStage(bl.stage);
        var hsa = HighSpeedAssist.Instance;
        if (hsa != null) { hsa.SetEngageKmh(bl.engageKmh); hsa.SetEnabled(true); hsa.SetAutoInBoss(true); hsa.SetAutoAttack(true); hsa.SetAutoAvoid(true); }
        bl.engageKmh = hsa != null ? hsa.EngageSettingKmh : bl.engageKmh;
        Random.InitState(bl.seed);
        GameManager.QaDamageEvent = (reason, dmg, before, after) =>
        {
            var h = new BlHit { dist = gm != null ? gm.MaxDistance : 0f, t = blT, reason = reason, dmg = dmg, after = after, boss = BossManager.Instance != null && BossManager.Instance.IsBossPhase, near = BlNear(4f) };
            blHits.Add(h); if (blHits.Count > 60) blHits.RemoveAt(0);
            bl.hitsTaken++; if (blCurBoss != null && h.boss) { blCurBoss.hitsTaken++; if (reason.StartsWith("DeathY") || reason.Contains("TerrainWall")) blCurBoss.terrainHits++; }
            BlEvent("hit", $"{reason} -{dmg} -> {after} near[{h.near}]");
        };

        // ---- 出発(通常 / 疾走)
        if (bl.depart == "sprint")
        {
            SprintRunner.QaRingPolicy = bl.ringPolicy == "all" ? 1 : -1; // none = 入力なし(下の段のリングだけ自然に通る)
            bool okDep = gm.DepartSprint(bl.stage, sprintDest);
            bl.depart = $"sprint:{sprintDest}";
            if (!okDep) { bl.outcome = "setup_error"; bl.notes += " DepartSprint refused"; BlWrite(); yield break; }
        }
        else typeof(GameManager).GetMethod("StartGame", NP).Invoke(gm, null);
        w = 0f;
        while (!(gm.HasStarted) && w < 20f) { yield return null; w += Time.unscaledDeltaTime; }
        pc = PlayerController.Instance;
        if (fast) { QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; Time.captureDeltaTime = 1f / 60f; }
        else { QualitySettings.vSyncCount = 0; Application.targetFrameRate = int.Parse(Arg("-blFps", "60")); } // スマホと同じ 60fps の通常速度(画面の更新間隔に左右されない)。-blFps 30 で低 fps の再現(2026-10-12)
        if (partialAt > 0f)
        {
            float wt = 0f; while (gm.CountdownActive && wt < 15f) { yield return null; wt += Time.unscaledDeltaTime; }
            yield return new WaitForSeconds(1f);
            foreach (var key in gm.DeckCards.Distinct().ToList())
            {
                string baseId = CardVariant.IsVariantKey(key) ? CardVariant.Parse(key)?.mainId : key;
                var c = CardDatabase.FindById(baseId);
                if (c != null) gm.DebugApplyRunCard(c, GameManager.MaxRunCardLevel);
            }
            WarpTo(partialAt - 400f);
            bl.depart = $"partial:{partialAt:F0}";
            BlEvent("partial", $"build Lv9 applied, warped to {partialAt - 400f:F0}m HP {gm.Lives}/{gm.MaxLives} [{BlAbilities()}]");
        }
        blRunReal0 = Time.realtimeSinceStartup; blFrames = 0;
        // 2026-10-11(再検証): 結果に影響する DEBUG 設定が無効か(無敵/速度・時間の倍率/攻撃の上乗せ/経験値停止/ボスHPの固定/カード試験の適用)
        {
            var p0 = PlayerController.Instance;
            var def = CharacterDatabase.AllCharacters.FirstOrDefault(c => c.characterId == bl.character);
            int baseAtk = def != null ? def.attackPower : -1;
            int atk = p0 != null ? p0.AttackPower : -1;
            bool clean = !gm.InvincibleMode && Mathf.Approximately(PlayerController.DebugSpeedScale, 1f) && Mathf.Approximately(PlayerController.DebugRunOnlyScale, 1f)
                && Mathf.Approximately(TimeControl.DebugTimeScale, 1f) && !GameManager.BlockExpGain && BossManager.NetTestBossHpOverride == 0 && CardBalanceTest.Applications == 0
                && !ComboSystem.DebugForceAwakened && !FinalEvolution.DebugForceAwakened && string.IsNullOrEmpty(FinalEvolution.DebugForceCandidate) && (partialAt > 0f || atk == baseAtk);
            bl.debugCheck = $"invincible={gm.InvincibleMode} speedScale={PlayerController.DebugSpeedScale} runOnly={PlayerController.DebugRunOnlyScale} timeScale={TimeControl.DebugTimeScale} blockExp={GameManager.BlockExpGain} bossHpOverride={BossManager.NetTestBossHpOverride} cardTest={CardBalanceTest.Applications} comboForce={ComboSystem.DebugForceAwakened} feForce={FinalEvolution.DebugForceAwakened} attack={atk} base={baseAtk}";
            bl.debugClean = clean;
            if (!clean) bl.notes += " DEBUG_ACTIVE";
            bl.exe = Arg("-blExe", "");
        }
        blSwing0 = PlayerAttackInfo.SwingCount;
        blHitTap = (e, kind, launched, killed) => { bl.zakoHits++; if (killed) bl.zakoKills++; };
        EnemyController.LocalHit += blHitTap;
        BlEvent("start", $"{b.name} {bl.character} {bl.stage} growth{bl.growth} seed{bl.seed} {bl.depart} engage{bl.engageKmh}");

        // ---- 走る
        bool lastDungeon = bl.stage == BossManager.LastStageId;
        bool lastDungeonPartialFinale = lastDungeon && partialAt >= 99999f; // ラスダン 100km の部分試験は最終戦の突破まで
        float lastProgressT = 0f, lastProgressD = 0f, snapAt = 0f, progressAt = 0f, memAt = 0f;
        // 2026-11-30(ラスダンのボス間隔の比較): 5km ごとの成長の控え(km イベント)と、指定の距離で止める(-blStopAt m。ボス戦の外で止める)
        blTimeoutKill = Arg("-blTimeoutKill", "0") == "1"; blTimeoutKills = 0;
        float blKmNext = 5000f, blStopAt = float.Parse(Arg("-blStopAt", "0"), System.Globalization.CultureInfo.InvariantCulture);
        bool wasBoss = false;
        while (true)
        {
            yield return null;
            if (gm == null) { gm = GameManager.Instance; if (gm == null) continue; }
            if (gm.HasStarted && !gm.IsGameOver) blT += Time.deltaTime;
            blFrames++; if (Time.unscaledDeltaTime > 1f / 30f) bl.slowFrames++;
            // 2026-10-13 第3弾: 一時的なフレーム落ちの再現(-blHitchMs ミリ秒を -blHitchEvery フレームごと)と、1フレームに始まった攻撃の数(まとめ出しが無いか)
            if (blHitchMs > 0 && blHitchEvery > 0 && blFrames % blHitchEvery == 0) System.Threading.Thread.Sleep(blHitchMs);
            { int sc = PlayerAttackInfo.SwingCount; if (blPrevSwing >= 0) { int dsw = sc - blPrevSwing; if (dsw > bl.maxSwingsInFrame) bl.maxSwingsInFrame = dsw; if (Time.unscaledDeltaTime > 0.05f && dsw > bl.maxSwingsInHitch) bl.maxSwingsInHitch = dsw; } blPrevSwing = sc; }
            float d = gm.MaxDistance;
            var pcNow = PlayerController.Instance;
            if (pcNow != null) bl.maxKmh = Mathf.Max(bl.maxKmh, SpeedKmhOf(pcNow.CurrentAutoRunSpeed));
            if (hsa == null) hsa = HighSpeedAssist.Instance;
            if (hsa != null && gm.HasStarted && !gm.IsGameOver && Time.timeScale > 0.01f) { var st = hsa.CurrentStatus; blAssistT[st] = (blAssistT.TryGetValue(st, out float at) ? at : 0f) + Time.deltaTime; }
            // 常に補助(検証の間だけ。保存しない。闘技場の「常時」と同じ入口): 補助の部品が作り直されたら当て直す
            if (assistAlways && hsa != null && hsa != blAlwaysApplied) { hsa.ArenaApply(2, 0f, hsa.breakObstacles, hsa.earlyDoubleJump); blAlwaysApplied = hsa; BlEvent("assist", "always on"); }
            if (bl.assistFirstActiveDist < 0f && hsa != null && pcNow != null && (assistAlways || SpeedKmhOf(pcNow.CurrentAutoRunSpeed) >= bl.engageKmh)) bl.assistFirstActiveDist = d;

            // 案内(初回の脱出の説明など)は「わかった」で閉じる(プレイヤーが閉じるのと同じ)
            if (FirstRunGuide.Open) FirstRunGuideDebug.Answer(0);
            // 再開の停止画面(疾走の到着/CONTINUE)は、プレイヤーがタップするのと同じ入口で始める
            if (gm.ResumeGate == GameManager.ResumeGatePhase.Waiting) { if (gm.RequestResumeFromGate()) BlEvent("resume_gate", "tap"); }
            // メモリの記録(60秒ごと): 何が増えているかの手がかり
            if (blT >= memAt) { memAt = blT + 60f; BlMem(d); }
            // 経過の控え(長い試行の様子を外から見る)
            if (blT >= progressAt) { progressAt = blT + 30f; System.IO.File.WriteAllText(System.IO.Path.Combine(outDir, "progress.txt"), $"{blT / 60f:F1}min {d:F0}m {(Time.realtimeSinceStartup - blReal0) / 60f:F1}min-real {blSnapshot}"); }
            // カード選択(レベルアップ/ボス報酬/リング)
            if (gm.IsRewardSequenceWaitingForSelection) { yield return BlPickCard(b); continue; }

            // ボス
            var bm = BossManager.Instance;
            bool boss = bm != null && bm.IsBossPhase;
            if (boss && !wasBoss) { blCurBoss = new BlBoss { dist = d, t0 = blT, playerHpStart = gm.Lives }; blBosses.Add(blCurBoss); blCurBossLastFrac = -1f; blCurBossSwing0 = PlayerAttackInfo.SwingCount; BlEvent("boss_start", "");
                // 2026-10-13: 撃破の動画(-blVideo 秒 [-blVideoAt 距離]): 指定の距離以降の最初のボス戦を30fpsで書き出す
                float vsec = float.Parse(Arg("-blVideo", "0"), System.Globalization.CultureInfo.InvariantCulture);
                if (vsec > 0f && !blVideoStarted && d >= float.Parse(Arg("-blVideoAt", "0"), System.Globalization.CultureInfo.InvariantCulture)) { blVideoStarted = true; StartCoroutine(RecordUltimate($"buildlab_{bl.build}_{d:F0}", vsec)); }
            }
            if (boss && blCurBoss != null)
            {
                var alive = BlBossesAlive();
                if (alive.Count > 0)
                {
                    string names = string.Join("+", alive.Select(x => x.name).Distinct());
                    if (string.IsNullOrEmpty(blCurBoss.names) || (blCurBoss.names.Length < 120 && !blCurBoss.names.Contains(names))) blCurBoss.names = string.IsNullOrEmpty(blCurBoss.names) ? names : blCurBoss.names + "|" + names;
                    blCurBoss.hpLeftFrac = alive.Average(x => x.frac);
                    if (blCurBoss.hpStartFrac < 0f) blCurBoss.hpStartFrac = blCurBoss.hpLeftFrac;
                    if (blCurBossLastFrac >= 0f && blCurBoss.hpLeftFrac < blCurBossLastFrac - 0.0005f) { blCurBoss.hpDrops++; blCurBoss.lastDropT = blT - blCurBoss.t0; if (blCurBoss.firstDropT < 0f) blCurBoss.firstDropT = blT - blCurBoss.t0; }
                    blCurBossLastFrac = blCurBoss.hpLeftFrac;
                    blCurBoss.swings = PlayerAttackInfo.SwingCount - blCurBossSwing0; blCurBoss.playerHpEnd = gm.Lives;
                    // 2026-10-12(命中不良の調査): 長引いたボス戦(20秒〜)は1秒ごとにボスの動き・間合い・当たり判定の状態を記録
                    if (blT - blCurBoss.t0 > 20f && blT >= blDiagNext)
                    {
                        blDiagNext = blT + 1f;
                        foreach (var wbb in FindObjectsByType<WildBossBase>(FindObjectsSortMode.None))
                        {
                            if (wbb == null || wbb.IsDead) continue;
                            var bb = wbb.AssistBounds;
                            BlEvent("boss_diag", $"{wbb.name} act={wbb.DebugAct} pose={wbb.DebugPose} gap={wbb.DebugGap:F1} front={wbb.DebugFrontDist:F1} relV={wbb.DebugRelVelocity:F1} inv={wbb.DebugInvulnerable} tgt={wbb.AssistTargetable} dy={bb.center.y - pc.transform.position.y:F1} h={bb.size.y:F1} w={bb.size.x:F1} phase={wbb.Phase} hp={wbb.Hp}/{wbb.maxHp} broken={wbb.Broken} swings={blCurBoss.swings} drops={blCurBoss.hpDrops} grounded={pc.IsGrounded} kmh={GameManager.SpeedKmh(pc.CurrentAutoRunSpeed):F0} fps={(1f / Mathf.Max(0.001f, Time.unscaledDeltaTime)):F0} assist={(HighSpeedAssist.Instance != null ? HighSpeedAssist.Instance.CurrentStatus + "/" + HighSpeedAssist.Instance.LastAction : "-")}{(pc.Kit == CharacterKit.Mage ? $" mageLv={pc.MageAltitudeLevel}" : "")}");
                        }
                    }
                }
                // 2026-11-30(長い比較の続行): -blTimeoutKill 1 = 上限を超えたボスは試験が倒して続ける(撃破の報酬は通常どおり。回数は notes に残す)
                if (blT - blCurBoss.t0 > bl.bossLimit && blTimeoutKill)
                {
                    if (!blCurBoss.timedOut) { blCurBoss.timedOut = true; blTimeoutKills++; BlEvent("boss_timeout_kill", $"{blCurBoss.names} @{blCurBoss.dist:F0}m HP残り{blCurBoss.hpLeftFrac:P0}"); }
                    foreach (var wb in FindObjectsByType<WildBossBase>(FindObjectsSortMode.None)) if (wb != null && !wb.IsDead && !(wb is ReaperSisterBoss)) wb.TakeDamage(Mathf.Max(99999, wb.Hp), wb.CenterWorld);
                    foreach (var dc in FindObjectsByType<DragonController>(FindObjectsSortMode.None)) if (dc != null && !dc.IsDead) dc.TakeDamage(Mathf.Max(99999, dc.Hp));
                    foreach (var mj in FindObjectsByType<MajinController>(FindObjectsSortMode.None)) if (mj != null && !mj.IsDead) mj.TakeDamage(Mathf.Max(99999, mj.Hp));
                    bl.notes = $"{bl.notes.Split('|')[0]}| timeoutKills={blTimeoutKills}";
                }
                else if (blT - blCurBoss.t0 > bl.bossLimit)
                {
                    blCurBoss.seconds = blT - blCurBoss.t0; blCurBoss.timedOut = true;
                    bl.outcome = "boss_timeout"; bl.cause = "検証の時間上限(ボス戦)内に撃破できず"; // ゲームの敗北ではない(ゲームにボス戦の時間制限は無い)
                    bl.causeDetail = $"{blCurBoss.names} @{blCurBoss.dist:F0}m HP残り{blCurBoss.hpLeftFrac:P0} {bl.bossLimit:F0}s";
                    BlEvent("boss_timeout", bl.causeDetail);
                    break;
                }
            }
            if (!boss && wasBoss && blCurBoss != null) { blCurBoss.seconds = blT - blCurBoss.t0; blCurBoss.defeated = true; blCurBoss.playerHpEnd = gm.Lives; blCurBoss.swings = PlayerAttackInfo.SwingCount - blCurBossSwing0; BlEvent("boss_end", $"{blCurBoss.names} {blCurBoss.seconds:F1}s"); }
            if (partialAt > 0f && !lastDungeonPartialFinale && !boss && wasBoss && blCurBoss != null && blCurBoss.dist >= partialAt - 1f) { bl.outcome = "partial_cleared"; bl.success = false; BlEvent("partial_cleared", $"{blCurBoss.names} {blCurBoss.seconds:F1}s"); wasBoss = false; break; }
            wasBoss = boss;
            if (d >= blKmNext) { blKmNext = (Mathf.Floor(d / 5000f) + 1f) * 5000f; BlEvent("km", BlGrowth()); }
            if (blStopAt > 0f && d >= blStopAt && !boss) { bl.outcome = "stop_at"; bl.success = false; BlEvent("stop_at", BlGrowth()); break; }

            // 状態の控え(倒れた直前を残す)
            if (blT >= snapAt) { snapAt = blT + 0.5f; blSnapshot = BlSnapshot(); }

            // 成功
            if (!bl.success)
            {
                bool done = lastDungeon
                    ? (LastDungeonFlow.Instance != null && LastDungeonFlow.Instance.Current >= LastDungeonFlow.State.Credits)
                    : d >= 100000f;
                if (done) { bl.success = true; bl.successGameSeconds = blT; BlEvent("success", lastDungeon ? "final battle cleared" : "100,000m"); if (lastDungeon) { bl.outcome = "success"; break; } }
            }
            else if (!lastDungeon && blT - bl.successGameSeconds > reaperLimit) { bl.reaperEnd = "time_limit"; bl.outcome = "success"; break; }

            // 終わり
            if (gm.IsGameOver)
            {
                bl.outcome = bl.success ? "success" : "dead";
                if (bl.success) bl.reaperEnd = "captured_or_dead:" + gm.DeathReason;
                else BlClassifyDeath();
                BlEvent("dead", gm.DeathReason);
                break;
            }
            // 進まない(ボス戦/選択/停止ではないのに距離が止まっている)
            bool holds = boss || gm.IsRewardSequenceRunning || gm.LevelUpPending || (Time.timeScale < 0.01f && !gm.ResumeGateActive);
            if (d > lastProgressD + 1f || holds) { lastProgressD = d; lastProgressT = blT; }
            if (blT - lastProgressT > 90f) { bl.outcome = "stuck"; bl.cause = "不具合の疑い"; bl.causeDetail = $"距離が90秒進まない @{d:F0}m"; BlEvent("stuck", bl.causeDetail); break; }
            if (blT > maxMin * 60f) { bl.outcome = "time_limit"; bl.cause = "検証の時間上限"; bl.causeDetail = $"{maxMin}分"; break; }
        }
        if (bl.success && !lastDungeon) { bl.reaperSurvivedMeters = gm.MaxDistance - 100000f; bl.reaperSurvivedSeconds = blT - bl.successGameSeconds; }
        Time.captureDeltaTime = 0f;
        GameManager.QaDamageEvent = null;
        if (blHitTap != null) EnemyController.LocalHit -= blHitTap;
        BlWrite();
    }

    static float SpeedKmhOf(float mps) => mps * 3.6f;

    readonly StringBuilder blMem = new StringBuilder("gameMin\tdist\tprivateMB\tmonoMB\tallocMB\treservedMB\tgfxMB\ttextures\ttexMB\tsprites\tmeshes\tmaterials\tgameObjects\taudio\n");
    void BlMem(float d)
    {
        float priv = System.Diagnostics.Process.GetCurrentProcess().PrivateMemorySize64 / 1048576f;
        if (bl.memStartMB < 0f) bl.memStartMB = priv;
        bl.memEndMB = priv; bl.memPeakMB = Mathf.Max(bl.memPeakMB, priv);
        var tex = Resources.FindObjectsOfTypeAll<Texture2D>();
        long texBytes = 0; foreach (var t in tex) texBytes += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(t);
        int go = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        blMem.Append($"{blT / 60f:F1}\t{d:F0}\t{priv:F0}\t{UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() / 1048576f:F0}\t{UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576f:F0}\t{UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() / 1048576f:F0}\t{UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver() / 1048576f:F0}\t{tex.Length}\t{texBytes / 1048576f:F0}\t{Resources.FindObjectsOfTypeAll<Sprite>().Length}\t{Resources.FindObjectsOfTypeAll<Mesh>().Length}\t{Resources.FindObjectsOfTypeAll<Material>().Length}\t{go}\t{Resources.FindObjectsOfTypeAll<AudioClip>().Length}\n");
        System.IO.File.WriteAllText(System.IO.Path.Combine(outDir, "mem.tsv"), blMem.ToString());
        // 増えている物の手がかり: 名前ごとの数(多い順 15 件)。Sprite / Material / Mesh / Texture2D
        var sbn = new StringBuilder();
        sbn.Append($"== {blT / 60f:F1}min {d:F0}m\n");
        void Top<T>(string label) where T : Object
        {
            var g = Resources.FindObjectsOfTypeAll<T>().GroupBy(x => x != null ? x.name : "(null)").Select(x => (x.Key, x.Count())).OrderByDescending(x => x.Item2).Take(15);
            sbn.Append(label).Append(": ").Append(string.Join(" | ", g.Select(x => $"{(string.IsNullOrEmpty(x.Key) ? "(no name)" : x.Key)} x{x.Item2}"))).Append("\n");
        }
        Top<Sprite>("sprites"); Top<Material>("materials"); Top<Mesh>("meshes"); Top<Texture2D>("textures"); Top<RenderTexture>("renderTextures");
        // 名前の無い Sprite は元の画像(texture)と大きさで、Sprites/Default の Material は使っている物(Renderer)の名前で分ける
        var noName = Resources.FindObjectsOfTypeAll<Sprite>().Where(x => x != null && string.IsNullOrEmpty(x.name))
            .GroupBy(x => $"{(x.texture != null ? x.texture.name : "(no tex)")} {x.rect.width:F0}x{x.rect.height:F0} ppu{x.pixelsPerUnit:F0}").Select(x => (x.Key, x.Count())).OrderByDescending(x => x.Item2).Take(15);
        sbn.Append("unnamedSpritesByTexture: ").Append(string.Join(" | ", noName.Select(x => $"{x.Key} x{x.Item2}"))).Append("\n");
        var users = new Dictionary<string, int>();
        foreach (var rr in FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var m = rr.sharedMaterial; if (m == null || m.name != "Sprites/Default") continue;
            string k = rr.GetType().Name + ":" + rr.gameObject.name.Replace("(Clone)", "");
            users[k] = users.TryGetValue(k, out int c) ? c + 1 : 1;
        }
        // 増え続けるオブジェクトの手がかり: 名前ごとの数(多い順 25)と、いちばん上の親(ルート)ごとの数(多い順 15)。非アクティブも数える
        var allT = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var byName = allT.GroupBy(t => t.name.Replace("(Clone)", "")).Select(g => (g.Key, g.Count(), g.Count(t => !t.gameObject.activeInHierarchy))).OrderByDescending(x => x.Item2).Take(25);
        sbn.Append("objectsByName: ").Append(string.Join(" | ", byName.Select(x => $"{x.Key} x{x.Item2}(off {x.Item3})"))).Append("\n");
        var byRoot = allT.GroupBy(t => t.root.name.Replace("(Clone)", "")).Select(g => (g.Key, g.Count())).OrderByDescending(x => x.Item2).Take(15);
        sbn.Append("objectsByRoot: ").Append(string.Join(" | ", byRoot.Select(x => $"{x.Key} x{x.Item2}"))).Append("\n");
        sbn.Append("liveSpritesDefaultUsers: ").Append(string.Join(" | ", users.OrderByDescending(x => x.Value).Take(15).Select(x => $"{x.Key} x{x.Value}"))).Append("\n");
        System.IO.File.AppendAllText(System.IO.Path.Combine(outDir, "mem_names.txt"), sbn.ToString());
    }

    // ---- カード選択: 出た候補から、ビルドの優先順位の一番上(FINAL EVOLUTION はビルドの方針どおり)。順位に無い物しか無ければ1枚目
    IEnumerator BlPickCard(BlBuild b)
    {
        yield return null; yield return null;
        var seq = FindFirstObjectByType<RewardCardSequence>();
        if (seq == null || !gm.IsRewardSequenceWaitingForSelection) yield break;
        var data = typeof(RewardCardSequence).GetField("currentCardData", NP)?.GetValue(seq) as RewardCardData[];
        int count = data != null ? data.Length : 0;
        var offered = new string[count];
        for (int i = 0; i < count; i++) offered[i] = data[i].CardId ?? "";
        int best = 0, bestRank = int.MaxValue; string why = "fallback-first";
        var pr = b.priority != null && b.priority.Length > 0 ? b.priority : b.deck;
        for (int i = 0; i < count; i++)
        {
            string id = offered[i];
            int rank;
            if (id.StartsWith(FinalEvolution.ChoicePrefix)) rank = b.takeFinalEvolution ? -1 : int.MaxValue - 1;
            else
            {
                string baseId = CardVariant.IsVariantKey(id) ? CardVariant.Parse(id)?.mainId : id;
                rank = System.Array.IndexOf(pr, baseId);
                if (rank < 0) rank = 10000 + i;
            }
            if (rank < bestRank) { bestRank = rank; best = i; why = rank == -1 ? "final-evolution" : rank >= 10000 ? "not-in-priority" : $"priority#{rank}"; }
        }
        string kind = gm.SprintActive ? "ring" : (BossManager.Instance != null && BossManager.Instance.IsBossPhase) ? "boss" : "levelup";
        string picked = count > 0 ? offered[best] : "";
        var p = new BlPick { dist = gm.MaxDistance, t = blT, kind = kind, offered = offered, picked = picked, why = why, level = gm.Level };
        blPicks.Add(p);
        BlEvent("pick", $"{kind} [{string.Join(",", offered.Select(BlShort))}] -> {BlShort(picked)} ({why})");
        if (count == 0) yield break;
        seq.OnCardClicked(best);
        for (int i = 0; i < 6; i++) yield return null;
        seq.OnCardClicked(best);
        for (int i = 0; i < 6; i++) yield return null;
    }
    static string BlShort(string id) => string.IsNullOrEmpty(id) ? "-" : CardVariant.IsVariantKey(id) ? (CardVariant.Parse(id)?.mainId ?? id) + "*" : id;

    struct BlBossInfo { public string name; public float frac; public Vector3 pos; }
    List<BlBossInfo> BlBossesAlive()
    {
        var list = new List<BlBossInfo>();
        foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
        {
            if (!(mb is IBossBattleDebug dbg) || !mb.isActiveAndEnabled || !dbg.DebugAlive) continue;
            float hp = BlNum(mb, "Hp"), max = BlNum(mb, "maxHp");
            if (max <= 0f) max = BlNum(mb, "MaxHp");
            list.Add(new BlBossInfo { name = dbg.DebugName, frac = max > 0f ? Mathf.Clamp01(hp / max) : -1f, pos = mb.transform.position });
        }
        return list;
    }
    static float BlNum(object o, string name)
    {
        var t = o.GetType();
        const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.FlattenHierarchy;
        for (var tt = t; tt != null; tt = tt.BaseType)
        {
            var pinfo = tt.GetProperty(name, F); if (pinfo != null && pinfo.GetIndexParameters().Length == 0) { try { return System.Convert.ToSingle(pinfo.GetValue(o)); } catch { } }
            var f = tt.GetField(name, F); if (f != null) { try { return System.Convert.ToSingle(f.GetValue(o)); } catch { } }
        }
        return -1f;
    }

    // 近くにある物(被弾の原因の手がかり): 敵/障害物/ボス(距離 r 以内)
    string BlNear(float r)
    {
        var p = PlayerController.Instance; if (p == null) return "";
        Vector3 pp = p.transform.position;
        var sb = new List<string>();
        foreach (var e in FindObjectsByType<EnemyController>(FindObjectsSortMode.None))
            if (e.isActiveAndEnabled && Vector2.Distance(e.transform.position, pp) < r) sb.Add($"enemy:{e.name.Replace("(Clone)", "")}@{e.transform.position.x - pp.x:F1}");
        foreach (var o in FindObjectsByType<ObstacleController>(FindObjectsSortMode.None))
            if (o.isActiveAndEnabled && Vector2.Distance(o.transform.position, pp) < r) sb.Add($"obstacle:{o.name.Replace("(Clone)", "")}@{o.transform.position.x - pp.x:F1}");
        foreach (var bb in BlBossesAlive())
            if (Mathf.Abs(bb.pos.x - pp.x) < r * 4f) sb.Add($"boss:{bb.name}@{bb.pos.x - pp.x:F1}");
        return string.Join(";", sb.Take(8));
    }

    string BlSnapshot()
    {
        var p = PlayerController.Instance;
        var tm = FindFirstObjectByType<TerrainManager>();
        string terr = "";
        if (p != null && tm != null)
        {
            float x = p.transform.position.x;
            tm.TryGetGroundFast(x, out float gy, out bool pitHere);
            terr = $"grounded={p.IsGrounded} y={p.transform.position.y:F1} groundY={gy:F1} pitHere={pitHere} pitNear={tm.IsNearPit(x + 3f, 3f)}";
        }
        var kmh = p != null ? SpeedKmhOf(p.CurrentAutoRunSpeed) : 0f;
        var hsa = HighSpeedAssist.Instance;
        return $"HP {gm.Lives}/{gm.MaxLives} Lv{gm.Level} {gm.MaxDistance:F0}m {kmh:F0}km/h assist={(hsa != null ? hsa.CurrentStatus.ToString() : "-")} boss={(BossManager.Instance != null && BossManager.Instance.IsBossPhase)} {terr} near[{BlNear(6f)}] abilities[{BlAbilities()}]";
    }

    // 成長の控え(2026-11-30): レベル / 累計EXP / MILE(内訳)/ 能力の段の合計と数 / ボス撃破 / HP / 次の関門
    bool blTimeoutKill; int blTimeoutKills;
    string BlGrowth()
    {
        var abil = BlAbilities().Split(',').Where(x => x.Contains(':')).ToList();
        int stacks = abil.Sum(x => int.TryParse(x.Substring(x.LastIndexOf(':') + 1), out int s) ? s : 0);
        var bmG = BossManager.Instance;
        return $"Lv={gm.Level} exp={gm.TotalExpEarned:F0} mile={gm.RunMile} bossMile={gm.RunBossMile} bonusMile={gm.RunBonusMile} enemyMile={gm.RunEnemyMile} distMile={gm.RunDistanceMile}"
            + $" timeoutKills={blTimeoutKills} abil={abil.Count} stacks={stacks} lv9={abil.Count(x => x.EndsWith(":9"))} bossKills={gm.BossKillCount} bonusZones={(BonusZone.Instance != null ? BonusZone.Instance.ZonesStarted : -1)} hp={gm.Lives}/{gm.MaxLives} nextGate={(bmG != null ? bmG.NextBossDistance : 0f):F0} [{string.Join(",", abil)}]";
    }

    string BlAbilities()
    {
        var ids = new HashSet<string>();
        foreach (var k in gm.DeckCards) ids.Add(CardVariant.IsVariantKey(k) ? CardVariant.Parse(k)?.mainId : k);
        foreach (var k in gm.CharacterCardIds) if (!string.IsNullOrEmpty(k)) ids.Add(CardVariant.IsVariantKey(k) ? CardVariant.Parse(k)?.mainId : k);
        return string.Join(",", ids.Where(x => x != null).Select(x => $"{x}:{gm.GetAbilityRunStack(x)}").Where(s => !s.EndsWith(":0")));
    }

    // 敗因の分類(手がかりから。判断できない時は 未確定)
    void BlClassifyDeath()
    {
        var last = blHits.Count > 0 ? blHits[blHits.Count - 1] : null;
        string reason = gm.DeathReason ?? "";
        bool fall = reason.StartsWith("DeathY");
        bool assistOff = bl.assistFirstActiveDist < 0f || (last != null && last.dist < bl.assistFirstActiveDist);
        bool inBoss = last != null && last.boss;
        string near = last != null ? last.near : "";
        if (fall) { bl.cause = assistOff ? "補助が未作動(開始速度に届く前)の落下" : "穴・落下"; }
        else if (reason.Contains("TerrainWall") || reason.Contains("Wall")) bl.cause = assistOff ? "補助が未作動(開始速度に届く前)の地形の段差(壁)" : "地形の段差(壁)";
        else if (inBoss) bl.cause = blCurBoss != null && blCurBoss.hpLeftFrac > 0.98f ? "攻撃が届かない(ボスがほぼ無傷)" : "耐久不足(ボス戦)";
        else if (reason.Contains("Reaper") || near.Contains("Reaper")) bl.cause = "死神";
        else if (near.Contains("obstacle:")) bl.cause = assistOff ? "補助が未作動(開始速度に届く前)の障害物" : "障害物";
        else if (near.Contains("enemy:")) bl.cause = assistOff ? "補助が未作動(開始速度に届く前)の雑魚" : "耐久不足(雑魚)";
        else bl.cause = "未確定";
        bl.causeDetail = $"{reason} last[{(last != null ? last.reason + " near " + last.near : "-")}]";
        bl.deathSnapshot = blSnapshot;
    }

    // 止まった理由の区分(2026-10-11、依頼の分類)。手がかりからの推定で、判断できない時は「未確定」
    string BlCategory()
    {
        if (bl.success) return bl.stage == BossManager.LastStageId ? "成功(最終戦突破)" : "成功(10万m)";
        if (bl.outcome == "partial_cleared") return "部分試験: 関門突破";
        if (bl.outcome == "stuck" || bl.outcome == "setup_error") return "G 不具合・試験環境";
        if (bl.outcome == "time_limit") return "G 試験の時間上限(走行)";
        var lb = blBosses.Count > 0 ? blBosses[blBosses.Count - 1] : null;
        if (bl.outcome == "boss_timeout" && lb != null)
        {
            float dealt = Mathf.Max(0f, lb.hpStartFrac - lb.hpLeftFrac);
            if (lb.hpDrops == 0 || dealt < 0.05f) return "C 攻撃が当てられない(ボス戦、試験の上限)";
            if (lb.lastDropT >= 0f && lb.seconds - lb.lastDropT > 30f) return "C 途中から当てられない(ボス戦、試験の上限)";
            return "D 当たるが火力不足(ボス戦、試験の上限)";
        }
        string c = bl.cause ?? "";
        if (c.Contains("補助が未作動")) return "A 自動補助が未発動";
        if (c.Contains("穴") || c.Contains("段差") || c.Contains("障害物")) return "B 穴・段差・地形";
        if (c.Contains("攻撃が届かない")) return "C 攻撃が当てられない";
        if (c.Contains("ボス戦"))
        {
            if (lb != null && lb.seconds > 20f && lb.hpDrops < lb.seconds / 8f) return "C 当てる機会が少ない(ボス戦で被弾)";
            return "E 被弾の積み重ね(ボス戦)";
        }
        if (c.Contains("雑魚")) return "E 被弾の積み重ね(雑魚)";
        if (c.Contains("死神")) return "死神";
        return "未確定";
    }

    void BlWrite()
    {
        L($"[buildlab] SISDMG {SisterDamageAudit.Summary()} moves={ReaperSisterBoss.TotalMoves} sisAlive={ReaperSisterBoss.StatAliveSeconds:F1} sisBroken={ReaperSisterBoss.StatBrokenSeconds:F1} shieldBlocksAll={GameManager.ShieldBlocks} {PlayerAttackInfo.PressAuditSummary()}"); // 2026-11-29 依頼⑦続き②③
        if (gm != null)
        {
            bl.maxDistance = gm.MaxDistance; bl.level = gm.Level;
            bl.bossesDefeated = BossManager.Instance != null ? BossManager.Instance.BossesDefeated : 0;
            bl.finalAbilities = BlAbilities();
            if (string.IsNullOrEmpty(bl.deathSnapshot)) bl.deathSnapshot = blSnapshot;
        }
        bl.gameSeconds = blT; bl.realSeconds = Time.realtimeSinceStartup - blReal0;
        if (blCurBoss != null && blCurBoss.seconds <= 0f) blCurBoss.seconds = blT - blCurBoss.t0; // ボス戦の途中で倒れた/止めた時も秒数を残す
        bl.swings = PlayerAttackInfo.SwingCount - blSwing0;
        float atot = blAssistT.Values.Sum();
        bl.assistSeconds = string.Join(" ", blAssistT.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key}={kv.Value:F0}s"));
        bl.assistActiveFrac = atot > 0f ? (blAssistT.TryGetValue(HighSpeedAssist.Status.Active, out float act) ? act / atot : 0f) : -1f;
        var hsa2 = HighSpeedAssist.Instance;
        if (hsa2 != null) bl.assistLast = $"status={hsa2.CurrentStatus} action={hsa2.LastAction} why={hsa2.LastActionReason} fail={hsa2.LastFailure}";
        if (hsa2 != null) bl.assistCounters = $"jumps={hsa2.AutoJumps} dbl={hsa2.AutoDoubleJumps} atk={hsa2.AutoAttacks} noSafe={hsa2.NoSafeActionCount} bossDodge={hsa2.BossDodgeJumps} bossDbl={hsa2.BossDoubleJumps} bossAtk={hsa2.BossAttacks} bossDown={hsa2.BossDownAttacks} bossTerrain={hsa2.BossTerrainJumps} terrainOverLow={hsa2.BossTerrainOverStayLow} bossJumpUnsafe={hsa2.BossJumpUnsafe} shotJumps={hsa2.BossShotJumps} frames={blFrames}";
        bl.fpsTarget = Application.targetFrameRate; bl.hitchMs = blHitchMs;
        if (gm != null)
        {
            var abil = BlAbilities().Split(',').Where(x => x.Contains(':')).ToList();
            bl.abilityCount = abil.Count; bl.lv9Abilities = abil.Count(x => x.EndsWith(":9"));
        }
        bl.stopEnemy = BlNear(8f);
        bl.category = BlCategory();
        bl.avgFps = blFrames / Mathf.Max(1f, Time.realtimeSinceStartup - blRunReal0);
        bl.picks = blPicks.ToArray(); bl.bosses = blBosses.ToArray(); bl.lastHits = blHits.Skip(Mathf.Max(0, blHits.Count - 12)).ToArray();
        System.IO.File.WriteAllText(System.IO.Path.Combine(outDir, "result.json"), JsonUtility.ToJson(bl));
        System.IO.File.WriteAllText(System.IO.Path.Combine(outDir, "events.tsv"), blEvents.ToString());
        L($"[buildlab] {bl.build} {bl.stage} g{bl.growth} seed{bl.seed} {bl.depart}: {bl.outcome} {bl.maxDistance:F0}m {bl.gameSeconds / 60f:F1}min game / {bl.realSeconds / 60f:F1}min real cause={bl.cause} {bl.causeDetail}");
    }
}
#endif
