#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;

// 依頼L(2026-12-05): 死神の追跡の実測(ソロ)。開発版だけ。
//  -qaReaperChase <dir> [-rpChars all|a,b] [-rpKmh 100,200,300,500,900] [-rpConds ABCTDEF] [-rpSecs 25] [-rpFps 60]
//  キャラごとに荒野 100km の先で、条件 × 速度ごとに死神を出し直し(登場からの時間を揃える)、追跡の間合いを測る。
//   A 通常走行 / B 前攻撃(フリック)を 0.6 秒ごと / C 前攻撃(フリック)を最短間隔(0.12 秒ごと)/ T タップ攻撃を最短間隔 /
//   D 固有の動き: 前/上/下のフリックを 0.12 秒ごとに順に(忍者の突進/スライド・吸血鬼の霧・猫の跳び・空中の急降下など。上はジャンプも使う)
//   E 速度カード(SPEED UP Lv9)+ A / F 速度カード + C / G FINAL DRIVE Lv9(走行の速さに入らない加速)+ A
//  2026-12-05 エステルの追加検証: H SPEED UP Lv9 + FINAL DRIVE Lv9 + 前攻撃連打 / X SPEED UP Lv9 + FE(SPEED UP)+ 前攻撃連打 /
//   P 前攻撃連打を 3 秒 → 休み 2 秒の繰り返し(加速の終わり直後の再加速)/ Q 巡航を 4 秒ごとに ×1.6 と ×1 で上下 + 前攻撃連打 /
//   K 前/上/下/後ろの攻撃を 0.12 秒ごとに順に(大鎌を攻撃でかわし続けられるか)
//   -rpHitch 10:0.3 = 10 秒ごとに 0.3 秒の処理落ち(メインスレッドを止める)。maxNoReach = 届いた大鎌の間の最長秒(最初は開始から)
//  -rpLegacy 1 で修正前の追う基準(巡航の速さだけ)に戻して測る(修正前後の比較)
//  速さは「カードなしで指定 km/h」に合わせてからカードを付ける(E/F は指定 × カードの倍率)
//  無敵 + 大鎌で終わらない(DebugNoReap)。穴/障害物/敵/ボスの関門なし
//  → reaper_chase.tsv(1ケース1行)/ reaper_series.tsv(0.25 秒ごと)
public partial class QaSweep
{
    static readonly MethodInfo RpSpawnDeath = typeof(BossManager).GetMethod("SpawnDeath", BindingFlags.NonPublic | BindingFlags.Instance);

    void RpFlat()
    {
        var tmz = TerrainManager.Instance; if (tmz == null) return;
        float lx0 = FloatingOrigin.ToLogical(pc.transform.position.x);
        tmz.SetResumeFlatZone(lx0 - 50f, lx0 + 12000f);
        tmz.enemySpawnChance = 0f;
        var os = FindFirstObjectByType<ObstacleSpawner>(); if (os != null) os.enabled = false;
        foreach (var ob in FindObjectsByType<ObstacleController>(FindObjectsSortMode.None)) Destroy(ob.gameObject);
        if (EncounterDirector.Instance != null) EncounterDirector.Instance.enabled = false;
        BossManager.SuppressGates = true;
        foreach (var e in FindObjectsByType<EnemyController>(FindObjectsSortMode.None)) Destroy(e.gameObject);
    }

    IEnumerator ReaperChaseMode()
    {
        int fps = int.Parse(Arg("-rpFps", "60"));
        Application.targetFrameRate = fps; QualitySettings.vSyncCount = 0;
        var chars = Arg("-rpChars", "all") == "all" ? CharacterDatabase.AllCharacters.Select(c => c.characterId).ToArray() : Arg("-rpChars", "swordsman").Split(',');
        var kmhs = Arg("-rpKmh", "100,200,300,500,900").Split(',').Select(s => float.Parse(s, IC)).ToArray();
        string conds = Arg("-rpConds", "ABCTDEF");
        ReaperBase.LegacyCruiseBasis = Arg("-rpLegacy", "0") == "1";
        float pulse = float.Parse(Arg("-rpPulse", "1.6"), IC); // Q の巡航の上げ幅
        float secs = float.Parse(Arg("-rpSecs", "25"), IC);
        var hitchA = Arg("-rpHitch", "0:0").Split(':'); float hitchEvery = float.Parse(hitchA[0], IC), hitchFor = float.Parse(hitchA[1], IC);
        var tsv = new StringBuilder("char\tcond\tkmh\tfps\tcruiseKmh\tactualKmh\textraMps\tgapStart\tgapMean\tgapMax\tgapLast5\tleftEdge\tescapeLine\toffSec\tlongestOff\tbackToScreenSec\treacqMax\treaperMeanMps\tstrikes\treached\tfirstCaptureSec\tcapturedSec\tattacks\ttapAttacks\tmaxNoReach\tgapMaxAfterCap\thitches\n");
        var series = new StringBuilder("char\tcond\tkmh\tt\tgap\tleftEdge\tplayerMps\tcruiseMps\treaperMps\tfollowMps\treacq\tphase\tfwdExtra\n");
        L($"[reaperChase] chars={string.Join(",", chars)} kmh={string.Join("/", kmhs)} conds={conds} secs={secs} fps={fps} legacy={ReaperBase.LegacyCruiseBasis}");
        foreach (var ch in chars)
        {
            yield return BeginRun(ch, "wasteland_road");
            SetGod(true);
            ReaperBase.DebugNoReap = true;
            GameManager.BlockExpGain = true;
            stopKeepAlive = true;
            if (HighSpeedAssist.Instance != null) HighSpeedAssist.Instance.SetEnabled(false);
            yield return new WaitForSeconds(1.0f);
            WarpTo(100150f);
            yield return new WaitForSeconds(0.5f);
            RpFlat();
            float w = 0f;
            while (ReaperBase.Active == null && w < 15f) { yield return null; w += Time.deltaTime; }
            Check(ReaperBase.Active != null, $"reaperChase {ch}: the reaper spawns after 100km");
            foreach (char cond in conds)
                foreach (float kmh in kmhs)
                {
                    RpFlat();
                    V3Reset();
                    SetKmh(kmh);
                    if (cond == 'E' || cond == 'F' || cond == 'H' || cond == 'X') V3Apply("speed_up", 9);
                    if (cond == 'G' || cond == 'H') V3Apply("final_drive", 9);
                    if (cond == 'X') { FinalEvolution.DebugMakeReady("speed_up"); Check(FinalEvolution.Activate("speed_up"), $"reaperChase {ch} X: FE speed_up activates"); FinalEvolution.DebugSetRemaining("speed_up", 9999f); }
                    // 死神を出し直す(登場からの時間・再追跡の状態を揃える)
                    if (ReaperBase.Active != null) Destroy(ReaperBase.Active.gameObject);
                    yield return null;
                    RpSpawnDeath.Invoke(Bm, null);
                    var r = ReaperBase.Active;
                    if (r == null) { Warn($"reaperChase {ch} {cond} {kmh}: no reaper"); continue; }
                    w = 0f;
                    while (r != null && r.CurrentPhase != ReaperBase.Phase.Chase && r.CurrentPhase != ReaperBase.Phase.Captured && w < 30f) { yield return null; w += Time.deltaTime; if (w % 5f < Time.deltaTime) RpFlat(); }
                    if (r == null) continue;
                    var chaseData = r.data.chase;
                    float t0 = Time.time, lastAct = -9f, lastSample = -9f, lastFlat = Time.time;
                    double x0 = FloatingOrigin.ToLogical(pc.transform.position.x);
                    float cruiseSum = 0f, reaperSum = 0f, gapSum = 0f, gapMax = 0f, last5Sum = 0f, off = 0f, longest = 0f, cur = 0f, reacqMax = 0f;
                    float firstCapture = -1f, captured = 0f, backToScreen = -1f, offStartedAt = -1f;
                    int n = 0, last5N = 0, strikes0 = r.Strikes, reached = 0, lastStrikes = r.Strikes, attacks = 0, tap0 = PlayerController.TapAttacks;
                    float gapStart = r.Gap, leftEdgeSum = 0f, lastReachT = 0f, maxNoReach = 0f, gapMaxAfterCap = 0f, nextHitch = hitchEvery;
                    int hitches = 0; bool pulseHigh = false;
                    while (Time.time - t0 < secs && r != null)
                    {
                        float t = Time.time - t0;
                        bool flick = cond == 'C' || cond == 'F' || cond == 'B' || cond == 'D' || cond == 'H' || cond == 'X' || cond == 'K' || cond == 'Q' || (cond == 'P' && t % 5f < 3f);
                        if (cond == 'Q' && (t % 8f < 4f) != pulseHigh) { pulseHigh = !pulseHigh; SetKmh(kmh * (pulseHigh ? pulse : 1f)); }
                        if (hitchEvery > 0f && t >= nextHitch) { nextHitch += hitchEvery; hitches++; System.Threading.Thread.Sleep(Mathf.RoundToInt(hitchFor * 1000f)); }
                        float interval = cond == 'B' ? 0.6f : 0.12f;
                        if ((flick || cond == 'T') && Time.time - lastAct >= interval)
                        {
                            lastAct = Time.time; attacks++;
                            if (cond == 'T') PlayerController.DebugTapNow = true;
                            else if (cond == 'K') StartCoroutine(Flick(attacks % 4 == 1 ? PlayerController.FlickDirection.Forward : attacks % 4 == 2 ? PlayerController.FlickDirection.Up : attacks % 4 == 3 ? PlayerController.FlickDirection.Down : PlayerController.FlickDirection.Backward));
                            else if (cond == 'D') StartCoroutine(Flick(attacks % 3 == 1 ? PlayerController.FlickDirection.Forward : attacks % 3 == 2 ? PlayerController.FlickDirection.Up : PlayerController.FlickDirection.Down));
                            else StartCoroutine(Flick(PlayerController.FlickDirection.Forward));
                        }
                        yield return null;
                        if (r == null) break;
                        float dt = Time.deltaTime;
                        if (Time.time - lastFlat > 5f) { lastFlat = Time.time; RpFlat(); }
                        n++;
                        cruiseSum += pc.CurrentAutoRunSpeed; reaperSum += r.ReaperSpeed; gapSum += r.Gap; leftEdgeSum += r.LeftEdgeGap;
                        gapMax = Mathf.Max(gapMax, r.Gap); reacqMax = Mathf.Max(reacqMax, r.Reacquire);
                        if (t >= secs - 5f) { last5Sum += r.Gap; last5N++; }
                        if (r.OffScreen) { off += dt; cur += dt; longest = Mathf.Max(longest, cur); if (offStartedAt < 0f) offStartedAt = t; }
                        else { if (cur > 0f && backToScreen < 0f) backToScreen = t - offStartedAt; cur = 0f; }
                        if (r.CurrentPhase == ReaperBase.Phase.Captured) { captured += dt; if (firstCapture < 0f) firstCapture = t; }
                        if (r.Strikes != lastStrikes) { lastStrikes = r.Strikes; if (r.Gap <= chaseData.captureGap + 0.6f) { reached++; maxNoReach = Mathf.Max(maxNoReach, t - lastReachT); lastReachT = t; } }
                        if (firstCapture >= 0f) gapMaxAfterCap = Mathf.Max(gapMaxAfterCap, r.Gap);
                        if (Time.time - lastSample >= 0.25f)
                        {
                            lastSample = Time.time;
                            series.AppendLine($"{ch}\t{cond}\t{kmh:0}\t{t:0.00}\t{r.Gap:0.00}\t{r.LeftEdgeGap:0.00}\t{r.PlayerSpeed:0.00}\t{pc.CurrentAutoRunSpeed:0.00}\t{r.ReaperSpeed:0.00}\t{r.FollowSpeed:0.00}\t{r.Reacquire:0.00}\t{r.CurrentPhase}\t{r.ForwardExtra:0.00}");
                        }
                    }
                    if (FinalEvolution.IsActive("speed_up")) FinalEvolution.DebugEnd("speed_up");
                    if (r == null) continue;
                    float el = Mathf.Max(0.01f, Time.time - t0);
                    double dx = FloatingOrigin.ToLogical(pc.transform.position.x) - x0;
                    float actual = (float)(dx / el), cruiseM = cruiseSum / Mathf.Max(1, n);
                    float le = leftEdgeSum / Mathf.Max(1, n);
                    string row = $"{ch}\t{cond}\t{kmh:0}\t{fps}\t{cruiseM * 3.6f:0.0}\t{actual * 3.6f:0.0}\t{actual - cruiseM:0.00}\t{gapStart:0.0}\t{gapSum / Mathf.Max(1, n):0.0}\t{gapMax:0.0}\t{(last5N > 0 ? last5Sum / last5N : 0f):0.0}\t{le:0.0}\t{le * chaseData.escapeScreenFraction:0.0}\t{off:0.0}\t{longest:0.0}\t{backToScreen:0.0}\t{reacqMax:0.00}\t{reaperSum / Mathf.Max(1, n):0.0}\t{r.Strikes - strikes0}\t{reached}\t{firstCapture:0.0}\t{captured:0.0}\t{attacks}\t{PlayerController.TapAttacks - tap0}\t{Mathf.Max(maxNoReach, el - lastReachT):0.0}\t{gapMaxAfterCap:0.0}\t{hitches}";
                    tsv.AppendLine(row);
                    L($"[reaperChase] {row.Replace('\t', ' ')}");
                    System.IO.File.WriteAllText(System.IO.Path.Combine(outDir, "reaper_chase.tsv"), tsv.ToString());
                    System.IO.File.WriteAllText(System.IO.Path.Combine(outDir, "reaper_series.tsv"), series.ToString());
                }
            ReaperBase.DebugNoReap = false;
            stopKeepAlive = false;
            SetGod(false); GameManager.BlockExpGain = false; PlayerController.DebugSpeedScale = 1f;
            BossManager.SuppressGates = false;
            if (EncounterDirector.Instance != null) EncounterDirector.Instance.enabled = true;
            yield return EndRun();
        }
    }
}
#endif
