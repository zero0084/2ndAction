using System.Collections.Generic;
using UnityEngine;

// お知らせ(更新内容)の画面(2026-11-14)。タイトル画面の左上の「お知らせ」から開く。
//  ・中身はアプリに同梱(下の Notes。オフラインでも読める)。新しい版を先頭に: バージョン・更新日・主な変更点・(必要なら)既知の不具合
//  ・まだ読んでいない版がある時だけ、ボタンに NEW。開いたら「一番新しい版まで読んだ」を保存(設定の扱い。データの切り替えで消えない)
//  ・長い文はスクロール(UiScroll: 指/ホイール/パッド)。閉じる(×/閉じる/戻る/Esc)とタイトルへ
//  ・開いている間と、閉じた指が離れるまでは、後ろの「ゲーム開始」へ届かない(TitleScreen が Open と UiInputGate.Latched を見る)
//  ・文章は利用者向け(内部の試験名・実装の言葉を並べない)。原文は日本語、訳は Loc(未訳の言語は英語 → 日本語の順に出る)
public class PatchNotesUi : MonoBehaviour
{
    public const string ReadKey = "PatchNotesReadV1"; // 読んだ一番新しい版(int)
    public static bool IsOpen { get; private set; }
    public static float ClosedAt { get; private set; } = -99f; // 閉じた時刻(実時間)。閉じた入力(戻るキー等)を後ろの開始に数えない
    public static int Opens { get; private set; } // 確認用

    public struct Note
    {
        public int code; public string date; public string[] changes; public string[] known;
    }

    // 新しい順。code は Android の versionCode(Windows でも同じ番号で数える)
    public static readonly Note[] Notes =
    {
        // 2026-11-15: 451〜454 は配っていない確認用の版 → Play で配る版(455)の項目にまとめ、ガチャの説明を確定版(最後に出発したマップ + 共通 30%)へ差し替え。
        //  番号は本番用の AAB の versionCode と同じにする(BuildAndroid.BuildProduction が違うと止める)
        // 2026-11-19: クローズドテストへ上げる AAB(458)の版。広告なしパスの購入・ログイン特典・クレジット。456/457 は配っていない確認用
        // 2026-12-05: Google Play の正式公開の版(468)。459〜467 は配っていない確認用の版(Play の最後は 458)。文はエステルの確認済み
        // 2026-12-11 初回アップデート(マルチプレイ改善)。日付は 12/12 の初回公開の直後に出す予定の日(マスター指示 2026-12-11)。
        //  2026-12-13: マスターの指示で 469 の配信予定日 2026/12/13 に変更。
        //  日付は表示だけで、何とも比べない。468 も仕上げた日(12/05)で、公開(12/12)と違う。配るのが遅れても版の日付として出す(直す必要は無い)。
        //  旧コメント: 日付は配る日が決まったら直す。文はエステルの確認待ち(LocPendingReview → 製品版のビルドは訳が入るまで止まる)
        new Note { code = 469, date = "2026/12/13", changes = new[] {
            LocNotes.N469a, LocNotes.N469b, LocNotes.N469c, LocNotes.N469d, LocNotes.N469e, LocNotes.N469f, LocGuide.Notes469, LocControlHint.Notes469, LocNotes.N469g, LocNotes.N469h } }, // 2026-12-11 夜: 各画面の初回ガイド(ID 11527) / 2026-12-12: 走行中の操作ヒント(ID 11539)
        new Note { code = 468, date = "2026/12/05", changes = new[] {
            LocNotes.N468a, LocNotes.N468b, LocNotes.N468c, LocNotes.N468d, LocNotes.N468e, LocNotes.N468f, LocNotes.N468g, LocNotes.N468h, LocNotes.N468i } },
        new Note { code = 458, date = "2026/11/19", changes = new[] {
            LocNotes.N458a, LocNotes.N458b, LocNotes.N458c } },
        new Note { code = 455, date = "2026/11/15", changes = new[] {
            LocNotes.N453a, LocNotes.N451b, LocNotes.N451c, LocNotes.N451d, LocNotes.N451e } },
        new Note { code = 450, date = "2026/11/08", changes = new[] {
            LocNotes.N450a, LocNotes.N450b, LocNotes.N450c, LocNotes.N450d, LocNotes.N450e } },
    };
    public static int Latest => Notes.Length > 0 ? Notes[0].code : 0;
    // 2026-12-11 初回アップデート: その OS に無い物の項目は出さない(iOS は広告なしパスの購入が無く、Windows 版の特典も関係ない)
    static readonly HashSet<string> NotOnIos = new HashSet<string> { LocNotes.N458a, LocNotes.N458b };
    static readonly HashSet<string> OnlyOnIos = new HashSet<string> { LocNotes.N469h };
    public static bool ShowsOnThisPlatform(string item) => PlatformCaps.IsIos ? !NotOnIos.Contains(item) : !OnlyOnIos.Contains(item);
    public static bool HasUnread => SaveStore.GetInt(ReadKey, 0) < Latest;

    static PatchNotesUi instance;
    readonly UiScroll scroll = new UiScroll();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        if (instance != null) return;
        var go = new GameObject("[PatchNotesUi]");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<PatchNotesUi>();
    }

    public static void Open()
    {
        IsOpen = true; Opens++;
        Debug.Log("[Notes] open");
        if (instance != null) instance.scroll.Reset();
        if (HasUnread) { SaveStore.SetInt(ReadKey, Latest); SaveStore.Save(); }
        if (AudioManager.Instance != null) AudioManager.Instance.PlaySe(SeId.Decide);
        UiInputGate.LatchUntilRelease(); // 開いた指で中のボタンを押さない
    }
    public static void Close()
    {
        if (!IsOpen) return;
        IsOpen = false; ClosedAt = Time.realtimeSinceStartup;
        Debug.Log("[Notes] close");
        UiInputGate.LatchUntilRelease(); // 閉じた指を後ろ(タイトルの開始)へ通さない
        if (AudioManager.Instance != null) AudioManager.Instance.PlaySe(SeId.Cancel);
    }

    const float Bullet = 22f;
    static float S => UiScalePref.Menu(Mathf.Clamp(Mathf.Min(Screen.width, Screen.height) / 720f, 1f, 2.6f));

    void OnGUI()
    {
        if (!IsOpen) return;
        GUI.depth = -31993; // タイトル(-31990)より手前、終了の確認(-31995)より後ろ
        int padLayer = PadNav.BeginLayer(31);
        float s = S;
        Matrix4x4 keep = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
        float w = Screen.width / s, h = Screen.height / s;
        UiKit.Fill(new Rect(0f, 0f, w, h), new Color(0.02f, 0.03f, 0.08f, 0.78f));
        Rect safe = StableSafeArea.Rect;
        float sl = safe.x / s, sr = (Screen.width - safe.xMax) / s, st = (Screen.height - safe.yMax) / s, sb = safe.y / s;
        float pw = Mathf.Min(760f, w - sl - sr - 24f), ph = Mathf.Min(700f, h - st - sb - 24f);
        var p = new Rect(sl + (w - sl - sr - pw) * 0.5f, st + (h - st - sb - ph) * 0.5f, pw, ph);
        OrnateUi.DrawPanel(p, 0.96f);
        LocGUI.Label(new Rect(p.x + 24f, p.y + 12f, p.width - 100f, 44f), LocNotes.Title, UiKit.Label(28f, TextAnchor.MiddleLeft, true, UiTheme.GoldText));
        if (UiIcons.CloseButton(new Rect(p.xMax - 66f, p.y + 12f, 48f, 42f), true)) Close();

        float x = p.x + 26f, full = p.width - 52f;
        float by = p.yMax - 22f - 50f;
        var view = new Rect(x, p.y + 66f, full, by - 12f - (p.y + 66f));
        var head = new GUIStyle(UiKit.Label(22f, TextAnchor.UpperLeft, true, UiTheme.GoldText)) { wordWrap = true };
        var sub = new GUIStyle(UiKit.Label(17f, TextAnchor.UpperLeft, true, UiTheme.TextSub)) { wordWrap = true };
        var body = new GUIStyle(UiKit.Label(19f, TextAnchor.UpperLeft, false, UiTheme.Text)) { wordWrap = true };
        float cw = view.width - 14f;
        // 中身の高さ(先に測る)
        var lines = new List<(string text, GUIStyle st, float indent, float gapAfter)>();
        foreach (var n in Notes)
        {
            lines.Add((Loc.F(LocNotes.VersionLine, n.code.ToString(), n.date), head, 0f, 6f));
            lines.Add((Loc.T(LocNotes.Changes), sub, 0f, 2f));
            foreach (var c in n.changes) if (ShowsOnThisPlatform(c)) lines.Add((c == LocGuide.Notes469 ? LocGuide.T(c) : c == LocControlHint.Notes469 ? LocControlHint.T(c) : Loc.T(c), body, Bullet, 9f)); // 初回ガイド/操作ヒントの行は訳が入るまで英語
            if (n.known != null && n.known.Length > 0)
            {
                lines.Add((Loc.T(LocNotes.Known), sub, 0f, 2f));
                foreach (var c in n.known) lines.Add((Loc.T(c), body, Bullet, 9f));
            }
            lines[lines.Count - 1] = (lines[lines.Count - 1].text, lines[lines.Count - 1].st, lines[lines.Count - 1].indent, 22f);
        }
        float contentH = 4f;
        var hs = new float[lines.Count];
        for (int i = 0; i < lines.Count; i++) { hs[i] = lines[i].st.CalcHeight(new GUIContent(LocGUI.RtlFix(Loc.Auto(lines[i].text), cw - lines[i].indent, lines[i].st)), cw - lines[i].indent); contentH += hs[i] + lines[i].gapAfter; }
        scroll.Begin(view, contentH, "patchnotes");
        float yy = 2f;
        for (int i = 0; i < lines.Count; i++)
        {
            // 箇条書き: 「・」は左の余白に置き、折り返した行の頭を本文の始まりにそろえる(エステル)
            if (lines[i].indent >= Bullet) GUI.Label(new Rect(lines[i].indent - 18f, yy, 18f, 26f), "・", lines[i].st);
            LocGUI.Label(new Rect(lines[i].indent, yy, cw - lines[i].indent, hs[i]), lines[i].text, lines[i].st);
            yy += hs[i] + lines[i].gapAfter;
        }
        scroll.End(view, contentH);

        if (UiKit.Button(new Rect(x + full - 200f, by, 200f, 50f), "閉じる", 19f, false, false)) Close();

        GUI.matrix = keep;
        GUI.Button(new Rect(0f, 0f, Screen.width, Screen.height), GUIContent.none, GUIStyle.none); // 背後へ通さない
        if (Event.current.type == EventType.MouseDown || Event.current.type == EventType.MouseUp || Event.current.type == EventType.MouseDrag) Event.current.Use();
        PadNav.EndLayer(padLayer);
    }
}

// お知らせの文言(2026-11-14)。訳は Tools/loc/keys_extra42.tsv(エステルの確認の後に反映)
public static class LocNotes
{
    public const string Title = "お知らせ";                         // ID 11010
    public const string VersionLine = "バージョン {0}（{1}）";          // ID 11011
    public const string Changes = "主な変更点";                       // ID 11012
    public const string Known = "既知の不具合";                       // ID 11013
    // 451 の文はエステルの差し替え案(2026-11-14)
    public const string N451a = "ガチャでカードの分類を選べるようになりました。選んだ分類のカードだけが出ます。"; // ID 11014
    public const string N453a = "ガチャで、最後に出発したマップのカードが70%、共通のカードが30%の割合で出るようになりました。割合は「提供割合」で確認できます。"; // ID 11050(N451a の差し替え)
    public const string N451b = "タイトル画面の「お知らせ」から、更新内容を確認できるようになりました。"; // ID 11015
    public const string N451c = "新しいバージョンがあるときに、更新をご案内するようになりました。更新しなくても、そのまま遊べます。"; // ID 11016
    public const string N451d = "カード合成の説明と結果を、スクロールして最後まで読めるようにしました。"; // ID 11017
    public const string N451e = "タイトル画面の文字を大きく、見やすくしました。"; // ID 11018
    // 468(2026-12-05、Google Play の正式公開の版)。エステルの日本語の確認 56 の後の文
    public const string N468a = "新しいカードを50枚追加し、全200枚になりました。すべてのカードで FINAL EVOLUTION が可能です（ソロプレイのみ）。"; // ID 11450
    public const string N468b = "マルチプレイでは、敵を強くするカード（TOUGH ENEMIES など）の Lv が全員分合算されるようになりました。強くなった敵を倒すと、報酬も増えます。"; // ID 11451
    public const string N468c = "VERSUS に12分の制限時間を設け、死神の乱入までの時間を5分・10分・乱入なしから選べるようにしました。走行距離はプレイヤーごとに記録されます。"; // ID 11452
    public const string N468d = "CO-OP で仲間から大きく遅れると、自動で仲間の近くに合流するようになりました。マルチプレイの安定性も改善しました。"; // ID 11453
    public const string N468e = "チュートリアルを完了すると、ガチャ10回分の5,000 MILE がもらえるようになりました。すでに完了している方にも報酬をお届けします。"; // ID 11456
    public const string N468f = "敵やボスを倒したときにもらえる MILE を増やしました。"; // ID 11454
    public const string N468g = "ラストダンジョンの名前を「終焉ノ路」に変更し、ボスの出現間隔と報酬を見直しました。"; // ID 11455
    public const string N468h = "最後に走ったマップの風景が、タイトル画面の背景に表示されるようになりました。"; // ID 11457
    public const string N468i = "画面表示や操作性を改善し、さまざまな不具合を修正しました。"; // ID 11458
    // 469(初回アップデート、ID 11489〜11496)。N469h は iOS だけに出す
    public const string N469a = "VERSUS のルールを変更しました。死神に捕まると即脱落し、最後の1人になると勝利（WIN）です。生存者が上位となり、脱落者は長く生き残った人ほど上位になります。"; // ID 11489
    public const string N469b = "VERSUS の死神の乱入までの時間に「3分」を追加しました。脱落した後は、観戦を続けるか、その場で RESULT へ進めます。"; // ID 11490
    public const string N469c = "ランキングとマルチプレイの部屋から、ほかのプレイヤーの通報用メールを作成したり、ブロックしたりできるようになりました。ブロックした相手のコードネームと定型メッセージは、この端末では表示されません。設定から一覧の確認と解除ができます。"; // ID 11491
    public const string N469d = "不適切と判定されたコードネームは登録できず、ほかのプレイヤーの不適切と判定されたコードネームも表示されないようにしました。"; // ID 11492
    public const string N469e = "マルチプレイで脱落したときや RESULT の画面に、ほかの通知が重ならないようにしました。"; // ID 11493
    public const string N469f = "カード「ARCANE LANTERN」「RETURN BLADE」「SPLIT PACT」が正しく効かないことがある不具合を修正しました。"; // ID 11494
    public const string N469g = "以前のバージョンのプレイヤーとは、マルチプレイで一緒に遊べません。一緒に遊ぶ全員が最新バージョンに更新してください。"; // ID 11495
    public const string N469h = "iOS 版では、LOCAL PLAY（同じ Wi-Fi でのマルチプレイ）を一時的に利用できません。ONLINE PLAY は引き続き遊べます。"; // ID 11496
    public static readonly (string id, string key)[] Keys469 =
    {
        ("11489", N469a), ("11490", N469b), ("11491", N469c), ("11492", N469d), ("11493", N469e), ("11494", N469f), ("11495", N469g), ("11496", N469h),
    };
    public const string N458a = "Android 版で、広告なしパス（買い切り）を購入できるようになりました。設定の「広告なしパス」から購入、または購入の復元ができます。"; // ID 11062
    public const string N458b = "Windows 版と、広告なしパスをお持ちの方は、毎日はじめてホームに入ったときに 5,000 MILE を受け取れるようになりました。"; // ID 11063
    public const string N458c = "制作クレジットを英語表記にそろえ、テストプレイヤーのお名前を追加しました。"; // ID 11064
    public const string N450a = "プロフィール、走る理由、常設チャレンジ、バッヂ、定型メッセージを追加しました。"; // ID 11019
    public const string N450b = "荒野街道の 10km 以降に、城下町の景色を追加しました。"; // ID 11020
    public const string N450c = "カードの分類（共通・荒野・洞窟・天空・ラスダン）を見直しました。"; // ID 11021
    public const string N450d = "95km から先の連戦の難しさを調整しました。"; // ID 11022
    public const string N450e = "中断したプレイを再開すると、撃破や BREAK の報酬が二重に加算されることがある不具合を修正しました。"; // ID 11023
    public const string ButtonNew = "NEW";
    public static readonly string[] All = { Title, VersionLine, Changes, Known, N468a, N468b, N468c, N468d, N468e, N468f, N468g, N468h, N468i, N458a, N458b, N458c, N453a, N451a, N451b, N451c, N451d, N451e, N450a, N450b, N450c, N450d, N450e };
}
