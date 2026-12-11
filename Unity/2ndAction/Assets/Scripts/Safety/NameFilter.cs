using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

// コードネームのアプリ側フィルター(2026-12-11 初回アップデート、Apple 1.2 の対策の続き)
//  ・元は Tools/ugs/moderation/name_filter.js(UGS production のランキングで使っているサーバー側のフィルター)。
//    判定の手順は同じ形に写し、語の一覧は生成で写す(手で書き換えない):
//      写す:     node Tools/ugs/moderation/sync_filter_cs.js
//      確かめる: node Tools/ugs/moderation/sync_filter_cs.js --check  (語の一覧のずれ)
//                Tools/ugs/test/namefilter_parity.sh                  (JS と C# の判定が同じか、例文で照合)
//  ・使う所: ① コードネームの入力(引っかかったら保存しない) ② 他の人の名前の表示(引っかかったら「P2」などの番号に置き換える)
//  ・運営が足した語(サーバーの words)はプレイヤーから読めないので、アプリ側は組み込みの語だけ。サーバーの方が厳しいことはあっても、
//    アプリが通した名前をサーバーが「組み込みの語」で落とすことはない(同じ一覧・同じ手順)。
//  ・UnityEngine を使わない(dotnet で単体の照合ができるように)。
public static class NameFilter
{
    public const int Version = 1; // == NAME_FILTER_VERSION(name_filter.js)

    public enum Issue { None = 0, Word, Contact }

    // >>> NG LISTS (Tools/ugs/moderation/sync_filter_cs.js が name_filter.js から写す。ここを直接書き換えない)
    static readonly string[] NgSubstr = {
        "fuck", "shit", "cunt", "nigger", "nigga", "faggot", "bitch", "whore", "slut", "rapist", "penis", "vagina", "pussy",
        "porn", "hentai", "hitler", "killyourself", "asshole", "bastard", "dildo", "blowjob", "cumshot", "jizz", "masturbat",
        "orgasm", "pedophil", "paedophil", "molest", "tranny", "wetback", "motherfuck", "死ね", "殺す", "ころす", "ぶっころ", "ちんこ", "ちんぽ",
        "まんこ", "せっくす", "れいぷ", "強姦", "きちがい", "気違い", "基地外", "自殺しろ", "めくら", "つんぼ", "ふぁっく", "ぺにす", "ばいた", "売女", "ぽるの", "操你", "肏",
        "傻逼", "傻屄", "他妈的", "鸡巴", "屄", "婊子", "草泥马", "去死", "씨발", "시발", "병신", "개새끼", "좆", "mierda", "pendejo", "cabron", "caralho",
        "fodase", "maricon", "putain", "salope", "connard", "encule", "fotze", "hurensohn", "wichser", "schlampe", "arschloch",
        "cazzo", "vaffanculo", "stronzo", "хуй", "пизд", "ебат", "ебан", "бляд", "блят", "orospu", "siktir", "kontol", "ngentot",
        "運営", "公式", "official", "moderator", "administrator", "gamemaster", "onemoremile",
    };
    static readonly string[] NgToken = {
        "ass", "sex", "rape", "dick", "cock", "tits", "nazi", "kkk", "pedo", "spic", "chink", "kike", "fag", "cum", "xxx",
        "retard", "admin", "gm", "puta", "pute", "porra", "сука", "amk", "しね", "ちょん", "かたわ", "보지", "자지",
    };
    // name_filter.js v1: 102 + 28 語
    // <<< NG LISTS

    static string[] foldedSubstr, foldedToken;

    // 判定。名前そのものはログへ出さない(呼ぶ側も)
    public static Issue Check(string name)
    {
        string b = Base(name);
        if (b.Trim().Length == 0) return Issue.None;
        string compact = RemoveSeparators(b);
        if (ContactRe.IsMatch(b) || MailRe.IsMatch(b) || HasLongNumber(compact)) return Issue.Contact;
        EnsureFolded();
        string loose = Letters(Leet(b));
        string loose2 = Collapse(loose);
        foreach (string f in foldedSubstr)
            if (f.Length > 0 && (loose.IndexOf(f, StringComparison.Ordinal) >= 0 || loose2.IndexOf(f, StringComparison.Ordinal) >= 0)) return Issue.Word;
        var tokens = new HashSet<string>(StringComparer.Ordinal) { loose, loose2 };
        foreach (string t in SplitTokens(Leet(b))) { tokens.Add(t); tokens.Add(Collapse(t)); }
        foreach (string f in foldedToken)
            if (f.Length > 0 && tokens.Contains(f)) return Issue.Word;
        return Issue.None;
    }

    // 画面の描画から毎フレーム呼ばれるので、同じ名前の結果を控える(名前の種類は部屋の人数・ランキングの行数ほど)
    static readonly Dictionary<string, bool> okCache = new Dictionary<string, bool>(StringComparer.Ordinal);
    public static bool IsOk(string name)
    {
        if (string.IsNullOrEmpty(name)) return true;
        if (okCache.TryGetValue(name, out bool ok)) return ok;
        if (okCache.Count >= 512) okCache.Clear();
        ok = Check(name) == Issue.None;
        okCache[name] = ok;
        return ok;
    }

    // 表示用: 問題がある名前は fallback(例: "P2")に置き換える
    public static string Display(string name, string fallback) => string.IsNullOrEmpty(name) || IsOk(name) ? name : fallback;

    // ---- 正規化(name_filter.js の nfBase / nfLeet / nfLetters / nfCollapse / nfFold と同じ) ----

    public static string Fold(string s) => Collapse(Letters(Leet(Base(s))));

    static string Base(string s)
    {
        string t = s ?? "";
        try { t = t.Normalize(NormalizationForm.FormKC); } catch (Exception) { }
        t = t.ToLowerInvariant();
        // ラテン文字の発音記号(U+0300〜U+036F)だけ外す(ひらがなの濁点 U+3099/309A は外さない)
        try
        {
            string d = t.Normalize(NormalizationForm.FormKD);
            var sb = new StringBuilder(d.Length);
            foreach (char c in d) if (c < 0x0300 || c > 0x036F) sb.Append(c);
            t = sb.ToString().Normalize(NormalizationForm.FormKC);
        }
        catch (Exception) { }
        // カタカナ(U+30A1〜U+30F6) → ひらがな
        var k = new StringBuilder(t.Length);
        foreach (char c in t) k.Append(c >= 0x30A1 && c <= 0x30F6 ? (char)(c - 0x60) : c);
        return k.ToString();
    }

    static string Leet(string t)
    {
        var sb = new StringBuilder(t.Length);
        foreach (char c in t)
        {
            switch (c)
            {
                case '0': sb.Append('o'); break;
                case '1': sb.Append('i'); break;
                case '3': sb.Append('e'); break;
                case '4': sb.Append('a'); break;
                case '5': sb.Append('s'); break;
                case '7': sb.Append('t'); break;
                case '8': sb.Append('b'); break;
                case '@': sb.Append('a'); break;
                case '$': sb.Append('s'); break;
                case '!': sb.Append('i'); break;
                default: sb.Append(c); break;
            }
        }
        return sb.ToString();
    }

    // \p{L} と \p{N}(コードポイント単位。サロゲートペアの文字も1文字として見る)
    static bool IsLetterOrNumber(UnicodeCategory cat)
    {
        switch (cat)
        {
            case UnicodeCategory.UppercaseLetter:
            case UnicodeCategory.LowercaseLetter:
            case UnicodeCategory.TitlecaseLetter:
            case UnicodeCategory.ModifierLetter:
            case UnicodeCategory.OtherLetter:
            case UnicodeCategory.DecimalDigitNumber:
            case UnicodeCategory.LetterNumber:
            case UnicodeCategory.OtherNumber:
                return true;
            default:
                return false;
        }
    }

    static bool IsNumber(UnicodeCategory cat) => cat == UnicodeCategory.DecimalDigitNumber || cat == UnicodeCategory.LetterNumber || cat == UnicodeCategory.OtherNumber;

    // コードポイントごとに (開始位置, 長さ, 分類)
    static IEnumerable<(int start, int len, UnicodeCategory cat)> CodePoints(string t)
    {
        for (int i = 0; i < t.Length;)
        {
            int len = char.IsSurrogatePair(t, i) ? 2 : 1;
            yield return (i, len, CharUnicodeInfo.GetUnicodeCategory(t, i));
            i += len;
        }
    }

    static string Letters(string t)
    {
        var sb = new StringBuilder(t.Length);
        foreach (var cp in CodePoints(t)) if (IsLetterOrNumber(cp.cat)) sb.Append(t, cp.start, cp.len);
        return sb.ToString();
    }

    // 3文字以上の同じ文字の繰り返しを1文字に(fuuuck → fuck。shiitake は変えない)
    static string Collapse(string t)
    {
        var sb = new StringBuilder(t.Length);
        var cps = new List<string>();
        foreach (var cp in CodePoints(t)) cps.Add(t.Substring(cp.start, cp.len));
        for (int i = 0; i < cps.Count;)
        {
            int j = i + 1;
            while (j < cps.Count && cps[j] == cps[i]) j++;
            int run = j - i;
            if (run >= 3) sb.Append(cps[i]);
            else for (int n = 0; n < run; n++) sb.Append(cps[i]);
            i = j;
        }
        return sb.ToString();
    }

    static IEnumerable<string> SplitTokens(string t)
    {
        var sb = new StringBuilder();
        foreach (var cp in CodePoints(t))
        {
            if (IsLetterOrNumber(cp.cat)) { sb.Append(t, cp.start, cp.len); continue; }
            if (sb.Length > 0) { yield return sb.ToString(); sb.Clear(); }
        }
        if (sb.Length > 0) yield return sb.ToString();
    }

    // 空白・ハイフン類(U+2010 U+2011 U+2013 U+2014)・_ . ( ) と全角の括弧(U+FF08 U+FF09)を除く
    static string RemoveSeparators(string t)
    {
        var sb = new StringBuilder(t.Length);
        foreach (char c in t)
        {
            if (char.IsWhiteSpace(c)) continue;
            if (c == '-' || c == '_' || c == '.' || c == '(' || c == ')') continue;
            if (c == (char)0x2010 || c == (char)0x2011 || c == (char)0x2013 || c == (char)0x2014 || c == (char)0xFF08 || c == (char)0xFF09) continue;
            sb.Append(c);
        }
        return sb.ToString();
    }

    static bool HasLongNumber(string t)
    {
        int run = 0;
        foreach (var cp in CodePoints(t))
        {
            if (IsNumber(cp.cat)) { if (++run >= 8) return true; }
            else run = 0;
        }
        return false;
    }

    // ECMAScript: \b と \s を JavaScript と同じ意味にする(\b は英数字と _ の境目)
    static readonly Regex ContactRe = new Regex(@"https?:|www\.|discord|line\.me|t\.me/|\.(com|net|org|jp|io|gg|me|ly|co|tv|xyz|info|biz)(\b|$)", RegexOptions.ECMAScript | RegexOptions.CultureInvariant);
    static readonly Regex MailRe = new Regex(@"[^@\s]+@[^@\s]+\.[a-z]{2,}", RegexOptions.ECMAScript | RegexOptions.CultureInvariant);

    static void EnsureFolded()
    {
        if (foldedSubstr != null) return;
        var a = new string[NgSubstr.Length];
        for (int i = 0; i < a.Length; i++) a[i] = Fold(NgSubstr[i]);
        var b = new string[NgToken.Length];
        for (int i = 0; i < b.Length; i++) b[i] = Fold(NgToken[i]);
        foldedToken = b;
        foldedSubstr = a;
    }

    public static int WordCount => NgSubstr.Length + NgToken.Length; // 確認用
}
