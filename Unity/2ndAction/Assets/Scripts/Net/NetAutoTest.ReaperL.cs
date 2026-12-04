#if UNITY_EDITOR || DEVELOPMENT_BUILD
// 開発版(Editor / Development Build)だけ(NetAutoTest 本体と同じ)
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// 2026-12-05 依頼L: マルチで死神に追われる人(HOST 自身 / JOIN)の追跡の実測
//  -netAutoReaperL <追われる人の番号 1|2> [-netAutoReaperLLegacy 1(修正前の追う基準)] [-netAutoReaperLConds ACDTF] [-netAutoReaperLKmh 100,300,900] [-netAutoReaperLSecs 20]
//  2 人で同じ速さで走る。死神の相手は追われる人に固定(EnemyTargetSelector の Fixed)。大鎌は当たらない(DebugNoReap + 無敵)。穴/障害物/敵/関門なし。
//  10 秒で HOST が死神を出す(VERSUS の時間切れと同じ入口 TryForceReaperByTime。CO-OP でも同じ入口で出す)。
//  条件 × 速度ごとに S 秒(最初の 3 秒は慣らしで数えない)。追われる人が条件の操作をする:
//   A 通常走行 / B 前攻撃 0.6 秒ごと / C 前攻撃 0.12 秒ごと / T タップ攻撃 0.12 秒ごと / D 前/上/下を順に 0.12 秒ごと / F 速度カード SPEED UP Lv9 + C
//  HOST: RPL 行(0.5 秒ごと)と RPLROW 行(1 枠 1 行)。追われる人: RPLME 行(自分の実際の速さ)
//  HP は既定の試験の補充で保つ(大鎌の回数・届いた回数だけ数える)
public partial class NetAutoTest
{
    int rplSubject; string rplConds = "ACDTF", rplKmhArg = "100,300,900"; float rplSecs = 20f;
    const float RplT0 = 14f, RplSettle = 10f; // 2026-12-05: 速さを一気に変えた直後(100→900)は死神の再追跡が落ち着くまで数えない(3 秒では 245m の間合いが残った)
    List<(char cond, float kmh)> rplSlots;
    readonly HashSet<string> rplDone = new HashSet<string>();
    float rplLastAct = -9f, rplLastLog = -9f; int rplActs, rplTap0;
    double rplX0; float rplT0Slot;
    // 1 枠の集計(HOST)
    int rplN, rplStrikes0, rplReached, rplLastStrikes, rplTargetWrong;
    float rplGapSum, rplGapMax, rplLast5Sum, rplOff, rplLongest, rplCur, rplReacqMax, rplReaperSum, rplFollowSum, rplPlayerSum; int rplLast5N;
    double rplSubjX0;
    // 2026-12-05: 短時間の位置同期停止(-netAutoReaperLStall 毎秒:長さ。追われる JOIN の端末で Network Simulator の TriggerLagSpike)と、死神の 1 フレームの飛び(瞬間移動の確認)
    float rplStallEvery, rplStallFor, rplStallNext, rplStaleSec; int rplStalls;
    // 2026-12-05 エステルの追加検証: 止める端末(-netAutoReaperLStallWho join|host|alt。alt = JOIN と HOST が半周期ずつ交互)/
    //  JOIN が送る巡航を偽る(-netAutoReaperLLie 倍率。0 = 0 を送る、0.5 = 半分。HOST が古い/矛盾する値をそのまま使わないか)
    string rplStallWho = "join";
    double rplReaperLastX; bool rplReaperHasX; float rplJumpMax;

    bool ParseReaperLArg(string a, string next)
    {
        if (a == "-netAutoReaperL") { int.TryParse(next, out rplSubject); return true; }
        if (a == "-netAutoReaperLConds") { rplConds = next ?? rplConds; return true; }
        if (a == "-netAutoReaperLKmh") { rplKmhArg = next ?? rplKmhArg; return true; }
        if (a == "-netAutoReaperLLegacy") { ReaperBase.LegacyCruiseBasis = next == "1"; return true; }
        if (a == "-netAutoReaperLStall") { var p = (next ?? "").Split(':'); if (p.Length == 2) { float.TryParse(p[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out rplStallEvery); float.TryParse(p[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out rplStallFor); } return true; }
        if (a == "-netAutoReaperLStallWho") { rplStallWho = next ?? "join"; return true; }
        if (a == "-netAutoReaperLLie") { float.TryParse(next, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out NetPlayer.QaRunSpeedLie); return true; }
        if (a == "-netAutoReaperLSecs") { float.TryParse(next, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out rplSecs); return true; }
        return false;
    }

    bool Rpl(float at, string key) => runTime >= at && rplDone.Add(key);

    static void RplSetKmh(PlayerController pc, float kmh)
    {
        PlayerController.DebugSpeedScale = 1f;
        float natural = pc.AbilityRunSpeed;
        PlayerController.DebugSpeedScale = Mathf.Max(0.2f, kmh / GameManager.KmhPerMps / Mathf.Max(0.1f, natural));
    }

    // 追われる人の位置(HOST から見た位置: 自分なら本人、JOIN なら分身)
    Transform RplSubjectTransform()
    {
        if (NetCombat.LocalPlayerNumber == rplSubject) return PlayerController.Instance != null ? PlayerController.Instance.transform : null;
        var p = NetPlayer.OfNumber(rplSubject);
        return p != null && p.Avatar != null ? p.Avatar.transform : null;
    }

    void RplFlat()
    {
        var tm = TerrainManager.Instance;
        if (tm != null) { tm.enemySpawnChance = 0f; tm.pitChanceBase = 0f; tm.pitChanceMax = 0f; tm.pitChanceRampPer1000m = 0f; }
        // 2026-12-05: すでに作られた先の穴も平らに(ソロの試験と同じ。mp_chk で JOIN が穴に 3 回落ちた)
        var pcf = PlayerController.Instance;
        if (tm != null && pcf != null) { float lx0 = FloatingOrigin.ToLogical(pcf.transform.position.x); tm.SetResumeFlatZone(lx0 - 50f, lx0 + 300000f); }
        foreach (var ob in FindObjectsByType<ObstacleController>(FindObjectsSortMode.None)) Destroy(ob.gameObject);
        var os = FindFirstObjectByType<ObstacleSpawner>(); if (os != null) os.enabled = false;
        if (EncounterDirector.Instance != null) EncounterDirector.Instance.enabled = false;
        BossManager.SuppressGates = true;
    }

    void ReaperLTick(GameManager gm)
    {
        if (rplSubject <= 0 || gm == null || !gm.HasStarted) return;
        var pc = PlayerController.Instance; if (pc == null) return;
        bool host = NetCombat.Authority;
        bool me = NetCombat.LocalPlayerNumber == rplSubject;
        if (rplSlots == null)
        {
            var kmhs = rplKmhArg.Split(',').Select(s => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            rplSlots = new List<(char, float)>();
            foreach (char c in rplConds) foreach (float km in kmhs) rplSlots.Add((c, km));
            if (HighSpeedAssist.Instance != null) HighSpeedAssist.Instance.SetEnabled(false);
            L($"RPL init role={role} me=P{NetCombat.LocalPlayerNumber} subject=P{rplSubject} slots={rplSlots.Count} conds={rplConds} kmh={rplKmhArg} secs={rplSecs} mode={NetRunLauncher.ActiveMode} legacy={ReaperBase.LegacyCruiseBasis}");
        }
        if (Rpl(0.3f, "flat0") | Rpl(6f, "flat")) RplFlat();
        // 2026-12-05: HP の表(HOST)ごと大きくしておく(VERSUS の JOIN は HOST の表の HP 40 のままで、穴に 3 回落ちて脱落した = mp_chk2)
        if (Rpl(0.5f, "hp0") || (runTime > 1f && Mathf.Repeat(runTime, 5f) < Time.deltaTime))
        {
            gm.maxLives = 990; QaCardProbe.SetLives(gm, 990);
            if (NetCombat.Authority) NetMatch.HostLocalHpChanged("qa-reaperL"); else NetMatch.RequestSetMax(990, true);
        }
        // 2026-12-05: 大鎌で脱落/DOWN しないように(追跡の間合いだけを測る)。両端末とも無敵 + HOST は被弾の確定をしない
        ReaperBase.DebugNoReap = true;
        GameManager.BlockExpGain = true; // レベルアップのカード選択で止まる/狙われなくなるのを防ぐ(mp_chk で 119 回の演出)
        SetPrivateProperty(gm, "InvincibleMode", true);
        if (runTime > 6f && Mathf.Repeat(runTime, 5f) < Time.deltaTime) RplFlat();
        int k = runTime < RplT0 ? -1 : Mathf.FloorToInt((runTime - RplT0) / rplSecs);
        float kmhNow = k >= 0 && k < rplSlots.Count ? rplSlots[k].kmh : rplSlots[0].kmh;
        // 追われる人以外は前へ(×1.6)
        // 速さは 0.5 秒ごとに合わせ直す(走り始めは自然加速の途中で、1 回合わせるだけだと枠の中で 120→200km/h へ上がった)
        if (runTime > 1f && Mathf.Repeat(runTime, 0.5f) < Time.deltaTime && !(me && k >= 0 && k < rplSlots.Count && rplSlots[k].cond == 'F')) RplSetKmh(pc, kmhNow);
        if (Rpl(0.5f, "kmh0") || (k >= 0 && Rpl(RplT0 + k * rplSecs, "kmh" + k)))
        {
            QaCardProbe.Reset(gm);
            RplSetKmh(pc, kmhNow); // 2026-12-05: 相手は固定(Fixed)にしたので、もう一人も同じ速さ(×1.6 で前へ出すと追われる人が大きく遅れ、追い上げの補正で速さがずれた)
            if (me && k >= 0 && k < rplSlots.Count && rplSlots[k].cond == 'F') { var c = CardDatabase.FindBaseById("speed_up"); if (c != null) gm.ApplyCardEffectsStacked(c, 9); }
        }
        if (host && Rpl(10f, "spawn"))
        {
            var bm = BossManager.Instance;
            bool ok = bm != null && bm.TryForceReaperByTime();
            L($"RPL spawn ok={ok} active={(ReaperBase.Active != null)}");
        }
        if (k >= rplSlots.Count) { if (Rpl(0f, "finish")) { L($"RPL finished role={role}"); Finish("reaperL done"); } return; }
        if (k < 0) return;
        var (cond, kmh) = rplSlots[k];
        float rel = runTime - (RplT0 + k * rplSecs);
        bool counting = rel >= RplSettle;
        // 追われる人の操作
        if (me && counting)
        {
            bool act = cond == 'B' || cond == 'C' || cond == 'D' || cond == 'T' || cond == 'F';
            float interval = cond == 'B' ? 0.6f : 0.12f;
            if (act && Time.unscaledTime - rplLastAct >= interval)
            {
                rplLastAct = Time.unscaledTime; rplActs++;
                if (cond == 'T') PlayerController.DebugTapNow = true;
                else pc.debugInjectFlick = cond == 'D' ? (rplActs % 3 == 1 ? PlayerController.FlickDirection.Forward : rplActs % 3 == 2 ? PlayerController.FlickDirection.Up : PlayerController.FlickDirection.Down) : PlayerController.FlickDirection.Forward;
            }
            else if (pc.debugInjectFlick != null && Time.unscaledTime - rplLastAct > 0.03f) pc.debugInjectFlick = null;
        }
        // 止める端末: join = 追われる JOIN(従来)/ host = HOST(追われる JOIN の位置が HOST へ届かない)/ alt = 両方が半周期ずらして交互
        bool stallHere = !host ? (me && rplStallWho != "host") : (!me && rplStallWho != "join");
        if (stallHere && rplStallNext <= 0f && host && rplStallWho == "alt") rplStallNext = runTime + rplStallEvery * 0.5f;
        if (stallHere && counting && rplStallEvery > 0f && rplStallFor > 0f && runTime >= rplStallNext)
        {
            rplStallNext = runTime + rplStallEvery;
            var sim = Unity.Netcode.NetworkManager.Singleton != null ? Unity.Netcode.NetworkManager.Singleton.GetComponent<Unity.Multiplayer.Tools.NetworkSimulator.Runtime.NetworkSimulator>() : null;
            if (sim == null) L("RPL stall: no NetworkSimulator");
            else { rplStalls++; L($"RPL stall {k} {cond} {kmh:0} t={rel:0.00} for={rplStallFor:0.00}s n={rplStalls} who={role}"); sim.TriggerLagSpike(System.TimeSpan.FromSeconds(rplStallFor)); }
        }
        if (me && Rpl(RplT0 + k * rplSecs + RplSettle, "me0" + k)) { rplX0 = FloatingOrigin.ToLogical(pc.transform.position.x); rplT0Slot = runTime; rplActs = 0; rplTap0 = PlayerController.TapAttacks; }
        if (me && Rpl(RplT0 + (k + 1) * rplSecs - 0.05f, "me1" + k))
        {
            float el = Mathf.Max(0.01f, runTime - rplT0Slot);
            double dx = FloatingOrigin.ToLogical(pc.transform.position.x) - rplX0;
            L($"RPLME {k} {cond} {kmh:0} role={role} actualKmh={dx / el * 3.6:0.0} cruiseKmh={pc.CurrentAutoRunSpeed * 3.6f:0.0} extraMps={dx / el - pc.CurrentAutoRunSpeed:0.00} acts={rplActs} taps={PlayerController.TapAttacks - rplTap0}");
        }
        if (!host) return;
        var r = ReaperBase.Active;
        var subj = RplSubjectTransform();
        // 2026-12-05: 死神の相手を追われる人に固定する(既定の「一番近い人」だと、出現の位置しだいで前を走るもう一人を追い続けた = mpbatch1 の targetWrong)
        if (r != null)
        {
            var sel = r.GetComponent<EnemyTargetSelector>();
            if (sel != null && (sel.strategy != NetTargets.Strategy.Fixed || sel.fixedTarget != rplSubject))
            { sel.strategy = NetTargets.Strategy.Fixed; sel.fixedTarget = rplSubject; L($"RPL target fixed to P{rplSubject}"); }
        }
        if (Rpl(RplT0 + k * rplSecs + RplSettle, "h0" + k))
        {
            rplN = 0; rplReached = 0; rplTargetWrong = 0; rplLast5N = 0;
            rplGapSum = rplGapMax = rplLast5Sum = rplOff = rplLongest = rplCur = rplReacqMax = rplReaperSum = rplFollowSum = rplPlayerSum = 0f;
            rplStrikes0 = r != null ? r.Strikes : 0; rplLastStrikes = rplStrikes0;
            rplSubjX0 = subj != null ? FloatingOrigin.ToLogical(subj.position.x) : 0;
            rplJumpMax = 0f; rplReaperHasX = false; rplStaleSec = 0f;
        }
        if (counting && r != null)
        {
            float dt = Time.deltaTime;
            rplN++;
            if (r.RemoteStale) rplStaleSec += dt;
            // 死神の 1 フレームの移動が「その時の速さ × dt」をどれだけ超えたか(瞬間移動なら大きく出る。出現/入り直しの置き直しは phase で分かる)
            double rx = FloatingOrigin.ToLogical(r.transform.position.x);
            if (rplReaperHasX && r.CurrentPhase == ReaperBase.Phase.Chase) rplJumpMax = Mathf.Max(rplJumpMax, Mathf.Abs((float)(rx - rplReaperLastX)) - Mathf.Abs(r.ReaperSpeed) * dt);
            rplReaperLastX = rx; rplReaperHasX = true;
            rplGapSum += r.Gap; rplGapMax = Mathf.Max(rplGapMax, r.Gap); rplReacqMax = Mathf.Max(rplReacqMax, r.Reacquire);
            rplReaperSum += r.ReaperSpeed; rplFollowSum += r.FollowSpeed; rplPlayerSum += r.PlayerSpeed;
            if (rel >= rplSecs - 5f) { rplLast5Sum += r.Gap; rplLast5N++; }
            if (r.OffScreen) { rplOff += dt; rplCur += dt; rplLongest = Mathf.Max(rplLongest, rplCur); } else rplCur = 0f;
            if (r.Strikes != rplLastStrikes) { rplLastStrikes = r.Strikes; if (r.Gap <= r.data.chase.captureGap + 0.6f) rplReached++; }
            var tgt = r.GetType().GetField("player", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(r) as Transform;
            if (tgt != subj) rplTargetWrong++;
            if (Time.unscaledTime - rplLastLog >= 0.5f)
            {
                rplLastLog = Time.unscaledTime;
                L($"RPL {k} {cond} {kmh:0} t={rel:0.00} gap={r.Gap:0.00} left={r.LeftEdgeGap:0.0} player={r.PlayerSpeed:0.00} follow={r.FollowSpeed:0.00} reaper={r.ReaperSpeed:0.00} reacq={r.Reacquire:0.00} fwd={r.ForwardExtra:0.00} phase={r.CurrentPhase} strikes={r.Strikes} target={(tgt == subj ? "subject" : "other")}");
            }
        }
        if (Rpl(RplT0 + (k + 1) * rplSecs - 0.05f, "h1" + k))
        {
            int n = Mathf.Max(1, rplN);
            float el = rplSecs - RplSettle;
            double sdx = subj != null ? FloatingOrigin.ToLogical(subj.position.x) - rplSubjX0 : 0;
            L($"RPLROW {k} subject=P{rplSubject} subjRole={(rplSubject == NetCombat.LocalPlayerNumber ? "HOST" : "JOIN")} mode={NetRunLauncher.ActiveMode} cond={cond} kmh={kmh:0} subjKmhSeen={sdx / el * 3.6:0.0} gapMean={rplGapSum / n:0.0} gapMax={rplGapMax:0.0} gapLast5={(rplLast5N > 0 ? rplLast5Sum / rplLast5N : 0f):0.0} offSec={rplOff:0.0} longestOff={rplLongest:0.0} reacqMax={rplReacqMax:0.00} reaperMean={rplReaperSum / n:0.0} followMean={rplFollowSum / n:0.0} playerMean={rplPlayerSum / n:0.0} strikes={(r != null ? r.Strikes - rplStrikes0 : -1)} reached={rplReached} targetWrong={rplTargetWrong} jumpMax={rplJumpMax:0.00} staleSec={rplStaleSec:0.0} reaper={(r != null)}");
        }
    }
}
#endif
