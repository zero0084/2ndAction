#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// 初回アップデートの安全対策の確認(2026-12-11): -qaSafety <dir> [-sfCorpus <tsv>] [-sfLangs ja,en] -lbMock <dir> -lbMockPlayer me -noOpenUrl
//  専用の保存(-fileSave)で動かすこと(ブロックの一覧・コードネームを書く)
//  A Unity の実行環境での NameFilter の判定が JS(サーバー)と同じか(-sfCorpus = Tools/ugs/test/namefilter_parity/corpus.js の出力)
//  B コードネーム: 引っかかる名前は Codename.Set で保存しない / 普通の名前は保存する
//  C ブロックの一覧: 追加・重複・鍵が無い相手は名前の印・読み直し(再起動と同じ)で残る・解除・上限
//  D ランキング(模擬サーバー): 引っかかる名前と、ブロックした相手は「-」。通報の下書き(相手の名前・ID・場所)。撮影
//  E 設定の「ブロックしたプレイヤー」の一覧・iOS の見せ方(-storeOs ios の時)の撮影
public partial class QaSweep
{
    IEnumerator SafetyMode()
    {
        float w = 0f;
        while (GameManager.Instance == null && w < 10f) { yield return null; w += Time.unscaledDeltaTime; }
        gm = GameManager.Instance;
        yield return new WaitForSecondsRealtime(3f);
        string[] langs = Arg("-sfLangs", "ja,en").Split(',');

        // ---- A ----
        string corpus = Arg("-sfCorpus", "");
        if (corpus.Length > 0 && File.Exists(corpus))
        {
            int n = 0, bad = 0;
            foreach (var line in File.ReadAllLines(corpus))
            {
                if (line.Length == 0) continue;
                int tab = line.LastIndexOf('\t');
                string name = JsonUtility.FromJson<Wrap>("{\"s\":" + line.Substring(0, tab) + "}").s;
                string js = line.Substring(tab + 1);
                var r = NameFilter.Check(name);
                string cs = r == NameFilter.Issue.None ? "" : r == NameFilter.Issue.Word ? "word" : "contact";
                n++;
                if (cs != js) { bad++; if (bad <= 20) L($"[A] MISMATCH js={js} unity={cs} {line.Substring(0, tab)}"); }
            }
            L($"[A] NameFilter on this runtime: {n - bad}/{n} same as the server (JS)");
            Check(n > 1000 && bad == 0, $"A: NameFilter matches the server on this runtime ({n - bad}/{n})");
        }
        else { L("[A] skipped (no -sfCorpus)"); failures++; }

        // ---- B ----
        string before = Codename.Current;
        Codename.Set("Runner A");
        Check(Codename.Current == "Runner A", "B: a normal codename is saved");
        int rej0 = Codename.Rejected;
        Codename.Set("fuuuck you");
        Check(Codename.Current == "Runner A" && Codename.Rejected == rej0 + 1, $"B: a flagged codename is not saved (now '{Codename.Current}')");
        Codename.Set("www.example.com");
        Check(Codename.Current == "Runner A", "B: a URL is not saved");
        Codename.Set("シオ");
        Check(Codename.Current == "シオ", "B: a Japanese codename is saved");

        // ---- C ----
        PlayerBlockList.ClearAll();
        Check(PlayerBlockList.Count == 0, "C: list cleared");
        string k1 = PlayerBlockList.KeyForRanking("PIDBLOCKED0001", "Blocky");
        Check(k1 == "u:PIDBLOCKED0001", $"C: ranking key uses the player id ({k1})");
        PlayerBlockList.Block(k1, PlayerBlockList.Where.Ranking, "Blocky");
        PlayerBlockList.Block(k1, PlayerBlockList.Where.Ranking, "Blocky");
        Check(PlayerBlockList.Count == 1, "C: blocking twice keeps one entry");
        string k2 = PlayerBlockList.KeyFor("", "Ｎａｍｅ　Only");
        Check(k2.StartsWith("n:"), $"C: no participant key -> name mark ({k2})");
        PlayerBlockList.Block(k2, PlayerBlockList.Where.Local, "Ｎａｍｅ　Only");
        Check(PlayerBlockList.IsBlocked("", "name only"), "C: the name mark matches the same name after normalization");
        Check(!PlayerBlockList.IsBlocked("d:someone", "other"), "C: other players are not blocked");
        PlayerBlockList.Block("d:abcdef0123", PlayerBlockList.Where.Local, "fuck");
        Check(PlayerBlockList.All[0].name == "", "C: a flagged name is stored as empty in the list");
        PlayerBlockList.ReloadForTest(); // 再起動と同じ(保存から読み直す)
        Check(PlayerBlockList.Count == 3 && PlayerBlockList.IsBlockedKey(k1) && PlayerBlockList.IsBlockedKey("d:abcdef0123"), $"C: the list survives a reload ({PlayerBlockList.Count})");
        PlayerBlockList.Unblock("d:abcdef0123");
        PlayerBlockList.ReloadForTest();
        Check(PlayerBlockList.Count == 2 && !PlayerBlockList.IsBlockedKey("d:abcdef0123"), "C: unblock is saved");
        for (int i = 0; i < PlayerBlockList.MaxEntries + 5; i++) PlayerBlockList.Block("d:cap" + i, PlayerBlockList.Where.Local, "cap" + i);
        Check(PlayerBlockList.Count == PlayerBlockList.MaxEntries, $"C: the list is capped at {PlayerBlockList.MaxEntries} ({PlayerBlockList.Count})");
        PlayerBlockList.ClearAll();
        PlayerBlockList.Block(k1, PlayerBlockList.Where.Ranking, "Blocky");

        // ---- D ----
        string mock = Arg("-lbMock", "");
        if (mock.Length > 0)
        {
            // 模擬サーバーに 5 人(自分・普通・ブロックした相手・フィルターの前に載った名前・名前なし)
            var stages = new List<string>(); foreach (var st in Leaderboard.Stages) if (UnlockRules.IsStageVisible(st)) stages.Add(st);
            string stage = stages.Count > 0 ? stages[0] : "wasteland";
            long now = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            string Rec(string pid, string name, int m) => "{\"playerId\":\"" + pid + "\",\"name\":\"" + name + "\",\"characterId\":\"swordsman\",\"stageId\":\"" + stage + "\",\"runId\":\"r" + pid + "\",\"meters\":" + m + ",\"usedAuto\":false,\"usedSprint\":false,\"updatedUtc\":" + now + "}";
            string db = "{\"recs\":[" + Rec("me", "シオ", 5000) + "," + Rec("PIDNORMAL0001", "Runner B", 9000) + "," + Rec("PIDBLOCKED0001", "Blocky", 8000) + "," + Rec("PIDBAD0001", "shithead", 7000) + "," + Rec("PIDNONAME01", "", 6000) + "],\"runIds\":[]}";
            File.WriteAllText(Path.Combine(mock, "leaderboard.json"), db);
            Leaderboard.Join();
            foreach (var lang in langs)
            {
                Loc.Set(lang, false);
                RankingPanel.OpenStatic();
                yield return new WaitForSecondsRealtime(2.5f);
                Shot($"sf_ranking_{lang}");
                yield return null; yield return null;
            }
            Loc.Set(langs[0], false);
            // 通報の下書き(普通の相手 → 下書きの中身)
            var row = new Leaderboard.Row { playerId = "PIDBAD0001", name = "shithead", meters = 7000, rank = 3 };
            int opened0 = PlayerSafetyUi.ReportsOpened;
            PlayerSafetyUi.OpenForRanking(row, stage, UnlockRules.StageName(stage));
            yield return new WaitForSecondsRealtime(0.5f);
            Shot("sf_menu");
            yield return null; yield return null;
            var sendM = typeof(PlayerSafetyUi).GetMethod("SendReport", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            sendM.Invoke(null, null);
            yield return new WaitForSecondsRealtime(0.5f);
            Shot("sf_report_sent");
            yield return null; yield return null;
            string body = PlayerSafetyUi.LastReportBody;
            L("[D] report body:\n" + body);
            Check(PlayerSafetyUi.ReportsOpened == opened0 + 1, "D: the report opens the mail draft");
            Check(body.Contains("PIDBAD0001") && body.Contains("shithead") && body.Contains(stage) && body.Contains("ランキング / Ranking"), "D: the draft has the name, player id and place");
            Check(!body.Contains("未確認"), "D: ranking ids are not marked unverified");
            PlayerSafetyUi.Close();
            yield return new WaitForSecondsRealtime(0.3f);
            // LOCAL の相手(ID なし)
            var rowLocal = new Leaderboard.Row { playerId = "", name = "LocalGuy", meters = 0, rank = 0 };
            PlayerSafetyUi.OpenForRanking(rowLocal, stage, "x");
            sendM.Invoke(null, null);
            Check(PlayerSafetyUi.LastReportBody.Contains("not available"), "D: no id -> 'not available' (no guessed id)");
            PlayerSafetyUi.Close();
            var rp = Object.FindAnyObjectByType<RankingPanel>();
            if (rp != null) typeof(RankingPanel).GetMethod("Close", NP).Invoke(rp, null);
            yield return new WaitForSecondsRealtime(0.4f);
        }
        else L("[D] skipped (no -lbMock)");

        // ---- E ----
        PlayerBlockList.Block("d:localfriend", PlayerBlockList.Where.Local, "Kai");
        PlayerBlockList.Block("u:onlinepid", PlayerBlockList.Where.Online, "Mika");
        foreach (var lang in langs)
        {
            Loc.Set(lang, false);
            PlayerSafetyUi.OpenList();
            yield return new WaitForSecondsRealtime(0.6f);
            Shot($"sf_blocklist_{lang}");
            yield return null; yield return null;
            PlayerSafetyUi.Close();
            yield return new WaitForSecondsRealtime(0.3f);
        }
        Loc.Set(langs[0], false);
        PlayerBlockList.ClearAll();
        PlayerSafetyUi.OpenList();
        yield return new WaitForSecondsRealtime(0.5f);
        Shot("sf_blocklist_empty");
        yield return null; yield return null;
        PlayerSafetyUi.Close();
        L($"[E] platform: {PlatformCaps.Describe()}");
        Codename.Set(before);
        yield return new WaitForSecondsRealtime(0.5f);
    }

    [System.Serializable] class Wrap { public string s; }
}
#endif
