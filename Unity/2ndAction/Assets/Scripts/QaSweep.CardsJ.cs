#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;

// 依頼J(2026-12-05): 全200枚の実測(ソロ)。開発版だけ(製品版には入らない)。
//  -qaCardJ <dir> [-cjOnly SPFHUCDRI] [-cjIds a,b] [-cjFrom id] [-cjLvs 1,5,9] [-cjSecs 4] [-cjChar swordsman] [-cjFeScale 6]
//  S: 適用後の状態(能力値の差分。ゲームのカードの処理そのまま)→ cj_state.tsv
//  P: 実際の動き → cj_probe.tsv
//     速さ: 論理Xの実際の移動から km/h(自然上限 100km/h に届いた 5,000m 以降、穴/障害物/敵なし)
//     攻撃: 硬いダミーを殴り続けた与ダメージ・当たった回数・主攻撃の1発平均・カードの武器/属性のダメージ・発動の数(静的な数の差)
//     HP 20%: 同じ攻撃を HP 20% で(条件のカード)。回復した量(吸血など)も数える
//     被弾: 満タンから通常の1発/重い1発の HP の減り・結果・被弾後の無敵の長さ
//     撃破: HP30 の敵1体を倒した時の EXP / MILE
//  F: FINAL EVOLUTION(Lv9 → READY → 発動 → 終わるまでのランの時間、発動中/終了後の差)→ cj_fe.tsv
// 保存は試験の前に控え、最後に戻す(-fileSave / 別製品名の試験版で動かすこと)
public partial class QaSweep
{
    struct CjAtk { public long dealt, weapon, element; public int hits; public int heal; public string counters; public string cls; }

    static float cjDistCache = -1f;
    static float CjDist { get { if (cjDistCache < 0f) cjDistCache = float.Parse(Arg("-cjDist", "1.6"), System.Globalization.CultureInfo.InvariantCulture); return cjDistCache; } }

    void CjClearEnemies() { foreach (var e in FindObjectsByType<EnemyController>(FindObjectsSortMode.None)) Destroy(e.gameObject); }

    void CjReflat()
    {
        var tmz = TerrainManager.Instance; if (tmz == null) return;
        float lx0 = FloatingOrigin.ToLogical(pc.transform.position.x);
        tmz.SetResumeFlatZone(lx0 - 5f, lx0 + 3000f);
        tmz.enemySpawnChance = 0f;
        foreach (var ob in FindObjectsByType<ObstacleController>(FindObjectsSortMode.None)) Destroy(ob.gameObject);
    }

    // 硬いダミーを殴り続ける。holdFrac>0 なら HP をその割合に保ち、上がった分を回復として数える
    IEnumerator CjAttack(float secs, float holdFrac, System.Action<CjAtk> result, bool jump = false)
    {
        CjClearEnemies();
        yield return null;
        int full = gm.maxLives;
        int hold = holdFrac > 0f ? Mathf.Max(1, Mathf.RoundToInt(full * holdFrac)) : full;
        V3LivesSet.Invoke(gm, new object[] { hold });
        var c0 = QaCardProbe.Counters();
        long w0 = QaCardProbe.WeaponDamage(), e0 = ElementSystem.ElementDamage;
        var dummy = HaSpawn(CjDist); // 2026-12-11: -cjDist で的までの距離(既定 1.6m。RANGE MARK の 3.5m 以上・ARCANE LANTERN の遠い的の確認)
        if (dummy == null) { result(new CjAtk { counters = "NO_DUMMY" }); yield break; }
        HaEnemyHp.SetValue(dummy, 10000000);
        pc.autoRunEnabled = false;
        float slot = dummy.transform.position.x - pc.transform.position.x;
        int prevHp = 10000000; long dealt = 0; int hits = 0, heal = 0;
        var cls = new SortedDictionary<string, long[]>(); // 2026-12-05 C: 当たった時の連撃の段(First/Combo/Finisher)と空中/地上ごとの {ダメージ, 回数}
        var clsVals = new Dictionary<string, List<int>>(); // 1 撃ずつの値(最も多い値 = 特別な一撃が混ざっても通常の 1 撃の大きさが分かる)
        float lastJump = -9f;
        float t0 = Time.time, lastFlick = 0f;
        while (Time.time - t0 < secs)
        {
            yield return null;
            int lv = gm.Lives;
            if (holdFrac > 0f && lv > hold) heal += lv - hold;
            if (lv != hold) V3LivesSet.Invoke(gm, new object[] { hold });
            if (jump && pc.IsGrounded && Time.time - lastJump > 0.5f) { lastJump = Time.time; lastFlick = Time.time; StartCoroutine(Flick(PlayerController.FlickDirection.Up)); }
            else if (Time.time - lastFlick > 0.12f) { lastFlick = Time.time; StartCoroutine(Flick(PlayerController.FlickDirection.Forward)); }
            if (dummy == null || dummy.IsDying)
            {
                dummy = HaSpawn(slot);
                if (dummy != null) { HaEnemyHp.SetValue(dummy, 10000000); prevHp = 10000000; }
                continue;
            }
            int hpNow = (int)HaEnemyHp.GetValue(dummy);
            if (hpNow < prevHp)
            {
                dealt += prevHp - hpNow; hits++;
                foreach (var key in new[] { pc.CurrentSeqTag.ToString(), pc.IsGrounded ? "ground" : "air" })
                {
                    if (!cls.TryGetValue(key, out var v)) cls[key] = v = new long[2];
                    v[0] += prevHp - hpNow; v[1]++;
                    if (!clsVals.TryGetValue(key, out var lst)) clsVals[key] = lst = new List<int>();
                    lst.Add(prevHp - hpNow);
                }
            }
            prevHp = hpNow;
            float want = pc.transform.position.x + slot;
            var tmz = TerrainManager.Instance;
            if (!(bool)HaEnemyLaunched.GetValue(dummy) && Mathf.Abs(dummy.transform.position.x - want) > 0.5f && tmz != null && tmz.GetHeightAt(want).HasValue)
                dummy.transform.position = new Vector3(want, dummy.transform.position.y, dummy.transform.position.z);
        }
        pc.autoRunEnabled = true;
        V3LivesSet.Invoke(gm, new object[] { gm.maxLives });
        CjClearEnemies();
        string modes = string.Join(" ", clsVals.Select(kv => $"{kv.Key}~{kv.Value.GroupBy(x => x).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First().Key}"));
        result(new CjAtk { cls = string.Join(" ", cls.Select(kv => $"{kv.Key}={kv.Value[0]}/{kv.Value[1]}")) + (modes != "" ? " " + modes : ""), dealt = dealt, hits = hits, heal = heal, weapon = QaCardProbe.WeaponDamage() - w0, element = ElementSystem.ElementDamage - e0, counters = QaCardProbe.CounterDiff(c0, QaCardProbe.Counters()) });
    }

    // 実際の移動の速さ(km/h)
    IEnumerator CjSpeed(float secs, System.Action<float, float> result)
    {
        CjClearEnemies();
        pc.autoRunEnabled = true;
        yield return new WaitForSeconds(0.4f); // 速さの切り替わり(加速の遅れ)を待つ
        float x0 = FloatingOrigin.ToLogical(pc.transform.position.x), t0 = Time.time;
        yield return new WaitForSeconds(secs);
        float dx = FloatingOrigin.ToLogical(pc.transform.position.x) - x0, dt = Time.time - t0;
        result(dt > 0f ? dx / dt * 3.6f : 0f, pc.CurrentRunKmh);
    }

    // 被弾: 満タンから通常/重い1発
    string CjHurt()
    {
        // 被弾は最低 1 ハート → 最大 HP が 1 ハート以下(GLASS CANNON Lv9)は試験の 1 発で倒れてランが終わるので飛ばす
        if (gm.maxLives <= CombatScale.HpPerHeart) return "skipped:maxHpOneHeart";
        var parts = new List<string>();
        foreach (var (name, amt0) in new[] { ("hit", CombatScale.PlayerHit), ("heavy", CombatScale.PlayerHeavyHit) })
        {
            V3LivesSet.Invoke(gm, new object[] { gm.maxLives });
            SetPrivate(pc, "hitInvincibleTimer", 0f);
            int l0 = gm.Lives, s0 = pc.ShieldCharges;
            // 2026-12-05: 最大 HP が下がるカードで試験の 1 発が致命傷にならないよう、最大 HP の 1/3 まで(使った量は記録に残る)
            int amt = Mathf.Min(amt0, Mathf.Max(1, (gm.maxLives - 1) / 3));
            var r = gm.TryDamagePlayer(true, "QaCardJ", amt);
            float inv = 0f; try { inv = (float)GetPrivate(pc, "hitInvincibleTimer"); } catch { }
            parts.Add($"{name}:{amt}->{l0 - gm.Lives}:{r}:sh{s0}->{pc.ShieldCharges}:inv{inv:0.00}");
        }
        V3LivesSet.Invoke(gm, new object[] { gm.maxLives });
        SetPrivate(pc, "hitInvincibleTimer", 0f);
        return string.Join(" ", parts);
    }

    // 撃破: HP30 の敵1体の EXP / MILE
    IEnumerator CjKill(System.Action<string> result)
    {
        CjClearEnemies();
        yield return null;
        float epm = gm.expPerMeter; gm.expPerMeter = 0f; // 距離の EXP を混ぜない(撃破 EXP だけを測る。マルチの CJKILL と同じ)
        GameManager.BlockExpGain = false;
        var expProp = typeof(GameManager).GetProperty("Exp");
        expProp.GetSetMethod(true).Invoke(gm, new object[] { 0f }); // 1体でレベルアップ(選択画面)しないように
        float x0 = gm.TotalExpEarned; int m0 = gm.RunEnemyMile, all0 = gm.RunMile; float mx0 = gm.MileExactDbg[1], mb0 = gm.MileBaseDbg[1]; // 端数の繰り越しで 1 体の整数 MILE は ±1 ぶれる → 正確な値も控える
        var en = HaSpawn(1.6f);
        if (en != null) HaEnemyHp.SetValue(en, 30);
        pc.autoRunEnabled = false;
        float t0 = Time.time, lastFlick = 0f;
        while (Time.time - t0 < 2.5f && en != null && !en.IsDying)
        {
            yield return null;
            if (Time.time - lastFlick > 0.12f) { lastFlick = Time.time; StartCoroutine(Flick(PlayerController.FlickDirection.Forward)); }
        }
        float killT = Time.time - t0;
        yield return new WaitForSeconds(0.3f);
        pc.autoRunEnabled = true;
        GameManager.BlockExpGain = true;
        gm.expPerMeter = epm;
        result($"{(en == null || en.IsDying ? "killed" : "alive")}\t{gm.TotalExpEarned - x0:0.###}\t{gm.RunEnemyMile - m0}\t{gm.RunMile - all0}\t{killT:0.00}\t{gm.MileExactDbg[1] - mx0:0.###}\t{gm.MileBaseDbg[1] - mb0:0.###}");
    }

    IEnumerator CardJMode()
    {
        var snapSave = SaveSystem.Capture();
        autoPickHold = true;
        string only = Arg("-cjOnly", "SPF");
        int[] lvs = Arg("-cjLvs", "1,5,9").Split(',').Select(int.Parse).ToArray();
        float secs = float.Parse(Arg("-cjSecs", "4"), IC);
        var ids = CardDatabase.AllCards.Select(c => c.cardId).ToList();
        string idArg = Arg("-cjIds", "");
        if (idArg != "") ids = idArg.Split(',').Where(ids.Contains).ToList();
        string from = Arg("-cjFrom", "");
        if (from != "" && ids.Contains(from)) ids = ids.Skip(ids.IndexOf(from)).ToList();
        L($"[cardj] {ids.Count} cards, Lv {string.Join("/", lvs)}, only {only}");

        yield return V3Begin(Arg("-cjChar", "swordsman"), "wasteland_road");
        WarpTo(5000f);
        yield return new WaitForSeconds(1.0f);
        V3FlatStretch();
        stopKeepAlive = true;
        SetGod(false);
        yield return new WaitForSeconds(2.0f); // 自然上限の速さへ

        var st = new StringBuilder("id\tlv\tstate_diff\n");
        var pr = new StringBuilder("id\tlv\thelpers\tkmh_meas\tkmh_state\tdealt\thits\tmain_per_hit\tweapon\telement\tcounters\tlow_dealt\tlow_hits\tlow_main_per_hit\tlow_heal\tlow_counters\thurt\tkill\tkill_exp\tkill_mile\tkill_mile_all\tkill_secs\tkill_mile_exact\tkill_mile_base\n");
        var helperOf = C2Cases.Where(c => c.helpers != null && c.helpers.Length > 0).ToDictionary(c => c.id, c => c.helpers);

        if (only.Contains('S') || only.Contains('P'))
        {
            // 基準(カードなし)
            V3Reset();
            var baseSnap = V3Snap();
            if (only.Contains('P'))
            {
                yield return CjProbeRow("(none)", 0, new string[0], pr);
                yield return CjProbeRow("(none)", 0, new string[0], pr);
            }
            int n = 0;
            foreach (var id in ids)
            {
                n++;
                CjReflat();
                helperOf.TryGetValue(id, out var helpers);
                helpers = helpers ?? new string[0];
                if (only.Contains('P') && helpers.Length > 0) yield return CjProbeRow("(helpers:" + id + ")", 0, helpers, pr);
                foreach (int lv in lvs)
                {
                    V3Reset();
                    foreach (var h in helpers) V3Apply(h, 1);
                    var s0 = V3Snap();
                    V3Apply(id, lv);
                    st.AppendLine($"{id}\t{lv}\t{V3Diff(s0, V3Snap())}");
                    if (only.Contains('P')) yield return CjProbeRow(id, lv, helpers, pr);
                }
                V3Write("cj_state.tsv", st);
                V3Write("cj_probe.tsv", pr);
                if (n % 20 == 0) { L($"[cardj] {n}/{ids.Count} done"); if (only.Contains('P')) { V3Reset(); yield return CjProbeRow("(none)", 0, new string[0], pr); } }
            }
            V3Write("cj_state.tsv", st);
            V3Write("cj_probe.tsv", pr);
        }
        if (only.Contains('C')) yield return CjCond(ids, lvs, secs);
        if (only.Contains('H')) yield return CjHp(ids, lvs, secs);
        if (only.Contains('D')) yield return CjDef(ids, lvs);
        if (only.Contains('R')) yield return CjSonic(lvs);
        if (only.Contains('I')) yield return CjInferno(lvs);
        if (only.Contains('U')) yield return CjUlt(lvs, secs);
        if (only.Contains('F')) yield return CjFe(ids);
        // 依頼J 第2弾(2026-12-04): NOT TESTED の行の実測(QaSweep.CardsJ2.cs)
        if (only.Contains('B')) yield return Cj2Boss(lvs);
        if (only.Contains('Y')) yield return Cj2Pay(lvs);
        if (only.Contains('Z')) yield return Cj2Body(lvs);
        if (only.Contains('K')) yield return Cj2Cond(lvs);

        stopKeepAlive = false;
        yield return V3End();
        GameManager.BlockExpGain = false;
        autoPickHold = false;
        SaveSystem.Restore(snapSave);
        CardInventory.ReloadFromPrefs();
        RunCheckpoint.Reload();
        CardMapUnlock.Reload(); UnlockRules.Reload(); ProgressStats.Reload();
        L("[cardj] test machine save restored");
    }

    IEnumerator CjProbeRow(string id, int lv, string[] helpers, StringBuilder pr)
    {
        float secs = float.Parse(Arg("-cjSecs", "4"), IC);
        // 状態を作り直す(前の試験の Shield の消費などを持ち越さない)
        V3Reset();
        foreach (var h in helpers) V3Apply(h, 1);
        if (lv > 0) V3Apply(id, lv);
        float kmh = 0f, kmhState = 0f;
        yield return CjSpeed(1.0f, (a, b) => { kmh = a; kmhState = b; });
        CjReflat();
        CjAtk A = default, B = default;
        yield return CjAttack(secs, 0f, r => A = r);
        V3Reset(); foreach (var h in helpers) V3Apply(h, 1); if (lv > 0) V3Apply(id, lv);
        yield return CjAttack(secs * 0.75f, 0.2f, r => B = r);
        V3Reset(); foreach (var h in helpers) V3Apply(h, 1); if (lv > 0) V3Apply(id, lv);
        string hurt = CjHurt();
        yield return new WaitForSeconds(0.2f);
        V3Reset(); foreach (var h in helpers) V3Apply(h, 1); if (lv > 0) V3Apply(id, lv);
        string kill = "";
        yield return CjKill(k => kill = k);
        float mph = A.hits > 0 ? (A.dealt - A.weapon - A.element) / (float)A.hits : 0f;
        float lmph = B.hits > 0 ? (B.dealt - B.weapon - B.element) / (float)B.hits : 0f;
        pr.AppendLine($"{id}\t{lv}\t{string.Join("+", helpers)}\t{kmh:0.0}\t{kmhState:0.0}\t{A.dealt}\t{A.hits}\t{mph:0.0}\t{A.weapon}\t{A.element}\t{A.counters}\t{B.dealt}\t{B.hits}\t{lmph:0.0}\t{B.heal}\t{B.counters}\t{hurt}\t{kill}");
        L($"[cardj] {id} Lv{lv}: {kmh:0.0}km/h dealt {A.dealt} ({A.hits} hits) low {B.dealt} heal {B.heal} | {hurt} | kill {kill.Replace('\t', ' ')}");
        CjReflat();
    }

    // C: 条件の付いた攻撃(初撃/連撃中/締め・空中/地上)。地上で殴り続ける回と、跳んで殴る回で、当たった 1 撃を段・空中/地上で分けて数える
    //  cls の形: First=ダメージ/回数 Combo=.. Finisher=.. None=.. ground=.. air=..(武器/属性の追加ダメージも混ざるので、それの無いカード向け)
    // R(2026-12-05 依頼J): SONIC BLADE の斬撃の到達距離(寿命 × 横の速さ)を Lv × 速さごとに。仕様の最大到達 8.2/9.0/9.8m(Lv1/5/9)
    IEnumerator CjSonic(int[] lvs)
    {
        var sb = new StringBuilder("lv\tkmh_target\tkmh\tslashes\treach_avg\treach_max\n");
        foreach (int lv in lvs)
            foreach (float kmh in new[] { 100f, 125f, 150f, 175f, 200f })
            {
                V3Reset();
                V3Apply("sonic_blade", lv);
                CjReflat();
                CjClearEnemies();
                float baseKmh = Mathf.Max(1f, pc.CurrentRunKmh / Mathf.Max(0.01f, PlayerController.DebugRunOnlyScale));
                PlayerController.DebugRunOnlyScale = kmh / baseKmh;
                yield return new WaitForSeconds(0.6f);
                int s0 = CardProcs.SonicSlashes; float sum = 0f, mx = 0f; int n = 0;
                for (int i = 0; i < 6; i++)
                {
                    StartCoroutine(Flick(PlayerController.FlickDirection.Forward));
                    yield return null; yield return null;
                    foreach (var kp in FindObjectsByType<KitProjectile>(FindObjectsSortMode.None))
                        if (kp.name == "CardSonicSlash") { float r = kp.lifetime * Mathf.Abs(kp.velocity.x); sum += r; n++; mx = Mathf.Max(mx, r); }
                    yield return new WaitForSeconds(0.5f);
                }
                sb.AppendLine($"{lv}\t{kmh:0}\t{pc.CurrentRunKmh:0}\t{CardProcs.SonicSlashes - s0}\t{(n > 0 ? sum / n : 0f):0.00}\t{mx:0.00}");
                L($"[cardj] R sonic Lv{lv} {pc.CurrentRunKmh:0}km/h: {CardProcs.SonicSlashes - s0} slashes reach avg {(n > 0 ? sum / n : 0f):0.00} max {mx:0.00}");
                V3Write("cj_sonic.tsv", sb);
            }
        PlayerController.DebugRunOnlyScale = 1f;
        V3Write("cj_sonic.tsv", sb);
    }

    // I(2026-12-05 依頼J): INFERNO の延焼。炎上中の敵を倒した時の 段の数 / 1 段目の威力 / 半径の内と外
    //  chain: 2.0m 間隔に HP1 の敵を 7 体(半径 2.32〜3.28m なので隣だけに届く)→ 倒れた数と発動の数 = 段の数
    //  dmg: 倒す敵の横に硬い敵を 2 体(半径の 0.25m 内 / 0.35m 外)→ 内だけ減る・減った量 = 1 段目の威力
    IEnumerator CjInferno(int[] lvs)
    {
        var sb = new StringBuilder("lv\tbursts\tkilled_in_line\tdmg_inside\tdmg_outside\tradius_used\tdamageScale\n");
        foreach (int lv in lvs)
        {
            V3Reset();
            V3Apply("inferno", lv);
            CjReflat();
            CjClearEnemies();
            pc.autoRunEnabled = false;
            yield return new WaitForSeconds(0.2f);
            // chain
            var line = new List<EnemyController>();
            for (int i = 0; i < 7; i++) { var en = HaSpawn(8f + 2.0f * i); if (en != null) { HaEnemyHp.SetValue(en, 1); line.Add(en); } }
            yield return null;
            int inf0 = CardProcs.Infernos;
            if (line.Count > 0)
            {
                ElementStatus.For(line[0]).AddBurn(1f, 5f);
                ElementSystem.DealQuiet(line[0], 99999, ElementType.None);
            }
            yield return new WaitForSeconds(1.2f);
            int bursts = CardProcs.Infernos - inf0;
            int killed = line.Count(e => e == null || e.IsDying);
            CjClearEnemies();
            yield return new WaitForSeconds(0.2f);
            // dmg / radius
            float r = CardProcs.InfernoRadius(lv);
            var e0 = HaSpawn(10f);
            var pin = HaSpawn(10f + r - 0.25f);
            var pout = HaSpawn(10f - (r + 0.35f));
            int dIn = -1, dOut = -1;
            if (e0 != null && pin != null && pout != null)
            {
                HaEnemyHp.SetValue(e0, 1); HaEnemyHp.SetValue(pin, 100000); HaEnemyHp.SetValue(pout, 100000);
                yield return null;
                ElementStatus.For(e0).AddBurn(1f, 5f);
                ElementSystem.DealQuiet(e0, 99999, ElementType.None);
                yield return new WaitForSeconds(0.15f);
                dIn = 100000 - (int)HaEnemyHp.GetValue(pin);
                dOut = 100000 - (int)HaEnemyHp.GetValue(pout);
            }
            sb.AppendLine($"{lv}\t{bursts}\t{killed}/{line.Count}\t{dIn}\t{dOut}\t{r:0.00}\t{ElementSystem.DamageScale:0.###}");
            L($"[cardj] I inferno Lv{lv}: bursts {bursts} killed {killed}/{line.Count} dmg in {dIn} out {dOut} r {r:0.00}");
            V3Write("cj_inferno.tsv", sb);
            CjClearEnemies();
            pc.autoRunEnabled = true;
            yield return new WaitForSeconds(0.2f);
        }
        V3Write("cj_inferno.tsv", sb);
    }

    IEnumerator CjLand()
    {
        CjClearEnemies();
        float w = 0f;
        while (!pc.IsGrounded && w < 3f) { yield return null; w += Time.deltaTime; }
        yield return new WaitForSeconds(0.3f);
    }

    IEnumerator CjCond(List<string> ids, int[] lvs, float secs)
    {
        var sb = new StringBuilder("id\tlv\tground_run\tjump_run\n");
        var list = new List<string> { "(none)" }; list.AddRange(ids);
        foreach (var id in list)
            foreach (int lv in id == "(none)" ? new[] { 0 } : lvs)
            {
                V3Reset();
                if (lv > 0) V3Apply(id, lv);
                CjReflat();
                CjAtk G = default, J = default;
                yield return CjLand(); // 前の跳ぶ回の空中のまま始めると、地上の回に空中の当たりが混ざる/当たり 0 になる
                yield return CjAttack(secs, 0f, r => G = r);
                V3Reset(); if (lv > 0) V3Apply(id, lv);
                CjReflat();
                yield return CjLand();
                yield return CjAttack(secs * 1.5f, 0f, r => J = r, true);
                sb.AppendLine($"{id}\t{lv}\t{G.cls}\t{J.cls}");
                L($"[cardj] C {id} Lv{lv}: ground [{G.cls}] jump [{J.cls}]");
                V3Write("cj_cond.tsv", sb);
            }
        V3Write("cj_cond.tsv", sb);
    }

    // H: HP の割合ごと(100/60/40/20%)の与ダメージと攻撃回数(ADRENALINE・BERSERK DRIVE など HP で変わるカード)
    // D(2026-12-05 依頼J): 守り/回復の「被弾で越えた瞬間」の試験。HP を直接書き換えるだけでは発動しないカード
    //  (SECOND WIND / SECOND RISE / LAST BASTION / SHIELD BURST / FLAME COUNTER / PERFECT GUARD など)を本物の被弾で確かめる。
    //  block: 満タンから 1 発(Shield で防げたか・カードの無敵の長さ・その間の反撃の数)
    //  cross: HP 40% から 1 発で 20% へ(越えた後の HP・一時シールド・回復・数)→ 無敵が切れてからもう 1 発(一時シールドで防げるか)
    IEnumerator CjDef(List<string> ids, int[] lvs)
    {
        var sb = new StringBuilder("id\tlv\tmaxLives\tblock_result\tblock_shield\tcardInv\tblock_counters\tcross_from\tcross_hit\tcross_after\ttemp_after\tshield_after\tcross_counters\tcross_inv\thit2_result\thit2_lives\thit2_temp\thit2_counters\n");
        var list = new List<string> { "(none)" }; list.AddRange(ids);
        var hpSet = typeof(GameManager).GetProperty("Lives").GetSetMethod(true);
        var shSet = typeof(PlayerController).GetProperty("ShieldCharges").GetSetMethod(true);
        foreach (var id in list)
            foreach (int lv in id == "(none)" ? new[] { 0 } : lvs)
            {
                V3Reset();
                if (lv > 0) V3Apply(id, lv);
                gm.QaResetMapCooldowns();
                CjReflat();
                CjClearEnemies();
                yield return null;
                var en = HaSpawn(1.6f); // 反撃/衝撃の当たる相手
                if (en != null) HaEnemyHp.SetValue(en, 99999);
                pc.autoRunEnabled = false;
                yield return new WaitForSeconds(0.1f);
                int max = gm.maxLives, per = CombatScale.HpPerHeart;
                // block
                hpSet.Invoke(gm, new object[] { max });
                SetPrivate(pc, "hitInvincibleTimer", 0f);
                // Shield が壊れた時のカード(SHIELD BURST / FLAME COUNTER / PERFECT GUARD 等)を見るため、Shield が無ければ 1 つ持たせる(カードなしの行も同じ)
                if (pc.ShieldCharges == 0 && pc.TempShieldCount == 0) shSet.Invoke(pc, new object[] { 1 });
                var c0 = QaCardProbe.Counters();
                int s0 = pc.ShieldCharges, t0 = pc.TempShieldCount;
                var r1 = gm.TryDamagePlayer(true, "QaCardJ", Mathf.Min(CombatScale.PlayerHit, Mathf.Max(1, (max - 1) / 3)));
                float cinv = Mathf.Max(0f, gm.CardInvincibleUntil - Time.time);
                yield return new WaitForSeconds(0.5f);
                string bc = QaCardProbe.CounterDiff(c0, QaCardProbe.Counters());
                string blockShield = $"{s0}+{t0}->{pc.ShieldCharges}+{pc.TempShieldCount}";
                // cross
                yield return new WaitForSeconds(Mathf.Max(0f, gm.CardInvincibleUntil - Time.time) + 0.05f);
                gm.QaResetMapCooldowns();
                int from = Mathf.CeilToInt(max * 0.4f), to = Mathf.Max(1, Mathf.RoundToInt(max * 0.2f));
                hpSet.Invoke(gm, new object[] { from });
                SetPrivate(pc, "hitInvincibleTimer", 0f);
                // 守りの Shield は使わせない(越えた時の発動を見る)。SHIELD の数はこの後のために控える
                shSet.Invoke(pc, new object[] { 0 });
                c0 = QaCardProbe.Counters();
                int hit = from - to;
                var r2 = gm.TryDamagePlayer(true, "QaCardJ", hit);
                float xinv = Mathf.Max(0f, gm.CardInvincibleUntil - Time.time); // LAST CHANCE 等(ハート1つになった瞬間の無敵)
                yield return new WaitForSeconds(0.3f);
                int after = gm.Lives, tAfter = pc.TempShieldCount, shAfter = pc.ShieldCharges;
                string cc = QaCardProbe.CounterDiff(c0, QaCardProbe.Counters());
                // hit2: 無敵が切れてから 1 発(一時シールド/通常の Shield で防げるか)
                float wInv = 0f;
                while ((gm.CardInvincibleActive || (float)GetPrivate(pc, "hitInvincibleTimer") > 0f) && wInv < 3f) { yield return null; wInv += Time.deltaTime; }
                SetPrivate(pc, "hitInvincibleTimer", 0f);
                c0 = QaCardProbe.Counters();
                int l2 = gm.Lives;
                var r3 = gm.TryDamagePlayer(true, "QaCardJ", Mathf.Min(per, Mathf.Max(1, gm.Lives - 1)));
                yield return new WaitForSeconds(0.5f);
                string hc = QaCardProbe.CounterDiff(c0, QaCardProbe.Counters());
                sb.AppendLine($"{id}\t{lv}\t{max}\t{r1}\t{blockShield}\t{cinv:0.00}\t{bc}\t{from}\t{hit}:{r2}\t{after}\t{tAfter}\t{shAfter}\t{cc}\t{xinv:0.00}\t{r3}\t{l2}->{gm.Lives}\t{pc.TempShieldCount}\t{hc}");
                L($"[cardj] D {id} Lv{lv}: block {r1} {blockShield} inv{cinv:0.00} | cross {from}-{hit}->{after} temp{tAfter} | hit2 {r3} {l2}->{gm.Lives}");
                V3Write("cj_def.tsv", sb);
                hpSet.Invoke(gm, new object[] { gm.maxLives });
                pc.autoRunEnabled = true;
                CjClearEnemies();
                yield return new WaitForSeconds(0.1f);
            }
        V3Write("cj_def.tsv", sb);
    }

    IEnumerator CjHp(List<string> ids, int[] lvs, float secs)
    {
        var sb = new StringBuilder("id\tlv\thpFrac\tlives\tmaxLives\tdealt\thits\tmain_per_hit\thits_per_sec\theal\tcounters\tatk_time_factor\n");
        var list = new List<string> { "(none)" }; list.AddRange(ids);
        // 攻撃の動作時間の倍率(小さいほど速い)。回数は入力の間隔(0.12 秒)で段になってぶれるので、ゲームが使う値そのものも控える
        var atkFactor = typeof(PlayerController).GetProperty("BaseAttackSpeedFactor", NP);
        foreach (var id in list)
            foreach (int lv in id == "(none)" ? new[] { 0 } : lvs)
                foreach (float f in new[] { 1f, 0.6f, 0.4f, 0.2f })
                {
                    V3Reset();
                    if (lv > 0) V3Apply(id, lv);
                    CjReflat();
                    CjAtk A = default;
                    int hold = Mathf.Max(1, Mathf.RoundToInt(gm.maxLives * f));
                    yield return CjLand();
                    V3LivesSet.Invoke(gm, new object[] { hold });
                    float atf = atkFactor != null ? (float)atkFactor.GetValue(pc) : -1f;
                    yield return CjAttack(secs, f, r => A = r);
                    float mph = A.hits > 0 ? (A.dealt - A.weapon - A.element) / (float)A.hits : 0f;
                    sb.AppendLine($"{id}\t{lv}\t{f:0.00}\t{hold}\t{gm.maxLives}\t{A.dealt}\t{A.hits}\t{mph:0.0}\t{A.hits / secs:0.00}\t{A.heal}\t{A.counters}\t{atf:0.0000}");
                    L($"[cardj] H {id} Lv{lv} hp{f:0.00}: dealt {A.dealt} hits {A.hits} perHit {mph:0.0}");
                    V3Write("cj_hp.tsv", sb);
                }
        V3Write("cj_hp.tsv", sb);
    }

    // U: ULTIMATE の発動後の BUFF を実測(同じ Lv の BUFF なしと比べる)。突破の前進が終わってから測る
    IEnumerator CjUlt(int[] lvs, float secs)
    {
        var sb = new StringBuilder("lv\tbuffTotal\tkmh_base\tkmh_buff\tkmh_ratio\tperHit_base\tperHit_buff\tatk_ratio\thps_base\thps_buff\thps_ratio\tmeasureSecs\tnote\tgauge_mul\tatkspd_mul\n");
        var addGauge = typeof(UltimateArt).GetMethod("AddGauge", NP);
        foreach (int lv in lvs)
        {
            V3Reset();
            V3Apply(UltimateArt.CardId, lv);
            CjReflat();
            float kb = 0f, kbs = 0f, kf = 0f, kfs = 0f;
            yield return CjSpeed(1.0f, (a, b) => { kb = a; kbs = b; });
            float ms = 2.5f;
            CjAtk B = default, F = default;
            yield return CjAttack(ms, 0f, r => B = r);
            var ua = UltimateArt.Instance;
            string note = "";
            if (ua == null) { sb.AppendLine($"{lv}\t-\t\t\t\t\t\t\t\t\t\t\tNO_INSTANCE"); continue; }
            float wr = 0f;
            while ((pc.IsReacting || gm.UltimateChoiceOpen) && wr < 8f) { yield return null; wr += Time.unscaledDeltaTime; }
            // Gauge の溜まり: 同じ 10% を足して何%増えたか(Lv による倍率。BUFF/FE なしの時)
            float gaugeMul = -1f;
            if (addGauge != null) { ua.DebugSetGauge(0f); addGauge.Invoke(ua, new object[] { 10f, 0 }); gaugeMul = ua.Gauge / 10f; }
            ua.DebugSetGauge(100f);
            bool ok = ua.TryActivate("qa cardj");
            if (!ok) { sb.AppendLine($"{lv}\t-\t\t\t\t\t\t\t\t\t\t\tBLOCKED:{ua.LastBlockReason}"); continue; }
            float w = 0f;
            while (ua.Active && w < 12f) { yield return null; w += Time.unscaledDeltaTime; }
            CjReflat();
            float total = ua.BuffTotal;
            if (!ua.BuffActive) note = "NO_BUFF";
            yield return CjSpeed(0.8f, (a, b) => { kf = a; kfs = b; });
            float atkSpd = 1f / Mathf.Max(0.0001f, UltimateArt.BuffDurationFactor); // BUFF 中の攻撃の速さの倍率(動作時間の逆数)
            if (!ua.BuffActive) note += " BUFF_ENDED_BEFORE_ATTACK";
            float left = ua.BuffRemaining;
            float am = Mathf.Min(ms, Mathf.Max(0.5f, left - 0.3f));
            yield return CjAttack(am, 0f, r => F = r);
            if (ua.BuffRemaining <= 0f && left < am) note += " buffEndedDuringAttack";
            float pb = B.hits > 0 ? (B.dealt - B.weapon - B.element) / (float)B.hits : 0f;
            float pf = F.hits > 0 ? (F.dealt - F.weapon - F.element) / (float)F.hits : 0f;
            float hb = B.hits / ms, hf = F.hits / am;
            sb.AppendLine($"{lv}\t{total:0.0}\t{kb:0.0}\t{kf:0.0}\t{(kb > 0 ? kf / kb : 0):0.000}\t{pb:0.0}\t{pf:0.0}\t{(pb > 0 ? pf / pb : 0):0.000}\t{hb:0.00}\t{hf:0.00}\t{(hb > 0 ? hf / hb : 0):0.000}\t{am:0.00}\t{note.Trim()}\t{gaugeMul:0.000}\t{atkSpd:0.000}");
            L($"[cardj] U Lv{lv}: buff {total:0.0}s kmh {kb:0.0}->{kf:0.0} perHit {pb:0.0}->{pf:0.0} hps {hb:0.00}->{hf:0.00} {note}");
            ua.DebugEndBuff();
            V3Write("cj_ult.tsv", sb);
        }
        V3Write("cj_ult.tsv", sb);
    }

    // FINAL EVOLUTION: 実際の長さ(ランの時間)と、発動中/終わった後の差
    IEnumerator CjFe(List<string> ids)
    {
        float scale = float.Parse(Arg("-cjFeScale", "6"), IC);
        var sb = new StringBuilder("id\tready\tactivated\tfe_run_secs\tfe_real_secs\tremaining_at_start\tactive_diff\tafter_diff\tofferAllowed\n");
        foreach (var id in ids)
        {
            CjReflat();
            CjClearEnemies();
            V3Reset();
            V3Apply(id, 9);
            var s9 = V3Snap();
            FinalEvolution.DebugMakeReady(id);
            bool ready = FinalEvolution.StageOf(id) == FinalEvolution.Stage.Ready;
            bool act = FinalEvolution.Activate(id);
            gm.RecomputeCardStats();
            float rem0 = FinalEvolution.Remaining(id);
            var sa = V3Snap();
            string activeDiff = V3Diff(s9, sa);
            pc.autoRunEnabled = false; // その場に立ったまま(ランの時間は進む)
            TimeControl.SetDebugTimeScale(scale);
            float run = 0f, real0 = Time.realtimeSinceStartup;
            while (act && FinalEvolution.IsActive(id) && run < 200f)
            {
                yield return null;
                run += Time.deltaTime;
                if (gm.Lives < gm.maxLives) V3LivesSet.Invoke(gm, new object[] { gm.maxLives });
            }
            TimeControl.SetDebugTimeScale(1f);
            pc.autoRunEnabled = true;
            float real = Time.realtimeSinceStartup - real0;
            yield return null;
            gm.RecomputeCardStats();
            string afterDiff = V3Diff(s9, V3Snap());
            sb.AppendLine($"{id}\t{ready}\t{act}\t{run:0.00}\t{real:0.0}\t{rem0:0.0}\t{activeDiff}\t{afterDiff}\t{FinalEvolution.OffersAllowed}");
            L($"[cardj:FE] {id}: ready={ready} act={act} run {run:0.0}s (start {rem0:0.0}) after=[{afterDiff}]");
            V3Write("cj_fe.tsv", sb);
        }
        V3Write("cj_fe.tsv", sb);
    }
}
#endif
