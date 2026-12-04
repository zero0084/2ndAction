using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

// 2026-12-05 マルチの「世界共有カード」の実行時の状態(計算は Cards/WorldCards.cs、設計は Docs/WorldCards_2026-12-05/01_design.md)。
//  ・ソロ: 今までと同じ値(GameManager / カードの合計)を返すだけ。何も変えない。
//  ・マルチの HOST: 全員の世界カードの Lv(NetPlayer.WorldCardsVar)を来た順に積み、合算 → 曲線 → 安全上限。
//    値が変わってから ApplyDelay 秒後に効かせる(目の前にいきなり強い敵が湧かないように)。結果を HOST の NetPlayer.WorldStateVar で全員へ。
//    数に入れる人: 生存 / 協力のダウン。外す人: 対戦の脱落 / 切断 / 脱出(一度外れたら戻さない)。
//    JOIN の Lv の申告は HOST が確かめる: 0〜9 / ランの始め・カード選択・ボス撃破の直後の増加はすぐ受け付け、
//    それ以外の増加は 1 Lv ずつ間を空けて受け付ける(任意の Lv をいきなり申告しても世界が一気に変わらない)
//  ・敵/ボスは出た時の世界の報酬を持つ(Stamp)。HP と報酬は出た後に変えない。
//  ・MONSTER RUSH の獲得 EXP(世界の EXP)は、HOST が通常の出現を進めている間(ボス戦・安全区間・BONUS などで止まっていない間)だけ全員に掛かる。
public struct WorldNet : INetworkSerializable, IEquatable<WorldNet>
{
    public ushort Seq;
    public byte Gate, Contributors;
    public float E0, E1, E2, E3, E4, E5, E6, E7, E8;   // 実効(WorldCards.Result.Eff)
    public float KillMile, KillExp, BossMile, ExpGain;  // 世界の報酬
    public ulong LvA, LvB;                              // カードごとの合計 Lv(8bit × 16)
    public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
    {
        s.SerializeValue(ref Seq); s.SerializeValue(ref Gate); s.SerializeValue(ref Contributors);
        s.SerializeValue(ref E0); s.SerializeValue(ref E1); s.SerializeValue(ref E2); s.SerializeValue(ref E3); s.SerializeValue(ref E4);
        s.SerializeValue(ref E5); s.SerializeValue(ref E6); s.SerializeValue(ref E7); s.SerializeValue(ref E8);
        s.SerializeValue(ref KillMile); s.SerializeValue(ref KillExp); s.SerializeValue(ref BossMile); s.SerializeValue(ref ExpGain);
        s.SerializeValue(ref LvA); s.SerializeValue(ref LvB);
    }
    public bool Equals(WorldNet o) => Seq == o.Seq && Gate == o.Gate && Contributors == o.Contributors && LvA == o.LvA && LvB == o.LvB
        && E0 == o.E0 && E1 == o.E1 && E2 == o.E2 && E3 == o.E3 && E4 == o.E4 && E5 == o.E5 && E6 == o.E6 && E7 == o.E7 && E8 == o.E8
        && KillMile == o.KillMile && KillExp == o.KillExp && BossMile == o.BossMile && ExpGain == o.ExpGain;
    public override bool Equals(object obj) => obj is WorldNet o && Equals(o);
    public override int GetHashCode() => Seq ^ (int)LvA;
    public float GetE(int s) { switch (s) { case 0: return E0; case 1: return E1; case 2: return E2; case 3: return E3; case 4: return E4; case 5: return E5; case 6: return E6; case 7: return E7; default: return E8; } }
    public void SetE(int s, float v) { switch (s) { case 0: E0 = v; break; case 1: E1 = v; break; case 2: E2 = v; break; case 3: E3 = v; break; case 4: E4 = v; break; case 5: E5 = v; break; case 6: E6 = v; break; case 7: E7 = v; break; default: E8 = v; break; } }
    public int CardLv(int i) => i < 8 ? (int)((LvA >> (i * 8)) & 0xFF) : (int)((LvB >> ((i - 8) * 8)) & 0xFF);
}

public static class WorldEffects
{
    public static float ApplyDelay = 0.75f;          // 値が変わってから効くまで(秒)
    public static float StartWindow = 30f;           // ランの始め(キャラカード・疾走の自動取得)の増加はすぐ受け付ける(秒)
    public static float ChoiceWindow = 3f;           // カード選択の最中/閉じてからこの秒数の増加はすぐ受け付ける
    public static float BossWindow = 12f;            // ボス撃破からこの秒数(ボスの報酬の自動取得)
    public static int MaxLvPerEvent = 9;             // 確かめられた 1 回の出来事で受け付ける増加の合計 Lv
    public static float UnverifiedGap = 8f;          // 確かめられない増加は 1 Lv ずつ、この秒数を空けて

    static GameManager GM => GameManager.Instance;
    public static bool Mp => NetRunLauncher.IsMultiplayerRun && NetMatch.Active;
    static bool Host => NetCombat.Authority;

    // ================================================================ 読む値(ソロは今までと同じ)
    static readonly WorldCards.Result cur = new WorldCards.Result();   // 今効いている値(HOST = 自分の合算 / JOIN = HOST から)
    public static WorldCards.Result Current => cur;
    public static bool GateOpen { get; private set; } = true;
    public static float Eff(WStat s) => cur.Eff[(int)s];

    public static float EnemyHpMul => Mp ? cur.Mul(WStat.Hp) : GM != null ? GM.EnemyHpMultiplier : 1f;
    public static float BossHpMul => Mp ? cur.Mul(WStat.BossHp) : GM != null ? GM.BossHpMultiplier : 1f;
    public static float SpawnMul => Mp ? cur.Mul(WStat.Spawn) : GM != null ? GM.EnemySpawnRateMultiplier : 1f;
    // EncounterDirector の出現頻度の上限(ソロは今の上限 ×2.0 のまま、マルチは安全上限 ×3.0)
    public static float SpawnMaxFrequency(float soloMax) => Mp ? 1f + WorldCards.Cap[(int)WStat.Spawn] : soloMax;
    // 世界の Lv の項目(第2段階)。ソロはカードの合計のまま
    public static float LevelOf(EffectType t, float soloValue)
    {
        if (!Mp || !WorldCards.TryStat(t, out WStat s)) return soloValue;
        return cur.Eff[(int)s];
    }
    // 世界の獲得 EXP(MONSTER RUSH)。通常の出現が進んでいる間だけ
    public static float ExpGainNow => Mp && GateOpen ? cur.ExpGain : 0f;

    // ================================================================ 敵/ボスに付ける世界の報酬(出た時の値)
    public struct Stamp { public float Mile, Exp, BossMile; public bool Any => Mile > 0f || Exp > 0f || BossMile > 0f; }
    public static Stamp CurrentStamp() => Mp && Host ? new Stamp { Mile = cur.KillMile, Exp = cur.KillExp, BossMile = cur.BossMile } : default;
    static readonly Dictionary<UnityEngine.Object, Stamp> bossStamps = new Dictionary<UnityEngine.Object, Stamp>();
    public static void StampBoss(Component boss) { if (boss != null && Mp && Host) bossStamps[boss] = CurrentStamp(); }
    public static Stamp StampOf(Component boss) => boss != null && bossStamps.TryGetValue(boss, out var s) ? s : default;
    public static int Stamped, StampedBosses; // 確認用

    // ================================================================ ランの始め/毎フレーム
    static int runSeedBound;
    public static void ResetRun()
    {
        segs.Clear(); tracks.Clear(); bossStamps.Clear(); cur.Clear(); pending = null; pendingAt = 0f;
        GateOpen = true; seq = 0; runStartReal = Time.realtimeSinceStartup; lastBossDefeatReal = -999f;
        Stamped = StampedBosses = Recomputes = Rejected = Deferred = Verified = Removed = 0;
        lastSyncSeq = -1;
        runSeedBound = NetRunLauncher.ActiveRunSeed;
    }
    public static void NoteBossDefeated() { lastBossDefeatReal = Time.realtimeSinceStartup; }

    // GameManager.Update(ラン中)から
    public static void Tick()
    {
        if (!Mp) return;
        if (runSeedBound != NetRunLauncher.ActiveRunSeed) ResetRun();
        if (Host) HostTick(); else ReadFromHost();
    }

    // ================================================================ HOST: 合算
    sealed class Track { public int[] Acc = new int[16]; public bool Excluded; public float NextUnverified; public float EventBudgetUntil; public int EventBudget; }
    static readonly Dictionary<int, Track> tracks = new Dictionary<int, Track>();
    static readonly List<WorldCards.Seg> segs = new List<WorldCards.Seg>();
    static WorldCards.Result pending; static float pendingAt;
    static ushort seq; static int lastSyncSeq = -1;
    static float runStartReal, lastBossDefeatReal = -999f;
    public static int Recomputes, Rejected, Deferred, Verified, Removed; // 確認用

    public static ulong Pack(GameManager gm)
    {
        if (gm == null) return 0;
        ulong v = 0;
        for (int i = 0; i < WorldCards.CardCount; i++)
        {
            int lv = Mathf.Clamp(gm.CardLevel(WorldCards.Ids[i]), 0, WorldCards.MaxLv);
            v |= (ulong)lv << (i * 4);
        }
        return v;
    }
    static int Unpack(ulong v, int i) => (int)((v >> (i * 4)) & 0xF);

    static bool Counts(int pn)
    {
        var r = NetMatch.Get(pn);
        if (r == null) return true; // まだ表に無い(ランの始め): 数に入れる
        return r.State == NetMatch.PState.Alive || r.State == NetMatch.PState.Down;
    }

    static void HostTick()
    {
        bool dirty = false;
        float now = Time.realtimeSinceStartup;
        // 2026-12-05: 切断した人は NetPlayer が消えるので、下の NetPlayer の巡回では外せなかった(試験 wc_c3 で切断した P3 が合算に残った)。
        //  記録(NetMatch)の状態で先に外す。切断 = Out / 対戦の脱落 = Eliminated / 脱出 = Escaped。一度外したら戻さない(再接続しても)
        excludeTmp.Clear();
        foreach (var kv in tracks) if (!kv.Value.Excluded && !Counts(kv.Key)) excludeTmp.Add(kv.Key);
        foreach (int pn in excludeTmp) { Exclude(pn, tracks[pn]); dirty = true; }
        foreach (var p in NetPlayer.All)
        {
            if (p == null || !p.IsSpawned) continue;
            int pn = p.PlayerNumber;
            if (pn <= 0) continue;
            if (p.RunSeed.Value != NetRunLauncher.ActiveRunSeed && p.OwnerClientId != 0) continue; // このランに居ない
            if (!tracks.TryGetValue(pn, out var t)) { t = new Track(); tracks[pn] = t; }
            if (t.Excluded) continue;
            if (!Counts(pn)) { Exclude(pn, t); dirty = true; continue; }
            ulong claim = p.OwnerClientId == 0 ? Pack(GM) : p.WorldCardsVar.Value; // HOST 自身は自分のカード
            bool self = p.OwnerClientId == 0;
            for (int i = 0; i < WorldCards.CardCount; i++)
            {
                int want = Mathf.Clamp(Unpack(claim, i), 0, WorldCards.MaxLv);
                int have = t.Acc[i];
                if (want == have) continue;
                if (want < have) { Lower(pn, i, want); t.Acc[i] = want; dirty = true; continue; }
                int add = AcceptIncrease(pn, t, want - have, self, now);
                if (add <= 0) continue;
                segs.Add(new WorldCards.Seg(pn, i, have, have + add));
                t.Acc[i] = have + add; dirty = true;
                Debug.Log($"[World] seg P{pn} {WorldCards.Ids[i]} {have}->{have + add} claim={want} why={lastWhy} rt={now:0.00}");
            }
        }
        // 自分(HOST)のゲートの状態(MONSTER RUSH の世界の EXP)
        bool gate = EncounterDirector.SpawningOpen;
        if (gate != GateOpen) { GateOpen = gate; WriteSync(); }
        if (dirty)
        {
            pending = new WorldCards.Result();
            WorldCards.Compute(segs, pending);
            pendingAt = Time.time + ApplyDelay;
            Recomputes++;
        }
        if (pending != null && Time.time >= pendingAt)
        {
            CopyResult(pending, cur); pending = null; seq++;
            Debug.Log($"[World] applied #{seq}: {Describe()}");
            WriteSync();
        }
    }

    static readonly List<int> excludeTmp = new List<int>();
    static void Exclude(int pn, Track t)
    {
        t.Excluded = true;
        int before = segs.Count;
        segs.RemoveAll(g => g.Pn == pn);
        Removed++;
        Debug.Log($"[World] P{pn} removed from the world sum ({NetMatch.Get(pn)?.State}) segs {before}->{segs.Count}");
    }

    // 増加を受け付ける Lv(0 = 今は受け付けない)
    static string lastWhy = "";
    static int AcceptIncrease(int pn, Track t, int add, bool self, float now)
    {
        if (self) { lastWhy = "host"; return add; }
        var r = NetMatch.Get(pn);
        bool start = now - runStartReal < StartWindow;
        bool choice = r != null && (r.Choosing || now - r.ChoiceEndedAt < ChoiceWindow);
        bool boss = now - lastBossDefeatReal < BossWindow;
        if (start || choice || boss)
        {
            if (now > t.EventBudgetUntil) { t.EventBudget = start ? WorldCards.MaxLv * WorldCards.Ids.Length : MaxLvPerEvent; t.EventBudgetUntil = now + (start ? StartWindow : ChoiceWindow); }
            int n = Mathf.Min(add, t.EventBudget);
            t.EventBudget -= n;
            if (n > 0) { Verified += n; lastWhy = start ? "start" : choice ? "choice" : "boss"; return n; }
        }
        if (now < t.NextUnverified) return 0;
        t.NextUnverified = now + UnverifiedGap;
        Deferred++; lastWhy = "unverified";
        Debug.Log($"[World] P{pn} unverified world-card increase (+{add} claimed) - accepting +1 now, the rest later");
        return 1;
    }

    static void Lower(int pn, int card, int to)
    {
        for (int k = segs.Count - 1; k >= 0; k--)
        {
            var g = segs[k];
            if (g.Pn != pn || g.Card != card) continue;
            if (g.From >= to) segs.RemoveAt(k);
            else if (g.To > to) { g.To = to; segs[k] = g; }
        }
        Debug.Log($"[World] P{pn} {WorldCards.Ids[card]} lowered to Lv{to}");
    }

    static void CopyResult(WorldCards.Result a, WorldCards.Result b)
    {
        Array.Copy(a.Raw, b.Raw, a.Raw.Length); Array.Copy(a.Eff, b.Eff, a.Eff.Length); Array.Copy(a.CardLv, b.CardLv, a.CardLv.Length);
        b.KillMile = a.KillMile; b.KillExp = a.KillExp; b.BossMile = a.BossMile; b.ExpGain = a.ExpGain;
        b.NominalKillMile = a.NominalKillMile; b.NominalBossMile = a.NominalBossMile; b.NominalKillExp = a.NominalKillExp; b.NominalExpGain = a.NominalExpGain;
        b.Contributors = a.Contributors;
    }

    static void WriteSync()
    {
        var me = NetPlayer.Local;
        if (me == null || !me.IsSpawned || !me.IsOwner) return;
        var w = new WorldNet { Seq = seq, Gate = (byte)(GateOpen ? 1 : 0), Contributors = (byte)Mathf.Clamp(cur.Contributors, 0, 255),
            KillMile = cur.KillMile, KillExp = cur.KillExp, BossMile = cur.BossMile, ExpGain = cur.ExpGain };
        for (int s = 0; s < WorldCards.StatCount; s++) w.SetE(s, cur.Eff[s]);
        for (int i = 0; i < 16; i++)
        {
            ulong lv = (ulong)Mathf.Clamp(cur.CardLv[i], 0, 255);
            if (i < 8) w.LvA |= lv << (i * 8); else w.LvB |= lv << ((i - 8) * 8);
        }
        me.WorldStateVar.Value = w;
    }

    // ================================================================ JOIN: HOST の値を読む
    static void ReadFromHost()
    {
        NetPlayer host = null;
        foreach (var p in NetPlayer.All) if (p != null && p.IsSpawned && p.OwnerClientId == 0) { host = p; break; }
        if (host == null) return;
        var w = host.WorldStateVar.Value;
        GateOpen = w.Gate != 0;
        if (w.Seq == lastSyncSeq) return;
        lastSyncSeq = w.Seq;
        cur.Clear();
        for (int s = 0; s < WorldCards.StatCount; s++) cur.Eff[s] = w.GetE(s);
        cur.KillMile = w.KillMile; cur.KillExp = w.KillExp; cur.BossMile = w.BossMile; cur.ExpGain = w.ExpGain;
        cur.Contributors = w.Contributors;
        for (int i = 0; i < 16; i++) cur.CardLv[i] = w.CardLv(i);
        // 足しただけの量(表示の Lv 換算)はカードの合計 Lv から(世界カードは全部 1Lv あたりの値 × Lv)
        for (int i = 0; i < WorldCards.CardCount; i++)
        {
            var d = WorldCards.Def(i);
            if (d == null || cur.CardLv[i] <= 0) continue;
            foreach (var e in d.effects) if (WorldCards.TryStat(e.type, out WStat ws)) cur.Raw[(int)ws] += CardRules.Scale(e.scaling, e.value, 1) * cur.CardLv[i];
        }
    }

    // ================================================================ 表示/ログ
    static readonly string[] StatTag = { "HP", "SPAWN", "ACT", "ELITE", "BOSSHP", "RUSH", "DANGER", "SKY", "CROSS" };
    public static int AppliedSeq => Mp && !Host ? lastSyncSeq : seq; // 確認用(HOST = 効かせた回数 / JOIN = 読んだ HOST の番号)
    public static bool PendingApply => pending != null;
    // HOST が受け付けた各人の Lv(確認用)。P1:tough_enemies9,horde3 / P2:x(外した)
    public static string DescribeTracks()
    {
        var sb = new System.Text.StringBuilder();
        foreach (var kv in tracks)
        {
            sb.Append($"P{kv.Key}:");
            if (kv.Value.Excluded) { sb.Append("x "); continue; }
            bool any = false;
            for (int i = 0; i < WorldCards.CardCount; i++) if (kv.Value.Acc[i] > 0) { sb.Append($"{(any ? "," : "")}{WorldCards.Ids[i]}{kv.Value.Acc[i]}"); any = true; }
            if (!any) sb.Append('-');
            sb.Append(' ');
        }
        return sb.ToString().Trim();
    }
    public static string Describe()
    {
        var sb = new System.Text.StringBuilder();
        for (int s = 0; s < WorldCards.StatCount; s++)
        {
            if (cur.Raw[s] <= 0f && cur.Eff[s] <= 0f) continue;
            sb.Append($"{StatTag[s]} Lv{cur.StatLv(s):0.#} raw+{cur.Raw[s]:0.###} eff+{cur.Eff[s]:0.###} ");
        }
        sb.Append($"| reward mile+{cur.KillMile:0.###}/{cur.NominalKillMile:0.###} exp+{cur.KillExp:0.###}/{cur.NominalKillExp:0.###} boss+{cur.BossMile:0.###}/{cur.NominalBossMile:0.###} expGain+{cur.ExpGain:0.###}/{cur.NominalExpGain:0.###} gate={(GateOpen ? 1 : 0)} contributors={cur.Contributors} segs={segs.Count}");
        return sb.ToString();
    }
}
