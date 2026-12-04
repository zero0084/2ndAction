using System.Collections.Generic;
using UnityEngine;

// 2026-12-05 マルチの「世界共有カード」(Docs/WorldCards_2026-12-05/01_design.md、マスター決定 2026-12-05)。
//  ・カードの効果を「個人(本人だけ)」と「世界(全員の寄与を合算して共有の世界へ)」と「世界の報酬(強化された敵に付く)」に分ける。
//  ・合算: 項目ごとに「そのカードの 1Lv あたりの値 × Lv」を全員分足す(Lv9 の上限は 1 人のカードだけ。合算は Lv27/72 相当まで伸びる)。
//    1) 各人の寄与はソロの上限で止める(出現 +100% / 行動 +60% / 精鋭 40%)→ 持つ人が 1 人ならソロと同じ値
//    2) 足した後に、マルチの曲線(Knee まではそのまま、超えた分は半分の伸び)と安全上限(Cap)
//  ・報酬の効率: 寄与を来た順(FIFO)に積み、その寄与が実際に世界を強くした割合だけ報酬を付ける。
//    上限に届いて強くならない分は報酬も増えない。後から来た寄与は先の寄与の効率を下げない(既存の報酬は減らない)。
//    ソロの上限を超えた 1 人分の余り(ソロでも報酬は付く)は、その時点の効率(直前の伸び)で付く → 1 人ならソロと同じ
//  このファイルは計算だけ(Unity の状態を読まない。CardDatabase の値だけ)。実行時の状態は Net/WorldEffects.cs
public enum WStat { Hp = 0, Spawn = 1, Action = 2, Elite = 3, BossHp = 4, BossRush = 5, Danger = 6, Sky = 7, Cross = 8 }

public static class WorldCards
{
    public const int StatCount = 9;
    // 通信の並び(NetPlayer.WorldCardsVar の 4bit の位置)。後ろに足すだけ(並べ替えない)
    public static readonly string[] Ids =
    {
        "greed", "more_enemies", "tough_enemies", "fast_enemies", "monster_rush", "elite_enemies", "horde",
        "boss_challenge", "hell_mode", "no_turning_back", "pandemonium",           // 第1段階(0〜10)
        "boss_rush", "danger_bounty", "sky_siege", "crossroads",                   // 第2段階(11〜14)
    };
    public const int Stage1Count = 11;
    public static bool Stage2Enabled = true; // 第2段階の 4 枚(BOSS RUSH / DANGER BOUNTY / SKY SIEGE / CROSSROADS)。2026-12-05 第1段階の報告後に有効化
    public static int CardCount => Stage2Enabled ? Ids.Length : Stage1Count;
    public const int MaxLv = 9;

    static Dictionary<string, int> index;
    public static int IndexOf(string id)
    {
        if (index == null) { index = new Dictionary<string, int>(); for (int i = 0; i < Ids.Length; i++) index[Ids[i]] = i; }
        return id != null && index.TryGetValue(id, out int k) && k < CardCount ? k : -1;
    }
    public static bool IsWorldCard(string id) => IndexOf(id) >= 0;

    // 世界の項目(リスク)になる効果
    public static bool TryStat(EffectType t, out WStat s)
    {
        switch (t)
        {
            case EffectType.EnemyHpMultiplier: s = WStat.Hp; return true;
            case EffectType.EnemySpawnRate: s = WStat.Spawn; return true;
            case EffectType.EnemyActionPct: s = WStat.Action; return true;
            case EffectType.EliteChance: s = WStat.Elite; return true;
            case EffectType.BossHpMultiplier: s = WStat.BossHp; return true;
            case EffectType.BossRushLevel: s = WStat.BossRush; return Stage2Enabled;
            case EffectType.DangerBountyLevel: s = WStat.Danger; return Stage2Enabled;
            case EffectType.SkySiegeLevel: s = WStat.Sky; return Stage2Enabled;
            case EffectType.CrossroadsLevel: s = WStat.Cross; return Stage2Enabled;
        }
        s = WStat.Hp; return false;
    }
    // 世界の報酬になる効果(世界カードに付いている時だけ。個人の MILE/EXP カードは今のまま本人)
    public static bool IsWorldReward(EffectType t) => t == EffectType.MileGainMultiplier || t == EffectType.BossMileGainMultiplier || t == EffectType.KillExpPct || t == EffectType.ExpGain;

    // ---------------------------------------------------------------- 項目ごとの値(試験用の上限。マスター決定 2026-12-05、正式なバランスではない)
    //                                   Hp     Spawn  Action Elite  BossHp BossRush Danger Sky  Cross
    // ソロの上限(1 人の寄与をここで止める。ソロのゲームの上限と同じ。∞ = ソロも上限なし)
    public static readonly float[] SoloCap = { 1e9f, 1.0f, 0.6f, 0.4f, 1e9f, 9f, 9f, 9f, 9f };
    // ここまでは足した値がそのまま効く(ソロで届く範囲を含む)
    public static readonly float[] Knee = { 4.0f, 1.0f, 0.6f, 0.4f, 2.0f, 9f, 9f, 9f, 9f };
    // 安全上限(足した値をこれより上げない)。敵HP ×8 / 出現 ×3.0 / 行動 ×2.0 / 精鋭 60% / ボスHP ×5。第2段階は Lv 換算
    public static readonly float[] Cap = { 7.0f, 2.0f, 1.0f, 0.6f, 4.0f, 18f, 18f, 18f, 18f };
    // 表示の「Lv 換算」の 1Lv(基準のカードの 1Lv あたりの値): 敵HP=TOUGH 15% / 出現=MORE 10% / 行動=FAST 4% / 精鋭=ELITE 4% / ボスHP=BOSS CHALLENGE 10% / 第2段階=Lv
    public static readonly float[] Ref = { 0.15f, 0.10f, 0.04f, 0.04f, 0.10f, 1f, 1f, 1f, 1f };
    public const float OverKneeSlope = 0.5f;

    public static float Curve(int s, float x)
    {
        if (x <= 0f) return 0f;
        float y = x <= Knee[s] ? x : Knee[s] + (x - Knee[s]) * OverKneeSlope;
        return Mathf.Min(y, Cap[s]);
    }
    // 直前の伸び(後ろ向きの傾き。0 の位置は 1)。ソロの上限を超えた余りの報酬の効率に使う
    static float SlopeBefore(int s, float x)
    {
        if (x <= 1e-5f) return 1f;
        const float e = 1e-3f;
        float a = Mathf.Max(0f, x - e);
        return (Curve(s, x) - Curve(s, a)) / (x - a);
    }

    // ---------------------------------------------------------------- 合算(HOST)
    // 1 つの寄与 = ある人の、ある世界カードの Lv が from → to に上がった(来た順に並べる)
    public struct Seg { public int Pn; public int Card; public int From, To; public Seg(int pn, int card, int from, int to) { Pn = pn; Card = card; From = from; To = to; } }

    public sealed class Result
    {
        public readonly float[] Raw = new float[StatCount];   // 足しただけ(ソロの上限も曲線も前)
        public readonly float[] Eff = new float[StatCount];   // 実際に効く量(1 + これ が倍率。精鋭は確率、第2段階は Lv)
        public readonly int[] CardLv = new int[16];           // カードごとの合計 Lv
        public float KillMile, KillExp, BossMile, ExpGain;   // 世界の報酬(MILE/EXP の枠に足す値)
        public float NominalKillMile, NominalBossMile, NominalKillExp, NominalExpGain; // 効率を掛ける前(確認用)
        public int Contributors;                               // 寄与している人の数
        public void Clear()
        {
            System.Array.Clear(Raw, 0, Raw.Length); System.Array.Clear(Eff, 0, Eff.Length); System.Array.Clear(CardLv, 0, CardLv.Length);
            KillMile = KillExp = BossMile = ExpGain = 0f; NominalKillMile = NominalBossMile = NominalKillExp = NominalExpGain = 0f; Contributors = 0;
        }
        public float StatLv(int s) => Raw[s] / Mathf.Max(1e-6f, Ref[s]);
        public float Mul(WStat s) => 1f + Eff[(int)s];
    }

    // 効果の定義(カードの値は CardDatabase から。未読込やカード無しは空)
    static readonly Dictionary<int, CardDefinition> defs = new Dictionary<int, CardDefinition>();
    public static CardDefinition Def(int card)
    {
        if (defs.TryGetValue(card, out var d) && d != null) return d;
        d = card >= 0 && card < Ids.Length ? CardDatabase.FindBaseById(Ids[card]) : null;
        if (d != null) defs[card] = d;
        return d;
    }

    // segs(来た順)から結果を作る。defOverride はテスト用(null なら CardDatabase)
    public static void Compute(List<Seg> segs, Result r, System.Func<int, CardDefinition> defOverride = null)
    {
        r.Clear();
        var perPlayer = new Dictionary<int, float[]>();
        var x = new float[StatCount];
        var rawD = new float[StatCount];
        var capD = new float[StatCount];
        foreach (var g in segs)
        {
            var def = defOverride != null ? defOverride(g.Card) : Def(g.Card);
            if (def == null || def.effects == null || g.To <= g.From) continue;
            if (!perPlayer.TryGetValue(g.Pn, out var mine)) { mine = new float[StatCount]; perPlayer[g.Pn] = mine; }
            System.Array.Clear(rawD, 0, StatCount);
            foreach (var e in def.effects)
                if (TryStat(e.type, out WStat ws)) rawD[(int)ws] += CardRules.Scale(e.scaling, e.value, g.To) - CardRules.Scale(e.scaling, e.value, g.From);
            // リスクの積み(1 人の寄与はソロの上限で止める → 合算 → 曲線)
            float wSum = 0f, effW = 0f;
            for (int s = 0; s < StatCount; s++)
            {
                float d = rawD[s];
                if (d <= 0f) { capD[s] = 0f; continue; }
                float before = Mathf.Min(mine[s], SoloCap[s]);
                mine[s] += d;
                float after = Mathf.Min(mine[s], SoloCap[s]);
                float cd = after - before;
                capD[s] = cd;
                float eff = cd > 1e-6f ? (Curve(s, x[s] + cd) - Curve(s, x[s])) / cd : SlopeBefore(s, x[s]);
                // ソロの上限で一部が止まった時: 入った分は曲線の効率、止まった余りは直前の効率(1 人ならソロと同じ 1)
                if (cd > 1e-6f && cd < d - 1e-6f) eff = (eff * cd + SlopeBefore(s, x[s] + cd) * (d - cd)) / d;
                x[s] += cd;
                r.Raw[s] += d;
                float w = d / Mathf.Max(1e-6f, Ref[s]);
                wSum += w; effW += w * eff;
            }
            float segEff = wSum > 1e-6f ? effW / wSum : 1f; // リスクの無いカード(あり得ない)は 1
            foreach (var e in def.effects)
            {
                if (!IsWorldReward(e.type)) continue;
                float v = CardRules.Scale(e.scaling, e.value, g.To) - CardRules.Scale(e.scaling, e.value, g.From);
                switch (e.type)
                {
                    case EffectType.MileGainMultiplier: r.NominalKillMile += v; r.KillMile += v * segEff; break;
                    case EffectType.BossMileGainMultiplier: r.NominalBossMile += v; r.BossMile += v * segEff; break;
                    case EffectType.KillExpPct: r.NominalKillExp += v; r.KillExp += v * segEff; break;
                    case EffectType.ExpGain: r.NominalExpGain += v; r.ExpGain += v * segEff; break;
                }
            }
            if (g.Card >= 0 && g.Card < r.CardLv.Length) r.CardLv[g.Card] += g.To - g.From;
        }
        for (int s = 0; s < StatCount; s++) r.Eff[s] = Curve(s, x[s]);
        foreach (var kv in perPlayer) { bool any = false; foreach (float v in kv.Value) if (v > 0f) any = true; if (any) r.Contributors++; }
    }
}
