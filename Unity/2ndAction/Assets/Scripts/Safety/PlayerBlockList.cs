using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

// プレイヤーのブロック(2026-12-11 初回アップデート)。この端末だけの設定。
//  できること(説明文もこの範囲だけ): ブロックした相手の「コードネーム」と「定型メッセージ」をこの端末に表示しない
//   ・ランキング: 名前を「-」にする(記録の行は残る)
//   ・ONLINE/LOCAL の部屋とラン中: 名前を「P2」などの番号にし、定型メッセージを出さない
//  できないこと(約束しない): 相手を部屋から外す・同じ部屋に入らないようにする・相手に知らせる・サーバーで止める(運営の対応は通報から)
//  相手の見分け方:
//   ・ランキング = UGS の PlayerId("u:" + ID)
//   ・部屋 = NetPlayer.ParticipantKey(ONLINE "u:" + PlayerId / LOCAL "d:" + 相手の端末の乱数)。鍵が無い時だけ名前("n:" + NameFilter.Fold)
//   → 相手がアカウントを作り直す・名前を変える(鍵が無い時)と効かないことがある。これは設定の説明に書く
//  保存: Safety.BlockListV1(設定。製品版への移行でも残す・データ引き継ぎには入れない)。1 行 = 鍵 TAB 場所 TAB 時刻(unix 秒) TAB その時の名前
public static class PlayerBlockList
{
    public const string Key = "Safety.BlockListV1";
    public const int MaxEntries = 200;

    public enum Where { Ranking = 0, Online = 1, Local = 2 }

    public class Entry
    {
        public string key;     // u:<PlayerId> / d:<端末の乱数> / n:<正規化した名前>
        public Where where;
        public long time;      // ブロックした時刻(unix 秒、UTC)
        public string name;    // ブロックした時の名前(一覧で見分ける用。フィルターに引っかかる名前は空にして保存)
    }

    static List<Entry> entries;
    static HashSet<string> keys;
    public static event Action Changed;
    public static int Version { get; private set; } // 変わるたびに +1(表示の控えの作り直し用)

    public static IReadOnlyList<Entry> All { get { Load(); return entries; } }
    public static int Count { get { Load(); return entries.Count; } }

    // 鍵を決める(鍵が無ければ名前から)。どちらも無ければ空 = ブロックできない
    public static string KeyFor(string participantKey, string name)
    {
        string k = Clean(participantKey);
        if (k.Length > 0) return k;
        string n = NameFilter.Fold(Codename.Sanitize(name));
        return n.Length > 0 ? "n:" + n : "";
    }

    public static string KeyForRanking(string playerId, string name) => KeyFor(string.IsNullOrEmpty(playerId) ? "" : "u:" + playerId, name);

    public static bool IsBlockedKey(string key) { if (string.IsNullOrEmpty(key)) return false; Load(); return keys.Contains(key); }

    // 部屋/ラン中の相手。鍵でも、鍵が無い時に作った名前の印でも見る
    public static bool IsBlocked(string participantKey, string name)
    {
        Load();
        if (keys.Count == 0) return false;
        string k = Clean(participantKey);
        if (k.Length > 0 && keys.Contains(k)) return true;
        string n = Codename.Sanitize(name);
        return n.Length > 0 && keys.Contains("n:" + NameFilter.Fold(n));
    }

    public static bool Block(string key, Where where, string name)
    {
        if (string.IsNullOrEmpty(key)) return false;
        Load();
        if (keys.Contains(key)) return true;
        string shown = Codename.Sanitize(name);
        if (!NameFilter.IsOk(shown)) shown = "";
        entries.Insert(0, new Entry { key = key, where = where, time = DateTimeOffset.UtcNow.ToUnixTimeSeconds(), name = shown });
        while (entries.Count > MaxEntries) entries.RemoveAt(entries.Count - 1);
        Rebuild(); Save();
        Debug.Log($"[Block] blocked ({where}, {KindOf(key)}) total {entries.Count}");
        return true;
    }

    public static bool Unblock(string key)
    {
        Load();
        int i = entries.FindIndex(e => e.key == key);
        if (i < 0) return false;
        entries.RemoveAt(i);
        Rebuild(); Save();
        Debug.Log($"[Block] unblocked ({KindOf(key)}) total {entries.Count}");
        return true;
    }

    // 確認用(開発版の試験・設定の初期化)
    public static void ClearAll() { Load(); entries.Clear(); Rebuild(); Save(); }
    public static void ReloadForTest() { entries = null; keys = null; Load(); }

    static string KindOf(string key) => key.Length >= 2 ? key.Substring(0, 2) : "?";

    static string Clean(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        s = s.Trim();
        return s.IndexOf('\t') >= 0 || s.IndexOf('\n') >= 0 || s.Length > 80 ? "" : s;
    }

    static void Load()
    {
        if (entries != null) return;
        entries = new List<Entry>();
        string raw = SaveStore.GetString(Key, "");
        if (!string.IsNullOrEmpty(raw))
        {
            foreach (string line in raw.Split('\n'))
            {
                string[] f = line.Split('\t');
                if (f.Length < 4) continue;
                string k = Clean(f[0]);
                if (k.Length < 3 || entries.Exists(e => e.key == k)) continue;
                int.TryParse(f[1], out int w);
                long.TryParse(f[2], out long t);
                entries.Add(new Entry { key = k, where = (Where)Mathf.Clamp(w, 0, 2), time = t, name = Codename.Sanitize(f[3]) });
                if (entries.Count >= MaxEntries) break;
            }
        }
        Rebuild(false);
    }

    static void Rebuild(bool notify = true)
    {
        keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var e in entries) keys.Add(e.key);
        Version++;
        if (notify) Changed?.Invoke();
    }

    static void Save()
    {
        var sb = new StringBuilder();
        foreach (var e in entries)
        {
            if (sb.Length > 0) sb.Append('\n');
            sb.Append(e.key).Append('\t').Append((int)e.where).Append('\t').Append(e.time).Append('\t').Append((e.name ?? "").Replace('\t', ' ').Replace('\n', ' '));
        }
        SaveStore.SetString(Key, sb.ToString());
        SaveStore.Save();
    }
}
