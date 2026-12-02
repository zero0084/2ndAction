#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;

// 2026-12-02 カード200枚化 確認版(APK460)の追加確認。値は変えない。 -qaC2Verify <dir> [-c2vOnly KFV] (-fileSave で)
//  K: CONTINUE で新カードの何が残り何が消えるか(Lv・封印・最大HP・ジャンプ・Shield の枠・回る刃・FE は残る /
//     装甲・月晶・連携の貯め・自動の待ちは消える)。再開後に自動のカード・回る刃・装甲の貯めが動き直すこと
//  F: 実際の敵(Encounter の雑魚)への命中率と処理性能(1枚だけ Lv9・低速/高速・カードのマップ)。カードなしの基準と比べる
//     [-c2fCards id,..] [-c2fSecs 45] [-c2fDists 800,6000]  → c2field.tsv / c2field_summary.tsv
//  V: 見やすさ(複数の追加攻撃を Lv9 で持ち、高速で走る/ボス戦)。カードの弾/刃がプレイヤー・敵・ボスの予兆を覆う割合(外接矩形 = 上限の見積もり)
//     と撮影。縦は窓を縦長にして同じ試験(Screen の縦横を名前に入れる)  [-c2vMaps wasteland_road,natural_cave] [-c2vSecs 35]  → c2vis.tsv
public partial class QaSweep
{
    static readonly FieldInfo C2vLastCard = typeof(CardWeapons).GetField("lastCardHitOn", BindingFlags.NonPublic | BindingFlags.Static);
    static readonly FieldInfo C2vBlades = typeof(CardOrbit).GetField("blades", BindingFlags.NonPublic | BindingFlags.Instance);
    static readonly FieldInfo C2vLastMain = typeof(CardWeapons).GetField("lastMainHitOn", BindingFlags.NonPublic | BindingFlags.Static);

    static string StageOf(CardMapCategory m) => m == CardMapCategory.Cave ? "natural_cave" : m == CardMapCategory.Sky ? "sky_corridor" : m == CardMapCategory.LastDungeon ? "last_corridor" : "wasteland_road";

    IEnumerator C2VerifyMode()
    {
        float w0 = 0f;
        while (GameManager.Instance == null && w0 < 10f) { yield return null; w0 += Time.unscaledDeltaTime; }
        yield return new WaitForSecondsRealtime(1.5f);
        gm = GameManager.Instance;
        bool safe = FileSaveStore.Active || MemorySaveStore.Active;
        Check(safe, "runs on a dedicated save only (-fileSave / -memSave)");
        if (!safe) yield break;
        var snap = SaveSystem.Capture();
        TutorialProgress.MarkOffered();
        bool unlock0 = UnlockRules.DevUnlockAll; UnlockRules.DevUnlockAll = true;
        autoPickHold = true;
        string only = Arg("-c2vOnly", "KFV");
        L($"[c2v] screen {Screen.width}x{Screen.height} only={only}");
        if (only.Contains('K')) yield return C2vContinue();
        if (only.Contains('F')) yield return C2vField();
        if (only.Contains('V')) yield return C2vVisibility();
        autoPickHold = false;
        UnlockRules.DevUnlockAll = unlock0;
        BossManager.SuppressGates = false; GameManager.BlockExpGain = false;
        if (HighSpeedAssist.Instance != null) HighSpeedAssist.Instance.ArenaRestore();
        SaveSystem.Restore(snap); CardInventory.ReloadFromPrefs(); RunCheckpoint.Reload();
        L("[c2v] test save restored");
    }

    // ================================================================ K: CONTINUE
    string C2vSig(out Dictionary<string, int> lv)
    {
        lv = new Dictionary<string, int>();
        foreach (var c in NewCards.Cards) { int v = NewCards.Lv(c.type); if (v > 0) lv[c.id] = v; }
        var orbits = string.Join(",", CardOrbit.All.Where(o => o != null).GroupBy(o => o.cardId).OrderBy(g => g.Key).Select(g => g.Key + "x" + g.Count()));
        return $"lv[{string.Join(",", lv.OrderBy(k => k.Key).Select(k => k.Key + "=" + k.Value))}] maxLives={gm.maxLives} sealed={gm.SealedHearts} jumps={pc.AssistMaxJumps} shieldCap={pc.ShieldCapacity} orbits[{orbits}] feSword={FinalEvolution.IsActive("sword_array")}";
    }

    IEnumerator C2vExercise(float secs, bool air = false)
    {
        var targets = new List<EnemyController>();
        for (int i = 0; i < 4; i++) { var en = HaSpawn(1.6f + i * 1.0f); if (en != null) { HaEnemyHp.SetValue(en, 1000000); targets.Add(en); } }
        var slots = targets.Select(t => t.transform.position.x - pc.transform.position.x).ToList();
        pc.autoRunEnabled = false;
        float t0 = Time.time, lastFlick = 0f;
        while (Time.time - t0 < secs)
        {
            yield return null;
            for (int i = 0; i < targets.Count; i++)
            {
                var t = targets[i];
                if (t == null || t.IsDying || (bool)HaEnemyLaunched.GetValue(t)) continue;
                float want = pc.transform.position.x + slots[i];
                var tmg = TerrainManager.Instance;
                if (Mathf.Abs(t.transform.position.x - want) > 0.5f && tmg != null && tmg.GetHeightAt(want).HasValue) t.transform.position = new Vector3(want, t.transform.position.y, t.transform.position.z);
            }
            if (Time.time - lastFlick > 0.2f) { lastFlick = Time.time; StartCoroutine(Flick(air && pc.IsGrounded ? PlayerController.FlickDirection.Up : PlayerController.FlickDirection.Forward)); }
        }
        pc.autoRunEnabled = true;
        foreach (var t in targets) if (t != null) Destroy(t.gameObject);
        yield return null;
    }

    IEnumerator C2vContinue()
    {
        L("==== K: CONTINUE with the new cards");
        BossManager.SuppressGates = true; GameManager.BlockExpGain = true;
        yield return BeginRun("swordsman", "natural_cave");
        WarpTo(3000f);
        yield return new WaitForSecondsRealtime(1.2f);
        var hist = (List<CardDefinition>)typeof(GameManager).GetField("upgradeHistory", NP).GetValue(gm);
        var apply = typeof(GameManager).GetMethod("ApplyCardEffects", NP, null, new[] { typeof(CardDefinition) }, null);
        // 取り方: Lv ぶん履歴へ積む(CONTINUE はこの履歴を同じ順で取り直す)
        var deck = new (string id, int n)[]
        {
            ("steel_cage", 3), ("familiar_pact", 2), ("leap_pact", 4), ("sealed_armor", 4), ("mirror_shield", 2), ("aegis_wings", 1), ("seeker_wings", 1),
            ("guard_ring", 5), ("ward_orbit", 2), ("crystal_moon", 1), ("sword_array", 9), ("cruise_shot", 9), ("star_rain", 5), ("arcane_lantern", 3),
            ("arcane_armor", 9), ("synergy_blade", 3), ("casting_pact", 2), ("element_weave", 2), ("flame_blade", 2), ("split_pact", 1), ("pierce_tuning", 3),
        };
        foreach (var (id, n) in deck)
        {
            var c = CardDatabase.FindById(id);
            if (c == null) { Check(false, $"K: card {id} exists"); continue; }
            for (int k = 0; k < n; k++) { apply.Invoke(gm, new object[] { c }); hist.Add(c); }
        }
        gm.RecomputeCardStats();
        FinalEvolution.DebugMakeReady("sword_array"); FinalEvolution.Activate("sword_array");
        yield return new WaitForSecondsRealtime(1.0f);
        yield return C2vExercise(4f);
        // ランの中の貯めを全部「貯まった」にしておく(何が消えるかをはっきりさせる)
        var cw = typeof(CardWeapons);
        foreach (var f in new[] { "armorCharged", "moonCharged", "synergyCharged" }) cw.GetField(f, BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, true);
        stopKeepAlive = true; yield return null;
        McLives(Mathf.Max(1, gm.maxLives - 13));
        typeof(GameManager).GetMethod("SaveCheckpoint", NP).Invoke(gm, null);
        string s1 = C2vSig(out var lv1);
        float feRem1 = FinalEvolution.Remaining("sword_array");
        int lives1 = gm.Lives, shields1 = pc.ShieldCharges;
        L($"K before: {s1} lives={lives1} shields={shields1} feRemain={feRem1:F1} armor={CardWeapons.ArmorCharged} moon={CardWeapons.MoonCharged} synergy={CardWeapons.SynergyCharged}");
        Check(lv1.Count >= 18 && gm.SealedHearts > 0, $"K: setup has {lv1.Count} new cards and sealed hearts {gm.SealedHearts}");
        // 中断の後に取ったカード(チェックポイントより後)は CONTINUE で戻らない(既存の決まり: チェックポイントから走り直して取り直す)
        var late = CardDatabase.FindById("crossfire");
        if (late != null) { apply.Invoke(gm, new object[] { late }); hist.Add(late); }
        yield return ResumeGoHome();
        yield return ResumeContinue("c2cont");
        BossManager.SuppressGates = true;
        yield return new WaitForSecondsRealtime(1.5f);
        string s2 = C2vSig(out var lv2);
        L($"K after : {s2} lives={gm.Lives} shields={pc.ShieldCharges} feRemain={FinalEvolution.Remaining("sword_array"):F1} armor={CardWeapons.ArmorCharged} moon={CardWeapons.MoonCharged} synergy={CardWeapons.SynergyCharged}");
        Check(lv1.Count == lv2.Count && lv1.All(k => lv2.TryGetValue(k.Key, out int v) && v == k.Value), "K: every new card keeps its Lv after CONTINUE");
        Check(s1 == s2, $"K: contracts / max HP / jumps / Shield slots / orbit blades / FE are the same after CONTINUE");
        if (s1 != s2) L($"   before: {s1}\n   after : {s2}");
        Check(gm.Lives == lives1, $"K: HP is the value at the interruption ({gm.Lives} vs {lives1})");
        Check(FinalEvolution.IsActive("sword_array") && Mathf.Abs(FinalEvolution.Remaining("sword_array") - feRem1) < 3f, $"K: an ACTIVE FE of a new card continues (remaining {feRem1:F1} -> {FinalEvolution.Remaining("sword_array"):F1})");
        Check(!lv2.ContainsKey("crossfire"), "K: a card taken after the checkpoint is not in the CONTINUE (existing rule: re-run from the checkpoint)");
        Check(!CardWeapons.ArmorCharged && !CardWeapons.MoonCharged && !CardWeapons.SynergyCharged, "K: the in-run charges (ARCANE ARMOR / CRYSTAL MOON / SYNERGY BLADE) are not saved (by design, they start empty)");
        L($"K: shields at save {shields1} / after CONTINUE {pc.ShieldCharges} (capacity {pc.ShieldCapacity}; existing Shield rule)");
        // 再開の後も動く
        CardWeapons.ResetCounters();
        McLives(gm.maxLives);
        yield return C2vExercise(8f);
        var fired = string.Join(" ", CardWeapons.FiredBy.OrderBy(k => k.Key).Select(k => k.Key + "=" + k.Value));
        L($"K after resume 8s: fired {fired} orbitHits={CardOrbit.HitsTotal} armorCharges={CardWeapons.ArmorCharges} copies={CardWeapons.Copies}");
        foreach (var id in new[] { "cruise_shot", "star_rain", "arcane_lantern", "familiar_pact", "sword_array" })
            Check(CardWeapons.FiredBy.TryGetValue(id, out int n) && n > 0, $"K: {id} fires again after CONTINUE");
        Check(CardOrbit.HitsTotal > 0 && CardWeapons.ArmorCharges > 0, $"K: orbit blades hit and ARCANE ARMOR charges again after CONTINUE (hits {CardOrbit.HitsTotal}, charges {CardWeapons.ArmorCharges})");
        Shot("c2v_K_after_continue");
        yield return null;
        stopKeepAlive = false; StartCoroutine(KeepAlive());
        BossManager.SuppressGates = false; GameManager.BlockExpGain = false;
        yield return EndRun();
    }

    // ================================================================ F: 実際の敵への命中率・処理性能
    class C2fTrack { public float firstSeen, firstHit = -1f, death = -1f; public int hits; public float lastCard = -1f, lastMain = -1f; public string killer; public bool cardTouched; }

    IEnumerator C2vField()
    {
        L("==== F: hit rate / clearing on real encounters (one card Lv9, invincible, auto attack from 0 km/h)");
        float secs = float.Parse(Arg("-c2fSecs", "45"), IC);
        float[] dists = Arg("-c2fDists", "800,6000").Split(',').Select(x => float.Parse(x, IC)).ToArray();
        var defIds = NewCards.Cards.Where(c => c.category == CardCategory.Attack || c.id == "steel_cage" || c.id == "familiar_pact" || c.id == "ward_orbit" || c.id == "crystal_moon").Select(c => c.id);
        string[] ids = Arg("-c2fCards", string.Join(",", defIds)).Split(',');
        var runs = new List<(string card, string stage)>();
        foreach (var st in ids.Select(i => StageOf(NewCards.Cards.First(c => c.id == i).map)).Distinct()) runs.Add(("(none)", st));
        foreach (var id in ids) runs.Add((id, StageOf(NewCards.Cards.First(c => c.id == id).map)));
        var tsv = new StringBuilder("card\tstage\tdist\tkmh\tsecs\tseen\thitByAny\tkilled\tkillRatio\tmedianTtk\tfired\tshotsSpawned\tshotsMissed\tmissRate\tcardHits\thitsPerFire\tcardDmg\tallDmg\tcardShare\tkillsCard\tkillsMain\tkillsBoth\tkillsOther\tenemiesTouchedByCard\tfps\n");
        foreach (float d in dists)
            foreach (var (card, stage) in runs)
            {
                BossManager.SuppressGates = true; GameManager.BlockExpGain = true;
                yield return BeginRun("swordsman", stage);
                if (!gm.InvincibleMode) gm.DebugToggleInvincible();
                if (HighSpeedAssist.Instance != null) HighSpeedAssist.Instance.ArenaApply(2, 0f, HighSpeedAssist.Instance.breakObstacles, HighSpeedAssist.Instance.earlyDoubleJump);
                if (card != "(none)") { V3Apply(card, 9); gm.RecomputeCardStats(); }
                WarpTo(d); RunLedger.DevClearDebug();
                yield return new WaitForSecondsRealtime(2.5f);
                CardWeapons.ResetCounters();
                var tracks = new Dictionary<EnemyController, C2fTrack>();
                long allDmg = 0; float t = 0f; int frames = 0; float dtSum = 0f, kmhSum = 0f; int killsPrev = gm.EnemyKillCount, killDelta = 0, kCard = 0, kMain = 0, kBoth = 0, kOther = 0; float prevT = Time.time;
                var hp = new Dictionary<EnemyController, int>();
                while (t < secs && gm.HasStarted && !gm.IsGameOver)
                {
                    var lc = (Dictionary<Component, float>)C2vLastCard.GetValue(null);
                    var lm = (Dictionary<Component, float>)C2vLastMain.GetValue(null);
                    // 新しく画面に入った敵を数え始める(表示中の敵だけ)
                    foreach (var e in FindObjectsByType<EnemyController>(FindObjectsSortMode.None))
                    {
                        if (e == null || tracks.ContainsKey(e) || e.GetComponent<BonusEnemy>() != null || e.NetReplica || !e.isActiveAndEnabled) continue;
                        float dx = e.transform.position.x - pc.transform.position.x;
                        if (dx > 22f || dx < -2f) continue; // 画面に入った敵だけ数える
                        tracks[e] = new C2fTrack { firstSeen = t }; hp[e] = e.CurrentHpForUltimate;
                    }
                    // 数えている敵は、撃破と同じフレームで非表示になった物も見る(FindObjectsByType は非表示の物を返さない)
                    // 撃破はゲームの数え(EnemyKillCount)で数える(1発で倒れて片付けられた敵は HP の減りが見えないため)。
                    //  このフレームの撃破は、同じフレームに当たったのがカードか主攻撃かで分ける(両方/どちらでもない = 属性・FE 等)
                    int killsNow = gm.EnemyKillCount, kd = killsNow - killsPrev; killDelta += kd; killsPrev = killsNow;
                    if (kd > 0)
                    {
                        float since = prevT - 0.03f;
                        bool cHit = lc.Values.Any(v => v > since), mHit = lm.Values.Any(v => v > since);
                        if (cHit && mHit) kBoth += kd; else if (cHit) kCard += kd; else if (mHit) kMain += kd; else kOther += kd;
                    }
                    prevT = Time.time;
                    foreach (var e in tracks.Keys.ToList())
                    {
                        var tr = tracks[e];
                        if (e == null) continue; // 消えた(画面の後ろで片付けられた等)
                        if (tr.death >= 0f) continue;
                        int h = e.CurrentHpForUltimate;
                        float cT = lc.TryGetValue(e, out float cv) ? cv : -1f, mT = lm.TryGetValue(e, out float mv) ? mv : -1f;
                        bool cardNew = cT > tr.lastCard, mainNew = mT > tr.lastMain;
                        if (cardNew) tr.cardTouched = true;
                        if (h < hp[e])
                        {
                            allDmg += hp[e] - Mathf.Max(0, h); tr.hits++; if (tr.firstHit < 0f) tr.firstHit = t; hp[e] = h;
                        }
                        if ((h <= 0 || e.IsDying) && tr.hits > 0)
                        {
                            tr.death = t;
                            tr.killer = cardNew && mainNew ? "both" : cardNew ? "card" : mainNew ? "main" : "other";
                        }
                        tr.lastCard = cT; tr.lastMain = mT;
                    }
                    frames++; dtSum += Time.unscaledDeltaTime; kmhSum += GameManager.SpeedKmh(pc.CurrentAutoRunSpeed);
                    if (frames % 600 == 1) { var hsa = HighSpeedAssist.Instance; L($"[F]   t={t:0} {gm.MaxDistance:0}m {GameManager.SpeedKmh(pc.CurrentAutoRunSpeed):0}km/h assist={(hsa != null ? hsa.StatusText() + " engaged=" + hsa.Engaged + " eff=" + hsa.EffectiveEngageKmh : "-")} ts={Time.timeScale:0.00} seen={tracks.Count}"); }
                    yield return null; t += Time.deltaTime;
                }
                int seen = tracks.Count, hitAny = tracks.Values.Count(x => x.hits > 0), killed = killDelta;
                var ttk = tracks.Values.Where(x => x.death >= 0f && x.firstHit >= 0f).Select(x => x.death - x.firstHit).OrderBy(x => x).ToList();
                int fired = CardWeapons.FiredBy.Values.Sum(), chits = CardWeapons.HitsBy.Values.Sum();
                long cdmg = CardWeapons.DamageBy.Values.Sum();
                int sp = CardShot.Spawned, ms = CardShot.Missed;
                string R(float v) => v.ToString("0.000", IC);
                string line = $"{card}\t{stage}\t{d:0}\t{kmhSum / Mathf.Max(1, frames):0}\t{t:0}\t{seen}\t{hitAny}\t{killed}\t{R(seen > 0 ? killed / (float)seen : 0f)}\t{(ttk.Count > 0 ? R(ttk[ttk.Count / 2]) : "-")}\t{fired}\t{sp}\t{ms}\t{(sp > 0 ? R(ms / (float)sp) : "-")}\t{chits}\t{(fired > 0 ? R(chits / (float)fired) : "-")}\t{cdmg}\t{allDmg}\t{R(allDmg > 0 ? cdmg / (float)allDmg : 0f)}\t{kCard}\t{kMain}\t{kBoth}\t{kOther}\t{tracks.Values.Count(x => x.cardTouched)}\t{frames / Mathf.Max(0.01f, dtSum):0.0}";
                tsv.AppendLine(line);
                L($"[F]   kills by the game counter {killDelta} (card {kCard} / main {kMain} / both {kBoth} / other {kOther}), tracked deaths {tracks.Values.Count(x => x.death >= 0f)}, seen {seen}");
                L($"[F] {line.Replace('\t', ' ')}");
                V3Write("c2field.tsv", tsv);
                if (gm.InvincibleMode) gm.DebugToggleInvincible();
                if (HighSpeedAssist.Instance != null) HighSpeedAssist.Instance.ArenaRestore();
                BossManager.SuppressGates = false; GameManager.BlockExpGain = false;
                yield return EndRun();
            }
        Check(tsv.ToString().Split('\n').Length > runs.Count, "F: every run produced a row");
    }

    // ================================================================ V: 見やすさ
    static readonly List<Bounds> c2vOcc = new List<Bounds>();
    static float C2vCover(Bounds target)
    {
        if (target.size.x <= 0f || target.size.y <= 0f) return 0f;
        int n = 0, hit = 0;
        for (int i = 0; i < 6; i++)
            for (int j = 0; j < 6; j++)
            {
                var p = new Vector3(target.min.x + target.size.x * (i + 0.5f) / 6f, target.min.y + target.size.y * (j + 0.5f) / 6f, 0f);
                n++;
                foreach (var b in c2vOcc) if (p.x >= b.min.x && p.x <= b.max.x && p.y >= b.min.y && p.y <= b.max.y) { hit++; break; }
            }
        return hit / (float)n;
    }
    static bool C2vBounds(IEnumerable<SpriteRenderer> rs, out Bounds b, float minAlpha = 0.2f)
    {
        b = default; bool any = false;
        foreach (var r in rs)
        {
            if (r == null || !r.enabled || r.sprite == null || !r.gameObject.activeInHierarchy || r.color.a < minAlpha) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        return any;
    }

    class C2vStat { public int frames, over30, over60; public double sum; public float max; public void Add(float c) { frames++; sum += c; max = Mathf.Max(max, c); if (c > 0.3f) over30++; if (c > 0.6f) over60++; } public string Row => frames == 0 ? "-\t-\t-\t-\t0" : $"{sum / frames:0.000}\t{max:0.00}\t{over30 / (float)frames:0.000}\t{over60 / (float)frames:0.000}\t{frames}"; }

    IEnumerator C2vVisibility()
    {
        L("==== V: visibility (many card attacks Lv9 + 2 FE)");
        autoPickHold = false; // ボスの報酬の選択で止まらないように(選んだカードが足されても見やすさの試験には差し支えない)
        string orient = Screen.width >= Screen.height ? "land" : "port";
        float secs = float.Parse(Arg("-c2vSecs", "35"), IC);
        string[] maps = Arg("-c2vMaps", "wasteland_road,natural_cave").Split(',');
        var heavy = new[] { "guard_ring", "steel_cage", "sword_array", "crystal_moon", "ward_orbit", "cruise_shot", "crossfire", "star_rain", "arcane_lantern", "return_blade", "familiar_pact", "follow_blade", "guiding_light", "echo_crystal", "crescent_gun", "element_weave", "flame_blade", "split_pact" };
        var tsv = new StringBuilder("orient\tstage\tscene\tkmh\ttarget\tmeanCover\tmaxCover\tframes>30%\tframes>60%\tsamples\tliveShotsMax\torbitBlades\n");
        foreach (var stage in maps)
            foreach (var scene in new[] { "run", "boss" })
            {
                BossManager.SuppressGates = true; GameManager.BlockExpGain = true; // 関門は止める(ボスは下で直接出す: ワープの近くの関門は除外されるため)
                yield return BeginRun("swordsman", stage);
                if (!gm.InvincibleMode) gm.DebugToggleInvincible();
                if (HighSpeedAssist.Instance != null) HighSpeedAssist.Instance.ArenaApply(2, 0f, HighSpeedAssist.Instance.breakObstacles, HighSpeedAssist.Instance.earlyDoubleJump);
                foreach (var id in heavy) V3Apply(id, 9);
                gm.RecomputeCardStats();
                foreach (var fe in new[] { "sword_array", "star_rain" }) { FinalEvolution.DebugMakeReady(fe); FinalEvolution.Activate(fe); }
                WarpTo(scene == "run" ? 6000f : 3000f); RunLedger.DevClearDebug();
                yield return new WaitForSecondsRealtime(2f);
                // ボス戦: 予兆の多いボスを順に出す(倒れたら次)。洞窟は洞窟のボス
                int fam = stage == "natural_cave" ? 1 : 0;
                int[] kinds = fam == 1 ? new[] { (int)CaveBossKind.Troll, (int)CaveBossKind.CrystalGolem, (int)CaveBossKind.Basilisk } : new[] { (int)WildBossKind.Cyclops, (int)WildBossKind.Hydra, (int)WildBossKind.BlackKnight };
                int kindNo = 0; float bossCheck = 0f; int spawned = 0;
                bool BossAlive() => FindObjectsByType<WildBossBase>(FindObjectsSortMode.None).Any(x => x != null && !x.IsDead && x.isActiveAndEnabled);
                if (scene == "boss") { Bm.DebugSpawnBossForTest(fam, kinds[0]); spawned++; yield return new WaitForSecondsRealtime(0.5f); }
                var sPlayer = new C2vStat(); var sEnemy = new C2vStat(); var sBoss = new C2vStat(); var sTele = new C2vStat();
                float t = 0f, nextShot = 1f, kmh = 0f; int frames = 0, liveMax = 0, coverShots = 0, teleShots = 0, blades = 0;
                while (t < secs && gm.HasStarted && !gm.IsGameOver)
                {
                    c2vOcc.Clear();
                    foreach (var s in CardShot.Live) if (s != null && C2vBounds(s.GetComponentsInChildren<SpriteRenderer>(), out var b)) c2vOcc.Add(b);
                    int bl = 0;
                    // 回る刃は CardOrbit の子ではない(刃ごとの GameObject)→ 刃の表を読む。本体と白い輪郭(どちらもプレイヤーより手前か同じ深さ)
                    foreach (var o in CardOrbit.All)
                        if (o != null && C2vBlades.GetValue(o) is System.Collections.IList list)
                            foreach (var bo in list)
                                foreach (var fn in new[] { "sr", "outline" })
                                    if (bo.GetType().GetField(fn).GetValue(bo) is SpriteRenderer r && r != null && r.enabled && r.sprite != null && r.color.a >= 0.2f && r.gameObject.activeInHierarchy) { c2vOcc.Add(r.bounds); if (fn == "sr") bl++; }
                    blades = Mathf.Max(blades, bl);
                    liveMax = Mathf.Max(liveMax, CardShot.Live.Count);
                    float pCov = 0f;
                    if (C2vBounds(pc.GetComponentsInChildren<SpriteRenderer>().Where(r => r.sortingOrder == RenderOrder.Player), out var pb)) { pCov = C2vCover(pb); sPlayer.Add(pCov); }
                    foreach (var e in FindObjectsByType<EnemyController>(FindObjectsSortMode.None))
                        if (e != null && e.isActiveAndEnabled && !e.IsDying && Mathf.Abs(e.transform.position.x - pc.transform.position.x) < 16f && C2vBounds(e.GetComponentsInChildren<SpriteRenderer>(), out var eb)) sEnemy.Add(C2vCover(eb));
                    var bosses = new List<Component>();
                    bosses.AddRange(FindObjectsByType<WildBossBase>(FindObjectsSortMode.None).Where(x => x != null && x.isActiveAndEnabled && !x.IsDead));
                    bosses.AddRange(FindObjectsByType<DragonController>(FindObjectsSortMode.None).Where(x => x != null && x.isActiveAndEnabled && !x.IsDead));
                    bosses.AddRange(FindObjectsByType<MajinController>(FindObjectsSortMode.None).Where(x => x != null && x.isActiveAndEnabled && !x.IsDead));
                    foreach (var bo in bosses) if (C2vBounds(bo.GetComponentsInChildren<SpriteRenderer>(), out var bb, 0f)) sBoss.Add(C2vCover(bb));
                    // ボスの予兆: 予告の帯(TrackedHazard。薄い赤 = 透明度 0.1 なので透明度で除かない)・マーカー・洞窟の帯
                    bool tele = false;
                    var teles = new List<Component>();
                    teles.AddRange(FindObjectsByType<TrackedHazard>(FindObjectsSortMode.None));
                    teles.AddRange(FindObjectsByType<BossTelegraphMarker>(FindObjectsSortMode.None));
                    foreach (var tm in teles)
                        if (tm != null && ((Behaviour)tm).isActiveAndEnabled && C2vBounds(tm.GetComponentsInChildren<SpriteRenderer>(), out var tb, 0.01f)) { sTele.Add(C2vCover(tb)); tele = true; }
                    kmh += GameManager.SpeedKmh(pc.CurrentAutoRunSpeed); frames++;
                    if (scene == "boss" && (bossCheck += Time.deltaTime) > 1f) { bossCheck = 0f; if (!BossAlive()) { kindNo = (kindNo + 1) % kinds.Length; Bm.DebugSpawnBossForTest(fam, kinds[kindNo]); spawned++; } }
                    if (t >= nextShot) { nextShot += 4f; Shot($"c2v_{orient}_{stage}_{scene}_t{t:00}"); }
                    else if (pCov > 0.45f && coverShots < 3 && Time.frameCount - lastShotFrame > 30) { coverShots++; Shot($"c2v_{orient}_{stage}_{scene}_cover{pCov:0.00}"); }
                    else if (tele && teleShots < 4 && Time.frameCount - lastShotFrame > 45) { teleShots++; Shot($"c2v_{orient}_{stage}_{scene}_telegraph"); }
                    yield return null; t += Time.deltaTime;
                }
                float avgKmh = kmh / Mathf.Max(1, frames);
                if (scene == "boss") L($"[V] {stage} bosses spawned {spawned}");
                foreach (var (name, st) in new[] { ("player", sPlayer), ("enemy", sEnemy), ("boss", sBoss), ("telegraph", sTele) })
                {
                    tsv.AppendLine($"{orient}\t{stage}\t{scene}\t{avgKmh:0}\t{name}\t{st.Row}\t{liveMax}\t{blades}");
                    L($"[V] {orient} {stage} {scene} {avgKmh:0}km/h {name}: {st.Row.Replace('\t', ' ')} (live shots max {liveMax}, blades {blades})");
                }
                V3Write($"c2vis_{orient}.tsv", tsv);
                foreach (var fe in new[] { "sword_array", "star_rain" }) FinalEvolution.DebugEnd(fe);
                if (gm.InvincibleMode) gm.DebugToggleInvincible();
                if (HighSpeedAssist.Instance != null) HighSpeedAssist.Instance.ArenaRestore();
                BossManager.SuppressGates = false; GameManager.BlockExpGain = false;
                yield return EndRun();
            }
    }
}
#endif
