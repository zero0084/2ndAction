#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using System.Text;
using UnityEngine;

// 2026-11-29 依頼⑦の続き: マルチの三姉妹戦で「攻撃できなかった理由」を人ごとに分ける(HOST の記録)。
//  毎フレーム、生きている姉妹がいる間、各プレイヤーを次のどれかに数える:
//   choosing = カード選択中 / down = ダウン・脱落 / late = 戦闘範囲に着いていない(後ろから追いつく途中) /
//   present  = 戦闘範囲にいて戦える。present のうち reach = どれかの姉妹の体に近接が届く所にいる、targeted = 姉妹に狙われている
//  姉妹ごと(前半3人・後半の三人同時)の区切りで SISSHARE 行を出す。命中はダメージの記録(Damage id= attacker=)と合わせて sis4.py が集計
public partial class NetAutoTest
{
    class SsAcc { public float alive, present, choosing, down, late, reach, targeted; }
    readonly Dictionary<int, SsAcc> ssAcc = new Dictionary<int, SsAcc>();
    string ssPhase = ""; float ssLogNext;

    void SisShareTick()
    {
        if (!NetCombat.Authority || !NetMatch.Active) return;
        var fin = ReaperFinaleBattle.Instance;
        string phase = fin == null ? "" : fin.Current == ReaperFinaleBattle.Stage.Solo ? "solo" + fin.SoloIndex : fin.Current == ReaperFinaleBattle.Stage.Group ? "group" : "";
        if (phase != ssPhase)
        {
            if (ssPhase.Length > 0) SisShareFlush(ssPhase);
            ssPhase = phase; ssAcc.Clear();
        }
        if (phase.Length == 0) return;
        var live = new List<ReaperSisterBoss>();
        foreach (var s in ReaperSisterBoss.All) if (s != null && !s.IsDead && !s.Retreating && s.isActiveAndEnabled) live.Add(s);
        if (live.Count == 0) return;
        float dt = Time.deltaTime;
        double anchor = NetCombat.HoldAnchorLX;
        float arenaMin = anchor == 0.0 ? float.MinValue : (float)(anchor - FloatingOrigin.Offset) - BossHalt.ArenaBehind - 6f;
        void Count(int pn, Transform t, bool choosing)
        {
            if (pn <= 0) return;
            if (!ssAcc.TryGetValue(pn, out var a)) ssAcc[pn] = a = new SsAcc();
            a.alive += dt;
            if (!NetMatch.IsPlayerActive(pn)) { a.down += dt; return; }
            if (choosing) { a.choosing += dt; return; }
            if (t == null || t.position.x < arenaMin) { a.late += dt; return; }
            a.present += dt;
            bool reach = false, tgt = false;
            foreach (var s in live) { if (s.MeleeReachableFor(t.position)) reach = true; if (s.CurrentTargetPlayer == pn) tgt = true; }
            if (reach) a.reach += dt;
            if (tgt) a.targeted += dt;
        }
        var pc = PlayerController.Instance;
        Count(NetCombat.LocalPlayerNumber, pc != null ? pc.transform : null, pc != null && pc.NetIsChoosing);
        foreach (NetPlayer p in NetPlayer.All)
        {
            if (p == null || p.IsOwner || !p.IsSpawned) continue;
            Count(p.PlayerNumber, p.Avatar != null ? p.Avatar.transform : null, NetMatch.IsPlayerChoosing(p.PlayerNumber));
        }
        if (Time.unscaledTime >= ssLogNext)
        {
            ssLogNext = Time.unscaledTime + 1f;
            var sb = new StringBuilder();
            foreach (var s in live) sb.Append($" {s.sister}@{s.transform.position.x:F1}->P{s.CurrentTargetPlayer}");
            if (pc != null) sb.Append($" | P{NetCombat.LocalPlayerNumber}@{pc.transform.position.x:F1}");
            foreach (NetPlayer p in NetPlayer.All) if (p != null && !p.IsOwner && p.IsSpawned && p.Avatar != null) sb.Append($" P{p.PlayerNumber}@{p.Avatar.transform.position.x:F1}");
            L($"SISPOS {phase} arenaMin={arenaMin:F1} switches={ReaperSisterBoss.ShareSwitches}{sb}");
        }
    }

    // ---- 実際に組めるデッキ(Docs/BuildLab/builds_v1.json の型)と育成段階 ----
    //  -netAutoNatBuild <型の名前> -netAutoNatBuildFile <json> -netAutoNatGrowth 0|9 [-netAutoNatMastery 0..5]
    //   ホームで: デッキ/キャラカードを育成段階の Lv で持たせて装備(QaSweep.BuildLab と同じ手順。試験専用の保存ファイルの中だけ)
    //  -netAutoCondDeckLv t:lv … t 秒目に、デッキのカードをランの中で lv まで取った状態にする(部分試験の「完成ビルド」と同じ。上限 Lv9)
    string natBuild = "", natBuildFile = ""; int natGrowth, natMastery; bool natBuildDone;
    float condDeckAt = -1f; int condDeckLv = 9; bool condDeckDone;
    bool ParseSisArg(string a, string next)
    {
        switch (a)
        {
            case "-netAutoNatBuild": natBuild = next; return true;
            case "-netAutoNatBuildFile": natBuildFile = next; return true;
            case "-netAutoNatGrowth": int.TryParse(next, out natGrowth); return true;
            case "-netAutoNatMastery": int.TryParse(next, out natMastery); return true;
            case "-netAutoCondDeckLv": { var p = next.Split(':'); if (p.Length == 2) { float.TryParse(p[0], out condDeckAt); int.TryParse(p[1], out condDeckLv); } condOn = true; return true; }
        }
        return false;
    }

    void NatApplyBuild(GameManager gm)
    {
        if (natBuildDone || string.IsNullOrEmpty(natBuild)) return;
        natBuildDone = true;
        QaSweep.BlBuild b = null;
        try
        {
            var file = JsonUtility.FromJson<QaSweep.BlBuildFile>(System.IO.File.ReadAllText(natBuildFile));
            foreach (var x in file.builds) if (x.name == natBuild) b = x;
        }
        catch (System.Exception e) { L($"NATBUILD file error {e.Message}"); }
        if (b == null) { L($"NATBUILD {natBuild} NOT FOUND in {natBuildFile}"); return; }
        int lv = natGrowth >= 9 ? 9 : 1;
        string Key(string id) => string.IsNullOrEmpty(id) ? "" : lv > 1 ? CardDataMigration.LegacyToKey(id, lv) : id;
        var ids = new List<string>();
        foreach (var id in b.deck ?? new string[0]) if (!string.IsNullOrEmpty(id) && !ids.Contains(id)) ids.Add(id);
        foreach (var id in b.charCards ?? new string[0]) if (!string.IsNullOrEmpty(id) && !ids.Contains(id)) ids.Add(id);
        foreach (var id in ids) CardInventory.AddCard(id, lv, 16);
        int mastery = Mathf.Clamp(natMastery, 0, CardMastery.MaxStars);
        if (mastery > 0)
        {
            var mw = new CardMastery.SaveWrapper();
            foreach (var id in ids) mw.cards.Add(new CardMastery.Entry { cardId = id, level = mastery, awakened = mastery >= CardMastery.MaxStars, maxReached = true });
            SaveStore.SetString(CardMastery.SaveKey, JsonUtility.ToJson(mw));
            CardMastery.ReloadFromPrefs();
        }
        UnlockRules.DevUnlockAll = true;
        gm.SetSelectedCharacter(b.character);
        gm.SetCharacterCardOwner(b.character);
        var cc = b.charCards ?? new string[0];
        var ccSet = new List<string>();
        for (int s = 0; s < GameManager.CharacterCardSlotCount; s++)
        {
            string id = s < cc.Length ? cc[s] : "";
            bool ok = string.IsNullOrEmpty(id) ? gm.EquipCharacterCard(s, null, 1) : gm.EquipCharacterCard(s, Key(id), lv);
            ccSet.Add(string.IsNullOrEmpty(id) ? "-" : (ok ? Key(id) : "FAILED:" + id));
        }
        var deck = new List<string>();
        foreach (var id in b.deck ?? new string[0]) deck.Add(Key(id));
        gm.SetDeck(deck);
        SaveStore.Save();
        L($"NATBUILD {b.name} char={b.character} growth=G{lv} mastery={mastery} deck={gm.DeckCards.Count} [{string.Join(",", gm.DeckCards)}] charCards=[{string.Join(",", ccSet)}]");
    }

    void CondDeckTick(GameManager gm)
    {
        if (condDeckAt < 0f || condDeckDone || runTime < condDeckAt || gm == null || !gm.HasStarted || gm.IsGameOver) return;
        condDeckDone = true;
        int n = 0;
        var seen = new HashSet<string>();
        foreach (var key in gm.DeckCards)
        {
            string baseId = CardVariant.IsVariantKey(key) ? CardVariant.Parse(key)?.mainId : key;
            if (string.IsNullOrEmpty(baseId) || !seen.Add(baseId)) continue;
            var c = CardDatabase.FindById(baseId);
            if (c != null) { gm.DebugApplyRunCard(c, Mathf.Clamp(condDeckLv, 1, GameManager.MaxRunCardLevel)); n++; }
        }
        var pc = PlayerController.Instance;
        L($"COND deck Lv{condDeckLv}: applied {n} cards bossHpMul={gm.BossHpMultiplier:F2} lives={gm.Lives}/{gm.MaxLives} atk={(pc != null ? pc.EffectiveBossAttackPower : 0)}");
    }

    void SisShareFlush(string phase)
    {
        var sb = new StringBuilder();
        var keys = new List<int>(ssAcc.Keys); keys.Sort();
        foreach (int pn in keys)
        {
            var a = ssAcc[pn];
            sb.Append($" P{pn}[alive={a.alive:F1} present={a.present:F1} choosing={a.choosing:F1} down={a.down:F1} late={a.late:F1} reach={a.reach:F1} targeted={a.targeted:F1} targetedTotal={ReaperSisterBoss.TargetedSeconds(pn):F1}]");
        }
        L($"SISSHARE {phase} share={ReaperSisterBoss.ShareTargets} switches={ReaperSisterBoss.ShareSwitches} travelFrames={WildBossBase.GapTravelFrames} moves={ReaperSisterBoss.TotalMoves} sisAlive={ReaperSisterBoss.StatAliveSeconds:F1} sisBroken={ReaperSisterBoss.StatBrokenSeconds:F1}{sb}");
    }
}
#endif
