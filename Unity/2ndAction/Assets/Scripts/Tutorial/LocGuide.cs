// 各画面の初回ガイドの文(2026-12-11 初回アップデート 469、ID 11497〜11527)。日本語が元の文。
//  2026-12-11 夜: エステルの日本語の確認(Tools/loc/est59 の確認 59)の直しを入れ、29 言語の訳を表へ反映済み(make_keys59 → make_queue59 → collect59 → merge_add.py 59)。
//  文を変えたら訳も出し直す(変えた文は LocPendingReview.Pending に載せる → 製品版のビルドは訳が入るまで止まる)。
//  訳が無い言語の間は英語の仮の文(En)を出す。ボタンの「次へ」「スキップ」「OK」は既存の訳を使う(新しい文にしない)。
//  文は短く、画面に出ているボタンの名前を引用しない(「ここ」で指す。光っている所がその場所)。
public static class LocGuide
{
    // 設定(共通のヘルプ)
    public const string SettingsRow = "画面のガイド";                                                                 // ID 11497 設定の行の名前
    public const string SettingsButton = "ガイドをもう一度見る";                                                     // ID 11498 設定のボタン
    public const string SettingsNote = "各画面を次に開いたとき、ガイドをもう一度表示します。";                     // ID 11499 設定の行の下の説明
    // ホーム
    public const string HomeGacha = "ガチャ: 走って集めた MILE でカードを引けます。";                                // ID 11500
    public const string HomeDeck = "デッキ編集: 引いたカードをデッキに入れて、ランで使います。";                      // ID 11501
    public const string HomeDepart = "出発: マップを選んで走り出します。";                                     // ID 11502
    // ガチャ(ホームのガチャの機械)
    public const string GachaPull = "1回 {0} MILE でカードを1枚引けます。最後に出発したマップのカードか、共通のカードが出ます。"; // ID 11503 {0}=1回の MILE
    public const string GachaOdds = "出るカードと提供割合は、ここで確認できます。";                                  // ID 11504
    // デッキ編集
    public const string DeckOwned = "所持カードをタップしてデッキに追加・解除できます。長押しで詳細を確認できます。"; // ID 11505
    public const string DeckSlots = "デッキは{0}枚まで。ラン中のカード選択の候補は、デッキから出ます。";   // ID 11506 {0}=12
    public const string DeckPreset = "ここでデッキの切り替えや名前の変更ができます。{0}つまで保存できます。"; // ID 11507 {0}=8
    // カード合成
    public const string FusionList = "一覧からメインカードと素材カードを選びます。";                               // ID 11508
    public const string FusionSlots = "同じカードなら成功率100%。違うカードなら、確率で能力を引き継ぎます。";   // ID 11509
    public const string FusionButton = "成功率を確認して合成します。合成に使ったカードはなくなります。";            // ID 11510
    // マップ選択
    public const string StageMaps = "走るマップを選びます。マップごとに敵やガチャで出るカードが違います。";             // ID 11511
    public const string StageDepart = "出発: 選んだマップを最初から走ります。";                                       // ID 11512
    public const string StageSprint = "疾走出発: 攻略済みの区間を自動で駆け抜け、途中から走れます（ソロのみ）。";              // ID 11513
    // キャラクター選択
    public const string CharPick = "左右に動かして、キャラを選びます。";                  // ID 11514
    public const string CharStats = "ライフ・パワー・速度・COMBOで、性能を比べられます。";                            // ID 11515
    public const string CharDecide = "決定すると、次のランはこのキャラで走ります。";                                         // ID 11516
    // マルチプレイ
    public const string MultiTop = "LOCAL PLAY は同じ Wi-Fi、ONLINE PLAY はインターネットで遊べます。全員が最新版に更新してください。"; // ID 11517
    public const string MultiTopIos = "ONLINE PLAY はインターネットで離れた人と遊べます。全員が最新版に更新してください。"; // ID 11518(iOS: LOCAL PLAY を案内しない)
    public const string MultiCoop = "CO-OP: 全員で協力して、同じ道を進みます。";                                        // ID 11519
    public const string MultiVersus = "VERSUS: 最後の1人が勝利。死神は最後尾を狙い、捕まると即脱落です。"; // ID 11520
    public const string MultiRoom = "1人が部屋を作り、ほかの人はその部屋に参加します。";                               // ID 11521
    // ランキング
    public const string RankOptional = "ランキングへの参加は自由です。参加の有無で遊べるモードは変わりません。";    // ID 11522
    public const string RankPublic = "参加すると、コードネームと記録(マップ別の最高到達距離など)が公開されます。";   // ID 11523
    // プロフィール
    public const string ProfRecords = "ここで戦績を確認できます。";                                               // ID 11524
    public const string ProfBadges = "チャレンジ達成でバッヂと MILE を獲得できます。バッヂは3個まで飾れます。";   // ID 11525
    // WORLD EFFECT(マルチのラン中。止めない小さな吹き出し)
    public const string World = "WORLD EFFECT: 全員分の世界カードの Lv を合算し、全員の敵が強くなり、撃破報酬も増えます。タップで詳細。"; // ID 11526
    // お知らせ 469 の追加の行
    public const string Notes469 = "各画面を初めて開いたときに、短いガイドを表示するようにしました。設定の「ガイドをもう一度見る」で再表示できます。"; // ID 11527

    public static readonly (string id, string key)[] Keys =
    {
        ("11497", SettingsRow), ("11498", SettingsButton), ("11499", SettingsNote),
        ("11500", HomeGacha), ("11501", HomeDeck), ("11502", HomeDepart), ("11503", GachaPull), ("11504", GachaOdds),
        ("11505", DeckOwned), ("11506", DeckSlots), ("11507", DeckPreset), ("11508", FusionList), ("11509", FusionSlots), ("11510", FusionButton),
        ("11511", StageMaps), ("11512", StageDepart), ("11513", StageSprint), ("11514", CharPick), ("11515", CharStats), ("11516", CharDecide),
        ("11517", MultiTop), ("11518", MultiTopIos), ("11519", MultiCoop), ("11520", MultiVersus), ("11521", MultiRoom),
        ("11522", RankOptional), ("11523", RankPublic), ("11524", ProfRecords), ("11525", ProfBadges), ("11526", World), ("11527", Notes469),
    };

    // 訳が入るまでの英語(画面の確認とレビュー前の言語用)
    static string En(string key)
    {
        switch (key)
        {
            case SettingsRow: return "Screen Guides";
            case SettingsButton: return "Show Guides Again";
            case SettingsNote: return "Each screen's short guide will show again the next time you open it.";
            case HomeGacha: return "Gacha: Use the MILE you earn on runs to draw cards.";
            case HomeDeck: return "Edit Deck: Put the cards you draw into your deck to use them on runs.";
            case HomeDepart: return "Depart: Choose a map and head out on a run.";
            case GachaPull: return "Each draw costs {0} MILE and gives you 1 card. Cards come from the map you last departed to and from the common cards.";
            case GachaOdds: return "Check which cards can appear and their drop rates here.";
            case DeckOwned: return "Tap a card you own to add it to or remove it from your deck. Press and hold for details.";
            case DeckSlots: return "Your deck holds up to {0} cards. Card choices during a run come from your deck.";
            case DeckPreset: return "Switch decks or name them here. You can save up to {0} decks.";
            case FusionList: return "Choose a main card and a material card from the list.";
            case FusionSlots: return "Fusing two copies of the same card always succeeds. Different cards pass on their abilities by chance.";
            case FusionButton: return "Check the success rate before you fuse. Cards used in fusion are not returned.";
            case StageMaps: return "Choose the map to run. Each map has different enemies and cards.";
            case StageDepart: return "Depart: Run the chosen map from the start.";
            case StageSprint: return "Sprint Start: Speed through sections you've cleared and start running partway in.";
            case CharPick: return "Choose a character. Swipe left or right to see the others.";
            case CharStats: return "Compare Life, Power, Speed, and COMBO.";
            case CharDecide: return "Confirm to use this character on your next run.";
            case MultiTop: return "LOCAL PLAY connects devices on the same Wi-Fi. ONLINE PLAY uses the internet. Everyone playing together needs the latest version.";
            case MultiTopIos: return "ONLINE PLAY lets you play with people far away over the internet. Everyone playing together needs the latest version.";
            case MultiCoop: return "CO-OP: Work together and run the same road.";
            case MultiVersus: return "VERSUS: The last player standing wins. If the Reaper catches you, you're out on the spot. The Reaper targets the player at the back.";
            case MultiRoom: return "One player creates a room, and everyone else joins that room.";
            case RankOptional: return "Joining the ranking is optional. You can play every mode without joining.";
            case RankPublic: return "If you join, your codename and records (such as your best distance on each map) are made public.";
            case ProfRecords: return "Check your records so far.";
            case ProfBadges: return "Complete challenges to earn badges and MILE. You can display up to 3 badges.";
            case World: return "WORLD EFFECT: The Lv of everyone's World Cards is added up to strengthen everyone's enemies. Defeating strengthened enemies gives more rewards. Tap for details.";
            case Notes469: return "Added short guides that show the first time you open each screen. You can see them again with \"Show Guides Again\" in Settings.";
            default: return key;
        }
    }

    // 描く文: 訳があれば元の文(LocGUI.Label / Loc.Auto が訳す)、無ければ英語の仮の文
    public static string Src(string key, params object[] args)
    {
        if (Loc.Ready(key)) return Loc.Src(key, args);
        string s = En(key);
        for (int i = 0; i < args.Length; i++) s = s.Replace("{" + i + "}", args[i] != null ? args[i].ToString() : "");
        return s;
    }
    // 表示用(訳と字形の処理を済ませた文)。設定の行など、LocGUI を通さずに描く所で使う
    public static string T(string key) => Loc.Ready(key) ? Loc.T(key) : En(key);
}
