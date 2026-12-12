#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Linq;
using UnityEngine;

// 30 秒の公式宣伝動画(2026-12-13、Docs/PromoTrailer30_2026-12-13)の撮影: QaSweep -storeCapture の場面 t30_*(撮影用ビルドだけ。ゲームの仕様は変えない)
//  t30_rush            : 昼の荒野街道を高速で走り、前の敵の群れを次々に倒す(補助 ON = 製品の既定。カードの能力は実際の3択で取れる組)
//  t30s-<キャラ>-<マップ>-<距離> : キャラごとの戦い方(平らな所で敵の群れへ。補助 ON)
//  t30_boss            : 関門のボスを倒す → (報酬・初めての脱出の説明は録らずに閉じる)→ 長押しで脱出の輪を溜め、途中で離して走り続ける
//  ボスの見せ場は pv_boss_*(QaSweep.PromoCapture.cs)、締めの夜明けの道は pv_road(-pvRoadAt 35000)をそのまま使う
public partial class QaSweep
{
    IEnumerator T30Shot(string s)
    {
        if (s == "t30_rush") return T30Rush(s, Arg("-t30RushChar", "swordsman"), T30F("-t30RushAt", 8000f));
        if (s == "t30_boss") return T30Boss(s, Arg("-t30BossChar", "swordsman"), (int)WildBossKind.Griffin, T30F("-t30BossAt", 12150f));
        if (s.StartsWith("t30s-"))
        {
            var p = s.Split('-');
            if (p.Length >= 4) return T30Style(s, p[1], p[2], float.Parse(p[3], System.Globalization.CultureInfo.InvariantCulture));
        }
        return null;
    }

    float T30F(string key, float def) => float.Parse(Arg(key, def.ToString(System.Globalization.CultureInfo.InvariantCulture)), System.Globalization.CultureInfo.InvariantCulture);

    // 前に敵の群れを出す(画面の右端より先)。種類はそのマップで今出ている普通の敵から選ぶ(居なければゴブリン)。間隔は少しずつ変える
    void T30Wave(int count, float ahead, float gap)
    {
        var ids = FindObjectsByType<EnemyController>(FindObjectsSortMode.None)
            .Where(e => e != null && e.isActiveAndEnabled && e.Definition != null && e.Definition.category == EnemyCategory.Normal)
            .Select(e => e.Definition.enemyId).Distinct().ToList();
        if (ids.Count == 0) ids.Add("goblin");
        float x = ahead;
        for (int i = 0; i < count; i++)
        {
            string id = i % 4 == 1 ? "goblin_elite" : ids[Random.Range(0, ids.Count)];
            var e = HaSpawn(x, id);
            if (e != null) { AeHp.SetValue(e, -1); HaEnsureHp.Invoke(e, null); }
            x += gap * Random.Range(0.6f, 1.5f);
        }
    }

    // 見た目の分かるカードの能力(炎・雷・風・氷。どれもラン中の3択で取れるカード)
    static readonly string[] T30Fx = { "flame_blade", "thunder_strike", "chain_lightning", "inferno", "tornado", "frost_edge", "attack_speed_up", "double_attack" };
    void T30ApplyFx(int lv)
    {
        var got = new System.Collections.Generic.List<string>();
        foreach (var id in T30Fx) { var cd = CardDatabase.FindBaseById(id); if (cd != null) { gm.ApplyCardEffectsStacked(cd, lv); got.Add(id); } }
        L($"[t30] fx cards Lv{lv}: {string.Join(",", got)}");
    }

    IEnumerator T30Rush(string name, string ch, float distance)
    {
        yield return ScBegin(ch, "wasteland_road", distance, 9);
        T30ApplyFx(int.Parse(Arg("-t30FxLv", "3")));
        GameManager.BlockExpGain = true; // 撮影の途中で3択が出ないように
        yield return new WaitForSeconds(3f); // ワープ直後の生成が落ち着くまで(地形・敵はそのマップの普通の出方)
        L($"[t30] {name}: {ch} at {gm.MaxDistance:F0}m speed {pc.CurrentAutoRunSpeed * 3.6f:F0}km/h");
        ScRecStart(name);
        int waves = int.Parse(Arg("-t30Waves", "6"));
        for (int w = 0; w < waves; w++)
        {
            T30Wave(4, PfOffscreenAhead(1.5f), 1.8f);
            for (int i = 0; i < 4; i++) { yield return ScWait(0.35f); if (i == 3) ScStill($"w{w}"); }
        }
        yield return ScWait(1.5f);
        yield return ScRecStop();
        GameManager.BlockExpGain = false;
        yield return ScEnd();
    }

    IEnumerator T30Style(string name, string ch, string stage, float distance)
    {
        yield return ScBegin(ch, stage, distance, 8);
        GameManager.BlockExpGain = true;
        yield return new WaitForSeconds(3f);
        L($"[t30] {name}: {ch} {stage} at {gm.MaxDistance:F0}m speed {pc.CurrentAutoRunSpeed * 3.6f:F0}km/h");
        ScRecStart(name);
        for (int w = 0; w < 4; w++)
        {
            T30Wave(3, PfOffscreenAhead(1.5f), 2.0f);
            for (int i = 0; i < 4; i++) { yield return ScWait(0.4f); if (i == 3) ScStill($"w{w}"); }
        }
        yield return ScWait(1.2f);
        yield return ScRecStop();
        GameManager.BlockExpGain = false;
        yield return ScEnd();
    }

    IEnumerator T30Boss(string name, string ch, int kind, float distance)
    {
        yield return ScBegin(ch, "wasteland_road", distance, 10);
        T30ApplyFx(int.Parse(Arg("-t30FxLv", "3")));
        var hsa = HighSpeedAssist.Instance;
        if (hsa != null) hsa.SetAutoInBoss(true);
        yield return new WaitForSeconds(1.5f);
        var bm = FindFirstObjectByType<BossManager>();
        if (bm == null) { L("[t30] no BossManager"); yield return ScEnd(); yield break; }
        yield return ScWaitReach(ScFlatStage(160f, 1600f));
        bm.DebugSpawnBossForTest(0, kind);
        yield return null;
        autoPickHold = true; scGuideHold = true;
        ScRecStart(name + "_fight");
        float killAt = T30F("-t30KillAt", 9f), t = 0f;
        bool killed = false;
        while (t < 60f)
        {
            yield return ScWait(0.25f); t += 0.25f;
            var boss = FindObjectsByType<WildBossBase>(FindObjectsSortMode.None).FirstOrDefault(b => b != null && b.isActiveAndEnabled && !b.IsDead);
            if (boss == null) { if (t > 6f) { killed = true; L($"[t30] {name}: boss down at {t:F1}s"); break; } continue; }
            if (boss.IsEntering) continue;
            if (t >= killAt && boss.DebugKillWithAttack(BossFinalAttack.Forward)) { killed = true; L($"[t30] {name}: finish at {t:F1}s"); ScStill("finish"); break; }
        }
        // 撃破の演出の終わりまで(報酬の3択が出たら止める)
        float w = 0f;
        while (!gm.IsRewardSequenceWaitingForSelection && w < 8f) { yield return ScWait(0.1f); w += 0.1f; }
        yield return ScWait(0.4f);
        yield return ScRecStop();
        L($"[t30] {name}: killed={killed} reward={gm.IsRewardSequenceWaitingForSelection}");
        var seq = FindFirstObjectByType<RewardCardSequence>();
        int pick = ScPickIndex(seq);
        if (seq != null && gm.IsRewardSequenceWaitingForSelection) { seq.OnCardClicked(pick); yield return new WaitForSecondsRealtime(0.6f); seq.OnCardClicked(pick); }
        autoPickHold = false;
        // 初めての脱出の説明(製品でも初めての1回だけ)は録らずに閉じる
        w = 0f;
        while (!FirstRunGuide.Open && w < 6f) { yield return new WaitForSecondsRealtime(0.1f); w += 0.1f; }
        if (FirstRunGuide.Open) { yield return new WaitForSecondsRealtime(0.5f); FirstRunGuideDebug.Answer(0); }
        scGuideHold = false;
        yield return new WaitForSecondsRealtime(1.0f);
        L($"[t30] {name}: escape available={gm.EscapeAvailable}");
        // 長押しで脱出の輪を溜め、途中で離して走り続ける(脱出しない)
        float zone = ScFlatAhead(60f, 400f);
        yield return ScWaitReach(zone);
        var tm = TerrainManager.Instance;
        if (tm != null) { tm.enemySpawnChance = 0f; tm.ClearAllEnemies(); }
        GameManager.BlockExpGain = true; // 走り続ける所で3択が出ないように(撮影の間だけ)
        ScRecStart(name + "_escape");
        yield return ScWait(0.6f);
        int holdFrames = Mathf.RoundToInt(T30F("-t30Hold", 2.1f) * 60f);
        for (int f = 0; f < holdFrames && !gm.IsGameOver; f++) { GameInput.Inject(GameAction.Hold); if (f == holdFrames - 10) ScStill("hold"); yield return null; }
        L($"[t30] {name}: released after {holdFrames} frames (game over={gm.IsGameOver})");
        yield return ScWait(1.2f);
        ScStill("released");
        T30Wave(4, PfOffscreenAhead(1.5f), 1.6f);
        for (int i = 0; i < 8; i++) { yield return ScWait(0.5f); if (i % 2 == 1) ScStill($"run{i}"); }
        yield return ScRecStop();
        GameManager.BlockExpGain = false;
        if (tm != null) tm.enemySpawnChance = 1f;
        yield return ScEnd();
    }
}
#endif
