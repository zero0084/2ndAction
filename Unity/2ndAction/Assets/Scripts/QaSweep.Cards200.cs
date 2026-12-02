#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;

// 2026-12-01 カード200枚化(エステル案の50枚)の試験。 -qaCards200 <dir> [-c2Only ADFXC] [-c2Ids id,id] [-c2Secs 5] [-c2Char swordsman]
//  A: データ(200枚・ID/名前の重複なし・50枚のレア度/マップ/分類/効果の行 Lv1/5/9・全200枚に FINAL EVOLUTION)→ cards200_data.tsv
//  F: 動き(各カード Lv1 / Lv5 / Lv9。実際のランで主攻撃を出し続け、そのカードの弾/刃/印/貯めの数・ダメージを数える)→ cards200_func.tsv
//  X: 被ダメージ(軽減/代償/1点は通る/上限 60%)・回復の減り・Shield で防いだ後(反射/月晶)・敵の弾を消す
//  E: FINAL EVOLUTION(新しい50枚: Lv13 相当・固有の変化 → 終わった後に何も残らない / 既存の38枚 + ULTIMATE: 増幅と終了)
//  C: 組み合わせ(分身から分身が出ない・RECAST の下限・集中砲火・連携・装甲・属性織り・連続ヒットに数えない・弾の同時数の上限)
// 保存は試験の前に控え、最後に戻す(-fileSave / 別製品名の試験版で動かすこと)
public partial class QaSweep
{
    int c2Pass, c2Fail;
    void C2(bool ok, string what) { if (ok) { c2Pass++; L("[ok] " + what); } else { c2Fail++; } Check(ok, what); }
    readonly StringBuilder c2Func = new StringBuilder("card\tlv\tfe\thelpers\tmetric\tvalue\tfired\thits\tdamage\tsecs\n");

    struct C2Case { public string id; public string[] helpers; public string metric; public bool air, kill, far; }
    static C2Case Cs(string id, string metric, params string[] helpers) => new C2Case { id = id, metric = metric, helpers = helpers };
    static C2Case Air(C2Case c) { c.air = true; return c; }
    static C2Case Kill(C2Case c) { c.kill = true; return c; }
    static C2Case Far(C2Case c) { c.far = true; return c; }

    // カードごとの「動いたか」を見る数(dmg:<id> = そのカードの弾/刃のダメージ合計)
    static readonly C2Case[] C2Cases =
    {
        Cs("follow_blade", "dmg:follow_blade"), Cs("cruise_shot", "dmg:cruise_shot"), Cs("crossfire", "dmg:crossfire"), Cs("crescent_gun", "dmg:crescent_gun"),
        Cs("pierce_tuning", "pierce", "cruise_shot"), Cs("siege_pact", "dmg:cruise_shot", "cruise_shot"), Kill(Cs("herd_splitter", "push")),
        Cs("guard_ring", "dmg:guard_ring"), Cs("steel_cage", "dmg:steel_cage"), Cs("ward_orbit", "dmg:ward_orbit"), Cs("echo_crystal", "dmg:echo_crystal"),
        Cs("bloodfrost", "dmg:bloodfrost"), Cs("crystal_moon", "dmg:crystal_moon"), Cs("orbit_pact", "dmg:guard_ring", "guard_ring"),
        Cs("guiding_light", "dmg:guiding_light"), Cs("wind_reader", "dmg:arcane_lantern", "arcane_lantern"), Cs("familiar_pact", "dmg:familiar_pact"),
        Air(Cs("seeker_wings", "dmg:seeker_wings")), Cs("return_blade", "dmg:return_blade"), Cs("star_rain", "dmg:star_rain"),
        Cs("tailwind", "dmg:cruise_shot", "cruise_shot"), Cs("cruise_cast", "fired:cruise_shot", "cruise_shot"),
        Cs("arcane_lantern", "dmg:arcane_lantern"), Cs("focus_mark", "marks", "arcane_lantern"), Cs("split_pact", "copies", "cruise_shot"),
        Cs("sword_array", "dmg:sword_array"), Cs("shadow_spike", "dmg:shadow_spike"), Cs("convergence", "converge", "cruise_shot", "arcane_lantern", "guard_ring"),
        Cs("synergy_blade", "synergy", "cruise_shot"), Cs("arcane_armor", "armor", "cruise_shot", "guard_ring", "arcane_lantern"), Kill(Cs("retarget_seal", "retarget", "arcane_lantern", "cruise_shot")),
        Cs("casting_pact", "dmg:cruise_shot", "cruise_shot"), Cs("element_weave", "weave", "cruise_shot", "flame_blade"), Far(Cs("recast", "recast", "cruise_shot")),
        Cs("range_mark", "dmg:cruise_shot", "cruise_shot"),
    };

    float C2Metric(string m)
    {
        if (m.StartsWith("dmg:")) { CardWeapons.DamageBy.TryGetValue(m.Substring(4), out long d); return d; }
        if (m.StartsWith("fired:")) { CardWeapons.FiredBy.TryGetValue(m.Substring(6), out int f); return f; }
        switch (m)
        {
            case "pierce": return CardShot.PierceHits;
            case "push": return CardWeapons.Pushes;
            case "marks": return CardWeapons.Marks;
            case "copies": return CardWeapons.Copies;
            case "converge": return CardWeapons.Converges;
            case "synergy": return CardWeapons.SynergyCharges;
            case "armor": return CardWeapons.ArmorCharges;
            case "retarget": return CardShot.Retargeted;
            case "weave": return CardWeapons.WeaveApplied;
            case "recast": return CardWeapons.RecastHelps;
        }
        return 0f;
    }

    IEnumerator Cards200Mode()
    {
        var snapSave = SaveSystem.Capture();
        autoPickHold = true;
        string only = Arg("-c2Only", "ADFXEC");
        if (only.Contains('A')) C2Data();
        if (only.Contains('F') || only.Contains('X') || only.Contains('E') || only.Contains('C'))
        {
            yield return V3Begin(Arg("-c2Char", "swordsman"));
            V3FlatStretch();
            stopKeepAlive = true;
            SetGod(false);
            if (only.Contains('F')) yield return C2Functions();
            if (only.Contains('X')) yield return C2Defense();
            if (only.Contains('E')) yield return C2FinalEvo();
            if (only.Contains('C')) yield return C2Combos();
            if (only.Contains('B')) yield return C2Balance();
            V3Write("cards200_func.tsv", c2Func);
            yield return V3End();
        }
        GameManager.BlockExpGain = false;
        autoPickHold = false;
        SaveSystem.Restore(snapSave);
        CardInventory.ReloadFromPrefs();
        RunCheckpoint.Reload();
        CardMapUnlock.Reload(); UnlockRules.Reload(); ProgressStats.Reload();
        L($"[cards200] checks passed {c2Pass} / failed {c2Fail}");
        L("[cards200] test machine save restored");
    }

    // ---------------------------------------------------------------- A データ
    void C2Data()
    {
        var all = CardDatabase.AllCards.ToList();
        C2(all.Count == 200, $"[A] 200 cards ({all.Count})");
        C2(all.Select(c => c.cardId).Distinct().Count() == all.Count, "[A] card ids are unique");
        C2(all.Select(c => c.cardName).Distinct().Count() == all.Count, "[A] card names are unique");
        C2(NewCards.Cards.Length == 50, $"[A] 50 new cards in the table ({NewCards.Cards.Length})");
        var sb = new StringBuilder("no\tid\tname\trarity\tmap\tcategory\tunlock\tstage\tlv1\tlv5\tlv9\tfeTitle\tfeDesc\n");
        int[] rar = new int[6];
        var perMap = new Dictionary<CardMapCategory, int>();
        foreach (var n in NewCards.Cards)
        {
            var c = CardDatabase.FindBaseById(n.id);
            C2(c != null, $"[A] {n.id} asset exists");
            if (c == null) continue;
            C2(c.cardName == n.name && c.rarity == n.rarity && c.category == n.category, $"[A] {n.id} name/rarity/category ({c.cardName} ★{c.rarity} {c.category})");
            C2(CardMapCategories.Of(n.id) == n.map, $"[A] {n.id} map {CardMapCategories.Of(n.id)} = {n.map}");
            C2(c.effects != null && c.effects.Count > 0 && c.effects[0].type == n.type, $"[A] {n.id} effect {n.type}");
            C2(CardEffectFormat.IsBehaviorLevel(n.type), $"[A] {n.id} is shown as a behavior line");
            string l1 = CardBehaviorText.Describe(n.type, 1), l5 = CardBehaviorText.Describe(n.type, 5), l9 = CardBehaviorText.Describe(n.type, 9);
            C2(!string.IsNullOrEmpty(l1) && !l1.Contains("{"), $"[A] {n.id} Lv1 line: {l1}");
            var fe = FinalEvolutionTuning.I.For(n.id);
            C2(fe != null && Mathf.Approximately(fe.amplify, NewCards.FeAmplify), $"[A] {n.id} has a FINAL EVOLUTION ({fe?.title})");
            rar[Mathf.Clamp(n.rarity, 0, 5)]++;
            perMap.TryGetValue(n.map, out int pm); perMap[n.map] = pm + 1;
            sb.AppendLine($"{n.no}\t{n.id}\t{n.name}\t{n.rarity}\t{n.map}\t{n.category}\t{c.unlockDistance}\t{c.gachaStage}\t{l1}\t{l5}\t{l9}\t{fe?.title}\t{fe?.description}");
        }
        C2(rar[1] == 19 && rar[2] == 8 && rar[3] == 9 && rar[4] == 14, $"[A] rarity ★1 {rar[1]} / ★2 {rar[2]} / ★3 {rar[3]} / ★4 {rar[4]} (19/8/9/14)");
        C2(perMap.GetValueOrDefault(CardMapCategory.Wilderness) == 12 && perMap.GetValueOrDefault(CardMapCategory.Cave) == 12 && perMap.GetValueOrDefault(CardMapCategory.Sky) == 13 && perMap.GetValueOrDefault(CardMapCategory.LastDungeon) == 13,
            $"[A] per map 12/12/13/13 ({string.Join(" ", perMap.Select(kv => kv.Key + "=" + kv.Value))})");
        int noFe = all.Count(c => FinalEvolutionTuning.I.For(c.cardId) == null);
        C2(noFe == 0, $"[A] every card has a FINAL EVOLUTION (missing {noFe}: {string.Join(",", all.Where(c => FinalEvolutionTuning.I.For(c.cardId) == null).Select(c => c.cardId).Take(10))})");
        var ult = FinalEvolutionTuning.I.For(FeExtraTable.UltimateId);
        C2(ult != null && Mathf.Approximately(ult.amplify, 1f), "[A] ULTIMATE FE does not amplify the ULTIMATE level (gauge/consumption unchanged)");
        // 効果の行の訳: 表示(日本語の行を Auto で訳す)= 各言語の型へ値を直接差し込んだ物(差し込み番号の順が違う型で値が入れ替わっていた、2026-12-02)
        string lang0 = Loc.Current; int locBad = 0; var badLines = new List<string>();
        foreach (var lang in new[] { "ar", "bn", "cs", "de", "en", "es", "fa", "fil", "fr", "hi", "id", "it", "km", "ko", "lo", "ms", "my", "pl", "pt-BR", "ro", "ru", "sw", "ta", "th", "tr", "uk", "vi", "zh-Hans", "zh-Hant" }) // 2026-12-02: 全29言語(エステルの確認)
        {
            Loc.Set(lang, false);
            foreach (var n in NewCards.Cards)
                foreach (int lv in new[] { 1, 9 })
                {
                    var args = NewCards.Args(n.type, lv);
                    string want = Loc.Plain(n.behavior);
                    for (int i = 0; i < args.Length; i++) want = want.Replace("{" + i + "}", Loc.AutoPlain(args[i]));
                    want = Loc.Shape(want);
                    string got = Loc.Auto(NewCards.Describe(n.type, lv));
                    if (got != want) { locBad++; if (badLines.Count < 6) badLines.Add($"{lang} {n.id} Lv{lv}: '{got}' != '{want}'"); }
                }
        }
        Loc.Set(lang0, false);
        C2(locBad == 0, $"[A] translated level lines put each value in its own slot ({locBad} wrong) {string.Join(" | ", badLines)}");
        V3Write("cards200_data.tsv", sb);
    }

    // ---------------------------------------------------------------- F 動き
    IEnumerator C2Functions()
    {
        float secs = float.Parse(Arg("-c2Secs", "5"), IC);
        var ids = Arg("-c2Ids", "");
        foreach (var cs in C2Cases)
        {
            if (ids.Length > 0 && !ids.Split(',').Contains(cs.id)) continue;
            float v1 = 0f, v9 = 0f;
            foreach (int lv in new[] { 1, 5, 9 })
            {
                float got = 0f;
                yield return C2Run(cs, lv, false, secs, g => got = g);
                if (lv == 1) v1 = got; if (lv == 9) v9 = got;
                C2(got > 0f, $"[F] {cs.id} Lv{lv} works ({cs.metric} = {got:0})");
            }
            L($"[F] {cs.id} Lv1 {v1:0} -> Lv9 {v9:0}");
        }
        // 数値だけで動く物(条件の枠/間隔/猶予)
        C2(CardWeapons.ComboWindowBonus == 0f, "[F] COMBO ECHO: no bonus without the card");
        foreach (int lv in new[] { 1, 5, 9 })
        {
            V3Reset(); V3Apply("combo_echo", lv);
            C2(Mathf.Approximately(CardWeapons.ComboWindowBonus, NewCards.ComboEcho(lv)), $"[F] COMBO ECHO Lv{lv}: combo window +{CardWeapons.ComboWindowBonus:0.##}s");
            V3Reset(); V3Apply("ground_anchor", lv);
            C2(CardWeapons.AnchorKnockMul(true) < 1f && Mathf.Approximately(CardWeapons.AnchorKnockMul(false), 1f), $"[F] GROUND ANCHOR Lv{lv}: ground knockback x{CardWeapons.AnchorKnockMul(true):0.00} (air unchanged)");
        }
        // FINISH MARK / RANGE MARK の条件
        foreach (var e in FindObjectsByType<EnemyController>(FindObjectsSortMode.None)) Destroy(e.gameObject);
        yield return null;
        var near = HaSpawn(1.5f); var far = HaSpawn(6f);
        yield return null;
        var info = pc.GetComponentInChildren<PlayerAttackInfo>(true);
        if (near != null && far != null && info != null)
        {
            V3Reset(); V3Apply("finish_mark", 9);
            HaEnemyHp.SetValue(near, near.maxHp);
            float full = CardWeapons.TargetCondition(info, near);
            HaEnemyHp.SetValue(near, Mathf.Max(1, Mathf.RoundToInt(near.maxHp * 0.2f)));
            float low = CardWeapons.TargetCondition(info, near);
            C2(full == 0f && Mathf.Approximately(low, NewCards.FinishPct(9)), $"[F] FINISH MARK: full HP +{full:0.00} / 20% HP +{low:0.00}");
            V3Reset(); V3Apply("range_mark", 9);
            HaEnemyHp.SetValue(near, near.maxHp);
            C2(CardWeapons.TargetCondition(info, near) == 0f && CardWeapons.TargetCondition(info, far) > 0f, $"[F] RANGE MARK: 1.5m +0 / 6m +{CardWeapons.TargetCondition(info, far):0.00}");
            V3Reset(); V3Apply("intercept_seal", 9);
            C2(CardWeapons.TargetCondition(info, near) == 0f, "[F] INTERCEPT SEAL: no bonus vs an enemy that is not attacking");
        }
        else Warn("[F] conditions: spawn failed");
    }

    IEnumerator C2Run(C2Case cs, int lv, bool fe, float secs, System.Action<float> result)
    {
        foreach (var e in FindObjectsByType<EnemyController>(FindObjectsSortMode.None)) Destroy(e.gameObject);
        yield return null;
        V3Reset();
        CardWeapons.ResetRun(); CardWeapons.ResetCounters();
        foreach (var h in cs.helpers) V3Apply(h, 5);
        V3Apply(cs.id, lv);
        if (fe) { FinalEvolution.DebugMakeReady(cs.id); FinalEvolution.Activate(cs.id); gm.RecomputeCardStats(); }
        McLives(gm.maxLives);
        var targets = new List<EnemyController>();
        float baseAhead = cs.far ? 12.2f : 1.6f;
        for (int i = 0; i < 4; i++)
        {
            var en = HaSpawn(baseAhead + i * 1.0f);
            if (en == null) continue;
            HaEnemyHp.SetValue(en, cs.kill ? 30 : 1000000);
            targets.Add(en);
        }
        var slots = targets.Select(t => t.transform.position.x - pc.transform.position.x).ToList();
        pc.autoRunEnabled = false;
        float t0 = Time.time, lastFlick = 0f;
        while (Time.time - t0 < secs)
        {
            yield return null;
            McLives(gm.maxLives);
            for (int i = 0; i < targets.Count; i++)
            {
                var t = targets[i];
                if (t == null || t.IsDying) { var en = HaSpawn(slots[i]); if (en != null) { HaEnemyHp.SetValue(en, cs.kill ? 30 : 1000000); targets[i] = en; } continue; }
                if ((bool)HaEnemyLaunched.GetValue(t)) continue;
                float want = pc.transform.position.x + slots[i];
                var tmg = TerrainManager.Instance;
                if (Mathf.Abs(t.transform.position.x - want) > 0.5f && tmg != null && tmg.GetHeightAt(want).HasValue) t.transform.position = new Vector3(want, t.transform.position.y, t.transform.position.z);
            }
            if (!cs.far && Time.time - lastFlick > 0.18f)
            {
                lastFlick = Time.time;
                if (cs.air && pc.IsGrounded) StartCoroutine(Flick(PlayerController.FlickDirection.Up));
                else StartCoroutine(Flick(PlayerController.FlickDirection.Forward));
            }
        }
        pc.autoRunEnabled = true;
        float got = C2Metric(cs.metric);
        int fired = CardWeapons.FiredBy.Values.Sum(), hits = CardWeapons.HitsBy.Values.Sum();
        long dmg = CardWeapons.DamageBy.Values.Sum();
        c2Func.AppendLine($"{cs.id}\t{lv}\t{(fe ? 1 : 0)}\t{string.Join("+", cs.helpers)}\t{cs.metric}\t{got:0}\t{fired}\t{hits}\t{dmg}\t{secs:0.#}");
        L($"[F] {cs.id} Lv{lv}{(fe ? " FE" : "")}: {cs.metric}={got:0} fired={fired} hits={hits} dmg={dmg} live={CardShot.Live.Count} orbits={CardOrbit.All.Count} skippedCombo={ComboCounterUI.CardHitsSkipped}");
        if (fe) FinalEvolution.DebugEnd(cs.id);
        result(got);
    }

    // ---------------------------------------------------------------- X 被ダメージ
    int C2Loss(string reason, int amount = 20)
    {
        McLives(gm.maxLives);
        typeof(GameManager).GetProperty("InvincibleMode").SetValue(gm, false);
        int before = gm.Lives;
        gm.TryDamagePlayer(true, reason, amount);
        int lost = before - gm.Lives;
        McLives(gm.maxLives);
        return lost;
    }

    IEnumerator C2Defense()
    {
        foreach (var e in FindObjectsByType<EnemyController>(FindObjectsSortMode.None)) Destroy(e.gameObject);
        yield return null;
        V3Reset(); CardWeapons.ResetRun();
        int baseShot = C2Loss("Fireball:qa"), baseContact = C2Loss("Enemy:qa"), baseWall = C2Loss("Obstacle:qa"), baseFall = C2Loss("DeathY:qa");
        L($"[X] base loss: shot {baseShot} / contact {baseContact} / wall {baseWall} / fall {baseFall}");
        foreach (int lv in new[] { 1, 9 })
        {
            V3Reset(); V3Apply("shot_ward", lv);
            int s = C2Loss("Fireball:qa"), c = C2Loss("Enemy:qa");
            C2(s < baseShot && c == baseContact, $"[X] SHOT WARD Lv{lv}: shot {baseShot}->{s}, contact unchanged {c}");
            V3Reset(); V3Apply("deflect_pact", lv);
            s = C2Loss("Fireball:qa"); c = C2Loss("Enemy:qa");
            C2(s < baseShot && c > baseContact, $"[X] DEFLECT PACT Lv{lv}: shot {baseShot}->{s}, contact {baseContact}->{c} (penalty)");
            V3Reset(); V3Apply("impact_charm", lv);
            int w = C2Loss("Obstacle:qa"); s = C2Loss("Fireball:qa");
            C2(w < baseWall && s == baseShot, $"[X] IMPACT CHARM Lv{lv}: wall {baseWall}->{w}, shot unchanged {s}");
            V3Reset(); V3Apply("sealed_armor", lv);
            c = C2Loss("Enemy:qa"); int f = C2Loss("DeathY:qa");
            C2(c < baseContact && f == baseFall, $"[X] SEALED ARMOR Lv{lv}: contact {baseContact}->{c}, fall unchanged {f}");
            int healed = gm.HealScaled(100);
            C2(healed < 100 && healed >= 60, $"[X] SEALED ARMOR: heal 100 -> {healed}");
        }
        // 重ねても上限 60%・1点は通る
        V3Reset(); foreach (var id in new[] { "shot_ward", "deflect_pact", "sealed_armor", "arcane_armor" }) V3Apply(id, 9);
        int stacked = C2Loss("Fireball:qa");
        C2(stacked >= Mathf.RoundToInt(baseShot * (1f - NewCards.ReduceCap)) - 1 && stacked >= 1, $"[X] stacked reductions are capped at 60% ({baseShot} -> {stacked})");
        int tiny = C2Loss("Fireball:qa", 1);
        C2(tiny >= 1, $"[X] 1 point still goes through ({tiny})");
        // AEGIS WINGS: 離陸後の最初の空中の被弾だけ
        V3Reset(); V3Apply("aegis_wings", 9); CardWeapons.ResetRun();
        McGroundField.SetValue(pc, false); yield return null; McGroundField.SetValue(pc, false);
        int a1 = C2Loss("Enemy:qa"); McGroundField.SetValue(pc, false); int a2 = C2Loss("Enemy:qa");
        McGroundField.SetValue(pc, true); yield return null;
        C2(a1 < baseContact && a2 == baseContact, $"[X] AEGIS WINGS: first air hit {a1}, second {a2} (base {baseContact})");
        // VANGUARD CHARM: 当てた敵が近くにいる時だけ
        var en = HaSpawn(1.5f); yield return null;
        var info = pc.GetComponentInChildren<PlayerAttackInfo>(true);
        V3Reset(); V3Apply("vanguard_charm", 9); CardWeapons.ResetRun();
        int v0 = C2Loss("Enemy:qa");
        if (en != null && info != null) CardWeapons.OnMainHitLanded(en, info, 10);
        int v1 = C2Loss("Enemy:qa");
        C2(v0 == baseContact && v1 < baseContact, $"[X] VANGUARD CHARM: before mark {v0}, after mark {v1}");
        // MIRROR SHIELD / CRYSTAL MOON: Shield で弾を防ぐ
        V3Reset(); V3Apply("mirror_shield", 9); V3Apply("crystal_moon", 9); CardWeapons.ResetRun(); CardWeapons.ResetCounters();
        yield return new WaitForSeconds(0.2f);
        int sh = pc.ShieldCharges;
        int lost = C2Loss("Fireball:qa");
        C2(sh >= 1 && lost == 0, $"[X] MIRROR SHIELD gives a Shield ({sh}) that blocks the shot (lost {lost})");
        C2(CardWeapons.Reflects >= 1 || en == null, $"[X] MIRROR SHIELD reflected ({CardWeapons.Reflects})");
        C2(CardWeapons.MoonCharged, "[X] CRYSTAL MOON charged by the block");
        // WARD ORBIT: 敵の弾を消す
        V3Reset(); V3Apply("ward_orbit", 9); CardWeapons.ResetRun(); CardWeapons.ResetCounters();
        float t0 = Time.time;
        while (Time.time - t0 < 7f && CardWeapons.BulletsErased == 0)
        {
            if (FindObjectsByType<FireballController>(FindObjectsSortMode.None).Length == 0)
                FireballController.Create(FireballController.FireballArt(), pc.transform.position + new Vector3(2.0f * pc.FacingSign, 1.0f, 0f), Vector2.zero, 99f);
            McLives(gm.maxLives);
            yield return null;
        }
        C2(CardWeapons.BulletsErased >= 1, $"[X] WARD ORBIT erased an enemy bullet ({CardWeapons.BulletsErased}) in {Time.time - t0:0.0}s");
        foreach (var f in FindObjectsByType<FireballController>(FindObjectsSortMode.None)) Destroy(f.gameObject);
        if (en != null) Destroy(en.gameObject);
    }

    // ---------------------------------------------------------------- E FINAL EVOLUTION
    IEnumerator C2FinalEvo()
    {
        float secs = float.Parse(Arg("-c2FeSecs", "4.5"), IC);
        var only = Arg("-c2Ids", "");
        foreach (var cs in C2Cases)
        {
            if (only.Length > 0 && !only.Split(',').Contains(cs.id)) continue;
            float base9 = 0f, fe = 0f;
            yield return C2Run(cs, 9, false, secs, g => base9 = g);
            yield return C2Run(cs, 9, true, secs, g => fe = g);
            L($"[E] {cs.id}: Lv9 {base9:0} / FE {fe:0}");
            C2(fe > 0f, $"[E] {cs.id} works during FINAL EVOLUTION ({fe:0} vs Lv9 {base9:0})");
            yield return null;
            var t = NewCards.Find(cs.id).type;
            C2(!FinalEvolution.IsActive(cs.id) && NewCards.Lv(t) == 9, $"[E] {cs.id} ends cleanly (Lv {NewCards.Lv(t)})");
        }
        // 既存の38枚 + ULTIMATE / 新しい50枚の全部: 増幅と終了
        var ids = FeExtraTable.Rows.Select(r => r.id).Concat(NewCards.Ids).ToList();
        foreach (var id in ids)
        {
            var c = CardDatabase.FindBaseById(id);
            if (c == null || c.effects == null || c.effects.Count == 0) { C2(false, $"[E] {id} card exists"); continue; }
            V3Reset(); V3Apply(id, 9);
            var t = c.effects[0].type;
            float before = gm.Card.Get(t);
            FinalEvolution.DebugMakeReady(id);
            bool act = FinalEvolution.Activate(id);
            gm.RecomputeCardStats();
            float during = gm.Card.Get(t);
            FinalEvolution.DebugEnd(id);
            gm.RecomputeCardStats();
            float after = gm.Card.Get(t);
            bool amp = id == FeExtraTable.UltimateId ? Mathf.Approximately(during, before) : during > before * 1.3f;
            C2(act && amp && Mathf.Approximately(after, before) && !FinalEvolution.IsActive(id), $"[E] {id}: {t} {before:0.##} -> FE {during:0.##} -> end {after:0.##}");
        }
        V3Reset();
        yield return null;
    }

    // ---------------------------------------------------------------- B バランス(同じ敵4体・同じ時間で、敵が実際に失った HP の合計。カードなしとの差 = そのカードの分)
    //  既存の追加攻撃のカード(SONIC BLADE / SHOCKWAVE / DOUBLE ATTACK / PIERCING BLADE / CHAIN LIGHTNING+THUNDER / AERIAL 等)と並べる。主攻撃は同じ間隔で出し続ける
    IEnumerator C2Balance()
    {
        float secs = float.Parse(Arg("-c2BalSecs", "10"), IC);
        var sb = new StringBuilder("card\tlv\tgroup\ttotal\tbaseline\tcard_part\tper_sec\tfps_avg\tlive_max\n");
        string[] olds = { "sonic_blade", "shockwave", "double_attack", "piercing_blade", "combo_master", "flame_blade", "thunder_strike", "wind_cutter", "attack_up" };
        var news = NewCards.Cards.Where(c => c.category == CardCategory.Attack || c.id == "steel_cage" || c.id == "familiar_pact" || c.id == "ward_orbit" || c.id == "crystal_moon").Select(c => c.id).ToArray();
        // 2026-12-02: -c2BalIds id,id(この札だけ)/ -c2BalLvls 1,5,9(既定 1,9)。STEEL CAGE の序盤の調整の比べ用
        string onlyIds = Arg("-c2BalIds", "");
        if (onlyIds != "") { var keep = onlyIds.Split(','); olds = olds.Where(keep.Contains).ToArray(); news = news.Where(keep.Contains).ToArray(); }
        int[] lvls = Arg("-c2BalLvls", "1,9").Split(',').Select(int.Parse).ToArray();
        float baseline = 0f;
        yield return C2Damage(new string[0], 9, secs, (d, f, lm) => { baseline = d; sb.AppendLine($"(none)\t-\tbase\t{d:0}\t{d:0}\t0\t0\t{f:0.0}\t{lm}"); });
        L($"[B] baseline (main attack only, {secs}s): {baseline:0}");
        foreach (var grp in new[] { ("existing", olds), ("new", news) })
            foreach (var id in grp.Item2)
                foreach (int lv in lvls)
                {
                    float got = 0f, fps = 0f; int lm = 0;
                    yield return C2Damage(new[] { id }, lv, secs, (d, f, l) => { got = d; fps = f; lm = l; });
                    float part = got - baseline;
                    sb.AppendLine($"{id}\t{lv}\t{grp.Item1}\t{got:0}\t{baseline:0}\t{part:0}\t{part / secs:0.0}\t{fps:0.0}\t{lm}");
                    L($"[B] {grp.Item1} {id} Lv{lv}: +{part:0} ({part / secs:0.0}/s) fps {fps:0.0} live max {lm}");
                }
        V3Write("cards200_balance.tsv", sb);
    }

    IEnumerator C2Damage(string[] cards, int lv, float secs, System.Action<float, float, int> result)
    {
        foreach (var e in FindObjectsByType<EnemyController>(FindObjectsSortMode.None)) Destroy(e.gameObject);
        yield return null;
        V3Reset(); CardWeapons.ResetRun(); CardWeapons.ResetCounters();
        foreach (var id in cards) V3Apply(id, lv);
        McLives(gm.maxLives);
        const int Hp = 10000000;
        var targets = new List<EnemyController>();
        for (int i = 0; i < 4; i++) { var en = HaSpawn(1.6f + i * 1.0f); if (en != null) { HaEnemyHp.SetValue(en, Hp); targets.Add(en); } }
        var slots = targets.Select(t => t.transform.position.x - pc.transform.position.x).ToList();
        pc.autoRunEnabled = false;
        float t0 = Time.time, lastFlick = 0f, lost = 0f; int frames = 0, liveMax = 0; float dtSum = 0f;
        while (Time.time - t0 < secs)
        {
            yield return null;
            frames++; dtSum += Time.unscaledDeltaTime; liveMax = Mathf.Max(liveMax, CardShot.Live.Count);
            McLives(gm.maxLives);
            for (int i = 0; i < targets.Count; i++)
            {
                var t = targets[i];
                if (t == null || t.IsDying || (bool)HaEnemyLaunched.GetValue(t)) continue;
                float want = pc.transform.position.x + slots[i];
                var tmg = TerrainManager.Instance;
                if (Mathf.Abs(t.transform.position.x - want) > 0.5f && tmg != null && tmg.GetHeightAt(want).HasValue) t.transform.position = new Vector3(want, t.transform.position.y, t.transform.position.z);
            }
            if (Time.time - lastFlick > 0.18f) { lastFlick = Time.time; StartCoroutine(Flick(PlayerController.FlickDirection.Forward)); }
        }
        pc.autoRunEnabled = true;
        foreach (var t in targets) if (t != null) lost += Hp - (int)HaEnemyHp.GetValue(t);
        result(lost, frames / Mathf.Max(0.01f, dtSum), liveMax);
    }

    // ---------------------------------------------------------------- C 組み合わせ
    IEnumerator C2Combos()
    {
        // SPLIT PACT: 分身からは分身が出ない(分身の数 ≤ 元の弾の数 × 2)
        float got = 0f;
        yield return C2Run(Cs("split_pact", "copies", "cruise_shot", "arcane_lantern", "follow_blade"), 9, true, 6f, g => got = g);
        int orig = CardWeapons.FiredBy.Values.Sum();
        C2(got > 0 && CardWeapons.Copies <= orig * 3 + 2, $"[C] SPLIT PACT FE: copies {CardWeapons.Copies} for {orig} fired (no copy of a copy)");
        // RECAST: 外れても間隔の下限(0.6秒)より速く撃たない
        yield return C2Run(Far(Cs("recast", "recast", "cruise_shot", "cruise_cast", "casting_pact")), 9, true, 6f, g => got = g);
        CardWeapons.FiredBy.TryGetValue("cruise_shot", out int rf);
        C2(rf <= Mathf.CeilToInt(6f / NewCards.IntervalFloorSeconds) + 1, $"[C] RECAST + CRUISE CAST + CASTING PACT: fired {rf} in 6s (floor 0.6s), recast helps {CardWeapons.RecastHelps}");
        C2(CardWeapons.IntervalOf("cruise_shot") >= NewCards.IntervalFloorSeconds, $"[C] interval floor {CardWeapons.IntervalOf("cruise_shot"):0.00}s");
        // 弾の同時数の上限
        yield return C2Run(Cs("arcane_lantern", "dmg:arcane_lantern", "cruise_shot", "crossfire", "familiar_pact", "split_pact", "echo_crystal", "star_rain", "follow_blade", "guiding_light"), 9, false, 6f, g => got = g);
        C2(CardShot.Live.Count <= NewCards.LiveShotCap, $"[C] live shots {CardShot.Live.Count} <= {NewCards.LiveShotCap}");
        // 連続ヒットに数えない
        int skipped = ComboCounterUI.CardHitsSkipped;
        C2(skipped > 0, $"[C] card weapon hits are not counted as combo hits (skipped {skipped})");
        // 全部入り(重い組み合わせ)で例外なく動く
        yield return C2Run(Cs("sword_array", "dmg:sword_array", "guard_ring", "steel_cage", "ward_orbit", "crystal_moon", "orbit_pact", "convergence", "synergy_blade", "focus_mark", "retarget_seal", "element_weave", "flame_blade"), 9, true, 8f, g => got = g);
        C2(got > 0, $"[C] many cards together work ({got:0}); orbits {CardOrbit.All.Count} converge {CardWeapons.Converges} synergy {CardWeapons.SynergyCharges} weave {CardWeapons.WeaveApplied}");
        V3Reset(); CardWeapons.ResetRun();
        yield return null;
        C2(CardOrbit.All.Count == 0 && CardShot.Live.Count == 0, "[C] nothing is left after the cards are removed");
    }
}
#endif
