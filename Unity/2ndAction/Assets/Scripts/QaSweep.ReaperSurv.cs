#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Reflection;
using System.Text;
using UnityEngine;

// 依頼L(2026-12-05)エステルの追加検証 6: 守り/復活のカードを持って、死神の大鎌を本当に受ける(無敵なし・DebugNoReap なし)。開発版だけ。
//  -qaReaperSurv <dir> [-rsSets none,shield,phoenix,omc,second_wind,second_rise,all] [-rsChar ninja] [-rsKmh 100] [-rsSecs 90] [-rsCond A|C]
//  セットごとに新しいランを始め、100km の先で死神を出す。大鎌が届くたびに 命/Shield/復活の状態 を記録し、
//  守り・復活で生き延びた後も死神が追跡を続けて次の大鎌が来るか(contAfter = 生き延びた後に次に届くまでの最長秒)を見る。
//  死んだら RESULT → ホーム(-qaReaperDeath と同じ流れ)
public partial class QaSweep
{
    IEnumerator ReaperSurvMode()
    {
        Application.targetFrameRate = 60;
        string[] sets = Arg("-rsSets", "none,shield,phoenix,omc,second_wind,second_rise,all").Split(',');
        string ch = Arg("-rsChar", "ninja");
        float kmh = float.Parse(Arg("-rsKmh", "100"), IC), secs = float.Parse(Arg("-rsSecs", "90"), IC);
        string cond = Arg("-rsCond", "A");
        var tsv = new StringBuilder("set\tchar\tcond\tkmh\treachedStrikes\tsurvived\tdied\tdiedAt\treason\tcontAfterMax\tgapMaxAfterSurvive\tshieldBlocks\tphoenixUsed\tomcFired\tsecondWinds\tevents\n");
        foreach (string set in sets)
        {
            yield return BeginRun(ch, "wasteland_road");
            stopKeepAlive = true;
            SetGod(false);
            ReaperBase.DebugNoReap = false;
            GameManager.BlockExpGain = true;
            if (HighSpeedAssist.Instance != null) HighSpeedAssist.Instance.SetEnabled(false);
            yield return new WaitForSeconds(1.0f);
            WarpTo(100150f);
            yield return new WaitForSeconds(0.5f);
            RpFlat();
            float w = 0f;
            while (ReaperBase.Active == null && w < 15f) { yield return null; w += Time.deltaTime; }
            V3Reset();
            switch (set)
            {
                case "shield": V3Apply("shield", 9); break;
                case "phoenix": V3Apply("phoenix", 9); break;
                case "omc": V3Apply("one_more_chance", 9); break;
                case "second_wind": V3Apply("second_wind", 9); break;
                case "second_rise": V3Apply("second_rise", 9); break;
                case "all": foreach (var id in new[] { "shield", "phoenix", "one_more_chance", "second_wind", "second_rise" }) V3Apply(id, 9); break;
            }
            gm.QaResetMapCooldowns();
            V3LivesSet.Invoke(gm, new object[] { gm.maxLives });
            SetKmh(kmh);
            if (ReaperBase.Active != null) Destroy(ReaperBase.Active.gameObject);
            yield return null;
            RpSpawnDeath.Invoke(Bm, null);
            var r = ReaperBase.Active;
            if (r == null) { Warn($"reaperSurv {set}: no reaper"); yield return EndRun(); continue; }
            var chase = r.data.chase;
            int strikes = r.Strikes, reachedN = 0, survived = 0, blocks0 = ShieldFx.Blocks, phoenix0 = gm.PhoenixConsumedCount, sw0 = GameManager.SecondWinds;
            bool omcFired = false;
            float t0 = Time.time, lastAct = -9f, lastFlat = Time.time, survivedAt = -1f, contMax = 0f, gapAfter = 0f;
            var ev = new StringBuilder();
            while (!gm.IsGameOver && Time.time - t0 < secs && r != null)
            {
                float t = Time.time - t0;
                if (cond == "C" && Time.time - lastAct >= 0.12f) { lastAct = Time.time; StartCoroutine(Flick(PlayerController.FlickDirection.Forward)); }
                if (Time.time - lastFlat > 5f) { lastFlat = Time.time; RpFlat(); }
                // 生成済みの区画の障害物/敵で先に倒れない(第1回は木や岩で倒れて PHOENIX を先に使っていた)
                foreach (var ob in FindObjectsByType<ObstacleController>(FindObjectsSortMode.None)) Destroy(ob.gameObject);
                foreach (var en in FindObjectsByType<EnemyController>(FindObjectsSortMode.None)) Destroy(en.gameObject);
                int livesBefore = gm.Lives, shieldBefore = pc.ShieldCharges;
                yield return null;
                if (r == null) break;
                if (pc.OneMoreActive) omcFired = true;
                if (survivedAt >= 0f) gapAfter = Mathf.Max(gapAfter, r.Gap);
                if (r.Strikes != strikes)
                {
                    strikes = r.Strikes;
                    if (r.Gap > chase.captureGap + 0.6f) continue; // 届かなかった大鎌(踏み込みでかわした等)
                    reachedN++;
                    // 大鎌の判定は同じフレームで確定する(ReapPlayer → TryDamagePlayer)。数フレーム待って結果を見る
                    for (int i = 0; i < 3 && !gm.IsGameOver; i++) yield return null;
                    string e = $"t={t:F1} lives {livesBefore}->{gm.Lives} shield {shieldBefore}->{pc.ShieldCharges} phoenixUsed={gm.PhoenixConsumedCount - phoenix0} omc={pc.OneMoreActive} sw={GameManager.SecondWinds - sw0} dead={gm.IsGameOver}";
                    ev.Append(e).Append("; ");
                    L($"[reaperSurv] {set}: strike {e}");
                    if (!gm.IsGameOver)
                    {
                        survived++;
                        if (survivedAt >= 0f) contMax = Mathf.Max(contMax, t - survivedAt);
                        survivedAt = t;
                    }
                }
            }
            float el = Time.time - t0;
            if (!gm.IsGameOver && survivedAt >= 0f) contMax = Mathf.Max(contMax, el - survivedAt); // 最後に生き延びてから終わりまで届かなかった分
            bool died = gm.IsGameOver;
            string row = $"{set}\t{ch}\t{cond}\t{kmh:0}\t{reachedN}\t{survived}\t{died}\t{(died ? el : -1f):0.0}\t{(died ? gm.DeathReason : "-")}\t{contMax:0.0}\t{gapAfter:0.0}\t{ShieldFx.Blocks - blocks0}\t{gm.PhoenixConsumedCount - phoenix0}\t{omcFired}\t{GameManager.SecondWinds - sw0}\t{ev}";
            tsv.AppendLine(row);
            System.IO.File.WriteAllText(System.IO.Path.Combine(outDir, "reaper_surv.tsv"), tsv.ToString());
            L($"[reaperSurv] {row.Replace('\t', ' ')}");
            // 生き延びた後も追跡が続く: 生き延びた後、次の届く大鎌(または死)まで 15 秒以内
            if (survived > 0) Check(contMax <= 15f, $"reaperSurv {set}: the reaper keeps chasing after a survived strike (longest {contMax:F1}s)");
            bool byReaper = !died || (gm.DeathReason ?? "").StartsWith("Reaper");
            Check(byReaper, $"reaperSurv {set}: death came from the reaper ({gm.DeathReason})");
            if (set == "none") Check(died && reachedN == 1, $"reaperSurv none: the first reached strike kills ({reachedN}, died={died})");
            else if (set == "shield" || set == "phoenix" || set == "omc" || set == "all") Check(survived >= 1, $"reaperSurv {set}: the card lets the player survive at least one strike (survived {survived})");
            // SECOND WIND(回復)/ SECOND RISE(上昇)は倒れる被弾を防ぐカードではない → 生き延びたかは記録だけ
            ReaperBase.DebugNoReap = false;
            GameManager.BlockExpGain = false; PlayerController.DebugSpeedScale = 1f;
            BossManager.SuppressGates = false;
            if (EncounterDirector.Instance != null) EncounterDirector.Instance.enabled = true;
            if (died)
            {
                float w2 = 0f; while (w2 < gm.retryDelayAfterGameOver + 1.2f) { yield return null; w2 += Time.unscaledDeltaTime; }
                Check(gm.ResultShown && gm.RetryAllowedNow && (r == null || r.RunEnded), $"reaperSurv {set}: RESULT shown and the reaper stopped after death");
                var old = gm;
                typeof(GameManager).GetMethod("RetryWithTransition", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(gm, null);
                w2 = 0f; while ((GameManager.Instance == null || GameManager.Instance == old) && w2 < 8f) { yield return null; w2 += Time.unscaledDeltaTime; }
                float wt = 0f; while (Time.timeScale <= 0f && wt < 2f) { yield return null; wt += Time.unscaledDeltaTime; }
                Check(GameManager.Instance != null && GameManager.Instance != old && Time.timeScale > 0f, $"reaperSurv {set}: back to HOME");
                gm = GameManager.Instance;
                stopKeepAlive = false;
                yield return new WaitForSecondsRealtime(0.8f);
            }
            else
            {
                stopKeepAlive = false;
                yield return EndRun();
            }
        }
    }
}
#endif
