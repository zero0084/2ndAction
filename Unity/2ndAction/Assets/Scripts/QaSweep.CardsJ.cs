#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;

// 依頼J(2026-12-05): 全200枚の実測(ソロ)。開発版だけ(製品版には入らない)。
//  -qaCardJ <dir> [-cjOnly SPF] [-cjIds a,b] [-cjFrom id] [-cjLvs 1,5,9] [-cjSecs 4] [-cjChar swordsman] [-cjFeScale 6]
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
    struct CjAtk { public long dealt, weapon, element; public int hits; public int heal; public string counters; }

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
    IEnumerator CjAttack(float secs, float holdFrac, System.Action<CjAtk> result)
    {
        CjClearEnemies();
        yield return null;
        int full = gm.maxLives;
        int hold = holdFrac > 0f ? Mathf.Max(1, Mathf.RoundToInt(full * holdFrac)) : full;
        V3LivesSet.Invoke(gm, new object[] { hold });
        var c0 = QaCardProbe.Counters();
        long w0 = QaCardProbe.WeaponDamage(), e0 = ElementSystem.ElementDamage;
        var dummy = HaSpawn(1.6f);
        if (dummy == null) { result(new CjAtk { counters = "NO_DUMMY" }); yield break; }
        HaEnemyHp.SetValue(dummy, 10000000);
        pc.autoRunEnabled = false;
        float slot = dummy.transform.position.x - pc.transform.position.x;
        int prevHp = 10000000; long dealt = 0; int hits = 0, heal = 0;
        float t0 = Time.time, lastFlick = 0f;
        while (Time.time - t0 < secs)
        {
            yield return null;
            int lv = gm.Lives;
            if (holdFrac > 0f && lv > hold) heal += lv - hold;
            if (lv != hold) V3LivesSet.Invoke(gm, new object[] { hold });
            if (Time.time - lastFlick > 0.12f) { lastFlick = Time.time; StartCoroutine(Flick(PlayerController.FlickDirection.Forward)); }
            if (dummy == null || dummy.IsDying)
            {
                dummy = HaSpawn(slot);
                if (dummy != null) { HaEnemyHp.SetValue(dummy, 10000000); prevHp = 10000000; }
                continue;
            }
            int hpNow = (int)HaEnemyHp.GetValue(dummy);
            if (hpNow < prevHp) { dealt += prevHp - hpNow; hits++; }
            prevHp = hpNow;
            float want = pc.transform.position.x + slot;
            var tmz = TerrainManager.Instance;
            if (!(bool)HaEnemyLaunched.GetValue(dummy) && Mathf.Abs(dummy.transform.position.x - want) > 0.5f && tmz != null && tmz.GetHeightAt(want).HasValue)
                dummy.transform.position = new Vector3(want, dummy.transform.position.y, dummy.transform.position.z);
        }
        pc.autoRunEnabled = true;
        V3LivesSet.Invoke(gm, new object[] { gm.maxLives });
        CjClearEnemies();
        result(new CjAtk { dealt = dealt, hits = hits, heal = heal, weapon = QaCardProbe.WeaponDamage() - w0, element = ElementSystem.ElementDamage - e0, counters = QaCardProbe.CounterDiff(c0, QaCardProbe.Counters()) });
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
        GameManager.BlockExpGain = false;
        var expProp = typeof(GameManager).GetProperty("Exp");
        expProp.GetSetMethod(true).Invoke(gm, new object[] { 0f }); // 1体でレベルアップ(選択画面)しないように
        float x0 = gm.TotalExpEarned; int m0 = gm.RunEnemyMile, all0 = gm.RunMile;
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
        result($"{(en == null || en.IsDying ? "killed" : "alive")}\t{gm.TotalExpEarned - x0:0.###}\t{gm.RunEnemyMile - m0}\t{gm.RunMile - all0}\t{killT:0.00}");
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
        var pr = new StringBuilder("id\tlv\thelpers\tkmh_meas\tkmh_state\tdealt\thits\tmain_per_hit\tweapon\telement\tcounters\tlow_dealt\tlow_hits\tlow_main_per_hit\tlow_heal\tlow_counters\thurt\tkill\tkill_exp\tkill_mile\tkill_mile_all\tkill_secs\n");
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
        if (only.Contains('F')) yield return CjFe(ids);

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
