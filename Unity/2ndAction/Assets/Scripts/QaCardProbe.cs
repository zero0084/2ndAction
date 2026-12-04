#if UNITY_EDITOR || DEVELOPMENT_BUILD
// 開発版だけ(製品版には入らない)。2026-12-05 依頼J: カードの実測の部品(1人用 QaSweep -qaCardJ と マルチ NetAutoTest -netAutoCardJ で共通)
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

public static class QaCardProbe
{
    public static Dictionary<string, float> Snap(GameManager gm, PlayerController pc)
    {
        var T = gm.Card;
        var d = new Dictionary<string, float>
        {
            ["atkA"] = pc.CardAttackFactor - 1f,
            ["air"] = T.Get(EffectType.AirPct), ["ground"] = T.Get(EffectType.GroundPct), ["first"] = T.Get(EffectType.FirstPct), ["combo"] = T.Get(EffectType.ComboPct),
            ["fin"] = T.Get(EffectType.FinisherPct), ["boss"] = T.Get(EffectType.BossPct), ["mob"] = T.Get(EffectType.MobPct), ["antiair"] = T.Get(EffectType.AntiAirPct),
            ["down"] = T.Get(EffectType.DownPct), ["fullhp"] = T.Get(EffectType.FullHpPct), ["low50"] = T.Get(EffectType.LowHp50Pct), ["low25"] = T.Get(EffectType.LowHp25Pct),
            ["kmhCap"] = GameManager.SpeedKmh(pc.runSpeed * pc.MaxSpeedRatio), ["jump"] = pc.CardJumpFactor, ["jumps"] = pc.maxJumps, ["mageAlt"] = pc.MageExtraAltitudeLevels,
            ["tempo"] = 1f / Mathf.Max(0.01f, pc.AttackSpeedMultiplier), ["mainTempo"] = 1f / Mathf.Max(0.01f, pc.MainAttackSpeedMultiplier),
            ["range"] = pc.CardRangeFactor, ["projRange"] = PlayerController.ProjectileTravelFactor,
            ["hearts"] = gm.maxLives / (float)CombatScale.HpPerHeart, ["sealed"] = gm.SealedHearts, ["shield"] = pc.ShieldCapacity, ["shieldRe"] = pc.ShieldRechargeSeconds,
            ["exp"] = gm.ExpMultDistance, ["expKillMul"] = gm.ExpMultKill, ["expDist"] = T.Get(EffectType.DistanceExpPct), ["expKill"] = T.Get(EffectType.KillExpPct),
            ["mile"] = gm.MileGainMultiplier, ["bossMile"] = gm.BossMileGainMultiplier, ["treasure"] = T.Get(EffectType.TreasureMilePct), ["distMile"] = T.Get(EffectType.DistanceMilePct),
            ["spawn"] = gm.EnemySpawnRateMultiplier, ["enemyHp"] = gm.EnemyHpMultiplier, ["bossHp"] = gm.BossHpMultiplier, ["action"] = ChallengeSystem.EnemyActionScale, ["elite"] = ChallengeSystem.EliteChance,
            ["steal"] = T.Get(EffectType.LifestealChance), ["steal25"] = T.Get(EffectType.LowHp25LifestealChance), ["heal"] = gm.HealHearts(1), ["dbl"] = T.Get(EffectType.DoubleAttackChance),
            ["phoenix"] = gm.PhoenixCharges, ["phoenixHp"] = T.Get(EffectType.PhoenixLevel),
            ["edge"] = T.Get(EffectType.ComboEdgePct), ["airDom"] = T.Get(EffectType.AirDominionPct), ["momentum"] = T.Get(EffectType.MomentumPct),
            ["overdrive"] = T.Get(EffectType.OverdrivePct), ["odAS"] = T.Get(EffectType.OverdriveAttackSpeedPct), ["lowAS"] = T.Get(EffectType.LowHpAttackSpeedPct), ["sealedPct"] = T.Get(EffectType.SealedHeartPct),
            ["hurtInv"] = T.Get(EffectType.HurtInvincibleSeconds), ["kbReduce"] = T.Get(EffectType.HurtKnockbackReduce),
        };
        // 挙動のカードは Lv(EffectType の合計)をそのまま
        foreach (EffectType t in System.Enum.GetValues(typeof(EffectType)))
            if (CardEffectFormat.IsBehaviorLevel(t) || ElementStats.IsElementEffect(t) || t >= EffectType.BurnPowerPct) d["fx." + t] = T.Get(t);
        return d;
    }


    static readonly System.Type[] CounterTypes = { typeof(CardProcs), typeof(CardWeapons), typeof(ElementSystem), typeof(CardShot), typeof(CardDefense), typeof(NetCardProxy) };

    // 静的な数(発動の回数など)を全部控える → 差を取る
    public static Dictionary<string, double> Counters()
    {
        var d = new Dictionary<string, double>();
        foreach (var t in CounterTypes)
        {
            foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (f.IsLiteral) continue;
                object v = f.GetValue(null);
                if (v is int i) d[t.Name + "." + f.Name] = i;
                else if (v is long l) d[t.Name + "." + f.Name] = l;
                else if (v is IDictionary<string, long> dl) foreach (var kv in dl) d[t.Name + "." + f.Name + "[" + kv.Key + "]"] = kv.Value;
                else if (v is IDictionary<string, int> di) foreach (var kv in di) d[t.Name + "." + f.Name + "[" + kv.Key + "]"] = kv.Value;
            }
            foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Static))
            {
                if (!p.CanRead || p.GetIndexParameters().Length > 0) continue;
                if (p.PropertyType != typeof(int) && p.PropertyType != typeof(long)) continue;
                try { d[t.Name + "." + p.Name] = System.Convert.ToDouble(p.GetValue(null)); } catch { }
            }
        }
        return d;
    }

    public static string CounterDiff(Dictionary<string, double> a, Dictionary<string, double> b)
    {
        var parts = new List<string>();
        foreach (var kv in b)
        {
            a.TryGetValue(kv.Key, out double x);
            if (System.Math.Abs(kv.Value - x) > 0.5) parts.Add($"{kv.Key}=+{kv.Value - x:0}");
        }
        return string.Join(" ", parts);
    }

    public static long WeaponDamage() { long s = 0; foreach (var kv in CardWeapons.DamageBy) s += kv.Value; return s; }

    static string Fmt(float v) => Mathf.Approximately(v, Mathf.Round(v)) ? Mathf.RoundToInt(v).ToString() : v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
    public static string Diff(Dictionary<string, float> a, Dictionary<string, float> b)
    {
        var parts = new List<string>();
        foreach (var kv in b) if (!a.TryGetValue(kv.Key, out float x) || Mathf.Abs(x - kv.Value) > 1e-4f) parts.Add($"{kv.Key}={Fmt(kv.Value)}");
        return string.Join(" ", parts);
    }

    // キャラの基本値へ(カードLv/封印/復活/Shield も外れる)= QaSweep.V3Reset と同じ
    static readonly MethodInfo BaseStats = typeof(GameManager).GetMethod("ApplyCharacterBaseStats", BindingFlags.NonPublic | BindingFlags.Instance);
    static readonly MethodInfo LivesSet = typeof(GameManager).GetProperty("Lives").GetSetMethod(true);
    public static void Reset(GameManager gm)
    {
        var def = CharacterDatabase.FindById(gm.ActiveRunCharacterId);
        BaseStats.Invoke(gm, new object[] { def });
        LivesSet.Invoke(gm, new object[] { gm.maxLives });
        ElementSystem.ResetCounters(); CardProcs.ResetCounters();
    }
    public static void SetLives(GameManager gm, int v) => LivesSet.Invoke(gm, new object[] { v });
}
#endif
