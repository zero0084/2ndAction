#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEngine;

// 2026-12-01 ラスダンのランの MILE ×2(全経路で 1 回だけ)と、敵の攻撃 ×1.1 の確認。
//   -qaLdReward <dir> [-lrChar swordsman]
//  M … 各経路(雑魚/BONUS・WANTED/ボス/カードの固定報酬/距離)の倍率がちょうど ×2(カード等の補正は 1 回だけ、その後に ×2)
//  B … 30km の関門の本物のボスを倒す: 25〜85km の旧 ×2 と重ならない(×4 にならない)
//  D … 敵の攻撃 10→11 / 20→22 / 30→33、三姉妹/弾も。落下/障害物/天井の針は変わらない。血の盾は元のハートの数で消え、残りにだけ ×1.1
//  T … 持ち帰り予定(HUD)= RESULT のラン MILE = 財布に入った額(帰還)
//  W … 荒野街道では MILE ×1・ダメージの倍率なし
public partial class QaSweep
{
    IEnumerator LdRewardMode()
    {
        Application.targetFrameRate = 60;
        HookBossLogs();
        var snapSave = SaveSystem.Capture();
        string ch = Arg("-lrChar", "swordsman");
        var livesProp = typeof(GameManager).GetProperty("Lives");
        var bloodProp = typeof(GameManager).GetProperty("BloodShieldHearts");

        // ---------------- ラスダン ----------------
        L("== last dungeon ==");
        yield return BeginRun(ch, BossManager.LastStageId);
        stopKeepAlive = true;
        float mul = gm.LastDungeonMileMul;
        L($"[M] LastDungeonMileMul={mul} enemyAttackMul={LastDungeonDamage.Mul} MileGain={gm.MileGainMultiplier} BossMileGain={gm.BossMileGainMultiplier} FE={FinalEvolution.MileMul} horizon={CardRewards.HorizonMileMul(gm)}");
        Check(Mathf.Approximately(mul, 2f), $"M: the last dungeon run MILE multiplier is x2 ({mul})");
        float common = FinalEvolution.MileMul * CardRewards.HorizonMileMul(gm);
        // 同じ報酬を「ラスダンの倍率 1」と「本来の倍率」で 1 回ずつ足し、正確な値(端数込み)の比を見る(カード等の補正に左右されない)
        var tn = LastDungeonBossTuning.I; float keepMul = tn.runMileMul;
        float Pair(int ch, System.Action grant)
        {
            tn.runMileMul = 1f; float a0 = gm.MileExactDbg[ch]; grant(); float one = gm.MileExactDbg[ch] - a0;
            tn.runMileMul = keepMul; float a1 = gm.MileExactDbg[ch]; grant(); float two = gm.MileExactDbg[ch] - a1;
            return one > 0f ? two / one : -1f;
        }
        float re = Pair(1, () => gm.RegisterEnemyKill(10f, 1f, false));
        int gotB = 0; float rb = Pair(3, () => gotB += gm.AddRunBonusMile(100));
        float rs = Pair(2, () => gm.RegisterBossDefeat(100f, 0.2f, false));
        float rc = Pair(3, () => gm.AddCardRewardMile(50f));
        yield return new WaitForSecondsRealtime(3f);
        float rd = gm.DistanceMileBase > 0.01f ? gm.DistanceMileExact / gm.DistanceMileBase : -1f;
        L($"[M] ratio (x{keepMul} / x1): enemy {re:F3} bonus {rb:F3} (+{gotB}) boss {rs:F3} card {rc:F3} distance {rd:F3} (exact {gm.DistanceMileExact:F2} / base {gm.DistanceMileBase:F2})");
        Check(Mathf.Abs(re - 2f) < 0.01f, $"M: enemy kill MILE x2 once ({re:F3})");
        Check(Mathf.Abs(rb - 2f) < 0.01f, $"M: BONUS/WANTED MILE x2 once ({rb:F3})");
        Check(Mathf.Abs(rs - 2f) < 0.01f, $"M: boss MILE x2 once ({rs:F3})");
        Check(Mathf.Abs(rc - 2f) < 0.01f, $"M: card fixed-reward MILE x2 once ({rc:F3})");
        Check(rd < 0f || Mathf.Abs(rd - 2f) < 0.01f, $"M: distance MILE x2 once ({rd:F3})");

        // ---- T: 持ち帰り予定 = RESULT = 財布
        yield return new WaitForSecondsRealtime(0.5f);
        int takeHome = gm.TakeHomeMile, wallet0 = gm.TotalOwnedMile;
        L($"[T] before return: take-home (HUD) {takeHome} = dist {gm.RunDistanceMile}(now {gm.TakeHomeMile - gm.RunEnemyMile - gm.RunBossMile - gm.RunBonusMile - gm.RunRingMile}) enemy {gm.RunEnemyMile} boss {gm.RunBossMile} bonus {gm.RunBonusMile} ring {gm.RunRingMile}");
        gm.Win();
        yield return new WaitForSecondsRealtime(1.5f);
        int paid = gm.TotalOwnedMile - wallet0;
        L($"[T] after return: RunMile (RESULT) {gm.RunMile} wallet +{paid}");
        Check(paid == gm.RunMile && Mathf.Abs(gm.RunMile - takeHome) <= 1, $"T: take-home (HUD {takeHome}) = RESULT ({gm.RunMile}) = wallet (+{paid})");
        yield return EndRun();

        // ---------------- ラスダン(2本目、ワープあり = 記録対象外) ----------------
        yield return BeginRun(ch, BossManager.LastStageId);
        stopKeepAlive = true;

        // ---- B: 30km の本物のボス(旧: 25〜85km だけ ×2 → 今は全体 ×2 のみ)
        stopKeepAlive = false; StartCoroutine(KeepAlive());
        SetGod(true);
        WarpTo(29940f);
        yield return WaitBossSpawn(40f);
        yield return new WaitForSecondsRealtime(1.0f);
        float baseSum = WildAlive().Sum(b => (float)b.mileReward) + DragonsAlive().Sum(d => (float)d.mileReward)
            + FindObjectsByType<MajinController>(FindObjectsSortMode.None).Where(m => !m.IsDead).Sum(m => (float)m.mileReward);
        string names = string.Join("+", WildAlive().Select(b => b.name));
        float bx0 = gm.MileExactDbg[2], bb0 = gm.MileBaseDbg[2]; int bossMile0 = gm.RunBossMile;
        for (int i = 0; i < 20 && Bm.IsBossPhase; i++) { KillAllBosses(); yield return new WaitForSecondsRealtime(0.5f); }
        yield return WaitPhaseEnd(30f);
        float baseGot = gm.MileBaseDbg[2] - bb0, exactGot = gm.MileExactDbg[2] - bx0;
        float rboss = baseGot > 0f ? exactGot / (baseGot * gm.BossMileGainMultiplier * common) : -1f;
        L($"[B] 30km gate {names}: spawned base {baseSum:F0}, credited base {baseGot:F0} exact {exactGot:F1} (+{gm.RunBossMile - bossMile0} MILE) ratio {rboss:F3} gate={Bm.CurrentGateIndex}");
        Check(baseGot > 0f && Mathf.Abs(baseGot - baseSum) < 1f, $"B: the 30km boss base MILE is the normal value (credited {baseGot:F0} = spawned {baseSum:F0}, no gate x2 baked in)");
        Check(Mathf.Abs(rboss - 2f) < 0.01f, $"B: the 30km boss MILE is x2 in total, not x4 ({rboss:F3})");
        SetGod(false);

        // ---- D: 敵の攻撃
        stopKeepAlive = true;
        yield return null;
        int Hit(string reason, int amount)
        {
            for (int t = 0; t < 6; t++)
            {
                livesProp.SetValue(gm, gm.maxLives - 1); // 満タンの一撃の保護に掛からないように
                int before = gm.Lives;
                var r = gm.TryDamagePlayer(true, reason, amount);
                if (gm.LastDamageShielded) continue; // SHIELD のカードで消えた時はもう一度
                return before - gm.Lives;
            }
            return -1;
        }
        // 同じ被弾を「倍率 1」と「本来の倍率」で 1 回ずつ受けて比べる(高速時の事故(AccidentDamage)など既存の決まりで 10 → 20 になる分は、倍率 1 の側にも入る)
        var cases = new (string reason, int amount, bool enemy)[]
        {
            ("HPZero:Enemy:Enemy", 10, true), ("HPZero:EnemyMelee:SlashHitbox", 10, true), ("HPZero:BossCombatPart:Hitbox_Laser", 30, true),
            ("HPZero:BossProjectile:BossProjectile", 20, true), ("HPZero:ReaperBite:", 20, true), ("HPZero:ReaperBullet:Second/Breakable", 10, true),
            ("HPZero:SkyStrike:Bolt", 10, true), ("HPZero:Fireball:Fireball", 10, true), ("NetEnemyMelee#12", 10, true), ("HPZero:CaveBoss:Scorpion", 13, true),
            ("DeathY", 10, false), ("HPZero:Obstacle:Rock", 10, false), ("HPZero:CeilingSpike:", 10, false), ("HPZero:TerrainWall:", 10, false),
        };
        int bad = 0; var sb = new System.Text.StringBuilder();
        foreach (var c in cases)
        {
            LastDungeonDamage.DevMulOverride = 1f; int one = Hit(c.reason, c.amount);
            LastDungeonDamage.DevMulOverride = -1f; int got = Hit(c.reason, c.amount);
            int want = c.enemy ? Mathf.Max(1, Mathf.RoundToInt(one * LastDungeonDamage.Mul)) : one;
            sb.Append($" {c.reason.Replace("HPZero:", "")}:{c.amount}->{one}->{got}");
            if (got != want || one <= 0) { bad++; L($"[D] MISMATCH {c.reason} {c.amount}: x1 {one} -> {got} (want {want})"); }
            if (c.enemy && got > Mathf.CeilToInt(one * 1.2f)) { bad++; L($"[D] TOO BIG {c.reason}: {one} -> {got}"); }
        }
        L($"[D] (amount->x1->x{LastDungeonDamage.Mul}){sb}");
        Check(bad == 0, $"D: enemy attacks x1.1 on the final HP points once (x1 -> x1.1, rounded), falls/obstacles/walls/spikes unchanged ({bad} mismatches)");
        // 血の盾: 元のハートの数で消え、残りにだけ ×1.1
        bloodProp.GetSetMethod(true).Invoke(gm, new object[] { 3 });
        int g1 = Hit("HPZero:EnemyMelee:SlashHitbox", 10); int left1 = gm.BloodShieldHearts;
        bloodProp.GetSetMethod(true).Invoke(gm, new object[] { 1 });
        int g2 = Hit("HPZero:BossCombatPart:Hitbox_Claw", 20); int left2 = gm.BloodShieldHearts;
        bloodProp.GetSetMethod(true).Invoke(gm, new object[] { 0 });
        L($"[D] blood shield 3 + enemy 10 -> damage {g1}, shield left {left1} / shield 1 + boss 20 -> damage {g2}, shield left {left2}");
        Check(g1 == 0 && left1 == 2, $"D: a 10 hit uses ONE blood-shield heart (not two) ({g1}, left {left1})");
        Check(g2 == 11 && left2 == 0, $"D: shield 1 vs a 20 hit -> the remaining 10 becomes 11 ({g2}, left {left2})");
        livesProp.SetValue(gm, gm.maxLives);
        yield return EndRun();

        // ---------------- 荒野街道(対象外) ----------------
        L("== wasteland ==");
        yield return BeginRun(ch, "wasteland_road");
        stopKeepAlive = true;
        float wm = gm.LastDungeonMileMul, wd = LastDungeonDamage.Mul;
        float wb = gm.MileBaseDbg[1], we0 = gm.MileExactDbg[1]; gm.RegisterEnemyKill(10f, 1f, false);
        float wre = (gm.MileExactDbg[1] - we0) / Mathf.Max(0.001f, 10f * gm.MileGainMultiplier * FinalEvolution.MileMul * CardRewards.HorizonMileMul(gm));
        int ap0 = LastDungeonDamage.Applied; Hit("HPZero:Enemy:Enemy", 10);
        L($"[W] wasteland: mile mul {wm} enemy ratio {wre:F3} damage mul {wd} applied +{LastDungeonDamage.Applied - ap0}");
        Check(Mathf.Approximately(wm, 1f) && Mathf.Abs(wre - 1f) < 0.01f && Mathf.Approximately(wd, 1f) && LastDungeonDamage.Applied == ap0, "W: normal maps keep MILE x1 and enemy damage unchanged");
        livesProp.SetValue(gm, gm.maxLives);
        yield return EndRun();

        SaveSystem.Restore(snapSave); CardInventory.ReloadFromPrefs(); RunCheckpoint.Reload();
        L("[ldreward] test machine save restored");
    }
}
#endif
