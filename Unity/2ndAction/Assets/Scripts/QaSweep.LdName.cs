#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Linq;
using UnityEngine;

// 2026-12-01 ラスダンの正式名称「終焉ノ路」(旧 LAST CORRIDOR / ラスダン)の表示の確認(内部の stageId は last_corridor のまま)。
//   -qaLdName <dir> [-lnLangs ja,en,de,...] [-lnLand 1]   専用の保存ファイル(-fileSave)で動かす
//  言語ごとに: マップ選択 / デッキ編集のマップの絞り込みのタブ(終焉ノ路を選んだ所)/ ランキングのタブ / 解放の知らせ を撮る。
//  文字の見切れ(TextFit.Issues)と、旧名(LAST CORRIDOR / ラスダン / ラストダンジョン と各言語の旧訳)が残っていないかを数える
public partial class QaSweep
{
    IEnumerator LdNameMode()
    {
        float w = 0f;
        while (GameManager.Instance == null && w < 10f) { yield return null; w += Time.unscaledDeltaTime; }
        gm = GameManager.Instance;
        yield return new WaitForSecondsRealtime(3f);
        Check(FileSaveStore.Active || MemorySaveStore.Active, "runs on a dedicated save only");
        if (!(FileSaveStore.Active || MemorySaveStore.Active)) yield break;
        ProgressStats.DevSetFinalDungeonUnlocked(true);
        UnlockRules.DevUnlockAll = true;
        string stageName = UnlockRules.StageName(BossManager.LastStageId);
        Check(stageName == "終焉ノ路", $"the stage name source is 終焉ノ路 ({stageName}); the stage id stays {BossManager.LastStageId}");
        Check(CardMapCategories.LabelSrc(CardMapCategory.LastDungeon) == "終焉ノ路" && LocCardFilter.LastDungeon == "終焉ノ路", "the card map category label is 終焉ノ路");
        string[] oldWords = { "LAST CORRIDOR", "ラスダン", "ラストダンジョン", "LAST DUNGEON" };
        foreach (var lang in Arg("-lnLangs", "ja,en,de,fr,ru,ar,ta,my,ms,ro,vi,ko,zh-Hans,th,hi").Split(','))
        {
            Loc.Set(lang, false);
            TextFit.Issues.Clear();
            yield return new WaitForSecondsRealtime(0.4f);
            string shown = Loc.AutoPlain(stageName);
            string tab = Loc.AutoPlain(CardMapCategories.LabelSrc(CardMapCategory.LastDungeon)); // 並べ替え/字形の前の形で比べる(ar/ta)
            string unlock = Loc.Plain(LocCardCommon.UnlockLastDungeon);
            bool old = oldWords.Any(o => shown.Contains(o) || tab.Contains(o) || unlock.Contains(o));
            L($"[{lang}] name '{shown}' / tab '{tab}' / unlock '{unlock}'");
            Check(!old && shown != "終焉ノ路" || lang == "ja", $"{lang}: translated new name, no old name ({shown} / {tab} / {unlock})");
            Check(shown == tab, $"{lang}: the map name and the card category label are the same ({shown} / {tab})");

            // マップ選択
            gm.OpenStageSelect();
            yield return new WaitForSecondsRealtime(1.2f);
            yield return ShotW($"ln_{lang}_stageselect");
            var ss = FindFirstObjectByType<StageSelectUI>();
            // 画面に出ているマップの名前(カードの Name)そのものも見る(2026-12-01: データは新しい名前なのに、英語でだけ日本語のまま出ていた)
            var names = ss != null ? ss.GetComponentsInChildren<UnityEngine.UI.Text>(false).Where(t => t.name == "Name").Select(t => t.text).ToList() : new System.Collections.Generic.List<string>();
            bool shownJp = lang != "ja" && names.Any(n => n.Contains("終焉ノ路"));
            bool shownOld = names.Any(n => oldWords.Any(o => n.Contains(o)));
            L($"[{lang}] stage select card names: {string.Join(" / ", names)}");
            Check(names.Count > 0 && !shownJp && !shownOld, $"{lang}: the stage select shows the translated new name (no Japanese / old name on screen)");
            if (ss != null) ss.Close();
            yield return new WaitForSecondsRealtime(0.5f);

            // デッキ編集: マップの絞り込みのタブ(終焉ノ路を選んだ所)
            gm.OpenDeckEdit();
            yield return new WaitForSecondsRealtime(1.0f);
            var de = FindFirstObjectByType<DeckEditUI>();
            if (de != null) { de.DebugSetMapFilter((int)CardMapCategory.LastDungeon); yield return new WaitForSecondsRealtime(0.6f); }
            yield return ShotW($"ln_{lang}_deckfilter");
            if (de != null) { de.DebugSetMapFilter(-1); de.Close(); }
            yield return new WaitForSecondsRealtime(0.5f);

            // ランキングのタブ
            RankingPanel.OpenStatic();
            yield return new WaitForSecondsRealtime(1.0f);
            yield return ShotW($"ln_{lang}_ranking");
            if (RankingPanel.Instance != null) typeof(RankingPanel).GetMethod("Close", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(RankingPanel.Instance, null);
            yield return new WaitForSecondsRealtime(0.4f);

            // 解放の知らせ(UnlockRules.QueueNotice と同じ組み立て)
            NoticeQueue.Enqueue("qa_ldname_" + lang, $"{stageName} が解放されました", "マップ選択から出発できます。", null);
            yield return new WaitForSecondsRealtime(1.0f);
            yield return ShotW($"ln_{lang}_notice");
            NoticeQueue.DebugAnswer();
            NoticeQueue.Toast("UNLOCKED: " + Loc.AutoPlain(stageName));
            yield return new WaitForSecondsRealtime(0.8f);
            yield return ShotW($"ln_{lang}_toast");
            yield return new WaitForSecondsRealtime(2.5f);
            L($"[{lang}] text fit issues: {TextFit.Issues.Count} {string.Join(" | ", TextFit.Issues.Take(4))}");
        }
        Loc.Set("ja", false);
        UnlockRules.DevUnlockAll = false;
        ProgressStats.DevSetFinalDungeonUnlocked(false);
    }

}
#endif
