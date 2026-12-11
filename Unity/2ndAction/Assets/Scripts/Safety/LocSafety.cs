// 初回アップデートの新しい文(2026-12-11、ID 11470〜11488): 通報・ブロック・コードネームの確認 / iOS 用の言い換え。
//  日本語が元。訳はエステルのレビュー待ち(LocPendingReview.Pending に載せる → 製品版のビルドは訳が入るまで止まる)。
//  訳が無い言語の間は英語の短い文(En)を出す。説明文は「できること」だけを書く(相手を部屋から外す等は書かない)。
public static class LocSafety
{
    public const string Report = "通報する";                                     // ID 11470 ボタン
    public const string Block = "ブロックする";                                   // ID 11471 ボタン
    public const string Unblock = "ブロックを解除";                               // ID 11472 ボタン
    public const string ReportConfirm = "このプレイヤーを運営へ通報します。相手の名前・ID・場所を入れたメールの下書きを開くので、理由を書いて送信してください。送信するまで通報は届きません。"; // ID 11473
    public const string WriteMail = "メールを作成";                               // ID 11474 ボタン
    public const string BlockConfirm = "ブロックすると、この端末では相手のコードネームと定型メッセージを表示しません。相手には知らされません。設定からいつでも解除できます。"; // ID 11475
    public const string BlockedTitle = "ブロックしたプレイヤー";                   // ID 11476 見出し/設定の行
    public const string BlockedNone = "ブロックしたプレイヤーはいません";           // ID 11477
    public const string BlockedNote = "ブロックは、この端末で相手の名前と定型メッセージを表示しないだけです。相手を部屋から外したり、同じ部屋に入れないようにすることはできません。相手が名前やアカウントを変えると効かないことがあります。"; // ID 11478
    public const string NameRejected = "このコードネームは使えません。別の名前にしてください。"; // ID 11479
    public const string NoName = "(名前なし)";                                   // ID 11480 一覧で名前が無い/表示しない相手
    public const string BlockedOpen = "一覧を開く";                               // ID 11481 設定のボタン
    public const string ReportDone = "メールの下書きを開きました。送信すると運営に届きます。開かない時は、下のアドレスへ相手の名前と場所を書いて送ってください。"; // ID 11482
    public const string MailFailed = "メールアプリを開けませんでした。お問い合わせのアドレスへ、相手の名前と場所を書いて送ってください。"; // ID 11483
    public const string PlayerMenuTitle = "このプレイヤーについて";                 // ID 11484 小窓の見出し
    // iOS(アプリ内課金なし・LOCAL PLAY なし)用の言い換え。既存の文から広告なしパス/LOCAL PLAY の部分を除いたもの
    public const string IosDeleteKeeps = "この端末のカード・MILE・進行は消えません。";                          // ID 11485(DataDeletionUi の確認)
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
            case ReportConfirm: return "Report this player to the developer. A draft email with the player's name, ID and location will open. Add the reason and send it. Nothing is sent until you send the email.";
            case WriteMail: return "Write Email";
            case BlockConfirm: return "Blocking hides this player's codename and preset messages on this device. They are not notified. You can unblock them anytime in Settings.";
            case BlockedTitle: return "Blocked Players";
            case BlockedNone: return "No blocked players";
            case BlockedNote: return "Blocking only hides the player's name and preset messages on this device. It does not remove them from rooms or stop them from joining. It may stop working if they change their name or account.";
            case NameRejected: return "This codename can't be used. Please choose another.";
            case NoName: return "(no name)";
            case BlockedOpen: return "Open List";
            case ReportDone: return "A draft email was opened. Send it to report the player. If it didn't open, email the address below with the player's name and where you saw them.";
            case MailFailed: return "Couldn't open the email app. Please email the contact address with the player's name and where you saw them.";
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
