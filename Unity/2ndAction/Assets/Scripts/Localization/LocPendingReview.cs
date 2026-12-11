using UnityEngine;

// 翻訳の反映待ち(エステルのレビュー待ち)の文の一覧(2026-10-15)。
//  ・画面は Loc.Reviewed(新しい文, 前の文) / Loc.Ready(新しい文) で出す: 日本語と、訳が入った言語だけ新しい文。ほかの言語は前の(レビュー済みの)文のまま
//  ・前の文は古い仕様の説明なので、公開版までに必ず訳を入れる → 製品版の Android ビルドは、ここの文の訳が全言語に無いと止まる(Editor/ReleaseBuildGuard)
//  ・訳を入れたら、ここ(Pending)から外す
//  2026-10-15: ID 10007〜10009 はエステルのレビュー(Docs/LocReview_2026-10-15b/estelle)を 30言語へ反映済み → 一覧から外した。
//  ID 10010 / 10011(RETURN TO HOME の確認)はレビュー待ち(Docs/LocReview_2026-10-15c)。
//    日本語の元の文もレビューで直った(10008 / 10009)ので、画面の文はここの定数を使う
public static class LocPendingReview
{
    // ID 10007: CPU サポートの画面の説明の下 / マルチの CO-OP の説明の下
    public const string MileShareNote = "獲得MILEは参加人数で分配";
    // ID 10008: CPU サポートの画面の説明
    public const string SupportDesc = "CPU の仲間と一緒に走ります(最大3人)。仲間は自動で戦い、倒れても少しすると戻ってきます。MILEは自分とCPUの仲間の合計人数で割り、自分の分だけ受け取れます。サポートを使ったランはランキングの対象外です(解放・自己ベストは通常どおり)。";
    // ID 10009: 疾走出発の画面の説明
    public const string SprintDesc = "攻略済みの区間を一気に駆け抜け、選んだ関門の少し手前から走り始めます。ボス報酬のカードはランダムに自動取得。5,000mごとのリングに上下で高さを合わせると追加で1枚選べます。飛ばした距離のMILEは獲得できません。到着後は、到着地点の距離に応じて上がったプレイヤーLvで走り始めます。";

    // ID 10010 / 10011(2026-10-15 第3弾): 一時停止の「RETURN TO HOME」の確認。訳は行ごと(1行目「ホームへ戻ります。」は既存の訳)。
    // 前の文 = ReturnHomeOld(3行目の「CONTINUEできます。」の訳は "CONTINUE from here." = 中断した地点からと読めるので、新しい文では使わない)
    public const string ReturnHomeLine1 = "ホームへ戻ります。";
    public const string ReturnHomeLine2 = "ランは終了せず、直前のチェックポイント({0}m)からCONTINUEできます。"; // {0} = 距離(3桁区切り)
    public const string ReturnHomeLine3 = "それより後に獲得したMILE・EXP・カードは取り消されます。";
    public const string ReturnHomeOld = "ホームへ戻ります。\nランは終了せず、この続きから\nCONTINUEできます。";
    public static bool ReturnHomeReady => Loc.Ready(ReturnHomeLine2) && Loc.Ready(ReturnHomeLine3);
    public static string ReturnHomeText(float checkpointMeters) => ReturnHomeReady
        ? Loc.T(ReturnHomeLine1) + "\n" + Loc.F(ReturnHomeLine2, Mathf.FloorToInt(checkpointMeters).ToString("N0")) + "\n" + Loc.T(ReturnHomeLine3)
        : ReturnHomeOld;

    // ID 10048〜10050(2026-10-22 画面側の完成度向上 第2段階): 英語の開発表示風だった見出しを日本語の言葉へ。前の文 = 今までの英語。
    //  エステルのレビュー(Docs/LocReview_2026-10-22)を 30言語へ反映済み → Pending から外した(Lv. はラテン文字のままに揃えた)
    public const string GachaStageNext = "カードガチャ Lv.{0}  次の進化まで {1}m"; // ID 10049 {0}=段階 {1}=距離(3桁区切り)
    public const string GachaStageMax = "カードガチャ Lv.{0}  最終進化済み";        // ID 10050(エステルの提案で「進化は最大」から変更)

    // ID 10051〜10053(2026-10-22 RESULT の正式化): エステルのレビュー(Docs/LocReview_2026-10-23)を30言語へ反映済み(keys_extra21)
    public const string ResultNewBest = "NEW BEST!";                           // ID 10051(前: NEW + BEST)
    public const string ResultTakeHome = "持ち帰った MILE";                      // ID 10052(前: TOTAL MILE)
    public const string ResultRunBuild = "ラン中の強化(ラン中だけ・持ち帰りません)"; // ID 10053(前: UPGRADES OBTAINED)
    // ID 11097〜11098(2026-11-26 依頼①): RESULT の能力の一覧。訳が入るまでは前の見出し(ResultRunBuild)だけを出す
    public const string ResultAbilitiesTitle = "このランで取得した能力"; // ID 11097
    public const string ResultAbilitiesNote = "所持カードには追加されません"; // ID 11098

    // ID 10054〜10055(2026-10-23 タップ攻撃の復活): 練習の説明に足す行。エステルのレビューを30言語へ反映済み(keys_extra22)
    public const string TapAttackLine = "タップ: その場で前へ攻撃(踏み込みなし)。前へフリックすると、踏み込みながら攻撃します。"; // ID 10054
    public const string TapAirLine = "浮いた敵へは、空中でタップを続けると追撃できます。上へフリックで高さを戻し、下へフリックで締めます。";    // ID 10055

    // ID 10056〜10058(2026-10-23 MS Basic のライセンス表示): 設定の「ライセンス」。レビュー待ち(Docs/LocReview_2026-10-23d)。
    //  ライセンスの本文は原文(英語)のまま出すので訳さない
    public const string LicensesTitle = "ライセンス";                                                   // ID 10056(設定の行と画面の見出し)
    public const string LicensesOpen = "表示する";                                                     // ID 10057
    // ID 10059(2026-10-23 マスター依頼): RESULT の成功の見出し。「GAME CLEAR」はゲーム全体のクリアに見えるため、帰還の成功と分かる言葉へ。
    //  見出しの文字だけ(成功/失敗の判定・MILE・記録・保存は変えない)。訳が入るまでは前の文(GAME CLEAR)
    public const string ResultEscaped = "脱出成功！";                                                   // ID 10059(英: ESCAPED!)
    public const string ResultEscapedOld = "GAME CLEAR";
    public const string LicensesNote = "このゲームで使っている素材の著作権表示とライセンスです(原文のまま掲載しています)。"; // ID 10058

    // ID 10135〜10145(2026-10-26 公開前の案内の整備): 設定の「このゲームについて」(バージョン/制作クレジット/ライセンス/お問い合わせ)。
    //  © の表記・問い合わせのメールの件名(マスター指定)・ライセンスの本文は訳さない
    public const string AboutTitle = "このゲームについて";                                                 // ID 10135
    public const string VersionLabel = "バージョン";                                                       // ID 10136
    public const string CopyButton = "コピー";                                                            // ID 10137
    public const string CreditsTitle = "制作クレジット";                                                    // ID 10138(設定の行と画面の見出し)
    public const string ContactTitle = "お問い合わせ";                                                      // ID 10139
    public const string ContactOpen = "メールを送る";                                                       // ID 10140
    public const string ContactNote = "メールアプリが開かない時は、次のアドレスへ送ってください: {0}";             // ID 10141 {0}=アドレス
    public const string CopyAddress = "アドレスをコピー";                                                   // ID 10142
    public const string Copied = "コピーしました";                                                         // ID 10143
    public const string CreditsNote = "このゲームを作った人と、使っている素材です。";                            // ID 10144
    public const string ContactHint = "件名と、バージョン・利用環境の欄は自動で入ります。";                       // ID 10145
    // ID 10146 / 10147: サーバーのデータの削除がまだアプリの中からできない環境(production に未配置)の案内
    public const string DeletionByMailOnly = "アプリの中からの削除は準備中です。削除をご希望の時は、プレイヤーIDを書いて上のアドレスへメールでご依頼ください。"; // ID 10146
    public const string DeletionNoteByMail = "ランキングの記録など、サーバー上のデータの削除は、メールでご依頼いただけます(この端末のカードや進行は消えません)。";       // ID 10147

    // 最高速度の設定(2026-10-24、設定 → 操作)。エステルのレビュー済み・30言語へ反映済み(Tools/loc/keys_extra25.tsv)
    public const string MaxSpeedTitle = "最高速度";                                                     // ID 10063
    public const string MaxSpeedStandardSuffix = "(標準)";                                              // ID 10064(100% の後ろ)
    public const string MaxSpeedEstimate = "{0}: 約 {1}km/h";                                           // ID 10065 {0}=キャラ名 {1}=速さ
    public const string MaxSpeedSlow = "ゆっくり";                                                       // ID 10066
    public const string MaxSpeedStandard = "標準";                                                       // ID 10067
    public const string MaxSpeedFast = "速い";                                                           // ID 10068
    public const string MaxSpeedNote = "自然に加速した時の最高速度です。キャラごとの速さの違いと速さのカードの効果はそのまま残ります。"; // ID 10069
    public const string MaxSpeedLocked = "ラン中は変更できません。次のランから反映されます。";             // ID 10070
    public const string MaxSpeedBelowAssist = "この最高速度では、高速補助が作動しない場合があります(オート開始速度より遅いため)。"; // ID 10071

    // ID 10012〜10047(2026-10-19): データとプライバシー(プライバシーポリシー/データの削除)と LOCAL の暗号化。レビュー待ち(Docs/LocReview_2026-10-19)。
    //  前の文が無い新しい画面なので、訳が入るまでは日本語のまま出る(開発版だけ)。製品版の Android ビルドは全言語の訳が入るまで止まる
    //  2026-10-23: 10010〜10047・10056〜10059 をエステルのレビュー(Tools/loc/est23、42件 × 29言語)で 30言語へ反映 → すべて外した
    //  (10026 の「購入を復元」は各言語の既存のボタン名 8133 にそろえた: est23/fix10026.py)
    // ID 10196〜10198(2026-10-30 デッキの同一カード重複禁止): エステルのレビュー後に30言語へ反映済み(Docs/LocReview_2026-10-30b)。最初は 10148〜10150 だったが、ルカ/宇宙人の訳の表(keys_extra28)と重なっていたので付け直した
    //  訳が入るまで: 10196 は前の文「デッキで使用中のため選べません」/ 10197 は出さない / 10198 は出さない(お知らせの残りの行はレビュー済み)
    public const string DeckAlreadyIn = "このカードはすでにデッキに入っています";                                   // ID 10196(デッキ編集: 同じカードを追加しようとした時)
    public const string DeckAlreadyInOld = "デッキで使用中のため選べません";                                       // 前の文(レビュー済み)
    public const string DeckSwapHint = "Lvの違う同じカードに替える時は、先にデッキから外してください。";               // ID 10197(Lv/合成の違う同じカードを押した時の2行目)
    public const string DeckDuplicatesRemoved = "同じカードが複数入っていたため、2枚目以降をデッキから外しました。";      // ID 10198(更新後の1回だけのお知らせ)

    // ID 10199〜10203(2026-10-30 属性20枚の再設計): 効果の表示の新しい名前・挙動の説明。エステルのレビュー後に30言語へ反映済み(Docs/LocReview_2026-10-30b)。カードの説明19枚は ID 10204〜10222
    //  訳が入るまで: 新しい名前の行はその言語では出さない / 竜巻は前の文(×3回) / 雷の確定は出さない / PREDATOR は前の文(1/10)
    public const string LabelHitLifesteal = "命中時の吸収";                                                        // ID 10199
    public const string LabelIceBreak = "冷え・凍結中のボスへのBREAK蓄積量";                                             // ID 10200
    public const string TornadoText = "竜巻：威力{0}×{1}回・半径{2}m・1回ごとに{3}m引き寄せ";                            // ID 10201 {0}=威力 {1}=回数 {2}=半径 {3}=引き寄せ
    public const string LightningCounterText = "命中{0}回ごとに必ず落雷";                                          // ID 10202 {0}=回数
    public const string PredatorText = "ボス命中時にも撃破時の1/4の確率で回復・ボスへの命中による吸収量2倍";          // ID 10203
    // ID 11420〜11423(2026-12-04 依頼J 第2弾: 説明の欠けを補う。数・バランスは不変)。エステルのレビュー待ち(Docs/Cards200_Verify_2026-12-05/loc)。
    //  訳が入るまで: 11420〜11422 はその言語では出さない(前の行のまま)/ 11423 は前の文(基本飛距離だけ)
    public const string UltBuffText = "強化中 攻撃+{0}%・走行速度+{1}%・攻撃速度+{2}%";                              // ID 11420 ULTIMATE {0}{1}{2}=%
    public const string UltGaugeText = "Gauge蓄積量 ×{0}";                                                        // ID 11421 ULTIMATE {0}=倍率(1.00〜1.32)
    public const string LabelLowHp25AttackSpeed = "HP25%以下の攻撃速度";                                             // ID 11422 ADRENALINE / BERSERK DRIVE(後ろに +数値%)
    public const string SonicBladeText = "飛ぶ斬撃 威力{0}・飛距離{1}m(60km/h以下)〜{2}m(150km/h以上)";          // ID 11423 {0}=威力 {1}=基本 {2}=最大
    // ID 10223〜10238(2026-10-31 デッキのプリセット。10232 は欠番): エステルのレビュー後に30言語へ反映済み(Docs/LocReview_2026-10-31)。
    public const string PresetListTitle = "デッキの切り替え";                                                   // ID 10223(一覧の見出し)
    public const string PresetUse = "使う";                                                                     // ID 10224(選んだプリセットを使用中にする)
    public const string PresetRename = "名前の変更";                                                            // ID 10225
    public const string PresetCopy = "コピー";                                                                  // ID 10226
    public const string PresetClear = "初期化";                                                                 // ID 10227(中身と名前を消す)
    public const string PresetInUse = "使用中";                                                                 // ID 10228(一覧の印)
    public const string PresetCopyPick = "コピー先のデッキを選んでください";                                     // ID 10229
    public const string PresetCopyConfirm = "「{0}」の中身を「{1}」で上書きします。よろしいですか?";             // ID 10230 {0}=コピー先 {1}=コピー元
    public const string PresetClearConfirm = "「{0}」のカードと名前を消します。よろしいですか?";                 // ID 10231 {0}=デッキの名前
    public const string PresetLocked = "ラン中はデッキを切り替えられません";                                     // ID 10233
    public const string PresetAppliedToast = "このマップ/モードで前回使った「{0}」に切り替えました";            // ID 10234 {0}=デッキの名前
    public const string PresetDroppedToast = "今は持っていないカード{0}枚をデッキから外しました";                // ID 10235 {0}=枚数
    public const string PresetRoomLabel = "使うデッキ";                                                         // ID 10236(マルチの部屋の画面)
    public const string PresetEmpty = "空";                                                                     // ID 10237(中身の無いプリセット)
    public const string PresetMigratedNotice = "デッキを8つまで保存して切り替えられるようになりました。今のデッキは「デッキ 1」に入っています。"; // ID 10238(更新後に1回だけ)

    // ID 10374〜10384(2026-11-05 マルチのルール: CO-OP の長押し復活 / 参加者の欄 / VERSUS の死神の乱入時間と MILE ボーナス)。エステルのレビュー後に30言語へ反映済み。
    //  英語の見出し(REVIVE / FRONT / DOWN / REAPER APPROACHING / REAPER BONUS など)は訳さない(CO-OP/VERSUS と同じ扱い)
    public const string CoopRuleDesc = "倒れたらDOWN。DOWNした本人が長押しすると、一番前を走っている仲間(HP2以上)からHPを1もらって復活。全員DOWNで終了。"; // ID 10374(前: CoopRuleDescOld)
    public const string CoopRuleDescOld = "倒れたらDOWN。倒れた地点まで来た仲間(HP2以上)がHPを1つ渡すと復活。全員DOWNで終了。";
    public const string VersusRuleDesc = "倒れたら脱落(復活なし)。HOSTが決めた時間か100,000mで死神が乱入。到達距離で順位が決まり、順位に応じてMILEにボーナス。"; // ID 10375(前: VersusRuleDescOld)
    public const string VersusRuleDescOld = "倒れたら脱落(復活なし)。最後の1人まで続き、到達距離で順位が決まる。";
    public const string ReaperTimeHelp = "この時間になると、100,000m前でも死神が乱入します(100,000mに先に着いたらその時点)。"; // ID 10376(訳が無い言語では出さない)
    public const string ReviveHoldHint = "長押しで復活";                                               // ID 10377(訳が無い言語では出さない = REVIVE の見出しだけ)
    public const string ReviveFrontHpLow = "一番前のプレイヤーのHPが足りません";                     // ID 10378(前: FRONT PLAYER HP IS TOO LOW)
    public const string ReviveNoRunner = "走っている仲間がいません";                                  // ID 10379(前: NO PLAYER IS RUNNING)
    public const string ReaperInSeconds = "死神の乱入まで {0}秒";                                     // ID 10380 {0}=秒(前: {0}s)
    public const string ReaperSuddenDeath = "死神が乱入! ここからは最後まで距離を競います";          // ID 10381(前: SUDDEN DEATH)
    public const string ResultRankBonus = "順位ボーナス";                                             // ID 10382(前: RANK BONUS)
    public const string ResultBaseMile = "脱落までのMILE";                                            // ID 10383(前: MILE)
    // ID 11459〜11467(2026-12-06 マスター依頼: マルチも死神に捕まったら終わり / VERSUS は残り1人で WIN / 順位は生き残り優先 / 脱落したらその場で RESULT)。
    //  仕様: Docs/VersusRules_2026-12-06/SPEC.md。日本語はエステルの確認済み(日本語の確認 57)。訳はレビュー待ち → 訳が入るまでは英語の短い表示(または前の文)
    public const string VsRankOf = "{0}位 / {1}人";                 // 既存(ID 11119、NetMatch.RankVersusKey と同じ文 = 訳あり)
    public const string VsOutByReaper = "死神に捕まり脱落";          // ID 11459(前: CAUGHT BY THE REAPER)
    public const string VsOut = "脱落";                              // ID 11460(前: ELIMINATED)
    public const string VsRunnersLeft = "残り{0}人が走行中";         // ID 11461 {0}=人数(前: {0} RUNNING)
    public const string VsSpectate = "観戦する";                     // ID 11462(前: SPECTATE)
    public const string VsFinishToResult = "終了してRESULTへ";       // ID 11463(前: RESULT)
    public const string VsHostStays = "HOSTは試合終了まで観戦し、部屋を維持します。"; // ID 11464(訳が無い言語では出さない)
    public const string VersusRuleDesc2 = "倒れたら脱落（復活なし）。死神に捕まると即脱落。最後の1人が勝利（WIN）。順位は長く生き残った順で、時間切れの場合は生存者同士の距離で決まります。順位に応じてMILEにボーナスが付きます。"; // ID 11465(前: VersusRuleDesc)
    public const string VersusTakeHomeNote2 = "脱落した時点で順位が確定し、それまでに稼いだMILEとボーナスを持ち帰れます（脱落前に退出すると報酬を失います）。"; // ID 11466(前: VersusTakeHomeNote)
    public const string ReaperSuddenDeath2 = "死神が乱入！ 捕まると即脱落！";  // ID 11467(前: ReaperSuddenDeath)
    public const string VersusTakeHomeNote = "VERSUSは試合が終わった時に、脱落までに稼いだMILEとボーナスを持ち帰ります(途中で抜けると失います)。"; // ID 10384(訳が無い言語では出さない)

    // 2026-11-07 プロフィール/走る理由/常設チャレンジ/バッヂ/定型メッセージ(ID 10800〜10898、LocProfile)。訳はアイリーンの下書きを 30 言語の表へ入れた(画面の確認用)。
    //  エステルのレビュー(Docs/Profile_2026-11-07/loc_review_profile.tsv)が済むまで製品版のビルドを止める(Editor/ReleaseBuildGuard)。反映したら false に
    //  2026-11-07 夜: エステルのレビュー(30言語・直し190件)を表と json へ反映済み → false
    public static readonly bool ProfileDraftsUnreviewed = false;

    // 訳が無い言語では null(その行を出さない)
    public static string Pend(string key) => Loc.Ready(key) ? key : null;

    // 2026-10-30: 10196〜10203 はエステルのレビュー後に30言語へ反映済み(Tools/loc/keys_extra33)→ 外した
    // 2026-10-31: 10223〜10298(デッキのプリセット 15件・カード拡張 60件。10232 は欠番)はエステルのレビュー後に30言語へ反映済み(Tools/loc/keys_extra34)→ 外した
    // 2026-11-05: 10374〜10384(マルチのルール)はエステルのレビュー後に30言語へ反映済み(Tools/loc/keys_extra38・Docs/LocReview_2026-11-05)→ 外した
    // 2026-11-06: 共通カードの追加 18 枚(ID 10500〜10556、LocCardCommon)とカード編集の絞り込み(10460〜10469)は、エステルの訳を 28 言語へ反映済み
    //  (Tools/loc/est39・keys_extra39all.tsv、merge_add.py 39)→ 外した。カード名(10500〜10517)は既存のカードと同じく全言語で英字のまま
    // 2026-11-06: マップ専用カード 20 枚(LocCardMap、map_cards_v2.md)。説明 10577〜10596・効果の行 10597〜10616 → エステルの訳を28言語へ反映済み(merge_add.py 40)
    //  (Tools/loc/est40/src40_for_estelle.txt・keys_extra40.tsv)。日本語と英語だけ入っている。名前(10557〜10576)は英字のまま
    // 2026-12-04 依頼J 第2弾: 11420〜11423 はエステルの日本語の確認と 29 言語の訳を反映済み(Tools/loc/keys_extra54・est54・collect54.py・merge_add.py 54)→ 外した
    // 2026-12-06: VERSUS の新しい決まり(ID 11459〜11467)はエステルの日本語の確認と 29 言語の訳を反映済み(Tools/loc/keys_extra57・est57・collect57.py・merge_add.py 57)→ 外した
    // 2026-12-11 初回アップデート: 通報・ブロック・コードネームの確認・iOS 用の言い換え・お知らせ 469(ID 11470〜11496)はエステルの日本語の確認(14 文を直した)と
    //  29 言語の訳を反映済み(Tools/loc/keys_extra58・est58・make_queue58.py・collect58.py・merge_add.py 58)→ 外した
    // 2026-12-11 夜: 各画面の初回ガイド(ID 11497〜11527、LocGuide)はエステルの日本語の確認(59)と 29 言語の訳を反映済み → 訳待ちなし
    public static readonly (string id, string key)[] Pending = new (string id, string key)[0];
}
