#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Linq;
using UnityEngine;

// 2026-12-01 カード200枚化: 新しい50枚の見え方の撮影(エステルと実画面確認)。 -qaC200Shots <dir> [-csLangs ja,en](-fileSave で)
//  ガチャの結果 / カード編集(マップの絞り込み 4 つ・200枚)/ 長押しの詳細 / ラン中の3択 / ラン中の弾と回る刃(敵を置いて数秒)
public partial class QaSweep
{
    IEnumerator Cards200ShotsMode()
    {
        float w0 = 0f;
        while (GameManager.Instance == null && w0 < 10f) { yield return null; w0 += Time.unscaledDeltaTime; }
        yield return new WaitForSecondsRealtime(2f);
        gm = GameManager.Instance;
        bool safe = FileSaveStore.Active || MemorySaveStore.Active;
        Check(safe, "runs on a dedicated save only");
        if (!safe) yield break;
        TutorialProgress.MarkOffered();
        GachaStage.DevAllCardsOpen = true; UnlockRules.DevUnlockAll = true; ProgressStats.DevSetFinalDungeonUnlocked(true);
        string res = $"{Screen.width}x{Screen.height}";
        var ids = NewCards.Ids;
        foreach (var id in ids) CardInventory.AddCard(id, 1, 1);
        CardInventory.AddCard("sword_array", 9, 1); CardInventory.AddCard("element_weave", 5, 1);
        foreach (var lang in Arg("-csLangs", "ja,en").Split(','))
        {
            Loc.Set(lang, false);
            yield return new WaitForSecondsRealtime(0.5f);
            // ---- ガチャ
            foreach (var id in new[] { "follow_blade", "steel_cage", "seeker_wings", "sword_array", "element_weave" })
            {
                var c = CardDatabase.FindBaseById(id);
                if (c == null) { Check(false, $"card {id} exists"); continue; }
                gm.DebugGachaInject(c);
                float t = 0f; while (!gm.GachaResultOpen && t < 3f) { yield return null; t += Time.unscaledDeltaTime; }
                yield return new WaitForSecondsRealtime(c.rarity >= 4 ? 1.2f : 0.8f);
                Shot($"c2_{lang}_gacha_{id}_{res}"); yield return null; yield return null;
                gm.DebugGachaClose();
                yield return new WaitForSecondsRealtime(0.4f);
            }
            // ---- カード編集
            gm.SetDeck(ids.Take(12).ToList());
            gm.OpenDeckEdit();
            yield return new WaitForSecondsRealtime(1.5f);
            var ui = gm.deckEditUI;
            Shot($"c2_{lang}_deck_all_{res}"); yield return null; yield return null;
            foreach (var m in new[] { CardMapCategory.Wilderness, CardMapCategory.Cave, CardMapCategory.Sky, CardMapCategory.LastDungeon })
            {
                ui.DebugSetMapFilter((int)m); yield return new WaitForSecondsRealtime(0.5f);
                Shot($"c2_{lang}_deck_{GachaSkinFx.KeyOf(m)}_{res}"); yield return null; yield return null;
            }
            foreach (var want in new[] { "follow_blade", "steel_cage", "ward_orbit", "seeker_wings", "sword_array", "element_weave", "casting_pact" })
            {
                ui.DebugSetMapFilter((int)CardMapCategories.Of(CardDatabase.FindBaseById(want))); yield return new WaitForSecondsRealtime(0.4f);
                int idx = -1; for (int i = 0; i < ui.DebugOwnedShownCount; i++) { var d = ui.DebugShownDef(i); if (d != null && CardMastery.BaseIdOf(d.cardId) == want) { idx = i; break; } }
                Check(idx >= 0, $"{want} shown in its map filter");
                if (idx < 0) continue;
                ui.DebugLongPress(false, false, idx);
                yield return new WaitForSecondsRealtime(0.6f);
                Shot($"c2_{lang}_detail_{want}_{res}"); yield return null; yield return null;
                ui.CloseBigDetail(); yield return new WaitForSecondsRealtime(0.3f);
            }
            ui.DebugSetMapFilter(-1);
            ui.Close();
            yield return new WaitForSecondsRealtime(1.0f);
        }
        Loc.Set(Arg("-csLangs", "ja,en").Split(',')[0], false);

        // ---- ラン中の3択と、弾/回る刃の見え方
        gm.SetDeck(new[] { "guard_ring", "crossfire", "arcane_lantern", "sword_array", "star_rain", "return_blade", "crescent_gun", "echo_crystal", "familiar_pact", "steel_cage", "follow_blade", "guiding_light" }.ToList());
        yield return BeginRun("swordsman", "wasteland_road");
        typeof(GameManager).GetProperty("InvincibleMode").SetValue(gm, true);
        yield return new WaitForSecondsRealtime(2f);
        autoPickHold = true;
        typeof(GameManager).GetMethod("TriggerLevelUpChoice", NP).Invoke(gm, null);
        yield return WaitTut(() => gm.IsRewardSequenceWaitingForSelection, 6f);
        yield return new WaitForSecondsRealtime(0.8f);
        Shot($"c2_choice_{res}"); yield return null; yield return null;
        autoPickHold = false;
        yield return WaitTut(() => !gm.IsRewardSequenceRunning, 8f);
        autoPickHold = true;
        // 弾と刃(何組か)
        string[][] sets =
        {
            new[] { "guard_ring", "steel_cage", "crystal_moon", "sword_array" },
            new[] { "cruise_shot", "crossfire", "follow_blade", "split_pact" },
            new[] { "arcane_lantern", "familiar_pact", "guiding_light", "element_weave", "flame_blade" },
            new[] { "crescent_gun", "star_rain", "return_blade", "echo_crystal", "bloodfrost" },
        };
        V3FlatStretch();
        for (int s = 0; s < sets.Length; s++)
        {
            V3Reset();
            foreach (var id in sets[s]) V3Apply(id, 9);
            foreach (var e in FindObjectsByType<EnemyController>(FindObjectsSortMode.None)) Destroy(e.gameObject);
            for (int i = 0; i < 5; i++) { var en = HaSpawn(3f + i * 1.6f); if (en != null) HaEnemyHp.SetValue(en, 1000000); }
            pc.autoRunEnabled = false; // 走って敵を追い越さない(弾/刃が前の敵へ向かう所を撮る)
            for (int k = 0; k < 3; k++)
            {
                float t1 = 0f, lastFlick = 0f;
                while (t1 < 1.1f) { yield return null; t1 += Time.deltaTime; lastFlick += Time.deltaTime; if (lastFlick > 0.25f) { lastFlick = 0f; StartCoroutine(Flick(PlayerController.FlickDirection.Forward)); } }
                Shot($"c2_run{s}_{k}_{res}"); yield return null; yield return null;
            }
        }
        pc.autoRunEnabled = true;
        stopKeepAlive = true;
        L($"[cards200] shots done ({res}) fired={CardWeapons.Fired} live={CardShot.Live.Count} orbits={CardOrbit.All.Count}");
    }
}
#endif
