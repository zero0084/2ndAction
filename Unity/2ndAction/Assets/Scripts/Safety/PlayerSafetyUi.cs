using System;
using UnityEngine;

// 通報・ブロックの小窓(2026-12-11 初回アップデート、Apple 1.2 の対策の続き)
//  ・開く所: ランキングの行の「…」(RankingPanel)/ マルチの部屋の参加者の「…」(NetDebugUI)/ 設定の「ブロックしたプレイヤー」(一覧)
//  ・通報 = 既存のお問い合わせのメール(AppInfo.OpenReportMail)の下書きに、相手の名前・ID・場所・日時を入れて開く。送るのは本人。
//    運営はその ID で、サーバーの名前の非表示 / ban / アカウントの停止(UgsDevDeploy.Moderation、Docs/Release_2026-12-08/Moderation_Server.md)。
//  ・ブロック = PlayerBlockList(この端末で名前と定型メッセージを出さない)。説明文もそれだけ(LocSafety.BlockConfirm / BlockedNote)。
//  ・ID が取れない時(LOCAL・名前だけの相手)は「取得できません」と書く(推測の ID を書かない)。
public class PlayerSafetyUi : MonoBehaviour
{
    public static bool IsOpen => state != State.Closed;
    enum State { Closed, Menu, ReportConfirm, ReportSent, BlockConfirm, List }
    static State state = State.Closed;
    static PlayerSafetyUi instance;

    // 開いている相手
    struct Target
    {
        public string key;          // ブロックの鍵(PlayerBlockList)
        public string name;         // 相手のコードネーム(整えた元の名前。通報の下書きにはこのまま入れる)
        public string playerId;     // UGS の PlayerId(無ければ空)
        public bool idVerified;     // ランキング = サーバーの値 / ONLINE = 部屋のメンバーと照合できた
        public PlayerBlockList.Where where;
        public string place;        // マップ名 / 部屋の名前
        public string detail;       // ランキング: 順位と距離 / 部屋: P番号
    }
    static Target target;
    static bool mailFailed;
    static readonly UiScroll listScroll = new UiScroll();

    // 確認用
    public static int ReportsOpened { get; private set; }
    public static string LastReportBody { get; private set; } = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (instance != null) return;
        var go = new GameObject("PlayerSafetyUi");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<PlayerSafetyUi>();
    }

    public static void OpenForRanking(Leaderboard.Row row, string stageId, string stageName)
    {
        if (row == null || row.isMe) return;
        target = new Target
        {
            key = PlayerBlockList.KeyForRanking(row.playerId, row.name),
            name = Codename.Sanitize(row.name),
            playerId = row.playerId ?? "",
            idVerified = !string.IsNullOrEmpty(row.playerId),
            where = PlayerBlockList.Where.Ranking,
            place = $"{stageName} ({stageId})",
            detail = $"#{row.rank}  {row.meters:N0}m",
        };
        Open(State.Menu);
    }

    public static void OpenForNetPlayer(NetPlayer p, PlayerBlockList.Where where, string roomName)
    {
        if (p == null || p.IsOwner) return;
        string pid = p.ReportPlayerId(out bool verified);
        target = new Target
        {
            key = PlayerBlockList.KeyFor(p.ParticipantKey.Value.ToString(), p.RawCodename),
            name = p.RawCodename,
            playerId = pid,
            idVerified = verified,
            where = where,
            place = roomName ?? "",
            detail = $"P{p.PlayerNumber}",
        };
        Open(State.Menu);
    }

    public static void OpenList() { target = default; Open(State.List); listScroll.Reset(); }

    static void Open(State s) { state = s; mailFailed = false; }
    public static void Close() { state = State.Closed; UiInputGate.LatchUntilRelease(); }

    float S => UiScalePref.Menu(Mathf.Clamp(Mathf.Min(Screen.width, Screen.height) / 720f, 1f, 2.6f));

    void OnGUI()
    {
        if (state == State.Closed) return;
        GUI.depth = -2500; // 設定(-2000)・ランキング(-1900)・データの削除(-2300)より手前
        int padLayer = PadNav.BeginLayer(13);
        float s = S;
        Matrix4x4 keep = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
        float w = Screen.width / s, h = Screen.height / s;
        UiKit.Fill(new Rect(0f, 0f, w, h), new Color(0.02f, 0.03f, 0.08f, 0.72f));
        if (state == State.List) DrawList(w, h); else DrawTarget(w, h);
        GUI.matrix = keep;
        PadNav.EndLayer(padLayer);
        // 小窓が開いている間は、後ろの画面(ランキング・部屋・設定)へ指の操作を通さない
        var e = Event.current;
        if (state != State.Closed && (e.type == EventType.MouseDown || e.type == EventType.MouseUp || e.type == EventType.MouseDrag || e.type == EventType.ScrollWheel)) e.Use();
    }

    static GUIStyle Body(float size, Color c) => new GUIStyle(UiKit.Label(size, TextAnchor.UpperLeft, false, c)) { wordWrap = true };

    void DrawTarget(float w, float h)
    {
        float pw = Mathf.Min(600f, w - 24f), ph = Mathf.Min(430f, h - 24f);
        var p = new Rect((w - pw) * 0.5f, (h - ph) * 0.5f, pw, ph);
        OrnateUi.DrawPanel(p, 0.96f);
        GUI.Label(new Rect(p.x + 24f, p.y + 12f, p.width - 100f, 40f), LocSafety.T(LocSafety.PlayerMenuTitle), UiKit.Label(24f, TextAnchor.MiddleLeft, true, UiTheme.GoldText));
        if (UiIcons.CloseButton(new Rect(p.xMax - 66f, p.y + 12f, 48f, 42f))) { Close(); return; }
        float x = p.x + 28f, y = p.y + 62f, full = p.width - 56f;
        bool blocked = PlayerBlockList.IsBlockedKey(target.key);
        // 相手: 名前(フィルターに引っかかる名前は画面には出さない。通報の下書きには入る)
        string shown = string.IsNullOrEmpty(target.name) || !NameFilter.IsOk(target.name) ? LocSafety.T(LocSafety.NoName) : target.name;
        GUI.Label(new Rect(x, y, full, 34f), shown + "   " + target.detail + (blocked ? "   [BLOCKED]" : ""), UiKit.Label(21f, TextAnchor.MiddleLeft, true, Color.white));
        y += 34f;
        GUI.Label(new Rect(x, y, full, 26f), WhereLabel(target.where) + (string.IsNullOrEmpty(target.place) ? "" : "  " + target.place), UiKit.Label(15f, TextAnchor.MiddleLeft, false, UiTheme.TextSub));
        y += 36f;

        var body = Body(16f, UiTheme.Text);
        float bh = 54f, gap = 12f;
        switch (state)
        {
            case State.Menu:
                {
                    float bw = (full - gap) * 0.5f;
                    if (UiKit.Button(new Rect(x, y, bw, bh), LocSafety.T(LocSafety.Report), 20f, true)) state = State.ReportConfirm;
                    if (blocked)
                    {
                        if (UiKit.Button(new Rect(x + bw + gap, y, bw, bh), LocSafety.T(LocSafety.Unblock), 20f)) PlayerBlockList.Unblock(target.key);
                    }
                    else if (UiKit.Button(new Rect(x + bw + gap, y, bw, bh), LocSafety.T(LocSafety.Block), 20f, false, true, !string.IsNullOrEmpty(target.key))) state = State.BlockConfirm;
                    y += bh + 16f;
                    float th = body.CalcHeight(new GUIContent(LocSafety.T(LocSafety.BlockedNote)), full);
                    var bn = Body(14f, UiTheme.TextSub);
                    GUI.Label(new Rect(x, y, full, th), LocGUI.RtlFix(LocSafety.T(LocSafety.BlockedNote), full, bn), bn); // 右から左の言語は描く幅で行を分けてから並べ替える
                    if (UiKit.Button(new Rect(p.center.x - 110f, p.yMax - bh - 16f, 220f, bh), Loc.Auto("閉じる"), 19f)) Close();
                    break;
                }
            case State.ReportConfirm:
            case State.ReportSent:
                {
                    string msg = state == State.ReportConfirm ? LocSafety.T(LocSafety.ReportConfirm) : mailFailed ? LocSafety.T(LocSafety.MailFailed) : LocSafety.T(LocSafety.ReportDone);
                    float th = body.CalcHeight(new GUIContent(msg), full);
                    var ms = mailFailed ? Body(16f, UiTheme.Danger) : body;
                    GUI.Label(new Rect(x, y, full, th), LocGUI.RtlFix(msg, full, ms), ms);
                    y += th + 10f;
                    if (state == State.ReportSent) // メールアプリが無い端末では開いたかどうか分からないので、アドレスはいつも出す
                    {
                        GUI.Label(new Rect(x, y, full - 210f, 34f), PrivacyLinks.ContactEmail, UiKit.Label(16f, TextAnchor.MiddleLeft, true, Color.white));
                        if (UiKit.Button(new Rect(x + full - 200f, y, 200f, 34f), LocPendingReview.CopyAddress, 15f, false, false)) PrivacyLinks.Copy(PrivacyLinks.ContactEmail);
                    }
                    float by = p.yMax - bh - 16f, bw = (full - gap) * 0.5f;
                    if (state == State.ReportConfirm)
                    {
                        if (UiKit.Button(new Rect(x, by, bw, bh), LocSafety.T(LocSafety.WriteMail), 20f, true)) SendReport();
                        if (UiKit.Button(new Rect(x + bw + gap, by, bw, bh), Loc.Auto("キャンセル"), 19f)) state = State.Menu;
                    }
                    else
                    {
                        // 通報の後に、そのままブロックもできる(まだの時)
                        if (!blocked && !string.IsNullOrEmpty(target.key) && UiKit.Button(new Rect(x, by, bw, bh), LocSafety.T(LocSafety.Block), 19f)) state = State.BlockConfirm;
                        if (UiKit.Button(new Rect(x + bw + gap, by, bw, bh), Loc.Auto("閉じる"), 19f)) Close();
                    }
                    break;
                }
            case State.BlockConfirm:
                {
                    string msg = LocSafety.T(LocSafety.BlockConfirm);
                    float th = body.CalcHeight(new GUIContent(msg), full);
                    GUI.Label(new Rect(x, y, full, th), LocGUI.RtlFix(msg, full, body), body);
                    float by = p.yMax - bh - 16f, bw = (full - gap) * 0.5f;
                    if (UiKit.Button(new Rect(x, by, bw, bh), LocSafety.T(LocSafety.Block), 20f, true)) { PlayerBlockList.Block(target.key, target.where, target.name); state = State.Menu; }
                    if (UiKit.Button(new Rect(x + bw + gap, by, bw, bh), Loc.Auto("キャンセル"), 19f)) state = State.Menu;
                    break;
                }
        }
    }

    static string WhereLabel(PlayerBlockList.Where w) => w == PlayerBlockList.Where.Ranking ? Loc.Auto("ランキング") : w == PlayerBlockList.Where.Online ? "ONLINE" : "LOCAL";

    static void SendReport()
    {
        string body = ReportBody(target);
        LastReportBody = body;
        ReportsOpened++;
        mailFailed = !AppInfo.OpenReportMail(body);
        state = State.ReportSent;
        Debug.Log($"[Report] mail draft opened ({target.where}, id={(string.IsNullOrEmpty(target.playerId) ? "none" : target.idVerified ? "verified" : "unverified")}, failed={mailFailed})");
    }

    // 通報のメールの下書き(日本語と英語を並べる。お問い合わせと同じ形)。相手の名前・ID・場所・日時。理由は本人が書く
    static string ReportBody(Target t)
    {
        string id = string.IsNullOrEmpty(t.playerId) ? "(取得できません / not available)" : t.idVerified ? t.playerId : t.playerId + " (未確認 / unverified)";
        string where = t.where == PlayerBlockList.Where.Ranking ? "ランキング / Ranking" : t.where == PlayerBlockList.Where.Online ? "ONLINE の部屋 / ONLINE room" : "LOCAL の部屋 / LOCAL room";
        return
            "通報する相手 / Reported player\n" +
            "コードネーム / Codename: " + (string.IsNullOrEmpty(t.name) ? "(なし / none)" : t.name) + "\n" +
            "プレイヤーID / Player ID: " + id + "\n" +
            "場所 / Where: " + where + (string.IsNullOrEmpty(t.place) ? "" : " - " + t.place) + (string.IsNullOrEmpty(t.detail) ? "" : " - " + t.detail) + "\n" +
            "日時 / Time (UTC): " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm") + "\n\n" +
            "理由 / Reason (please describe):\n\n\n" +
            "---\n" +
            "ゲームのバージョン / Game version: " + AppInfo.VersionLabel + "\n" +
            "利用環境 / Device & OS: " + AppInfo.Environment + "\n";
    }

    void DrawList(float w, float h)
    {
        float pw = Mathf.Min(660f, w - 24f), ph = Mathf.Min(640f, h - 24f);
        var p = new Rect((w - pw) * 0.5f, (h - ph) * 0.5f, pw, ph);
        OrnateUi.DrawPanel(p, 0.96f);
        GUI.Label(new Rect(p.x + 24f, p.y + 12f, p.width - 100f, 40f), LocSafety.T(LocSafety.BlockedTitle), UiKit.Label(24f, TextAnchor.MiddleLeft, true, UiTheme.GoldText));
        if (UiIcons.CloseButton(new Rect(p.xMax - 66f, p.y + 12f, 48f, 42f))) { Close(); return; }
        float x = p.x + 24f, y = p.y + 60f, full = p.width - 48f;
        string note = LocSafety.T(LocSafety.BlockedNote);
        var ns = Body(14f, UiTheme.TextSub);
        float nh = ns.CalcHeight(new GUIContent(note), full);
        GUI.Label(new Rect(x, y, full, nh), LocGUI.RtlFix(note, full, ns), ns);
        y += nh + 10f;
        var all = PlayerBlockList.All;
        var view = new Rect(x, y, full, p.yMax - 16f - y);
        if (all.Count == 0) { GUI.Label(view, LocSafety.T(LocSafety.BlockedNone), UiKit.Label(18f, TextAnchor.MiddleCenter, false, UiTheme.TextSub)); return; }
        const float RowH = 58f;
        float contentH = all.Count * RowH;
        listScroll.Begin(view, contentH, "blocklist");
        string remove = null;
        for (int i = 0; i < all.Count; i++)
        {
            var e = all[i];
            var rr = new Rect(0f, i * RowH, view.width - 12f, RowH - 6f);
            UiKit.Fill(rr, new Color(1f, 1f, 1f, i % 2 == 0 ? 0.06f : 0.03f));
            string nm = string.IsNullOrEmpty(e.name) ? LocSafety.T(LocSafety.NoName) : e.name;
            GUI.Label(new Rect(rr.x + 10f, rr.y + 2f, rr.width - 200f, 28f), nm, UiKit.Label(18f, TextAnchor.MiddleLeft, true, Color.white));
            string when = e.time > 0 ? DateTimeOffset.FromUnixTimeSeconds(e.time).ToLocalTime().ToString("yyyy-MM-dd") : "";
            GUI.Label(new Rect(rr.x + 10f, rr.y + 28f, rr.width - 200f, 22f), WhereLabel(e.where) + "   " + when, UiKit.Label(13f, TextAnchor.MiddleLeft, false, UiTheme.TextSub));
            if (UiKit.Button(new Rect(rr.xMax - 180f, rr.y + 6f, 176f, rr.height - 12f), LocSafety.T(LocSafety.Unblock), 16f, false, false) && !listScroll.Dragging) remove = e.key;
        }
        listScroll.End(view, contentH);
        if (remove != null) PlayerBlockList.Unblock(remove);
    }
}
