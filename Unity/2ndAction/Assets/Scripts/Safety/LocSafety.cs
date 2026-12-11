// 初回アップデートの新しい文(2026-12-11、ID 11470〜11488): 通報・ブロック・コードネームの確認 / iOS 用の言い換え。
//  日本語が元。訳はエステルのレビュー待ち(LocPendingReview.Pending に載せる → 製品版のビルドは訳が入るまで止まる)。
//  訳が無い言語の間は英語の短い文(En)を出す。説明文は「できること」だけを書く(相手を部屋から外す等は書かない)。
public static class LocSafety
{
    public const string Report = "通報する";                                     // ID 11470 ボタン
    public const string Block = "ブロックする";                                   // ID 11471 ボタン
    public const string Unblock = "ブロックを解除する";                               // ID 11472 ボタン
    public const string ReportConfirm = "相手のコードネーム・ID・見かけた場所を記載した通報メールの下書きを開きます。通報理由を書いて送信してください。送信するまで通報は運営に届きません。"; // ID 11473
    public const string WriteMail = "通報メールを作成";                               // ID 11474 ボタン
    public const string BlockConfirm = "ブロックすると、この端末では相手のコードネームと定型メッセージが非表示になります。相手には通知されません。設定からいつでも解除できます。"; // ID 11475
    public const string BlockedTitle = "ブロックしたプレイヤー";                   // ID 11476 見出し/設定の行
    public const string BlockedNone = "ブロックしたプレイヤーはいません";           // ID 11477
    public const string BlockedNote = "ブロックはこの端末でのみ有効で、相手のコードネームと定型メッセージを非表示にします。相手を部屋から外したり、同じ部屋への参加を防いだりすることはできません。相手がコードネームやアカウントを変更すると、ブロックが効かなくなる場合があります。"; // ID 11478
    public const string NameRejected = "このコードネームは使えません。別のコードネームを入力してください。"; // ID 11479
    public const string NoName = "(名前なし)";                                   // ID 11480 一覧で名前が無い/表示しない相手
    public const string BlockedOpen = "一覧を開く";                               // ID 11481 設定のボタン
    public const string ReportDone = "メールの下書きに通報理由を書いて送信してください。下書きが開かない場合は、下のアドレスへ相手のコードネーム・見かけた場所・通報理由を書いて送ってください。"; // ID 11482
    public const string MailFailed = "メールアプリを開けませんでした。下のアドレスへ相手のコードネーム・見かけた場所・通報理由を書いて送ってください。"; // ID 11483
    public const string PlayerMenuTitle = "このプレイヤーについて";                 // ID 11484 小窓の見出し
    // iOS(アプリ内課金なし・LOCAL PLAY なし)用の言い換え。既存の文から広告なしパス/LOCAL PLAY の部分を除いたもの
    public const string IosDeleteKeeps = "この端末のカード・MILE・進行状況は消えません。";                          // ID 11485(DataDeletionUi の確認)
    public const string IosTransferNotSettings = "設定・中断中のラン・ランキングの登録は引き継がれません。";       // ID 11486(設定のデータ引き継ぎ)
    public const string IosTransferNotImport = "設定・ランキングの登録は引き継がれません。";                     // ID 11487(読み込みの確認)
    public const string OnlineRetryOnly = "インターネットにつながっているか確認して、もう一度お試しください。";    // ID 11488(ONLINE に接続できない画面、LOCAL PLAY を出さない時)

    public static readonly (string id, string key)[] Keys =
    {
        ("11470", Report), ("11471", Block), ("11472", Unblock), ("11473", ReportConfirm), ("11474", WriteMail),
        ("11475", BlockConfirm), ("11476", BlockedTitle), ("11477", BlockedNone), ("11478", BlockedNote), ("11479", NameRejected),
        ("11480", NoName), ("11481", BlockedOpen), ("11482", ReportDone), ("11483", MailFailed), ("11484", PlayerMenuTitle),
        ("11485", IosDeleteKeeps), ("11486", IosTransferNotSettings), ("11487", IosTransferNotImport), ("11488", OnlineRetryOnly),
    };

    // 訳が入るまでの英語(画面の確認とレビュー前の言語用)
    static string En(string key)
    {
        switch (key)
        {
            case Report: return "Report";
            case Block: return "Block";
            case Unblock: return "Unblock";
            case ReportConfirm: return "A draft report email with the player's codename, ID and where you saw them will open. Add the reason and send it. The report doesn't reach us until you send it.";
            case WriteMail: return "Write Report Email";
            case BlockConfirm: return "Blocking hides this player's codename and preset messages on this device. They are not notified. You can unblock them anytime in Settings.";
            case BlockedTitle: return "Blocked Players";
            case BlockedNone: return "No blocked players";
            case BlockedNote: return "Blocking works only on this device and hides the player's codename and preset messages. It can't remove them from rooms or stop them from joining. It may stop working if they change their codename or account.";
            case NameRejected: return "This codename can't be used. Please enter another codename.";
            case NoName: return "(no name)";
            case BlockedOpen: return "Open List";
            case ReportDone: return "Add the reason to the draft email and send it. If the draft didn't open, email the address below with the player's codename, where you saw them, and the reason.";
            case MailFailed: return "Couldn't open the email app. Email the address below with the player's codename, where you saw them, and the reason.";
            case PlayerMenuTitle: return "This Player";
            case IosDeleteKeeps: return "Your cards, MILE, and progress on this device will not be deleted.";
            case IosTransferNotSettings: return "Settings, suspended runs, and ranking registration are not transferred.";
            case IosTransferNotImport: return "Settings and ranking registration are not transferred.";
            case OnlineRetryOnly: return "Make sure you're connected to the internet and try again.";
            default: return key;
        }
    }

    public static string T(string key) => Loc.Ready(key) ? Loc.T(key) : En(key);
}
