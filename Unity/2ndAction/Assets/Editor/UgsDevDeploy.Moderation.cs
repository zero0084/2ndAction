using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using UnityEditor;

// コードネームの運営の道具(2026-12-08、Apple Guideline 1.2 対応。Build 9 のアプリを変えずにサーバー側で対処する)。
//  ・Cloud Code の omm_set_name / omm_submit_run が読む「運営の制限」(Cloud Save のカスタムデータ omm_moderation / rules)を書く。
//    形は Tools/ugs/moderation/name_filter.js の説明のとおり。プレイヤーは Access Control で読めない・書けない(Tools/ugs/access/omm_moderation.ac)。
//    ※ 非公開(private)のカスタムデータの道は管理の API に無かった(development で 404)ので、ふつうのカスタムデータ+Access Control にした。
//  ・認証・環境の選び方・production の拒否は UgsDevDeploy と同じ(画面ありのエディターで -executeMethod。トークンは出さない)。
//  ・production へ書く操作は -ugsProdConfirm production と -ugsProdConfirm2 OMM-PRODUCTION-MODERATION の両方が要る(マスターの承認の後だけ)。
//    一覧の読み出し(BatchModScan / BatchModShow)は読むだけなので production でも動く(-ugsModEnv production)。
//  入り口(どれも -ugsDeployReport <path> で結果を書き出す):
//    UgsDevDeploy.BatchModScan  -ugsModEnv <env> -ugsModOut <tsv>     4つの表の全員の「表, 順位, PlayerId, 距離, 表示名」を書き出す(読むだけ。
//                                                                      出力は個人に結び付く情報なのでリポジトリの外へ。判定は node Tools/ugs/moderation/scan_names.js <tsv>)
//    UgsDevDeploy.BatchModShow  -ugsModEnv <env>                       今の運営の制限を表示(読むだけ)
//    UgsDevDeploy.BatchModSet   -ugsModEnv <env> -ugsModConfirm <env> -ugsModPlayer <PlayerId> -ugsModAction hide|ban|clear
//                               [-ugsModReason <短い記号>] [-ugsModAccount disable|enable]
//        hide  = 名前を以後ずっと空に + 載っている記録の名前を今すぐ空に(記録は残す)
//        ban   = hide に加えて、新しい記録を受け付けない + 載っている記録を全部の表から消す
//        clear = 制限を外す(名前は、本人が次に名前を変える/記録を載せる時に戻る)
//        -ugsModAccount disable = アカウントを無効にする(サインインできない → ONLINE・ランキング・アプリ内の削除が使えない)/ enable = 戻す
//    UgsDevDeploy.BatchModApply -ugsModEnv <env> -ugsModConfirm <env> [-ugsModCheckFile <1行1つの PlayerId>]
//        hide/ban の人の名前を空にし直す+一覧の人の名前をフィルターで調べ直して、引っかかる物だけ空にする(Cloud Code omm_moderation_apply)
//    UgsDevDeploy.BatchModWords -ugsModEnv <env> -ugsModConfirm <env> [-ugsModAddWord <語>] [-ugsModRemoveWord <語>]
public static partial class UgsDevDeploy
{
    const string ModId = "omm_moderation", ModKey = "rules";
    const string ProdModConfirm2 = "OMM-PRODUCTION-MODERATION";

    static bool ModerationEntry(string what)
    {
        switch (what)
        {
            case "BatchModScan": ModRun(c => ModScan(c), write: false); return true;
            case "BatchModShow": ModRun(c => { var r = ReadRules(c); if (r == null) return false; ShowRules(r); return true; }, write: false); return true;
            case "BatchModSet": ModRun(ModSet, write: true); return true;
            case "BatchModWords": ModRun(ModWords, write: true); return true;
            case "BatchModApply": ModRun(ModApply, write: true); return true;
            case "BatchModProbe": ModRun(ModProbe, write: false); return true;
        }
        return false;
    }
    public static void BatchModScan() => Schedule("BatchModScan");
    public static void BatchModShow() => Schedule("BatchModShow");
    public static void BatchModSet() => Schedule("BatchModSet");
    public static void BatchModWords() => Schedule("BatchModWords");
    public static void BatchModProbe() => Schedule("BatchModProbe");
    public static void BatchModApply() => Schedule("BatchModApply");
    // 管理の API の道があるかを読むだけで確かめる(GET だけ。開発用)
    static bool ModProbe(Ctx c)
    {
        string pid = Arg("-ugsModPlayer", "");
        string cs = $"{Gateway}/cloud-save/v1/data/projects/{c.projectId}/environments/{c.envId}";
        foreach (var u in new[] { $"{cs}/custom", $"{cs}/custom/{ModId}/items", $"{cs}/custom/{ModId}/private-items", $"{cs}/custom/{ModId}/protected-items",
            $"{Gateway}/player-identity/v1/projects/{c.projectId}/users/{pid}", $"{Gateway}/player-identity/v1/projects/{c.projectId}/users?limit=1",
            EnvPath(c, "leaderboards/v1", $"leaderboards/omm_best_wasteland_road/scores/players/{pid}") })
        {
            var r = Send(c.http, HttpMethod.Get, u, null, quiet: true);
            L($"  GET {u.Replace(Gateway, "")}: {r.status} {(r.ok ? Tail(r.json?.ToString(Newtonsoft.Json.Formatting.None) ?? "", 300) : r.brief)}");
        }
        return true;
    }

    static void ModRun(Func<Ctx, bool> body, bool write)
    {
        report.Clear();
        bool ok = false;
        try
        {
            string env = Arg("-ugsModEnv", "development").Trim().ToLowerInvariant();
            bool prod = env == Production;
            if (write && Arg("-ugsModConfirm", "") != env) L($"refused: -ugsModConfirm {env} is required to write");
            else if (write && prod && (Arg("-ugsProdConfirm", "") != Production || Arg("-ugsProdConfirm2", "") != ProdModConfirm2))
                L($"refused: production needs -ugsProdConfirm {Production} and -ugsProdConfirm2 {ProdModConfirm2}");
            else
            {
                // 読むだけの入り口は production でも動く(GET だけ)。書く入り口の production は上の2つの確認の後だけ
                var c = Connect(env, allowProduction: prod);
                if (c != null) { L($"moderation on {c.envName}{(write ? "" : " (read only)")}"); ok = body(c); }
            }
        }
        catch (Exception e) { L("ERROR " + e.GetType().Name + ": " + FirstLine(e.Message)); }
        Finish(ok);
    }

    // ---------------------------------------------------------------- 運営の制限(Cloud Save のカスタムデータ)
    class Rules { public JObject value; public string writeLock; }
    static string RulesUrl(Ctx c) => $"{Gateway}/cloud-save/v1/data/projects/{c.projectId}/environments/{c.envId}/custom/{ModId}/items";
    static Rules ReadRules(Ctx c)
    {
        var r = Send(c.http, HttpMethod.Get, RulesUrl(c) + "?keys=" + ModKey, null, quiet: true);
        if (!r.ok && r.status != 404) { L($"rules: cannot read ({r.status} {r.brief})"); return null; }
        var item = r.ok ? ((JArray)r.json?["results"] ?? new JArray()).FirstOrDefault(x => (string)x["key"] == ModKey) : null;
        var v = item?["value"] as JObject ?? new JObject();
        if (!(v["players"] is JObject)) v["players"] = new JObject();
        if (!(v["words"] is JArray)) v["words"] = new JArray();
        v["v"] = 1;
        return new Rules { value = v, writeLock = (string)item?["writeLock"] };
    }
    static bool WriteRules(Ctx c, Rules rules)
    {
        if (c.envId == c.prodId && !c.allowProduction) throw new InvalidOperationException("production environment");
        var body = new JObject { ["key"] = ModKey, ["value"] = rules.value };
        if (!string.IsNullOrEmpty(rules.writeLock)) body["writeLock"] = rules.writeLock; // 読んだ後に別の書き込みがあれば 409 で止まる
        var r = Send(c.http, HttpMethod.Post, RulesUrl(c), body);
        L($"rules: write {(r.ok ? "ok" : "FAILED " + r.status + " " + r.brief)}");
        return r.ok;
    }
    static void ShowRules(Rules r)
    {
        var players = (JObject)r.value["players"];
        L($"rules: {players.Count} restricted player(s), {((JArray)r.value["words"]).Count} added word(s)");
        foreach (var p in players.Properties()) L($"  {p.Name}: {p.Value.ToString(Newtonsoft.Json.Formatting.None)}");
        foreach (var w in (JArray)r.value["words"]) L($"  word: {w}");
    }

    static bool ModSet(Ctx c)
    {
        string pid = Arg("-ugsModPlayer", "").Trim(), action = Arg("-ugsModAction", "").Trim(), reason = Arg("-ugsModReason", "report").Trim(), account = Arg("-ugsModAccount", "").Trim();
        if (!Regex.IsMatch(pid, "^[A-Za-z0-9_-]{8,64}$")) { L("refused: -ugsModPlayer <PlayerId> is required"); return false; }
        if (action != "hide" && action != "ban" && action != "clear") { L("refused: -ugsModAction hide|ban|clear is required"); return false; }
        if (account != "" && account != "disable" && account != "enable") { L("refused: -ugsModAccount must be disable or enable"); return false; }
        if (!Regex.IsMatch(reason, "^[A-Za-z0-9_-]{1,24}$")) reason = "report";

        var rules = ReadRules(c);
        if (rules == null) return false;
        var players = (JObject)rules.value["players"];
        if (action == "clear") players.Remove(pid);
        else players[pid] = new JObject { ["a"] = action, ["t"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds(), ["r"] = reason };
        bool ok = WriteRules(c, rules);
        if (!ok) return false;
        L($"{pid}: {action} ({reason})");

        // 載っている記録への反映(hide = 名前を空に書き直す / ban = 全部の表から消す)
        if (action == "hide") ok &= CallApply(c, null);
        else if (action == "ban")
        {
            var r = Send(c.http, HttpMethod.Delete, EnvPath(c, "leaderboards/v1", $"leaderboards/scores/players/{pid}/purge"), null);
            L($"  records removed from all boards: {(r.ok ? "ok" : r.status == 404 ? "nothing" : "FAILED " + r.status + " " + r.brief)}");
            if (!r.ok && r.status != 404) ok = false;
        }

        if (account != "")
        {
            // プレイヤーのアカウントは環境をまたいで共通(UGS の仕様)。無効にすると、どの環境でもサインインできない
            var r = Send(c.http, HttpMethod.Post, $"{Gateway}/player-identity/v1/projects/{c.projectId}/users/{pid}/{account}", new JObject());
            L($"  account {account}: {(r.ok ? "ok" : "FAILED " + r.status + " " + r.brief)}");
            if (!r.ok) ok = false;
        }
        return ok;
    }

    // 既存の記録の名前をフィルターで調べ直す(-ugsModCheckFile: 1行1つの PlayerId。BatchModScan + scan_names.js --ids で作る)。
    //  引っかかる名前だけを空にする(制限の一覧には入れない)。hide / ban の人の名前もあわせて空にする
    static bool ModApply(Ctx c)
    {
        string path = Arg("-ugsModCheckFile", "");
        var ids = new JArray();
        if (path != "")
        {
            if (!File.Exists(path)) { L("refused: -ugsModCheckFile not found"); return false; }
            foreach (var raw in File.ReadAllLines(path)) { string id = raw.Trim(); if (Regex.IsMatch(id, "^[A-Za-z0-9_-]{8,64}$")) ids.Add(id); }
        }
        bool ok = true;
        for (int i = 0; i < Math.Max(1, ids.Count); i += 100) ok &= CallApply(c, ids.Count == 0 ? null : new JArray(ids.Skip(i).Take(100)));
        return ok;
    }

    // Cloud Code omm_moderation_apply を呼ぶ。管理の API には記録を書き直す道が無い(development で 404)ため、
    // 使い捨ての匿名プレイヤーでサインインして呼び、終わったらそのアカウントを消す(トークンは表示・保存しない)
    static bool CallApply(Ctx c, JArray players)
    {
        if (c.envId == c.prodId && !c.allowProduction) throw new InvalidOperationException("production environment");
        const string Auth = "https://player-auth.services.api.unity.com/v1";
        using (var h = new HttpClient { Timeout = TimeSpan.FromSeconds(120) })
        {
            h.DefaultRequestHeaders.Add("ProjectId", c.projectId);
            h.DefaultRequestHeaders.Add("UnityEnvironment", c.envName);
            var s = Send(h, HttpMethod.Post, Auth + "/authentication/anonymous", new JObject());
            string token = s.ok ? (string)s.json?["idToken"] : null, bot = s.ok ? (string)s.json?["userId"] : null;
            if (string.IsNullOrEmpty(token)) { L($"  apply: sign-in FAILED {s.status} {s.brief}"); return false; }
            h.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
            var args = new JObject();
            if (players != null) args["players"] = players;
            var r = Send(h, HttpMethod.Post, $"https://cloud-code.services.api.unity.com/v1/projects/{c.projectId}/scripts/omm_moderation_apply", new JObject { ["params"] = args });
            var o = r.json?["output"];
            bool ok = r.ok && (string)o?["status"] == "ok";
            L($"  apply: {(ok ? $"{o?["changed"]} name(s) emptied ({o?["targets"]} restricted, {o?["checked"]} checked)" : "FAILED " + r.status + " " + (r.brief ?? "") + " " + o)}");
            var d = Send(h, HttpMethod.Delete, $"{Auth}/users/{bot}", null, quiet: true);
            if (!d.ok) L($"  apply: the temporary account was not deleted ({d.status})");
            return ok;
        }
    }

    static bool ModWords(Ctx c)
    {
        string add = Arg("-ugsModAddWord", "").Trim(), remove = Arg("-ugsModRemoveWord", "").Trim();
        if (add == "" && remove == "") { L("refused: -ugsModAddWord or -ugsModRemoveWord is required"); return false; }
        var rules = ReadRules(c);
        if (rules == null) return false;
        var words = (JArray)rules.value["words"];
        if (add != "" && !words.Any(w => (string)w == add)) words.Add(add);
        if (remove != "") foreach (var w in words.Where(w => (string)w == remove).ToList()) w.Remove();
        bool ok = WriteRules(c, rules);
        ShowRules(rules);
        return ok;
    }

    // ---------------------------------------------------------------- 全員の表示名を書き出す(読むだけ)
    static bool ModScan(Ctx c)
    {
        string outPath = Arg("-ugsModOut", "");
        if (outPath == "") { L("refused: -ugsModOut <tsv> is required"); return false; }
        if (Path.GetFullPath(outPath).StartsWith(RepoRoot, StringComparison.OrdinalIgnoreCase)) { L("refused: write the list outside the repository (it is player data)"); return false; }
        var sb = new StringBuilder("board\trank\tplayerId\tscore\tname\n");
        int total = 0, named = 0;
        bool ok = true;
        foreach (string stage in Leaderboard.Stages)
        {
            int count = 0;
            for (int offset = 0; offset < 100000; offset += 100)
            {
                // 読むだけ(GET)。production でも EnvPath は allowProduction のときだけ通る
                var r = Send(c.http, HttpMethod.Get, EnvPath(c, "leaderboards/v1", $"leaderboards/{Leaderboard.BoardId(stage)}/scores?offset={offset}&limit=100&includeMetadata=true"), null, quiet: true);
                if (r.status == 404) break;
                if (!r.ok) { L($"  {stage}: read FAILED at {offset} ({r.status} {r.brief})"); ok = false; break; }
                var rows = (JArray)r.json?["results"] ?? new JArray();
                foreach (var x in rows)
                {
                    string meta = Meta(x), name = "";
                    try { var mj = meta.StartsWith("{") ? JObject.Parse(meta) : null; name = (string)mj?["n"] ?? ""; } catch { }
                    name = name.Replace("\t", " ").Replace("\n", " ").Replace("\r", " ");
                    sb.Append($"{stage}\t{(int?)x["rank"] + 1}\t{x["playerId"]}\t{x["score"]}\t{name}\n");
                    count++; if (name != "") named++;
                }
                if (rows.Count < 100) break;
            }
            L($"  {stage}: {count} record(s)");
            total += count;
        }
        File.WriteAllText(outPath, sb.ToString(), new UTF8Encoding(false));
        L($"scan: {total} record(s), {named} with a name → {Path.GetFileName(outPath)} (outside the repository)");
        return ok;
    }
}
