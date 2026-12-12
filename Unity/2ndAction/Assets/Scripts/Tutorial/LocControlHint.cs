// 走行中の操作ヒントの文(2026-12-12 初回アップデート 469、ID 11528〜11539)。日本語が元の文。
//  既存の訳がある語(攻撃 / ジャンプ / 上へフリック / 下へフリック / 下攻撃 / 画面を3秒長押し など)は新しい文にせず、そのまま使う。
//  文を変えたら訳も出し直す(Tools/loc の make_keys60 → エステルの確認 → 訳 → merge_add.py)。訳が無い言語の間は英語の仮の文(En)を出す。
public static class LocControlHint
{
    // 設定(操作の欄)
    public const string Setting = "操作ヒントを表示する";                                   // ID 11528 設定の行の名前(OFF/ON)
    public const string SettingNote = "ラン中、画面の端に基本操作を表示します。";           // ID 11529 設定の行の下の説明
    // ヒントの左の列(入力)
    public const string InFlickLR = "左右にフリック";                                       // ID 11530
    public const string InAgain = "{0}(空中で再度)";                                         // ID 11531 {0}=「上へフリック」またはキー/ボタン(エステルの確認 60: 入力を先に、条件を後ろに)
    public const string InAir = "{0}(空中)";                                                 // ID 11533 {0}=「下へフリック」またはキー/ボタン
    // ヒントの右の列(効果)
    public const string DoubleJump = "二段ジャンプ";                                         // ID 11532
    public const string Dive = "急降下攻撃";                                                 // ID 11534
    public const string Barrier = "結界を張る";                                              // ID 11535 巫女の下フリック
    public const string MageUp = "高度を上げる";                                             // ID 11536 魔法使いの上フリック
    public const string MageDown = "高度を下げる";                                           // ID 11537 魔法使いの下フリック
    public const string Escape = "帰還";                                                     // ID 11538 長押しの効果
    // お知らせ 469 の追加の行
    public const string Notes469 = "ラン中に操作ヒントを表示するようにしました。設定の「操作ヒントを表示する」で OFF にできます。"; // ID 11539

    // 既存の訳を使う語(新しい文にしない)
    public const string Attack = "攻撃", Jump = "ジャンプ", DownAttack = "下攻撃";
    public const string InUp = "上へフリック", InDown = "下へフリック";
    public const string HoldTouch = "画面を3秒長押し", HoldMouse = "マウスの左ボタンを3秒長押し", HoldFmt = "{0}を3秒長押し";
    public const string HoldKeysOld = "H キー(またはマウスのボタン)を3秒長押し", HoldPadOld = "BACK ボタンを3秒長押し";

    public static readonly (string id, string key)[] Keys =
    {
        ("11528", Setting), ("11529", SettingNote), ("11530", InFlickLR), ("11531", InAgain), ("11532", DoubleJump), ("11533", InAir),
        ("11534", Dive), ("11535", Barrier), ("11536", MageUp), ("11537", MageDown), ("11538", Escape), ("11539", Notes469),
    };

    // 訳が入るまでの英語(画面の確認とレビュー前の言語用)
    static string En(string key)
    {
        switch (key)
        {
            case Setting: return "Show Control Hints";
            case SettingNote: return "Shows the basic controls at the edge of the screen during runs.";
            case InFlickLR: return "Flick left/right";
            case InAgain: return "{0} (again in midair)";
            case DoubleJump: return "Double jump";
            case InAir: return "{0} (in midair)";
            case Dive: return "Dive attack";
            case Barrier: return "Set a barrier";
            case MageUp: return "Rise";
            case MageDown: return "Descend";
            case Escape: return "Return home";
            case Notes469: return "Control hints now show during runs. You can turn them off with \"Show Control Hints\" in Settings.";
            default: return key;
        }
    }

    static bool IsNew(string key) { foreach (var k in Keys) if (k.key == key) return true; return false; }

    // 描く文: 訳があれば元の文(LocGUI / Loc.Auto が訳す)、新しい文で訳が無ければ英語の仮の文
    public static string Src(string key) => !IsNew(key) || Loc.Ready(key) ? key : En(key);
    // 表示用(訳と字形の処理を済ませた文)
    public static string T(string key) => !IsNew(key) || Loc.Ready(key) ? Loc.T(key) : En(key);
    // 差し込む前の訳(並べ替え/字形の処理の前)。型の文に差し込んでから Loc.Shape で1回だけ処理する
    public static string Plain(string key) => !IsNew(key) || Loc.Ready(key) ? Loc.Plain(key) : En(key);
    // 型の文({0}) に差し込んで表示用にする。arg は差し込む前の文(Plain かキーの名前)
    public static string Format(string fmtKey, string arg) => Loc.Shape(Plain(fmtKey).Replace("{0}", arg ?? ""));
}
