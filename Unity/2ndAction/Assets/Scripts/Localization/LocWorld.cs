// 2026-12-05 世界共有カード(マルチ)の画面の文(ID 11430〜11449)。日本語が元の文。
//  訳はエステルのレビュー後に 30 言語の表へ入れる(Tools/loc)。訳が入るまでは英語の仮の文を出す(W / WF)
public static class LocWorld
{
    public const string Explain = "全員の世界カードのLvを合算して敵を強くします。";                                   // ID 11431
    public const string Explain2 = "報酬は強化された敵を倒した人へ(CO-OPでは分配)。";                                                // ID 11430
    public const string StatHp = "敵のHP";                                                                         // ID 11432
    public const string StatSpawn = "敵の出現頻度";                                                                // ID 11433(既存の訳あり = 接続のみ)
    public const string StatAction = "敵の動きの速さ";                                                              // ID 11434
    public const string StatElite = "精鋭の出現率";                                                                // ID 11435(既存の訳あり = 接続のみ)
    public const string StatBossHp = "ボスのHP";                                                                   // ID 11436(既存の訳あり = 接続のみ)
    public const string RewKillMile = "敵撃破MILE +{0}%";                                                          // ID 11437 {0}=数
    public const string RewKillExp = "敵撃破EXP +{0}%";                                                            // ID 11438
    public const string RewBossMile = "ボス撃破MILE +{0}%";                                                          // ID 11439
    public const string RewExpGain = "獲得EXP +{0}%(敵の出現中のみ)";                                          // ID 11440
    public const string ExpPaused = "停止中";                                                                      // ID 11441
    public const string Removed = "合算の対象外";                                                                  // ID 11442(「対象外」だけだと既存の ID 10333 = Not applicable と同じ文になるので別の文)
    public const string NoWorld = "世界カードを持っている人はいません";                                            // ID 11443
    public const string MpCardNote = "マルチ: 全員の世界カードのLvを合算して敵を強化。報酬は倒した人へ(CO-OPでは分配)"; // ID 11444(マルチのカード選択の説明の最後の行)
    public const string ColSum = "合算";                                                                           // ID 11445(足しただけの量。曲線・上限の前)
    public const string ColEff = "実効";                                                                           // ID 11446
    public const string Players = "各プレイヤーの世界カード";                                                       // ID 11447
    public const string HudItem = "世界の強化(マルチ)";                                                          // ID 11448(設定の画面情報の項目)
    public const string TapHint = "タップで閉じる";                                                                // ID 11449

    // 訳が入っていない言語は英語の仮の文
    public static string W(string key, string en) => Loc.Ready(key) ? key : en;
    // 型の訳(並べ替え/字形の処理の前)に数を入れる。画面に出す時(HudStyle.Text → Loc.Auto)に 1 回だけ処理される
    public static string WF(string key, string en, params object[] a) => Loc.Ready(key) ? Loc.Src(Loc.Plain(key), a) : string.Format(en, a);
}
