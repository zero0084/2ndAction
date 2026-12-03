using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

// 2026-12-03 マスター依頼: VERSUS の試合時間の上限(12分)。死神の出現時刻・攻撃性能は変えない。
//  ・全員脱落 → 今までどおり終了(HostEndRun)。12分経過の時に生存者がいる → 試合終了(同じ HostEndRun = 順位・MILE・結果は既存の処理)
//  ・順位は既存の BuildResults のまま(最終距離の大きい順。生存者は時間切れの瞬間の個人距離、脱落者は確定した距離。同じ距離は番号の小さい方)
//  ・時刻: 各端末が「走り始め(RunState=Running。全員が同じ共通時刻に入る)からの実時間」で数える。カード選択/一時停止(マルチでは世界を
//    止めない)/通信の遅れで時計は止まらない・ずれない。上限の秒数は HOST が表の見出しで配る(JOIN は HOST の値を使う)
//  ・距離: 時間切れの瞬間に各端末が自分の距離を記録し、JOIN は HOST へ申告(ReqTimeUp)。HOST は自分の見えている距離から
//    TimeUpSlack を超える申告は認めない(水増し防止)。届かない人(切断/画面外)は TimeUpReportWait 秒後に HOST の見えている距離で決める
//    (HOST の画面の JOIN の距離は通信の遅れぶん後ろ = 申告を待つのは、遅れで HOST が有利にならないため)
//  ・時間切れの後(結果が出るまでの数秒)は誰も被弾しない(HOST の判定で全部断る・HOST 自身も受けない)= 結果が決まった後に状態が変わらない
public partial class NetMatch
{
    const byte ReqTimeUp = 11;                  // JOIN → HOST: 時間切れの瞬間の自分の距離(版 20)
    public const float TimeUpReportWait = 2.5f; // HOST が JOIN の申告を待つ最長(秒)
    public const double TimeUpSlack = 40.0;     // 申告の距離は HOST の見えている距離 + これまで(100km/h × 遅れ1秒強)
    // 2026-12-03 依頼G: 高速で走っている人の申告を不当に削らない。HOST の見えている距離は「最後に届いた位置の同期」の時点なので、
    //  許す幅 = max(TimeUpSlack, 速さ × TimeUpLagSeconds) + 速さ × (時間切れの瞬間に最後の同期から経っていた秒)。速さは本人の同期の走行速度(上限 MaxRunSpeedMps)
    public const double TimeUpLagSeconds = 1.5;
    readonly Dictionary<int, double> timeUpAllow = new Dictionary<int, double>();

    float matchStartRt = -1f;       // 両端末: 走り始めの実時間
    int timeLimitSec = -1;          // HOST が決めて配る(-1 = 上限なし。CO-OP は常に -1)
    bool timeUpLocal;               // この端末の時計で時間切れになった
    double timeUpLocalDistance;
    bool timeUpHost; float timeUpHostAt = -1f;
    readonly Dictionary<int, double> timeUpReports = new Dictionary<int, double>();
    public int TimeUpReportsAccepted { get; private set; }  // 確認用
    public int TimeUpReportsClamped { get; private set; }
    public int TimeUpReportsRejected { get; private set; }
    public int TimeUpFallbacks { get; private set; }         // 申告が届かず HOST の見えている距離で決めた人数
    public bool EndedByTimeLimit { get; private set; }

    // 試合の残り秒(-1 = 上限なし/まだ走り始めていない)
    public float MatchLeft => timeLimitSec > 0 && matchStartRt >= 0f ? Mathf.Max(0f, timeLimitSec - (Time.realtimeSinceStartup - matchStartRt)) : -1f;
    public int TimeLimitSeconds => timeLimitSec;
    public bool TimeUp => timeUpLocal;

    // 被弾の入口(GameManager / PlayerController / HOST の判定)が見る: VERSUS で時間切れになった後は誰も被弾しない
    public static bool TimeUpFrozen => Instance != null && Active && Mode == MultiplayerGameMode.Versus && (Instance.timeUpLocal || Instance.timeUpHost);

    int ActiveTimeLimitSeconds() => Mode != MultiplayerGameMode.Versus ? -1 : ConfiguredVersusLimitSeconds();

    // VERSUS の上限の秒(部屋の画面の表示にも使う。-1 = なし)
    public static int ConfiguredVersusLimitSeconds()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        int qa = MultiplayerRules.QaVersusLimitSeconds;
        if (qa > 0) return qa;
#endif
        return Rules.versusTimeLimitSeconds > 0 ? Rules.versusTimeLimitSeconds : -1;
    }

    void UpdateTimeLimit(GameManager gm, PlayerController pc)
    {
        if (matchStartRt < 0f && NetRunLauncher.RunState >= NetRunState.Running) matchStartRt = Time.realtimeSinceStartup;
        if (NetCombat.Authority) { int t = ActiveTimeLimitSeconds(); if (t != timeLimitSec) { timeLimitSec = t; dirty = true; } }
        if (Mode != MultiplayerGameMode.Versus || timeLimitSec <= 0 || matchStartRt < 0f || runOver) return;
        float elapsed = Time.realtimeSinceStartup - matchStartRt;
        int local = NetCombat.LocalPlayerNumber;

        if (!timeUpLocal && elapsed >= timeLimitSec)
        {
            timeUpLocal = true;
            Rec me = Get(local);
            timeUpLocalDistance = pc != null ? OwnDistance(pc) : (me != null ? me.Distance : 0); // 依頼G: 個人の距離(画面左上・順位表と同じ物差し。この後は ReportDistance が止まる)
            bool alive = me != null && me.State == PState.Alive;
            Log($"TIME UP (this device) elapsed={elapsed:F2}s limit={timeLimitSec}s alive={alive} distance={timeUpLocalDistance:F1}m");
            if (alive)
            {
                if (NetCombat.Authority) { timeUpReports[local] = timeUpLocalDistance; }
                else { double d = timeUpLocalDistance; SendToHost(w => { w.WriteValueSafe(ReqTimeUp); w.WriteValueSafe(d); }); }
            }
            if (gm != null) gm.NetCloseAllChoices("VERSUS time up", true); // 結果を優先(選択の途中で時間切れ)
        }

        if (!NetCombat.Authority || !timeUpLocal) return;
        if (!timeUpHost)
        {
            timeUpHost = true; timeUpHostAt = Time.realtimeSinceStartup;
            foreach (var r in recs.Values) if (r.State == PState.Alive && r.Pn != local) { r.FinalDistance = r.Distance; timeUpAllow[r.Pn] = TimeUpAllowance(r.Pn); } // 届かない時の距離(HOST の見えている距離)
            dirty = true;
        }
        bool all = true;
        foreach (var r in recs.Values) if (r.State == PState.Alive && !timeUpReports.ContainsKey(r.Pn)) { all = false; break; }
        if (all || Time.realtimeSinceStartup - timeUpHostAt >= TimeUpReportWait) HostEndRunByTime();
    }

    // HOST: JOIN の時間切れの距離の申告
    void OnTimeUpReport(Rec rec, FastBufferReader r)
    {
        r.ReadValueSafe(out double d);
        if (Mode != MultiplayerGameMode.Versus || timeLimitSec <= 0 || matchStartRt < 0f || runOver || rec.State != PState.Alive) { TimeUpReportsRejected++; return; }
        float elapsed = Time.realtimeSinceStartup - matchStartRt;
        if (elapsed < timeLimitSec - 2f) { TimeUpReportsRejected++; NetSecurity.Reject("TimeUp", $"P{rec.Pn} too early ({elapsed:F1}s / {timeLimitSec}s)"); return; } // 時計の合わせの誤差より大きく早い
        if (timeUpReports.ContainsKey(rec.Pn)) return;
        double view = timeUpHost ? rec.FinalDistance : rec.Distance; // HOST の時間切れの瞬間(まだなら今)に見えている距離
        double allow = timeUpHost && timeUpAllow.TryGetValue(rec.Pn, out double al) ? al : TimeUpAllowance(rec.Pn);
        double v = d;
        if (!NetSecurity.Finite(v) || v < 0) { NetSecurity.Reject("TimeUp", "non-finite"); v = view; }
        double lo = System.Math.Max(0.0, view - NetSecurity.DistanceSlack), hi = view + allow;
        if (v < lo || v > hi) { TimeUpReportsClamped++; NetSecurity.Reject("TimeUp", $"P{rec.Pn} {d:F1}m outside {lo:F1}..{hi:F1}"); v = System.Math.Min(hi, System.Math.Max(lo, v)); }
        timeUpReports[rec.Pn] = v;
        TimeUpReportsAccepted++;
        Log($"TIME UP report P{rec.Pn} {d:F1}m (HOST view {view:F1}m, allow +{allow:F1}m) -> {v:F1}m");
    }

    void HostEndRunByTime()
    {
        if (runOver) return;
        foreach (var r in recs.Values)
        {
            if (r.State != PState.Alive) continue;
            if (timeUpReports.TryGetValue(r.Pn, out double v)) r.Distance = v;
            else { r.Distance = r.FinalDistance; TimeUpFallbacks++; Log($"TIME UP P{r.Pn} no report -> HOST view {r.Distance:F1}m"); }
            r.FinalDistance = r.Distance;
        }
        EndedByTimeLimit = true;
        Log($"VERSUS TIME LIMIT {timeLimitSec}s reached: reports={timeUpReports.Count} fallbacks={TimeUpFallbacks} -> results");
        HostEndRun("HOST: VERSUS time limit");
    }

    // 時間切れの後(結果までの数秒)は HOST の表の距離を動かさない
    bool DistanceFrozenByTime => timeUpHost;

    // HOST: この人の申告に許す幅(m)。上の TimeUpLagSeconds の説明
    double TimeUpAllowance(int pn)
    {
        foreach (NetPlayer p in NetPlayer.All)
        {
            if (p == null || p.IsOwner || p.PlayerNumber != pn) continue;
            double v = System.Math.Min(NetSecurity.MaxRunSpeedMps, System.Math.Max(0.0, p.RemoteRunSpeed));
            double stale = System.Math.Min(TimeUpReportWait + 1.0, System.Math.Max(0.0, Time.realtimeSinceStartup - p.LastSnapshotRealtime));
            return System.Math.Max(TimeUpSlack, v * TimeUpLagSeconds) + v * stale;
        }
        return TimeUpSlack;
    }

    // 2026-12-03 依頼G(マスター方針、2通目): VERSUS はプレイヤーごとに独立した距離。
    //  個人の距離 = GameManager.MaxDistanceExact(ゲームの距離): ボス戦中も実際に前へ進んだ分を数える(VERSUS はボス戦の区間を作らない、
    //  GameManager.BossSegments.cs)・位置はそろえない・止まっている間は増えない・押し戻されても減らない・ワープ/置き直しは数えない(ExcludeWarpDistance)。
    //  HUD・順位(自分の行/位置の同期で HOST へ送る距離)・TIME UP・RESULT・距離の MILE/EXP は全部この1つの値。CO-OP/ソロは今まで通り
    public static bool VersusIndependentDistance => NetRunLauncher.IsMultiplayerRun && NetRunLauncher.ActiveMode == MultiplayerGameMode.Versus;
    public static double OwnDistance(PlayerController pc)
    {
        var gm = GameManager.Instance;
        if (VersusIndependentDistance && gm != null) return gm.MaxDistanceExact;
        return pc != null ? pc.DistanceExact : 0.0; // CO-OP: 今まで通りコース上の位置
    }
    public static bool VersusDistanceActive => Instance != null && Active && Mode == MultiplayerGameMode.Versus && NetRunLauncher.IsMultiplayerRun;
    // 画面(HUD・RESULT の大きな距離・「#順位 ○m」)に出す自分の距離。走っている間はゲームの距離、終わった後は順位表の確定した自分の行
    public static double VersusOfficialDistance(double running)
    {
        var m = Instance;
        if (m == null) return running;
        int local = NetCombat.LocalPlayerNumber;
        foreach (var r in m.results) if (r.Pn == local) return r.Distance;       // 確定した順位表の自分の行(RESULT)
        Rec rec = Get(local);
        if (rec != null && (rec.State == PState.Eliminated || rec.State == PState.Escaped || rec.State == PState.Out))
            return rec.FinalDistance > 0 ? rec.FinalDistance : rec.Distance;      // 脱落後は順位表の脱落の距離
        if (m.timeUpLocal) return m.timeUpLocalDistance;                         // 時間切れ〜順位表まで(TIME UP の表示と同じ)
        return running;
    }

    void OnSceneResetTimeLimit()
    {
        matchStartRt = -1f; timeLimitSec = -1; timeUpLocal = false; timeUpLocalDistance = 0; timeUpHost = false; timeUpHostAt = -1f;
        timeUpReports.Clear(); TimeUpReportsAccepted = TimeUpReportsClamped = TimeUpReportsRejected = TimeUpFallbacks = 0; EndedByTimeLimit = false;
        timeWarnLast = int.MaxValue; timeWarnAt = -99f;
        timeUpAllow.Clear();
    }
}
