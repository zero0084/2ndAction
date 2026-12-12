using System.Collections.Generic;

// セーブデータの全項目(2026-10-01)。保存先はすべて PlayerPrefs(Android=アプリ専用のXML / Windows=レジストリ)。
// PlayerPrefs はキーの一覧を取れないので、ここに全キーを登録しておく(バックアップ/初期化/検査がこの表を使う)。
// 新しい保存項目を足したら、必ずここへ追加すること(分類を間違えると製品版移行の初期化で消えたり残ったりする)。
//
//  Progress … ゲーム進行。製品版への移行(releaseGeneration)で初期化する。
//  Settings … 設定。製品版への移行でも残す。
//  Dev      … 開発版だけの値(リリース版では読まない)。製品版への移行で消す。
//  Meta     … セーブ自体の管理情報(形式の版/リリース世代)。
public enum SaveCategory { Progress, Settings, Dev, Meta }
public enum SaveType { Int, Float, String }

public static class SaveKeys
{
    public struct Entry
    {
        public string key; public SaveCategory cat; public SaveType type; public string note;
        public Entry(string k, SaveCategory c, SaveType t, string n) { key = k; cat = c; type = t; note = n; }
    }

    // ---- Meta ----
    public const string SchemaVersion = "SaveSchemaVersion";
    public const string ReleaseGeneration = "SaveReleaseGeneration";

    // ---- 今回追加した進行 ----
    public const string LifetimeDistance = "LifetimeDistance";          // ゲーム全体の累計走行距離(m、double文字列)
    public const string ReaperMetPrefix = "ReaperMet_";                // + Eldest / Second / Youngest (int 0/1)
    public const string FinalDungeonUnlocked = "FinalDungeonUnlocked"; // int 0/1(一度1になったら戻さない)
    public const string GameCleared = "GameClearedV1";                 // int 0/1: ソロで三姉妹を倒しエンディングへ到達した(2026-10-27。一度1になったら戻さない)
    public const string BossSeen = "BossSeenV1";
    public const string ArenaConfig = "ArenaConfigV1";                 // 闘技場の最後の構成(JSON。練習の設定なので「設定」。デッキ/所持には書かない)
    public const string SprintGates = "SprintGatesV1";                 // 疾走出発の解放: マップごとに実際に倒した 10,000m 刻みの門番(2026-10-05)
    public const string DevSprintUnlockAll = "Dev.SprintUnlockAll";    // 開発版だけ: 疾走出発の行き先を全部選べる                       // 会ったボス(カンマ区切りの "Wild/Wolf" 等)。ラスダンの抽選で製品版が優先する(2026-10-05)
    public const string DevFinalDungeonAlwaysOpen = "Dev.FinalDungeonAlwaysOpen"; // 開発版だけ: ラスダンを常に選べる(既定1。テスト用データでは既定0)

    // 既存のキー(保存しているクラスの定数と同じ文字列)
    public static readonly Entry[] All =
    {
        new Entry(SchemaVersion, SaveCategory.Meta, SaveType.Int, "セーブ形式の版(アプリのversionCodeとは無関係)"),
        new Entry(ReleaseGeneration, SaveCategory.Meta, SaveType.Int, "リリース世代(0=開発版 / 1=製品版)"),

        // ---- 進行 ----
        new Entry("OwnedCardsV1", SaveCategory.Progress, SaveType.String, "所持カード(JSON: cardId(能力一式のv2|キー)/Lv/枚数)"),
        new Entry("NewUnconfirmedCardsV1", SaveCategory.Progress, SaveType.String, "NEW表示の未確認カード(カンマ区切り)"),
        new Entry("CardMasteryV1", SaveCategory.Progress, SaveType.String, "カード長期育成(JSON: カードID/★0〜5/進み/★5後の保管/AWAKENED/Lv9到達の記録)。所持Lvとは別(2026-10-04)"),
        new Entry("CardDataFormat", SaveCategory.Progress, SaveType.Int, "カードデータの旧形式→能力一式形式の変換済み印"),
        new Entry("DeckCardIds", SaveCategory.Progress, SaveType.String, "デッキ(カンマ区切り、最大12。2026-10-07 までは最大10)"),
        new Entry(DeckPresets.PresetsKey, SaveCategory.Progress, SaveType.String, "デッキのプリセット 8 セット(JSON: 名前/カード/将来のキャラ欄。2026-10-31)。使用中の中身は DeckCardIds と同じ"),
        new Entry(DeckPresets.ActiveKey, SaveCategory.Progress, SaveType.Int, "使用中のデッキのプリセットの番号(0〜7)"),
        new Entry(DeckPresets.MemoryKey, SaveCategory.Progress, SaveType.String, "モード/マップごとに前回使ったプリセットの番号(JSON)"),
        new Entry("CharacterCardSlots", SaveCategory.Progress, SaveType.String, "(旧)全キャラ共通のキャラカード枠。2026-10-02以降は起動時に選択中のキャラの枠へ移して消す"),
        new Entry("TotalOwnedMile", SaveCategory.Progress, SaveType.Int, "所持MILE(通貨)"),
        new Entry("BestDistance", SaveCategory.Progress, SaveType.Float, "全体の最高距離(ガチャの段階/解放の判定)"),
        new Entry("BestTime", SaveCategory.Progress, SaveType.Float, "最高記録の時間"),
        new Entry("BestDistance_legacyBackup", SaveCategory.Progress, SaveType.Float, "旧・共通BESTの退避(マップ別BEST導入時)"),
        new Entry("UnlockedIds", SaveCategory.Progress, SaveType.String, "距離で解放した敵/カード/エリア(カンマ区切り)"),
        new Entry("ActiveRunCheckpointV1", SaveCategory.Progress, SaveType.String, "中断中のラン(CONTINUE用のJSON)"),
        new Entry(CommitJournal.Key, SaveCategory.Progress, SaveType.String, "成功の確定の控え(書きかけの確定を起動時にやり直す JSON。確定が終われば消える。進行なので製品版の初期化で一緒に消える、2026-10-13)"),
        new Entry("SelectedCharacterId", SaveCategory.Progress, SaveType.String, "選択中のキャラ"),
        new Entry("SelectedStageId", SaveCategory.Progress, SaveType.String, "選択中のステージ"),
        new Entry(LifetimeDistance, SaveCategory.Progress, SaveType.String, "累計走行距離(ラスダン解放の条件)"),
        new Entry(ReaperMetPrefix + "Eldest", SaveCategory.Progress, SaveType.Int, "死神三姉妹 長女と遭遇"),
        new Entry(ReaperMetPrefix + "Second", SaveCategory.Progress, SaveType.Int, "死神三姉妹 次女と遭遇"),
        new Entry(ReaperMetPrefix + "Youngest", SaveCategory.Progress, SaveType.Int, "死神三姉妹 三女と遭遇"),
        new Entry(FinalDungeonUnlocked, SaveCategory.Progress, SaveType.Int, "ラスダン(LAST CORRIDOR)解放"),
        new Entry(GameCleared, SaveCategory.Progress, SaveType.Int, "ゲームクリア: ソロで三姉妹を倒しエンディングへ到達(2026-10-27。ルカ/ペンタトゥットゥルー星人の解放の条件。過去の記録から推測しない)"),
        new Entry(BossSeen, SaveCategory.Progress, SaveType.String, "会ったボス(カンマ区切り。ラスダンの節目のボスの抽選に使う)"),
        new Entry(SprintGates, SaveCategory.Progress, SaveType.String, "疾走出発の解放: マップごとに実際に倒した10,000m刻みの門番"),
        new Entry(DevSprintUnlockAll, SaveCategory.Dev, SaveType.Int, "開発版: 疾走出発の行き先を全部選べる"),
        new Entry(UnlockRules.InitKey, SaveCategory.Progress, SaveType.Int, "解放条件の仕組みを入れた印(2026-10-07。既存データは今使えた物を全部解放済みにした)"),
        new Entry(UnlockRules.StagesKey, SaveCategory.Progress, SaveType.String, "解放したマップ(カンマ区切り。arena=闘技場。荒野街道は常に)"),
        new Entry(CardMapUnlock.InitKey, SaveCategory.Progress, SaveType.Int, "カードのマップ分類による解禁を入れた印(2026-11-06。既存データは今まで使えたカードを解禁済みのままにした)"),
        new Entry(CardMapUnlock.GrandfatherKey, SaveCategory.Progress, SaveType.String, "マップ分類の前から使えていたので解禁済みのままにするカード(カンマ区切りの cardId)"),
        new Entry(UnlockRules.CharsKey, SaveCategory.Progress, SaveType.String, "解放したキャラ(カンマ区切り。黒剣士は常に)"),
        new Entry(UnlockRules.NotifiedKey, SaveCategory.Progress, SaveType.String, "解放のお知らせを確認した物(s:/c: + ID)"),
        new Entry(UnlockRules.RevealShownKey, SaveCategory.Progress, SaveType.Int, "ラスダン出現の演出を出した(解放とは別)"),
        new Entry(UnlockRules.ReaperMapPrefix + "wasteland_road", SaveCategory.Progress, SaveType.Int, "荒野街道で死神戦が始まった"),
        new Entry(UnlockRules.ReaperMapPrefix + "natural_cave", SaveCategory.Progress, SaveType.Int, "自然洞窟で死神戦が始まった"),
        new Entry(UnlockRules.ReaperMapPrefix + "sky_corridor", SaveCategory.Progress, SaveType.Int, "天空回廊で死神戦が始まった"),
        new Entry(UnlockRules.ReachPrefix + "wasteland_road", SaveCategory.Progress, SaveType.String, "荒野街道: 1回のランの最高到達(解放の進捗)"),
        new Entry(UnlockRules.ReachPrefix + "natural_cave", SaveCategory.Progress, SaveType.String, "自然洞窟: 1回のランの最高到達"),
        new Entry(UnlockRules.ReachPrefix + "sky_corridor", SaveCategory.Progress, SaveType.String, "天空回廊: 1回のランの最高到達"),
        new Entry(UnlockRules.DevUnlockAllKey, SaveCategory.Dev, SaveType.Int, "開発版: 全マップ/全キャラを選べる(正式な解放状態は変えない)"),
        new Entry(UnlockRules.SeenKey, SaveCategory.Progress, SaveType.String, "解放した物を一覧で見た(NEW を消す。s:/c: + ID、2026-10-08)"),
        new Entry(RunLedger.CommittedKey, SaveCategory.Progress, SaveType.String, "正式記録に確定したランの ID(最新30。同じランを二度確定しない、2026-10-08)"),
        new Entry(Codename.Key, SaveCategory.Progress, SaveType.String, "コードネーム(ランキング/マルチの表示名。空=未設定、2026-10-08)"),
        new Entry(Leaderboard.JoinedKey, SaveCategory.Progress, SaveType.Int, "ランキングに参加した(コードネームと記録の公開に同意)"),
        new Entry(Leaderboard.PendingKey, SaveCategory.Progress, SaveType.String, "ランキングの投稿待ち(JSON。送れたら消す)"),
        new Entry(Leaderboard.VerifiedKey, SaveCategory.Progress, SaveType.String, "ランキングの資格のあるマップ別の自己ベスト(JSON。この版から確定した物だけ)"),
        new Entry(Leaderboard.SentKey, SaveCategory.Progress, SaveType.String, "ランキングへ送り終えたランの ID(最新50)"),
        new Entry(DeckCapacityNotice.Key, SaveCategory.Progress, SaveType.Int, "デッキ枠12枚の案内を出した(既存のデッキが12枚未満の時に1回だけ)"),
        new Entry(TutorialProgress.InitKey, SaveCategory.Progress, SaveType.Int, "初回チュートリアルの仕組みを入れた印(無い既存データは遊んでいれば案内を全部「出した」にする、2026-10-07)"),
        new Entry(TutorialProgress.OfferedKey, SaveCategory.Progress, SaveType.Int, "初回の扉で「操作を練習する/そのまま始める」を出した"),
        new Entry(TutorialProgress.PracticeDoneKey, SaveCategory.Progress, SaveType.Int, "操作の練習を最後まで(またはスキップ)"),
        new Entry(TutorialProgress.EscapeGuideKey, SaveCategory.Progress, SaveType.Int, "初めてのボス報酬の後の脱出の説明を出した"),
        new Entry(TutorialProgress.MileGuideKey, SaveCategory.Progress, SaveType.Int, "MILEの使い道の案内 0=まだ/1=初めて脱出した(ホームで出す)/2=出した"),
        new Entry(TutorialClearReward.RewardKey, SaveCategory.Progress, SaveType.Int, "初回チュートリアルの完了報酬 5,000 MILE 0=まだ/1=完了・受け取り待ち/2=受け取り済み/3=既存プレイヤー・受け取り待ち(2026-11-26)"),
        new Entry(ScreenGuide.KeyPrefix + "Home", SaveCategory.Progress, SaveType.Int, "各画面の初回ガイド(Home)を出した 0=まだ/1=出した(2026-12-11、設定の「ガイドをもう一度見る」で 0)"),
        new Entry(ScreenGuide.KeyPrefix + "Gacha", SaveCategory.Progress, SaveType.Int, "各画面の初回ガイド(Gacha)を出した 0=まだ/1=出した(2026-12-11、設定の「ガイドをもう一度見る」で 0)"),
        new Entry(ScreenGuide.KeyPrefix + "Deck", SaveCategory.Progress, SaveType.Int, "各画面の初回ガイド(Deck)を出した 0=まだ/1=出した(2026-12-11、設定の「ガイドをもう一度見る」で 0)"),
        new Entry(ScreenGuide.KeyPrefix + "Fusion", SaveCategory.Progress, SaveType.Int, "各画面の初回ガイド(Fusion)を出した 0=まだ/1=出した(2026-12-11、設定の「ガイドをもう一度見る」で 0)"),
        new Entry(ScreenGuide.KeyPrefix + "Stage", SaveCategory.Progress, SaveType.Int, "各画面の初回ガイド(Stage)を出した 0=まだ/1=出した(2026-12-11、設定の「ガイドをもう一度見る」で 0)"),
        new Entry(ScreenGuide.KeyPrefix + "Character", SaveCategory.Progress, SaveType.Int, "各画面の初回ガイド(Character)を出した 0=まだ/1=出した(2026-12-11、設定の「ガイドをもう一度見る」で 0)"),
        new Entry(ScreenGuide.KeyPrefix + "MultiTop", SaveCategory.Progress, SaveType.Int, "各画面の初回ガイド(MultiTop)を出した 0=まだ/1=出した(2026-12-11、設定の「ガイドをもう一度見る」で 0)"),
        new Entry(ScreenGuide.KeyPrefix + "MultiMode", SaveCategory.Progress, SaveType.Int, "各画面の初回ガイド(MultiMode)を出した 0=まだ/1=出した(2026-12-11、設定の「ガイドをもう一度見る」で 0)"),
        new Entry(ScreenGuide.KeyPrefix + "MultiRoom", SaveCategory.Progress, SaveType.Int, "各画面の初回ガイド(MultiRoom)を出した 0=まだ/1=出した(2026-12-11、設定の「ガイドをもう一度見る」で 0)"),
        new Entry(ScreenGuide.KeyPrefix + "Ranking", SaveCategory.Progress, SaveType.Int, "各画面の初回ガイド(Ranking)を出した 0=まだ/1=出した(2026-12-11、設定の「ガイドをもう一度見る」で 0)"),
        new Entry(ScreenGuide.KeyPrefix + "Profile", SaveCategory.Progress, SaveType.Int, "各画面の初回ガイド(Profile)を出した 0=まだ/1=出した(2026-12-11、設定の「ガイドをもう一度見る」で 0)"),
        new Entry(ScreenGuide.KeyPrefix + "World", SaveCategory.Progress, SaveType.Int, "各画面の初回ガイド(World)を出した 0=まだ/1=出した(2026-12-11、設定の「ガイドをもう一度見る」で 0)"),
        new Entry(AdRewards.Key, SaveCategory.Progress, SaveType.String, "広告/パスの報酬の記録(JSON: MILE 2倍にしたランの ID/広告ガチャの日付と回数/追加した MILE の合計。走行の記録とは別、2026-10-10)"),
        new Entry(AdRewards.RunsFinishedKey, SaveCategory.Progress, SaveType.Int, "終わったランの数(チュートリアル/練習/闘技場/DEBUG RUN を除く。初回ランの後に広告を出さない判定)"),
        new Entry(DailyLoginBonus.Key, SaveCategory.Progress, SaveType.String, "ログイン特典(Windows 版/広告なしパス、1日 5,000 MILE)の受け取りの記録(JSON: 最後に受け取った日(日本時間)/回数/合計/直近の記録)。MILE と同じ1回の保存で書く(2026-11-18)"),
        // ---- 2026-11-07 プロフィール/常設チャレンジ(進行: 引き継ぎで移る・製品版の初期化で消える)
        new Entry(ChallengeStore.DoneKey, SaveCategory.Progress, SaveType.String, "常設チャレンジの達成 = 獲得したバッヂ(id@達成時刻[@r = 既存の記録から復元] をセミコロン区切り)"),
        new Entry(ChallengeStore.CountersKey, SaveCategory.Progress, SaveType.String, "常設チャレンジの累計の数え(air_kills=空中撃破 / breaks=BREAK。key=値 をセミコロン区切り)"),
        new Entry(ChallengeStore.RunMarkKey, SaveCategory.Progress, SaveType.String, "累計の数えへ足し済みの、ラン内の通しの数(ランの印:空中撃破:BREAK をセミコロン区切り、最新6件。CONTINUE の走り直しで二重に足さない、2026-11-08)"),
        new Entry(ChallengeStore.InitKey,SaveCategory.Progress, SaveType.Int, "既存の記録からのチャレンジの復元を済ませた印(1回だけ)"),
        new Entry(ProfileStore.ReasonKey, SaveCategory.Progress, SaveType.Int, "プロフィールの走る理由(定型文の ID。0 = 未選択。文ではなく ID)"),
        new Entry(ProfileStore.BadgesKey, SaveCategory.Progress, SaveType.String, "プロフィールに装備したバッヂ3枠(チャレンジの ID をカンマ区切り。空き = 空文字)"),
        new Entry(ProfileStore.TopSpeedKey, SaveCategory.Progress, SaveType.String, "プロフィールの最高速度 km/h(2026-11-07 から測る。記録対象外のランは数えない)"),
        new Entry(ProfileStore.BestCharKey, SaveCategory.Progress, SaveType.String, "プロフィールの代表キャラ = 全体の BEST を出したキャラ \"キャラID|距離m[|p]\"(p = 既存データの暫定。2026-11-08)"),

        // ---- 設定 ----
        new Entry(ArenaConfig, SaveCategory.Settings, SaveType.String, "闘技場の最後の構成(キャラ/試用のビルド/相手/速度/操作アシスト/無敵)。進行ではない"),
        new Entry(Loc.PrefKey, SaveCategory.Settings, SaveType.String, "言語(無ければ端末の言語。ユーザーが選んだ時だけ保存、2026-10-07)"),
        new Entry("MasterVolume", SaveCategory.Settings, SaveType.Float, "全体音量 0〜1"),
        new Entry("BgmVolume", SaveCategory.Settings, SaveType.Float, "BGM音量 0〜1"),
        new Entry("SfxVolume", SaveCategory.Settings, SaveType.Float, "SE音量 0〜1"),
        new Entry("EnvVolume", SaveCategory.Settings, SaveType.Float, "環境音量 0〜1"),
        new Entry("AudioMuted", SaveCategory.Settings, SaveType.Int, "消音"),
        new Entry("ScreenShakeEnabled", SaveCategory.Settings, SaveType.Int, "画面揺れ"),
        new Entry("ObstacleWarnMode", SaveCategory.Settings, SaveType.Int, "障害物の警告(1 点滅あり / 2 輪郭のみ)"),
        new Entry("GlowIntensity", SaveCategory.Settings, SaveType.Float, "発光演出の強さ 0〜1"),
        new Entry(GameSettings.ControlHintsKey, SaveCategory.Settings, SaveType.Int, "走行中の操作ヒント 1=出す/0=出さない(2026-12-12、無ければ出す)"),
        new Entry(GameSettings.MaxSpeedKey, SaveCategory.Settings, SaveType.Int, "最高速度 % (60〜120、5刻み。無ければ 100)"),
        new Entry(HudPrefs.ModeKey, SaveCategory.Settings, SaveType.Int, "画面情報の表示 0=標準/1=シンプル/2=非表示/3=カスタム(2026-10-31、無ければ標準)"),
        new Entry(HudPrefs.ItemsKey, SaveCategory.Settings, SaveType.Int, "カスタムで表示する項目(HudPrefs.Item のビット。無ければ全部)"),
        new Entry(HudPrefs.ItemsVerKey, SaveCategory.Settings, SaveType.Int, "カスタムの項目の版(2026-12-05: 2 = WORLD EFFECT を足した後。無い/1 なら World は出す)"),
        new Entry(HudPrefs.ScaleKey, SaveCategory.Settings, SaveType.Int, "HUD の大きさ 0=小(75%)/1=標準/2=大(125%)"),
        new Entry(HudPrefs.OpacityKey, SaveCategory.Settings, SaveType.Int, "HUD の背景の濃さ 0=通常/1=薄め/2=最小"),
        new Entry("HighSpeedAssistEnabled", SaveCategory.Settings, SaveType.Int, "オートモード(高速時の自動操作補助)全体"),
        new Entry("HighSpeedAssistEngageKmh", SaveCategory.Settings, SaveType.Float, "オート開始速度(km/h)"),
        new Entry(HighSpeedAssist.BossPrefKey, SaveCategory.Settings, SaveType.Int, "ボス戦でもオート(既定1、2026-10-08)"),
        new Entry(HighSpeedAssist.AttackPrefKey, SaveCategory.Settings, SaveType.Int, "オートの自動攻撃(既定1)"),
        new Entry(HighSpeedAssist.AvoidPrefKey, SaveCategory.Settings, SaveType.Int, "オートの自動回避(既定1)"),
        new Entry("PreferredOrientation", SaveCategory.Settings, SaveType.Int, "画面の向き"),
        new Entry("Device.InstallIdV1", SaveCategory.Meta, SaveType.String, "この端末へのインストールの印(Android のバックアップからの復元を見分ける。RestoredInstallGuard、2026-11-25)"),
        new Entry(PortraitRunView.Key, SaveCategory.Settings, SaveType.Int, "縦画面のラン表示 0=横から見る / 1=斜め上から見る(2026-10-08。今までは保存なし→既定0)"),
        new Entry("net.lastHostIp", SaveCategory.Settings, SaveType.String, "マルチ: 最後に接続したHOSTのIP"),
        new Entry("net.lastPort", SaveCategory.Settings, SaveType.Int, "マルチ: 最後のポート"),
        new Entry("net.mode", SaveCategory.Settings, SaveType.Int, "マルチ: CO-OP/VERSUS"),
        new Entry(NetRunLauncher.ReaperPrefKey, SaveCategory.Settings, SaveType.Int, "マルチ: VERSUS の死神の時間(分、0=なし。2026-11-05、2026-12-03 から 5/10/なし。旧版の 20/30 は読んだ時に 10 へ)"),
        new Entry(NoAdsPass.Key, SaveCategory.Settings, SaveType.String, "広告なしパス: ストアで持っていると最後に確認した控え(JSON。権利はストアのアカウントの物。初期化でも消さない、2026-10-10)"),
        new Entry(AdManager.LastAdEndUtcKey, SaveCategory.Settings, SaveType.String, "最後に広告が終わった時刻(UTC ticks。次の広告までの間隔)"),
        new Entry(TrustedClock.LastSeenKey, SaveCategory.Settings, SaveType.String, "見た一番新しい時刻(UTC ticks。時計を戻して広告ガチャの回数を復活させない)"),
        new Entry(DailyLoginBonus.SharedDayKey, SaveCategory.Settings, SaveType.String, "ログイン特典を最後に受け取った日(日本時間 \"yyyy-MM-dd\")。セーブの初期化/はじめからでも残し、同じ日に2回受け取らない(2026-11-18)"),
        new Entry("net.roomName", SaveCategory.Settings, SaveType.String, "マルチ: LAN の部屋の名前(空なら汎用の「ROOM xxxx」。2026-10-19 からコードネームは使わない)"),
        new Entry(PlayerBlockList.Key, SaveCategory.Settings, SaveType.String, "ブロックしたプレイヤー(この端末で名前と定型メッセージを出さない。1行 = 鍵 TAB 場所 TAB 時刻 TAB 名前、最大200。2026-12-11 初回アップデート)"),
        new Entry(NetPlayer.LocalKeyPref, SaveCategory.Settings, SaveType.String, "マルチ: この端末の参加者の鍵(再接続で同じ番号/色に戻すため。オンラインはサービスの ID を使う、2026-10-14)"),
        new Entry(GameSettings.AuraKey, SaveCategory.Settings, SaveType.Float, "識別用オーラ(マルチ/CPU サポート)の濃さ 0〜1(2026-10-14、既定 0.6)"),
        new Entry(SupportDeparturePanel.PrefKey, SaveCategory.Settings, SaveType.String, "CPU サポート: 前回選んだ仲間(キャラの ID のカンマ区切り、最大3人。2026-10-14)"),
        new Entry(InputBindings.PrefKey, SaveCategory.Settings, SaveType.String, "キー設定(PC だけ。v1|行動=キー1,キー2,マウス/パッド1,パッド2。無ければ初期の表。Android は読まない、2026-10-25)"),
        new Entry(DisplaySettings.ModeKey, SaveCategory.Settings, SaveType.Int, "PC の表示モード 0=枠なし全画面(全画面のウィンドウ)/1=ウィンドウ/2=全画面(排他。対応する時だけ)(確定した時だけ保存。無ければ Unity の既定、2026-10-25 / 2026-10-31 注記を実際の値に合わせた)"),
        new Entry(DisplaySettings.WindowKey, SaveCategory.Settings, SaveType.String, "PC の最後のウィンドウの大きさ \"幅x高さ\"(全画面からウィンドウへ戻す時の大きさ。端のドラッグ/Alt+Enter でも保存、2026-10-31)"),
        new Entry(UiScalePref.Key, SaveCategory.Settings, SaveType.Int, "文字・UIの大きさ 0=標準/1=大きめ(2026-10-31)"),
        new Entry(PatchNotesUi.ReadKey, SaveCategory.Settings, SaveType.Int, "お知らせ(更新内容)を読んだ一番新しい版の番号(2026-11-14。これより新しい版があればタイトルの「お知らせ」に NEW)"),
        new Entry(GameManager.GachaLastMapKey, SaveCategory.Settings, SaveType.String, "ガチャの対象 = 最後に出発したマップのステージ ID(2026-11-14。出発の時に記録。無ければ荒野)"),
        new Entry(DisplaySettings.ResKey, SaveCategory.Settings, SaveType.String, "PC の解像度 \"幅x高さ\"(確定した時だけ保存、2026-10-25)"),
        new Entry(DisplaySettings.VSyncKey, SaveCategory.Settings, SaveType.Int, "PC の垂直同期 1/0(既定1、2026-10-25)"),
        new Entry(DisplaySettings.FpsKey, SaveCategory.Settings, SaveType.Int, "PC の FPS 上限(垂直同期 OFF の時。0=無制限、2026-10-25)"),

        // ---- 開発版のみ ----
        new Entry("InvincibleMode", SaveCategory.Dev, SaveType.Int, "無敵(開発版のみ)"),
        new Entry("DebugMode", SaveCategory.Dev, SaveType.Int, "DEBUGモード(開発版のみ)"),
        new Entry(BossHpPlan.PrefKey, SaveCategory.Dev, SaveType.Int, "ボスHPの再設計案 0=現行/15/20/25発(開発版のみ)"),
        new Entry(GachaStage.DevAllCardsOpenKey, SaveCategory.Dev, SaveType.Int, "全カード開放(開発版のみ)"),
        new Entry(DevFinalDungeonAlwaysOpen, SaveCategory.Dev, SaveType.Int, "ラスダンを常に選べる(開発版のみ)"),
        new Entry(Monetization.DevMockKey, SaveCategory.Dev, SaveType.Int, "広告/購入を模擬にする(開発版のみ。次の起動から)"),
        new Entry(NoAdsPass.DevMockKey, SaveCategory.Dev, SaveType.String, "模擬の広告なしパスの状態(開発版のみ。本物の権利とは別)"),
        new Entry("Dev.MockStoreOwnedV1", SaveCategory.Dev, SaveType.Int, "模擬ストアのアカウントで購入済み(開発版のみ)"),
        new Entry(GameManager.ResumeEaseDevKey, SaveCategory.Dev, SaveType.Int, "中断再開の慣らし 0=OFF/1=ON(開発版のみ、無ければGameManagerの設定)"),
    };

    // 登録の表に無いが設定として両方のデータで共有するキー(テスト用データ SaveProfile)
    public static readonly string[] ExtraSharedKeys = { };

    // 旧形式(移行で読み替えた後に消す)
    public static readonly string[] Legacy = { "MasterVolumeLevel", "BgmVolumeLevel", "SfxVolumeLevel", "EnvVolumeLevel" };

    // 可変のキー: マップ別BEST(BestDistance_v2_<stageId>、double文字列)。ステージが増えても拾えるよう既知のIDとStageDatabaseを合わせる
    public const string StageBestPrefix = "BestDistance_v2_";
    static readonly string[] KnownStageIds = { "wasteland_road", "natural_cave", "sky_corridor", "last_corridor", "test_wasteland", "test_wasteland_pit" };
    public static IEnumerable<string> StageBestKeys()
    {
        var ids = new HashSet<string>(KnownStageIds);
        try { if (StageDatabase.AllStages != null) foreach (var s in StageDatabase.AllStages) if (s != null && !string.IsNullOrEmpty(s.stageId)) ids.Add(s.stageId); } catch { }
        foreach (var id in ids) yield return StageBestPrefix + id;
    }

    // 可変のキー: キャラごとのキャラカード枠(CharacterCardSlots.<characterId>、2026-10-02)
    static readonly string[] KnownCharacterIds = { "swordsman", "dual_blade", "noble_lady", "gunslinger", "dragon_lancer", "archer", "mage", "fighter", "ninja", "miko", "vampire", "dragonkin", "luka", "pentatuttulu" };
    public static IEnumerable<string> CharacterCardKeys()
    {
        var ids = new HashSet<string>(KnownCharacterIds);
        try { foreach (var c in CharacterDatabase.AllCharacters) if (c != null && !string.IsNullOrEmpty(c.characterId)) ids.Add(c.characterId); } catch { }
        foreach (var id in ids) yield return GameManager.CharacterCardSlotsPrefix + id;
    }

    // 開発版のカード調整パネル(CardTest.<key>.<0..2>)はキー数が多く、開発版専用なのでバックアップ/移行の対象外(完全初期化では残る)。

    public static IEnumerable<Entry> Expanded()
    {
        foreach (var e in All) yield return e;
        foreach (var k in StageBestKeys()) yield return new Entry(k, SaveCategory.Progress, SaveType.String, "マップ別BEST(double文字列)");
        foreach (var k in CharacterCardKeys()) yield return new Entry(k, SaveCategory.Progress, SaveType.String, "キャラごとのキャラカード枠(id:Lv,id:Lv,id:Lv)");
    }
}
