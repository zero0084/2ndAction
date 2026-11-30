#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

// 2026-11-30 ラスダンのボス間隔(0〜20km は 1km ごと / 21〜89km は 5km ごと / 90〜98km ボスラッシュ / 99km 静寂 / 100km 三姉妹)の確認。
//   -qaLdGate <dir> [-lgParts S,B,C,R,K,P] [-lgChar swordsman] [-lgSpeed 4]
//  S … 関門の表(1〜100km と ONE MORE MILE? の後の 101〜110km)
//  B … 20km のボス → 撃破 → 次は 25km。21〜24km を走って関門が出ない / 25km で 5,000m 格 / 30km で 10,000m 格
//  C … 85km → 撃破 → 次は 90km(走りながらのボスラッシュ)。86〜89km は関門なし
//  R … ラン再開(20km のボスを残したまま 23km まで走る)→ 撃破しても 21〜23km の保留が出ない。次は 25km、25km で 1 回だけ
//  K … CONTINUE(20km / 22.5km / 85km / 87km で中断 → 再開)→ 次の関門と、そこまで走って出るボス
//  P … 疾走出発 30km → 到着 → 30km のボス → 撃破 → 次は 35km
//  ボス戦の開始はすべて記録し(距離・関門・格)、予定に無い関門のボスが出たら失敗にする
public partial class QaSweep
{
    readonly List<string> lgStarts = new List<string>();
    readonly List<int> lgStartK = new List<int>();
    bool lgWatch;
    float LgSpeed => float.Parse(Arg("-lgSpeed", "4"), System.Globalization.CultureInfo.InvariantCulture);

    bool LgGateExists(int k) => (bool)typeof(BossManager).GetMethod("GateExists", NP).Invoke(Bm, new object[] { k });
    static string LgClass(int k) => k >= BossManager.RushFirstK && k <= BossManager.RushLastK ? "R" : k % 10 == 0 ? "10" : k % 5 == 0 ? "5" : "1";
    static bool LgExpected(int k) => k >= 1 && k <= 98 && (k <= 20 || k % 5 == 0 || k >= BossManager.RushFirstK);

    IEnumerator LgWatcher()
    {
        bool was = false;
        while (lgWatch)
        {
            var bm = BossManager.Instance; var g = GameManager.Instance;
            bool now = bm != null && bm.IsBossPhase;
            if (now && !was && g != null)
            {
                int k = bm.NextGateIndex; // 開始の瞬間は関門の処理(currentGateK)より前なので、予定の関門(gateK)で数える
                lgStartK.Add(k);
                lgStarts.Add($"{g.MaxDistance:F0}m gate={k}km({LgClass(k)}) rush={bm.RushActive}");
                L($"[watch] boss phase start d={g.MaxDistance:F0} gateK={k} class={LgClass(k)} key={bm.CurrentEncounterKey} decision={bm.LastGateDecision}");
            }
            was = now;
            yield return null;
        }
    }

    IEnumerator LdGateMode()
    {
        Application.targetFrameRate = 60;
        HookBossLogs();
        string parts = Arg("-lgParts", "S,B,C,R,K,P");
        string ch = Arg("-lgChar", "swordsman");
        lgWatch = true; StartCoroutine(LgWatcher());
        var snapSave = SaveSystem.Capture();
        autoPickHold = false;
        if (parts.Contains("S")) yield return LgSchedule(ch);
        if (parts.Contains("B")) yield return LgBoundary20(ch);
        if (parts.Contains("C")) yield return LgBoundary85(ch);
        if (parts.Contains("R")) yield return LgResumed(ch);
        if (parts.Contains("K")) yield return LgContinue(ch);
        if (parts.Contains("P")) yield return LgSprint(ch);
        lgWatch = false;
        int bad = lgStartK.Count(k => !LgExpected(k));
        L($"[all] boss phase starts: {string.Join(" | ", lgStarts)}");
        Check(bad == 0, $"ALL: every boss phase started on a scheduled gate ({bad} off-schedule)");
        SaveSystem.Restore(snapSave); CardInventory.ReloadFromPrefs(); RunCheckpoint.Reload();
        L("[ldgate] test machine save restored");
    }

    // ---- S: 表
    IEnumerator LgSchedule(string ch)
    {
        L("== S: schedule ==");
        yield return BeginRun(ch, BossManager.LastStageId);
        var exist = new List<int>();
        for (int k = 1; k <= 100; k++) if (LgGateExists(k)) exist.Add(k);
        L($"[S] gates 1-100: {string.Join(",", exist.Select(k => k + LgClass(k).Replace("1", "").Replace("R", "r")))} ({exist.Count})");
        var want = Enumerable.Range(1, 100).Where(LgExpected).ToList();
        Check(exist.SequenceEqual(want), $"S: 1-20km every km, 25-85km every 5km, 90-98km rush, none at 99/100km ({exist.Count} gates, want {want.Count})");
        Check(exist.Count(k => k > 20 && k < 90 && k % 10 == 0) == 6 && exist.Count(k => k > 20 && k < 90 && k % 10 == 5) == 7, "S: 21-89km = 10km class at 30-80km (6) + 5km class at 25-85km (7)");
        // ONE MORE MILE? の後(101km〜)は今までどおり 1km ごと
        var beyond = typeof(LastDungeonFlow).GetProperty("BeyondActive", BindingFlags.Public | BindingFlags.Static);
        bool keep = LastDungeonFlow.BeyondActive;
        beyond.SetValue(null, true);
        var after = new List<int>();
        for (int k = 101; k <= 110; k++) if (LgGateExists(k)) after.Add(k);
        beyond.SetValue(null, keep);
        L($"[S] after ONE MORE MILE? YES: {string.Join(",", after)}");
        Check(after.Count == 10, $"S: after ONE MORE MILE? YES the gates stay every 1km ({after.Count}/10)");
        // 予定の表と BossManager の予定(次の関門)の一致: 各地点から次の関門
        var restore = typeof(BossManager).GetMethod("RestoreNextBossDistance");
        var mism = new List<string>();
        foreach (float d in new[] { 19500f, 20000f, 20500f, 22000f, 24990f, 25000f, 29000f, 44000f, 84000f, 85000f, 86000f, 88500f, 89500f })
        {
            restore.Invoke(Bm, new object[] { d });
            int expect = Enumerable.Range(Mathf.FloorToInt((d + 1f) / 1000f) + 1, 100).First(k => LgExpected(k));
            if (Mathf.Abs(Bm.NextBossDistance - expect * 1000f) > 0.5f) mism.Add($"{d:F0}->{Bm.NextBossDistance:F0}(want {expect * 1000})");
            else L($"[S] from {d:F0}m next gate {Bm.NextBossDistance:F0}m");
        }
        Check(mism.Count == 0, $"S: next gate from each distance follows the schedule {string.Join(" ", mism)}");
        yield return EndRun();
    }

    // 走って関門まで(god + 速さ×N)。途中のボス戦開始はウォッチャーが拾う
    IEnumerator LgRunTo(float target, float timeout = 150f)
    {
        PlayerController.DebugSpeedScale = LgSpeed;
        float w = 0f;
        while (gm.MaxDistance < target && !Bm.IsBossPhase && w < timeout) { yield return null; w += Time.unscaledDeltaTime; }
        PlayerController.DebugSpeedScale = 1f;
    }
    IEnumerator LgFightAndKill(string tag, int wantK, float timeout = 40f)
    {
        float w = 0f;
        while (!(Bm.IsBossPhase && Bm.AliveBossCount > 0) && w < timeout) { yield return null; w += Time.unscaledDeltaTime; }
        Check(Bm.IsBossPhase && Bm.CurrentGateIndex == wantK, $"{tag}: the {wantK}km gate boss appears (gate {Bm.CurrentGateIndex}km, d={gm.MaxDistance:F0}, {Bm.CurrentEncounterKey})");
        yield return WaitBossSpawn(8f);
        yield return new WaitForSecondsRealtime(1.0f);
        for (int i = 0; i < 20 && Bm.IsBossPhase; i++) { KillAllBosses(); yield return new WaitForSecondsRealtime(0.5f); }
        yield return WaitPhaseEnd(30f);
        yield return new WaitForSecondsRealtime(1.0f);
    }

    // ---- B: 20 → 25 → 30
    IEnumerator LgBoundary20(string ch)
    {
        L("== B: 20km -> 25km ==");
        yield return BeginRun(ch, BossManager.LastStageId);
        SetGod(true);
        WarpTo(19940f);
        yield return LgFightAndKill("B", 20);
        L($"[B] after 20km: next {Bm.NextBossDistance:F0}m decision={Bm.LastGateDecision}");
        Check(Mathf.Abs(Bm.NextBossDistance - 25000f) < 0.5f, $"B: after the 20km boss the next gate is 25km ({Bm.NextBossDistance:F0})");
        int n0 = lgStartK.Count;
        yield return LgRunTo(24900f);
        Check(lgStartK.Count == n0 && gm.MaxDistance >= 24850f, $"B: no boss between 21 and 24km (ran to {gm.MaxDistance:F0}m, {lgStartK.Count - n0} phases)");
        yield return LgRunTo(25100f, 30f);
        yield return LgFightAndKill("B", 25);
        L($"[B] after 25km: next {Bm.NextBossDistance:F0}m");
        Check(Mathf.Abs(Bm.NextBossDistance - 30000f) < 0.5f, $"B: after 25km the next gate is 30km ({Bm.NextBossDistance:F0})");
        yield return LgRunTo(30100f);
        yield return LgFightAndKill("B", 30);
        Check(Mathf.Abs(Bm.NextBossDistance - 35000f) < 0.5f, $"B: after 30km the next gate is 35km ({Bm.NextBossDistance:F0})");
        SetGod(false);
        yield return EndRun();
    }

    // ---- C: 85 → 90(ボスラッシュ)
    IEnumerator LgBoundary85(string ch)
    {
        L("== C: 85km -> 90km ==");
        yield return BeginRun(ch, BossManager.LastStageId);
        SetGod(true);
        WarpTo(83940f);
        yield return LgRunTo(84100f, 30f);
        Check(!lgStartK.Contains(84), "C: no 84km gate");
        yield return LgFightAndKill("C", 85);
        L($"[C] after 85km: next {Bm.NextBossDistance:F0}m decision={Bm.LastGateDecision}");
        Check(Mathf.Abs(Bm.NextBossDistance - 90000f) < 0.5f, $"C: after the 85km boss the next gate is the 90km rush ({Bm.NextBossDistance:F0})");
        int n0 = lgStartK.Count;
        PlayerController.DebugSpeedScale = LgSpeed;
        float w = 0f;
        while (!Bm.RushActive && w < 150f) { yield return null; w += Time.unscaledDeltaTime; }
        PlayerController.DebugSpeedScale = 1f;
        var between = lgStartK.Skip(n0).Where(k => k > 85 && k < 90).ToList();
        L($"[C] rush active={Bm.RushActive} at {gm.MaxDistance:F0}m rushGate={Bm.RushGateK}");
        Check(between.Count == 0, $"C: no boss at 86-89km ({string.Join(",", between)})");
        Check(Bm.RushActive && gm.MaxDistance >= 89900f && gm.MaxDistance < 90600f, $"C: the 90km running boss rush starts as before (d={gm.MaxDistance:F0})");
        SetGod(false);
        yield return EndRun();
    }

    // ---- R: ラン再開のまま 5km の間を走る(省いた関門が後からまとめて出ない)
    IEnumerator LgResumed(string ch)
    {
        L("== R: run resumed past skipped gates ==");
        yield return BeginRun(ch, BossManager.LastStageId);
        SetGod(true);
        int keepHp = BossManager.NetTestBossHpOverride;
        BossManager.NetTestBossHpOverride = 2000000; // ラン再開の間に倒れないように(倒す時は KillAllBosses)
        WarpTo(19940f);
        float w = 0f;
        while (!(Bm.IsBossPhase && Bm.AliveBossCount > 0) && w < 30f) { yield return null; w += Time.unscaledDeltaTime; }
        yield return WaitBossSpawn(8f);
        yield return new WaitForSecondsRealtime(2.5f);
        Bm.DebugForceResume();
        yield return new WaitForSecondsRealtime(0.5f);
        Check(Bm.RunResumed, "R: the 20km boss resumes the run");
        int n0 = lgStartK.Count;
        PlayerController.DebugSpeedScale = LgSpeed;
        w = 0f;
        while (gm.MaxDistance < 23200f && w < 120f) { yield return null; w += Time.unscaledDeltaTime; }
        PlayerController.DebugSpeedScale = 1f;
        L($"[R] ran to {gm.MaxDistance:F0}m with the 20km boss alive={Bm.AliveBossCount} resumed={Bm.RunResumed}");
        BossManager.NetTestBossHpOverride = keepHp;
        for (int i = 0; i < 20 && Bm.IsBossPhase; i++) { KillAllBosses(); yield return new WaitForSecondsRealtime(0.5f); }
        yield return WaitPhaseEnd(30f);
        yield return new WaitForSecondsRealtime(1.5f);
        L($"[R] after the kill: next {Bm.NextBossDistance:F0}m decision={Bm.LastGateDecision} pendingSkipped={Bm.PendingSkippedCount} phase={Bm.IsBossPhase}");
        Check(!Bm.IsBossPhase && Mathf.Abs(Bm.NextBossDistance - 25000f) < 0.5f, $"R: no pending 21-23km boss; the next gate is 25km ({Bm.LastGateDecision})");
        yield return LgRunTo(25100f);
        yield return LgFightAndKill("R", 25);
        var extra = lgStartK.Skip(n0).ToList();
        Check(extra.SequenceEqual(new[] { 25 }), $"R: exactly one boss phase after the resume, at 25km ({string.Join(",", extra)})");
        Check(Mathf.Abs(Bm.NextBossDistance - 30000f) < 0.5f, $"R: then 30km ({Bm.NextBossDistance:F0})");
        SetGod(false);
        yield return EndRun();
    }

    // ---- K: CONTINUE
    IEnumerator LgContinue(string ch)
    {
        L("== K: CONTINUE ==");
        foreach (var (save, next) in new[] { (20000f, 25), (22500f, 25), (85000f, 90), (87000f, 90) })
        {
            string name = $"K {save / 1000f:0.#}km";
            yield return BeginRun(ch, BossManager.LastStageId);
            SetGod(true);
            WarpTo(save);
            yield return new WaitForSecondsRealtime(1.2f);
            if (Bm.IsBossPhase) { for (int i = 0; i < 20 && Bm.IsBossPhase; i++) { KillAllBosses(); yield return new WaitForSecondsRealtime(0.5f); } yield return WaitPhaseEnd(30f); }
            stopKeepAlive = true;
            yield return null;
            typeof(GameManager).GetMethod("SaveCheckpoint", NP).Invoke(gm, null);
            var cp0 = RunCheckpoint.Load();
            L($"{name}: saved checkpoint {cp0.checkpointDistance:F0}m (d={gm.MaxDistance:F0})");
            yield return ResumeGoHome();
            yield return ResumeContinue(name);
            SetGod(true);
            L($"{name}: resumed at {gm.MaxDistance:F0}m next gate {Bm.NextBossDistance:F0}m");
            Check(Mathf.Abs(Bm.NextBossDistance - next * 1000f) < 0.5f, $"{name}: after CONTINUE the next gate is {next}km ({Bm.NextBossDistance:F0})");
            int n0 = lgStartK.Count;
            if (next < BossManager.RushFirstK)
            {
                yield return LgRunTo(next * 1000f + 100f);
                yield return LgFightAndKill(name, next);
                var got = lgStartK.Skip(n0).ToList();
                Check(got.SequenceEqual(new[] { next }), $"{name}: only the {next}km gate boss on the way ({string.Join(",", got)})");
            }
            else
            {
                PlayerController.DebugSpeedScale = LgSpeed;
                float w = 0f;
                while (!Bm.RushActive && w < 150f) { yield return null; w += Time.unscaledDeltaTime; }
                PlayerController.DebugSpeedScale = 1f;
                var got = lgStartK.Skip(n0).Where(k => k < BossManager.RushFirstK).ToList();
                Check(Bm.RushActive && got.Count == 0, $"{name}: no boss before the 90km rush, the rush starts (d={gm.MaxDistance:F0}, {string.Join(",", got)})");
            }
            SetGod(false);
            yield return EndRun();
        }
    }

    // ---- P: 疾走出発
    IEnumerator LgSprint(string ch)
    {
        L("== P: sprint departure ==");
        bool keepUnlock = SprintRecords.DevUnlockAll;
        SprintRecords.DevUnlockAll = true;
        sprintAfterArrival = LgSprintAfter;
        yield return SprintRunCase("LG30", BossManager.LastStageId, 30000, 0, true, 0, false, false, null, ch, false);
        SprintRecords.DevUnlockAll = keepUnlock;
    }
    IEnumerator LgSprintAfter()
    {
        gm = GameManager.Instance; pc = PlayerController.Instance;
        SetGod(true);
        Check(Bm.IsBossPhase && Bm.CurrentGateIndex == 30, $"P: the sprint arrival fights the 30km gate ({Bm.CurrentGateIndex})");
        for (int i = 0; i < 20 && Bm.IsBossPhase; i++) { KillAllBosses(); yield return new WaitForSecondsRealtime(0.5f); }
        yield return WaitPhaseEnd(30f);
        yield return new WaitForSecondsRealtime(1f);
        L($"[P] after the 30km boss: next {Bm.NextBossDistance:F0}m");
        Check(Mathf.Abs(Bm.NextBossDistance - 35000f) < 0.5f, $"P: after the sprint's 30km boss the next gate is 35km ({Bm.NextBossDistance:F0})");
        int n0 = lgStartK.Count;
        yield return LgRunTo(35100f);
        yield return LgFightAndKill("P", 35);
        Check(lgStartK.Skip(n0).SequenceEqual(new[] { 35 }), $"P: only the 35km boss between 30 and 35km ({string.Join(",", lgStartK.Skip(n0))})");
        SetGod(false);
    }
}
#endif
