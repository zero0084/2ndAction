#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;

// 依頼J 第2弾(2026-12-04): NOT TESTED の行を、実際に発動の条件を作って測る(開発版だけ)。
//  -qaCardJ <dir> -cjOnly B|Y|Z|K [-cjLvs 1,5,9]
//  B: ボス戦(本物の荒野のオオカミ。HP の上書きなし)→ cj_boss.tsv
//     ボスの最大HP・ボスへの1撃(最も多い値)・撃破の MILE(元の値/倍率後)・撃破の EXP・PREDATOR の回復・HIGH STAKES の被弾・BOSS RUSH の確率
//  Y: PAY / TRAINING(本物の連続ヒット・撃破・走った距離・時間)→ cj_pay.tsv
//  Z: 射程(届く最大の距離)・ジャンプ(高さ/回数)・最大HP(何発で残り1ハート)・PHOENIX の復活・OVERHEAL → cj_body.tsv
//  K: COMBO EDGE(HIT 数ごとの1撃)・DOUBLE ATTACK(追加の1撃の割合)・GLACIER GUARD(Shield が戻る間隔)・REVENGE ARMOR(効果時間)→ cj_k.tsv
// 期待値は仕様(expected_spec.tsv)と突き合わせる。ここでは測った値だけを書く(判定は gen/ 側)
public partial class QaSweep
{
    static readonly FieldInfo Cj2GateK = typeof(BossManager).GetField("gateK", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly MethodInfo Cj2RushExtra = typeof(BossManager).GetMethod("BossRushExtra", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly FieldInfo Cj2MaxJumps = typeof(PlayerController).GetField("maxJumps", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    static int Cj2Mode(List<int> v) => v.Count == 0 ? 0 : v.GroupBy(x => x).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First().Key;

    void Cj2Set(string id, int lv)
    {
        V3Reset();
        if (lv > 0) V3Apply(id, lv);
        gm.QaResetMapCooldowns();
    }

    // ================================================================ B: ボス戦
    IEnumerator Cj2Boss(int[] lvs)
    {
        var sb = new StringBuilder("id\tlv\tbossHpMul\tbossMileMul\tboss_maxHp\thits\tper_hit_mode\tper_hit_avg\tcond_code\tkilled\tmile_base\tmile_exact\tmile_ratio\tboss_exp\tpredator_heal\tpredator_hits\tstakes_hit\tstakes_lost\trush_rate\tnote\n");
        var ids = new[] { "(none)", "boss_killer", "boss_challenge", "boss_pay", "boss_rush", "boss_training", "treasure_hunter", "high_stakes", "predator", "pandemonium" };
        string only2 = Arg("-cj2Ids", ""); // 測り直す時: -cj2Ids high_stakes,predator(基準の (none) は必ず入る)
        if (only2 != "") ids = ids.Where(x => x == "(none)" || only2.Split(',').Contains(x)).ToArray();
        foreach (var id in ids)
            foreach (int lv in id == "(none)" ? new[] { 0 } : lvs)
            {
                Cj2Set(id, lv);
                CjReflat(); CjClearEnemies();
                yield return CjLand();
                SetGod(true);
                BossManager.NetTestBossHpOverride = 0;
                Bm.DebugWildEncounter(WildBossKind.Wolf, -1);
                yield return WaitBossSpawn(15f);
                var boss = WildAlive().FirstOrDefault();
                if (boss == null) { sb.AppendLine($"{id}\t{lv}\t\t\t\t\t\t\t\t\t\t\t\t\t\t\t\t\t\tNO_BOSS"); L($"[cardj] B {id} Lv{lv}: no boss"); continue; }
                int maxHp = boss.maxHp;
                // 1撃: 倒れないように HP を大きくしてから、本物の攻撃を当て続ける(倍率は 1撃の大きさで見る)
                boss.DebugScaleHp(1000f);
                int prev = boss.Hp; var vals = new List<int>();
                // PREDATOR: HP を半分に保ってボスへ当てた時の回復
                bool pred = id == "predator";
                int hold = Mathf.Max(1, gm.maxLives / 2);
                if (pred) V3LivesSet.Invoke(gm, new object[] { hold });
                int heal = 0, healN = 0;
                float predSecs = float.Parse(Arg("-cj2PredSecs", "40"), System.Globalization.CultureInfo.InvariantCulture); // 2026-12-11: Lv1 は 1% なので 40 秒では 0 回が普通(-cj2PredSecs で長く)
                float t0 = Time.time, lastFlick = 0f;
                while (Time.time - t0 < (pred ? predSecs : 5f) && boss != null && !boss.IsDead) // PREDATOR は確率(1 撃の 1/4 × 吸収率)なので長く
                {
                    yield return null;
                    if (Time.time - lastFlick > 0.12f) { lastFlick = Time.time; StartCoroutine(Flick(PlayerController.FlickDirection.Forward)); }
                    int h = boss.Hp;
                    if (h < prev) vals.Add(prev - h);
                    prev = h;
                    if (pred) { int lvNow = gm.Lives; if (lvNow > hold) { heal += lvNow - hold; healN++; V3LivesSet.Invoke(gm, new object[] { hold }); } }
                }
                if (pred) L($"[cardj] B predator Lv{lv}: heals {healN} (+{heal} HP) over {vals.Count} boss hits in {Time.time - t0:F0}s");
                V3LivesSet.Invoke(gm, new object[] { gm.maxLives });
                var info = new GameObject("qa-attack").AddComponent<PlayerAttackInfo>();
                float ct = boss != null ? pc.CardTargetCondition(info, boss) : 0f; // 参考(コードの値。判定には使わない)
                Object.Destroy(info.gameObject);
                // HIGH STAKES: ボスの攻撃として 1 発(神モードを外して)
                string stakesHit = "", stakesLost = "";
                if (id == "high_stakes" || id == "(none)")
                {
                    SetGod(false);
                    V3LivesSet.Invoke(gm, new object[] { gm.maxLives });
                    SetPrivate(pc, "hitInvincibleTimer", 0f);
                    // 2026-12-04: ハートの端数は確率で切り上げ(Lv1 = 10% で 2 ハート)→ 1 発では分からないので 200 発の平均
                    int amt = Mathf.Min(CombatScale.PlayerHit, Mathf.Max(1, (gm.maxLives - 1) / 3));
                    int lostSum = 0, n2 = 200; var r = GameManager.DamageResult.Ignored;
                    for (int i = 0; i < n2; i++)
                    {
                        V3LivesSet.Invoke(gm, new object[] { gm.maxLives });
                        SetPrivate(pc, "hitInvincibleTimer", 0f);
                        int l0 = gm.Lives;
                        r = gm.TryDamagePlayer(true, "WildBoss:QaCardJ", amt);
                        lostSum += l0 - gm.Lives;
                    }
                    stakesHit = $"{amt}x{n2}:{r}"; stakesLost = (lostSum / (float)n2).ToString("0.###");
                    V3LivesSet.Invoke(gm, new object[] { gm.maxLives });
                    SetPrivate(pc, "hitInvincibleTimer", 0f);
                    SetGod(true);
                }
                // 撃破の報酬
                float mb0 = gm.MileBaseDbg[2], mx0 = gm.MileExactDbg[2];
                autoPickHold = false;
                KillAllBosses();
                float w = 0f; while (Bm.IsBossPhase && WildAlive().Count > 0 && w < 10f) { yield return null; w += Time.unscaledDeltaTime; }
                yield return new WaitForSeconds(0.2f);
                float mb = gm.MileBaseDbg[2] - mb0, mx = gm.MileExactDbg[2] - mx0;
                float bexp = gm.LastBossExpGranted;
                w = 0f; while ((gm.IsRewardSequenceRunning || Bm.IsBossPhase) && w < 20f) { yield return null; w += Time.unscaledDeltaTime; }
                autoPickHold = true;
                // BOSS RUSH: 関門ごとの「もう1体」の確率(関門を始める時の判定そのものを 2000 回)
                string rush = "";
                if ((id == "boss_rush" || id == "(none)") && Cj2GateK != null && Cj2RushExtra != null)
                {
                    int gk = (int)Cj2GateK.GetValue(Bm), ex0 = BossManager.BossRushExtras, n = 2000, got = 0;
                    Cj2GateK.SetValue(Bm, 3);
                    for (int i = 0; i < n; i++) got += (int)Cj2RushExtra.Invoke(Bm, null);
                    Cj2GateK.SetValue(Bm, gk); BossManager.BossRushExtras = ex0;
                    rush = (got / (float)n).ToString("0.###");
                    // 10km ごとの関門には足さない
                    Cj2GateK.SetValue(Bm, 10); int got10 = 0; for (int i = 0; i < 200; i++) got10 += (int)Cj2RushExtra.Invoke(Bm, null);
                    Cj2GateK.SetValue(Bm, gk); BossManager.BossRushExtras = ex0;
                    rush += $"/gate10:{got10}";
                }
                SetGod(false);
                sb.AppendLine($"{id}\t{lv}\t{gm.BossHpMultiplier:0.###}\t{gm.BossMileGainMultiplier:0.###}\t{maxHp}\t{vals.Count}\t{Cj2Mode(vals)}\t{(vals.Count > 0 ? vals.Average() : 0):0.0}\t{ct:0.###}\t{(WildAlive().Count == 0 ? "killed" : "alive")}\t{mb:0.###}\t{mx:0.###}\t{(mb > 0 ? mx / mb : 0):0.###}\t{bexp:0.#}\t{heal}\t{(pred ? vals.Count : 0)}\t{stakesHit}\t{stakesLost}\t{rush}\t");
                L($"[cardj] B {id} Lv{lv}: maxHp {maxHp} hit {Cj2Mode(vals)} x{vals.Count} mile {mb:0.##}->{mx:0.##} exp {bexp:0.#} heal {heal} stakes {stakesHit}/{stakesLost} rush {rush}");
                V3Write("cj_boss.tsv", sb);
                KillAllBosses(); CjClearEnemies();
                yield return new WaitForSeconds(0.3f);
            }
        V3Write("cj_boss.tsv", sb);
    }

    // ================================================================ Y: PAY / TRAINING
    IEnumerator Cj2Pay(int[] lvs)
    {
        var sb = new StringBuilder("id\tlv\tkind\tmax_combo\thits\tkills\tdist_from\tdist_to\tsecs\tpays_combo\tpays_hunt\tpays_road\tpays_surv\tmile_paid_exact\texp_paid\tnote\n");
        var ids = new[] { "(none)", "combo_pay", "combo_training", "hunt_pay", "hunt_training", "road_pay", "road_training", "survival_pay", "survival_training" };
        var expProp = typeof(GameManager).GetProperty("Exp");
        foreach (var id in ids)
            foreach (int lv in id == "(none)" ? new[] { 0 } : lvs)
            {
                string kind = id == "(none)" ? "all" : id.Split('_')[0];
                Cj2Set(id, lv);
                CjReflat(); CjClearEnemies();
                yield return CjLand();
                int maxCombo = 0, hits = 0, kills = 0; float d0 = 0f, d1 = 0f, secs = 0f;
                CardRewards.ResetCounters(); CardRewards.QaResetRunState();
                float mx0 = gm.MileExactDbg[3];
                if (kind == "combo" || kind == "all")
                {
                    bool on = true;
                    IEnumerator Track() { while (on) { if (ComboCounterUI.Instance != null) maxCombo = Mathf.Max(maxCombo, ComboCounterUI.Instance.ComboCount); yield return null; } }
                    StartCoroutine(Track());
                    CjAtk A = default;
                    yield return CjAttack(5f, 0f, r => A = r);
                    on = false; hits = A.hits;
                }
                if (kind == "hunt" || kind == "all")
                {
                    for (int i = 0; i < 11; i++)
                    {
                        string res = "";
                        yield return CjKill(r => res = r);
                        if (res.StartsWith("killed")) kills++;
                        expProp.GetSetMethod(true).Invoke(gm, new object[] { 0f });
                    }
                }
                if (kind == "road" || kind == "survival" || kind == "all")
                {
                    CjClearEnemies();
                    var tmz = TerrainManager.Instance;
                    float lx0 = FloatingOrigin.ToLogical(pc.transform.position.x);
                    if (tmz != null) tmz.SetResumeFlatZone(lx0 - 5f, lx0 + 4000f);
                    pc.autoRunEnabled = true;
                    float rs = PlayerController.DebugRunOnlyScale;
                    PlayerController.DebugRunOnlyScale = 2f; // 1km を 18 秒ほどで(払いの判定は MaxDistance の 1km の区切り)
                    CardRewards.QaResetRunState();
                    d0 = gm.MaxDistance; float t0 = Time.time;
                    yield return new WaitForSeconds(31.5f);
                    d1 = gm.MaxDistance; secs = Time.time - t0;
                    PlayerController.DebugRunOnlyScale = rs;
                    CjReflat();
                }
                float mx = gm.MileExactDbg[3] - mx0;
                sb.AppendLine($"{id}\t{lv}\t{kind}\t{maxCombo}\t{hits}\t{kills}\t{d0:0.#}\t{d1:0.#}\t{secs:0.00}\t{CardRewards.ComboPays}\t{CardRewards.HuntPays}\t{CardRewards.RoadPays}\t{CardRewards.SurvivalPays}\t{mx:0.###}\t{CardRewards.ExpPaid:0.#}\tjumps{CardRewards.DistanceJumps}");
                L($"[cardj] Y {id} Lv{lv}: combo {maxCombo} kills {kills} dist {d0:0}->{d1:0} {secs:0.0}s pays c{CardRewards.ComboPays} h{CardRewards.HuntPays} r{CardRewards.RoadPays} s{CardRewards.SurvivalPays} mile {mx:0.##} exp {CardRewards.ExpPaid:0.#}");
                V3Write("cj_pay.tsv", sb);
            }
        V3Write("cj_pay.tsv", sb);
    }

    // ================================================================ Z: 射程・ジャンプ・HP・復活・回復
    // 1 回の前攻撃で、前方 d m に立つダミーへ当たるか
    // 2026-12-04 修正: 1 回目は攻撃の途中/被弾の無敵中に始めて当たり 0 になっていた → HitAudit の R と同じ手順にした
    //  (動きが止まるのを待つ → 同じ位置へ戻す → 置いて 0.08 秒 → 1 回 → 1.1 秒見る)
    Vector3 cj2Home;
    IEnumerator Cj2HitAt(float d, System.Action<bool> result)
    {
        CjClearEnemies();
        yield return HaWaitIdle();
        HaPlace(cj2Home);
        yield return null;
        var dummy = HaSpawn(d);
        yield return new WaitForSeconds(0.08f);
        if (dummy == null) { result(false); yield break; }
        HaEnemyHp.SetValue(dummy, 10000000);
        int hp0 = (int)HaEnemyHp.GetValue(dummy);
        yield return HaFlick(PlayerController.FlickDirection.Forward);
        yield return new WaitForSeconds(1.1f);
        bool hit = dummy != null && (int)HaEnemyHp.GetValue(dummy) < hp0;
        CjClearEnemies();
        result(hit);
    }

    IEnumerator Cj2Body(int[] lvs)
    {
        var sb = new StringBuilder("id\tlv\ttest\trangeMul\treach_m\tjumpMaxJumps\tjump_height\tjumps_used_max\tmaxLives\thearts\thits_to_last_heart\thurt\tphoenix\toverheal\tnote\n");
        int per = CombatScale.HpPerHeart;
        string zOnly = Arg("-cj2Z", ""); // 測り直す時: -cj2Z reach,jump(射程/ジャンプだけ)
        // 射程
        if (zOnly == "" || zOnly.Contains("reach"))
        foreach (var id in new[] { "(none)", "attack_range_up", "long_blade" })
            foreach (int lv in id == "(none)" ? new[] { 0 } : lvs)
            {
                // 2026-12-04 修正: ダミーへ 1 回当てる方法は当たり 0 になった(原因は未確定)→ 敵なしで 1 回攻撃し、出た攻撃の判定(近接の箱)の
                //  横幅と、始めの位置からの前の端を測る(HitAudit の R と同じ取り方)。3 回の最大
                Cj2Set(id, lv); CjReflat(); CjClearEnemies();
                pc.autoRunEnabled = false;
                yield return CjLand();
                // 2026-12-04: 連撃の段(初撃/連撃/締め)で判定の大きさが違い、比がぶれた → 毎回 連撃の窓(1.2 秒)より長く待って「初撃」だけを測り、3 回の中央値
                float wMax = 0f, front = 0f, lunge = 0f; int seen = 0;
                var ws = new List<float>(); var fs = new List<float>();
                for (int k = 0; k < 3; k++)
                {
                    yield return HaWaitIdle();
                    yield return new WaitForSeconds(1.8f);
                    wMax = 0f; front = 0f;
                    Vector3 home = pc.transform.position; float fx = HaFacing();
                    yield return HaFlick(PlayerController.FlickDirection.Forward);
                    float t0 = Time.time;
                    while (Time.time - t0 < 1.1f)
                    {
                        HaActiveAttackCols();
                        foreach (var c in haCols)
                        {
                            if (c.GetComponent<KitProjectile>() != null || c.GetComponent<PlayerBullet>() != null) continue;
                            var b = c.bounds; seen++;
                            wMax = Mathf.Max(wMax, b.size.x);
                            front = Mathf.Max(front, Mathf.Max((b.min.x - home.x) * fx, (b.max.x - home.x) * fx));
                        }
                        yield return null;
                    }
                    lunge = Mathf.Max(lunge, (pc.transform.position.x - home.x) * fx);
                    ws.Add(wMax); fs.Add(front);
                }
                ws.Sort(); fs.Sort(); wMax = ws[1]; front = fs[1];
                sb.AppendLine($"{id}\t{lv}\treach\t{pc.AttackRangeMultiplier:0.###}\t{front:0.000}\t\t\t\t\t\t\t\t\t\twidth={wMax:0.000} lunge={lunge:0.00} frames={seen}");
                pc.autoRunEnabled = true;
                L($"[cardj] Z reach {id} Lv{lv}: x{pc.AttackRangeMultiplier:0.###} front {front:0.000}m width {wMax:0.000} lunge {lunge:0.00} frames {seen}");
                V3Write("cj_body.tsv", sb);
            }
        // ジャンプ(高さ・回数)
        if (zOnly == "" || zOnly.Contains("jump"))
        foreach (var id in new[] { "(none)", "jump_power_up", "heavy_armor", "jump_count_up" })
            foreach (int lv in id == "(none)" ? new[] { 0 } : lvs)
            {
                Cj2Set(id, lv); CjReflat(); CjClearEnemies();
                // 2026-12-04: 走りながらだと地面の高さが変わり、同じ Lv で 1.13/1.25 とぶれた → 立ち止まって 3 回の中央値
                pc.autoRunEnabled = false;
                var hs = new List<float>(); float t = 0f;
                for (int k = 0; k < 3; k++)
                {
                    yield return CjLand();
                    yield return new WaitForSeconds(0.4f);
                    float y0 = pc.transform.position.y, top = y0;
                    yield return Flick(PlayerController.FlickDirection.Up);
                    t = 0f; while (t < 1.6f) { yield return null; t += Time.deltaTime; top = Mathf.Max(top, pc.transform.position.y); if (t > 0.2f && pc.IsGrounded) break; }
                    hs.Add(top - y0);
                }
                hs.Sort(); float height = hs[1];
                pc.autoRunEnabled = true;
                yield return CjLand();
                yield return new WaitForSeconds(0.3f);
                // 回数: 空中で上フリックを続け、使った回数の最大
                int used = 0; float lastUp = -9f; t = 0f;
                while (t < 5f) { yield return null; t += Time.deltaTime; used = Mathf.Max(used, pc.AssistJumpsUsed); if (Time.time - lastUp > 0.2f) { lastUp = Time.time; StartCoroutine(Flick(PlayerController.FlickDirection.Up)); } if (t > 0.5f && pc.IsGrounded) break; }
                int mj = Cj2MaxJumps != null ? (int)Cj2MaxJumps.GetValue(pc) : -1;
                sb.AppendLine($"{id}\t{lv}\tjump\t\t\t{mj}\t{height:0.00}\t{used}\t\t\t\t\t\t\t");
                L($"[cardj] Z jump {id} Lv{lv}: height {height:0.00} maxJumps {mj} used {used}");
                V3Write("cj_body.tsv", sb);
                yield return CjLand();
            }
        // 最大HP(何発で残り1ハートか)・被弾の量
        if (zOnly == "")
        foreach (var id in new[] { "(none)", "heart_up", "heavy_armor" })
            foreach (int lv in id == "(none)" ? new[] { 0 } : lvs)
            {
                Cj2Set(id, lv); CjReflat(); CjClearEnemies();
                SetGod(false);
                V3LivesSet.Invoke(gm, new object[] { gm.maxLives });
                int n = 0;
                while (gm.Lives > per && n < 200) { SetPrivate(pc, "hitInvincibleTimer", 0f); gm.QaResetMapCooldowns(); int l0 = gm.Lives; gm.TryDamagePlayer(false, "Obstacle:QaCardJ", per); if (gm.Lives < l0) n++; else break; }
                V3LivesSet.Invoke(gm, new object[] { gm.maxLives });
                string hurt = CjHurt();
                sb.AppendLine($"{id}\t{lv}\thp\t\t\t\t\t\t{gm.maxLives}\t{gm.maxLives / (float)per:0.##}\t{n}\t{hurt}\t\t\t");
                L($"[cardj] Z hp {id} Lv{lv}: max {gm.maxLives} hits {n} hurt {hurt}");
                V3Write("cj_body.tsv", sb);
                yield return new WaitForSeconds(0.2f);
            }
        // PHOENIX: 倒れる 1 発で復活するか・復活後の HP
        if (zOnly == "")
        foreach (int lv in lvs)
        {
            Cj2Set("phoenix", lv); CjReflat(); CjClearEnemies();
            SetGod(false);
            V3LivesSet.Invoke(gm, new object[] { per });
            SetPrivate(pc, "hitInvincibleTimer", 0f);
            int pr0 = GameManager.PhoenixRevives;
            var r = gm.TryDamagePlayer(true, "EnemyMelee:QaCardJ", per * 3);
            yield return new WaitForSeconds(0.3f);
            string ph = $"{r}:revives+{GameManager.PhoenixRevives - pr0}:hp{gm.Lives}:hearts{gm.Lives / (float)per:0.##}:over{gm.IsGameOver}:inv{Mathf.Max(0f, gm.CardInvincibleUntil - Time.time):0.00}";
            sb.AppendLine($"phoenix\t{lv}\tphoenix\t\t\t\t\t\t{gm.maxLives}\t\t\t\t{ph}\t\t");
            L($"[cardj] Z phoenix Lv{lv}: {ph}");
            V3Write("cj_body.tsv", sb);
            if (gm.IsGameOver) { sb.AppendLine("phoenix\t" + lv + "\tphoenix\t\t\t\t\t\t\t\t\t\t\t\tGAME_OVER_STOP"); V3Write("cj_body.tsv", sb); yield break; }
            V3LivesSet.Invoke(gm, new object[] { gm.maxLives });
            yield return new WaitForSeconds(Mathf.Max(0f, gm.CardInvincibleUntil - Time.time) + 0.1f);
        }
        // OVERHEAL: 満タン近くで 1 ハートの回復(回復の関数そのもの。吸血などの回復はここを通る)
        if (zOnly == "")
        foreach (var id in new[] { "(none)", "overheal" })
            foreach (int lv in id == "(none)" ? new[] { 0 } : lvs)
            {
                Cj2Set(id, lv); CjReflat();
                V3LivesSet.Invoke(gm, new object[] { gm.maxLives - per / 2 });
                int o0 = GameManager.OverhealShields, t0 = pc.TempShieldCount, s0 = pc.ShieldCharges, l0 = gm.Lives;
                gm.CardHeal(per);
                yield return null;
                string oh = $"heal1={gm.HealHearts(1)}h:hp{l0}->{gm.Lives}/{gm.maxLives}:overShields+{GameManager.OverhealShields - o0}:temp{t0}->{pc.TempShieldCount}:shield{s0}->{pc.ShieldCharges}";
                sb.AppendLine($"{id}\t{lv}\toverheal\t\t\t\t\t\t{gm.maxLives}\t\t\t\t\t{oh}\t");
                L($"[cardj] Z overheal {id} Lv{lv}: {oh}");
                V3Write("cj_body.tsv", sb);
            }
        SetGod(false);
        V3Write("cj_body.tsv", sb);
    }

    // ================================================================ K: 条件・発動間隔・効果時間
    IEnumerator Cj2Cond(int[] lvs)
    {
        var sb = new StringBuilder("id\tlv\ttest\tsecs\thits\tvalues\tnote\n");
        // COMBO EDGE: HIT 数ごとの 1 撃(最も多い値)
        foreach (var id in new[] { "(none)", "combo_edge" })
            foreach (int lv in id == "(none)" ? new[] { 0 } : lvs)
            {
                Cj2Set(id, lv); CjReflat(); CjClearEnemies();
                yield return CjLand();
                var by = new SortedDictionary<int, List<int>>();
                var dummy = HaSpawn(1.6f); if (dummy != null) HaEnemyHp.SetValue(dummy, 10000000);
                pc.autoRunEnabled = false;
                int prev = 10000000; float t0 = Time.time, lf = 0f; int hits = 0;
                while (Time.time - t0 < 8f && dummy != null)
                {
                    yield return null;
                    if (Time.time - lf > 0.12f) { lf = Time.time; StartCoroutine(Flick(PlayerController.FlickDirection.Forward)); }
                    if (dummy == null || dummy.IsDying) break;
                    int h = (int)HaEnemyHp.GetValue(dummy);
                    if (h < prev && ComboCounterUI.Instance != null && pc.CurrentSeqTag.ToString() == "Combo")
                    {
                        int c = ComboCounterUI.Instance.ComboCount; int b = c < 4 ? 1 : c < 10 ? 5 : c < 20 ? 10 : 20;
                        if (!by.TryGetValue(b, out var l)) by[b] = l = new List<int>(); l.Add(prev - h); hits++;
                    }
                    prev = h;
                }
                pc.autoRunEnabled = true; CjClearEnemies();
                string vals = string.Join(" ", by.Select(kv => $"combo{kv.Key}+:{Cj2Mode(kv.Value)}x{kv.Value.Count}"));
                sb.AppendLine($"{id}\t{lv}\tcombo_edge\t8\t{hits}\t{vals}\t(連撃の途中の段だけ。初撃/締めは別の倍率なので除く)");
                L($"[cardj] K edge {id} Lv{lv}: {vals}");
                V3Write("cj_k.tsv", sb);
            }
        // DOUBLE ATTACK: 追加の 1 撃の数 / 振りの数
        foreach (var id in new[] { "(none)", "double_attack" })
            foreach (int lv in id == "(none)" ? new[] { 0 } : lvs)
            {
                Cj2Set(id, lv); CjReflat();
                yield return CjLand();
                int d0 = CardProcs.DoubleAttacks;
                CjAtk A = default;
                yield return CjAttack(16f, 0f, r => A = r);
                int dbl = CardProcs.DoubleAttacks - d0, swings = Mathf.Max(1, A.hits - dbl);
                sb.AppendLine($"{id}\t{lv}\tdouble_attack\t16\t{A.hits}\tdouble={dbl} swings~{swings} rate={dbl / (float)swings:0.###}\t(当たった振り 1 回に追加の 1 撃。振りの数 = 当たり - 追加)");
                L($"[cardj] K double {id} Lv{lv}: {dbl}/{swings}");
                V3Write("cj_k.tsv", sb);
            }
        // GLACIER GUARD: 冷え/凍結で Shield が戻る間隔(戻ったら 0 にして次を待つ)
        foreach (int lv in lvs)
        {
            // 2026-12-04 修正: 単独では冷え3回/凍結がまれで間隔が測れなかった → FROST EDGE Lv9・ICE PRISON Lv9 を一緒に持たせ、条件を頻繁に起こす
            V3Reset(); V3Apply("frost_edge", 9); V3Apply("ice_prison", 9); V3Apply("glacier_guard", lv); gm.QaResetMapCooldowns();
            CjReflat(); CjClearEnemies();
            yield return CjLand();
            var shSet = typeof(PlayerController).GetProperty("ShieldCharges").GetSetMethod(true);
            shSet.Invoke(pc, new object[] { 0 });
            var times = new List<float>();
            int g0 = ElementSystem.ExpGuardRestores;
            var dummy = HaSpawn(1.6f); if (dummy != null) HaEnemyHp.SetValue(dummy, 10000000);
            pc.autoRunEnabled = false;
            float t0 = Time.time, lf = 0f, slot = 1.6f;
            float secs = 3.3f * ElementSystem.GlacierGuardInterval(lv) + 4f;
            while (Time.time - t0 < secs)
            {
                yield return null;
                if (Time.time - lf > 0.12f) { lf = Time.time; StartCoroutine(Flick(PlayerController.FlickDirection.Forward)); }
                if (dummy == null || dummy.IsDying) { dummy = HaSpawn(slot); if (dummy != null) HaEnemyHp.SetValue(dummy, 10000000); }
                if (ElementSystem.ExpGuardRestores > g0) { g0 = ElementSystem.ExpGuardRestores; times.Add(Time.time - t0); shSet.Invoke(pc, new object[] { 0 }); }
            }
            pc.autoRunEnabled = true; CjClearEnemies();
            var gaps = new List<float>(); for (int i = 1; i < times.Count; i++) gaps.Add(times[i] - times[i - 1]);
            sb.AppendLine($"glacier_guard\t{lv}\tguard_interval\t{secs:0}\t{times.Count}\trestores@{string.Join(",", times.Select(x => x.ToString("0.0")))} gaps={string.Join(",", gaps.Select(x => x.ToString("0.0")))} min_gap={(gaps.Count > 0 ? gaps.Min() : -1):0.0}\t(戻った Shield はすぐ 0 に戻して次を待つ。条件 = 凍結か冷え3回。手伝い FROST EDGE Lv9 + ICE PRISON Lv9)");
            L($"[cardj] K glacier Lv{lv}: {times.Count} restores gaps {string.Join(",", gaps.Select(x => x.ToString("0.0")))}");
            V3Write("cj_k.tsv", sb);
        }
        // REVENGE ARMOR: 重い 1 発(2 ハート以上)の後の効果時間と、その間の 1 撃
        foreach (int lv in lvs)
        {
            Cj2Set("revenge_armor", lv); CjReflat(); CjClearEnemies();
            yield return CjLand();
            SetGod(false);
            int per = CombatScale.HpPerHeart;
            V3LivesSet.Invoke(gm, new object[] { gm.maxLives });
            SetPrivate(pc, "hitInvincibleTimer", 0f);
            // 2026-12-04 修正: "EnemyMelee:" は距離の帯の調整(DifficultyTuning)で 2 ハート未満になり発動しなかった → 調整の掛からない名前で 2 ハート
            int rv0 = MapCardRules.RevengeTriggers;
            var r = gm.TryDamagePlayer(true, "QaCardJ", 2 * per);
            float t0 = Time.time; bool started = pc.RevengeActive;
            float cs = pc.CardStateCondition();
            // 効果中の 1 撃(本物の攻撃)
            CjAtk A = default;
            V3LivesSet.Invoke(gm, new object[] { gm.maxLives });
            yield return CjAttack(1.5f, 0f, x => A = x);
            float w = 0f; while (pc.RevengeActive && w < 20f) { yield return null; w += Time.deltaTime; }
            float dur = Time.time - t0;
            CjAtk B = default;
            yield return CjAttack(1.5f, 0f, x => B = x);
            float mphA = A.hits > 0 ? (A.dealt - A.weapon - A.element) / (float)A.hits : 0f, mphB = B.hits > 0 ? (B.dealt - B.weapon - B.element) / (float)B.hits : 0f;
            sb.AppendLine($"revenge_armor\t{lv}\trevenge\t{dur:0.00}\t{A.hits}/{B.hits}\thit={r} started={started} triggers+{MapCardRules.RevengeTriggers - rv0} duration={dur:0.00}s per_hit_during={mphA:0.0} after={mphB:0.0} ratio={(mphB > 0 ? mphA / mphB : 0):0.###} cond_code={cs:0.###}\t(効果時間は RevengeActive が切れるまで。1撃の比は効果中/効果後)");
            L($"[cardj] K revenge Lv{lv}: {r} dur {dur:0.00} ratio {(mphB > 0 ? mphA / mphB : 0):0.###}");
            V3Write("cj_k.tsv", sb);
            V3LivesSet.Invoke(gm, new object[] { gm.maxLives });
        }
        SetGod(false);
        V3Write("cj_k.tsv", sb);
    }
}
#endif
