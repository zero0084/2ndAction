# 初回アップデート「マルチプレイ改善アップデート」— 基準ビルドとの差と分類(2026-12-11)

## 基準ビルド(初回公開用。更新用とは分ける)
| ビルド | コミット | タグ | 通信の版 | 状態 |
|---|---|---|---|---|
| Google Play AAB 468(versionName 2026-12-05 1451) | 89e700b0 | `release/android-v468` | OMM-NET-25 | 12/12 初回公開予定 |
| App Store iOS 1.0.0 Build 9 | 44497cdd | `release/ios-build9` | OMM-NET-25 | 初回審査中(2.1 の回答待ち) |
| 更新用(main) | 8759804e〜 | — | 26(新 VERSUS) | この作業 |

- 初回公開のビルドは上のタグから作り直せる。更新用は main。初回公開用の Builds/Production/OneMoreMile_v468.* は触らない。
- 468 以降のコードの変更は VERSUS の新ルール 3 コミット(e56836c3 / d9f0db3c / 94909873)だけ。それ以外は資料・UGS のサーバー(Cloud Code / Access Control)・宣伝動画。
- 版 25 と 26 以降は同じ部屋に入れない(接続の承認で "VERSION MISMATCH"、LAN/ONLINE の部屋の一覧は版違いを別表示)。

## 分類(着手時点)
### 1. VERSUS 新仕様
| 項目 | 状態 | 場所 |
|---|---|---|
| 残り1人で WIN | 実装済み・PC で確認済み(qa1〜3, real6〜9) | NetMatch.VersusLast.cs HostCheckLastStanding |
| 生き残り優先の順位(B案) | 実装済み・PC 確認済み | HostAssignVersusRanks / SortResultsVersusB |
| 12分 TIME UP | 実装済み(依頼F) | NetMatch(MatchLeft / ReqTimeUp) |
| 死神に捕まると即脱落 | 実装済み・PC 確認済み | HostReaperCapture |
| 死神 3/5/10分/なし | 実装済み | MultiplayerRules / NetDebugUI |
| 最後尾から狙う | 実装済み・PC 確認済み(qa3) | NetTargets Strategy.Rearmost |
| 標的切替の即捕獲防止 | 実装済み・PC 確認済み(real6/7) | ReaperBase(Appear し直し) |
| 脱落後 RESULT/観戦/退出 | 実装済み(HOST は部屋を保つため退出なし) | DrawVersusElimPanel |
| 全端末で一致 | HOST が決めて配る(表+SyncVersusFinal)。4台の一致は PC 確認済み | — |
| 同時脱落・全員脱落・切断・HOST 切断・TIME UP と同時 | コード上は対応(切断はボーナスなし、HOST 切断で JOIN に WIN なし)。**今回の試験で再確認** | — |
| 実機 2〜8人 | **未確認** | — |

### 2. コードネームの安全対策(アプリ側)
| 項目 | 状態 |
|---|---|
| サーバー側フィルター(ランキング) | production 反映済み(12/08)。維持 |
| 入力時の検出 | **未実装** → NameFilter.cs(サーバーと同じ語・手順、JS と照合 1433/1433 一致) |
| 部屋の参加者名・部屋名の表示フィルター | **未実装**(部屋名は LAN/ONLINE とも無加工で表示) |
| 通報(ランキング/部屋の参加者) | **未実装**(既存のお問い合わせメールのみ) |
| ブロック・非表示/一覧・解除/保存 | **未実装** |
| 識別子 | ランキング = UGS PlayerId、部屋 = NetPlayer.ParticipantKey(ONLINE "u:"+PlayerId、LOCAL "d:"+端末の乱数)。通信の変更なしで使える |

### 3. マルチの UI
| 項目 | 状態 |
|---|---|
| 脱落の板/RESULT に REAPER・実績の通知が重なる | **未修正**(SPEC の「気づいた点」) |
| WIN・順位・脱落理由 | 脱落の板にあり。RESULT の見せ方を点検 |
| 観戦と退出 | あり(JOIN のみ退出)。分かりやすさを点検 |
| 縦横・HUD モード・誤タップ | **未検証** |

### 4. カード(依頼J の未解決)— コードを読んだ見立て
| カード | 見立て | 区分 |
|---|---|---|
| ARCANE LANTERN | 2m 上から 27° 上向きに出て、1.6m 先の的へ曲がりきれない(回る半径 約2.9m)。遠い的には当たる見込み | 試験条件+近距離で外れる作り。測り直してから判断 |
| RETURN BLADE | 帰りに Hits を戻さず、貫通の減り ×0.75 が帰りの命中にかかる(実測 32/46/90 と計算が一致) | **不具合**(コード) |
| SPLIT PACT | 分身の want を上書きした後に damageScale を合わせ直さず、最初の Update 前に当たると 20 のまま(実測と一致) | **不具合**(コード) |
| RANGE MARK | 的が 1.6m 固定で、条件の 3.5m 以上を一度も満たしていない | 試験条件 |
| PREDATOR Lv1 | 1発あたり 1%・40秒で約45回 → 0回の確率 64% | 試験の回数不足 |

### 5. iOS
| 項目 | 状態 |
|---|---|
| LOCAL PLAY(UDP ブロードキャスト) | iOS の権限(NSLocalNetworkUsageDescription・マルチキャストの entitlement = Apple の承認が要る)が無い。実機は**未確認** |
| パス・購入の復元の文言 | 4か所が iOS でも出る(DataDeletionUi 2・SettingsPanel・SaveTransferUi)+お知らせ 458 |
| Android/Windows 専用のお知らせ | お知らせに OS の区別が無い |
| AdMob の診断 | 失敗の理由がログの文だけ(コード・ResponseInfo・初期化の状態が無い) |

---

## 進み具合(2026-12-11 夕方)

コミット: 第1段 381e1bc9 / 第2段(このコミット)。製品版コンパイル(Windows・Android の AdMob/課金入り・iOS)はどちらも OK。

### 実装したもの
| 区分 | 内容 |
|---|---|
| 名前 | NameFilter(サーバーと同じ)。入力(プロフィール・ランキング参加)で弾く・Codename.Set でも保存しない。他人の名前・部屋の名前はフィルター/ブロックで番号だけ |
| 通報 | ランキングの行・部屋の参加者の「…」→ お問い合わせのメールの下書き(名前・ID・場所・時刻・版。ID が無い時は「取得できません」と書く)。送った後はアドレスとコピーを必ず出す |
| ブロック | この端末だけの一覧(設定として保存・200件・再起動で残る)。名前と定型メッセージを出さない。設定の「ブロックしたプレイヤー」で一覧と解除。説明は「できること」だけ |
| マルチ UI | 脱落の板・RESULT に場所が無い時はチャレンジの通知を待たせる / 脱落の板の間は REAPER の帯・通知の帯を板の外へ(入らなければ出さない)/ VERSUS 本人の「死神に倒されました」の帯は出さない(板が理由を出す)/ HUD の順位を板・RESULT と同じ数え方(B 案)に / 脱落の板と復活の欄で始まった指は攻撃にしない |
| カード | RETURN BLADE 帰りの減り・SPLIT PACT 分身の威力・ARCANE LANTERN 近い敵へ当たらない(狙う方向へ撃つ)を修正。RANGE MARK・PREDATOR は不具合なし |
| iOS | LOCAL PLAY を出さない(LAN も始めない)・パス/購入の復元の文を出さない・お知らせ 458 の Android/Windows の項目を出さない([iOS_LocalPlay.md](iOS_LocalPlay.md)) |
| 広告 | 同意・初期化(アダプターの状態)・読み込み/表示の失敗のコードを AdTrace(お問い合わせのメールの末尾)へ |
| 試験 | -qaSafety、-netAutoChatBlock、脱落の板の撮影、-cjDist / -cj2PredSecs、ReleaseCompileCheck.RunAll |

### 試験の結果(PC 自動試験。Windows の開発版・試験用の保存)
| 試験 | 結果 |
|---|---|
| -qaSafety(フィルターの Unity 上の一致・コードネーム・ブロックの保存/解除/上限・通報の下書き・撮影 ja/en/ar) | ALL CHECKS PASSED・例外 0。フィルターは Unity(Mono)上でもサーバーと 1433/1433 一致 |
| LOCAL VERSUS 2人 + ブロック | JOIN が HOST をブロック → 以後の定型 3 通が出ない・名前は「P1」。死神: カード選択中は捕まえない → 標的を P2 へ → 即脱落 → P1 が残り1人で WIN |
| LOCAL VERSUS 4人(P3 を 150 秒で強制切断・P4 縦画面) | P4 WIN #1、P1 #2・P2 #3(脱落の遅い順)、P3 #4 (DISCONNECTED)。例外 0 |
| ONLINE VERSUS 3人(UGS development・TIME UP 150 秒)+ブロック | TIME UP で全員生存・距離の順。ONLINE でも u: の ID でブロックし、後から入った P3 の文は出る |
| LOCAL CO-OP 4人(8分) | 復活 2 回・例外 0(CO-OP の決まりは変更なし) |
| LOCAL VERSUS 8人(TIME UP 240 秒) | 1〜8 位が重ならない・生存 → 脱落の順・例外 0 |
| LOCAL VERSUS 4人 小画面 480×270・HUD 標準/簡易/非表示 | 脱落の板に帯・通知が重ならない(修正後)。HUD の順位と板の順位が一致 |
| カードの測り直し | 下の表 |

| カード | 前 | 後 |
|---|---|---|
| ARCANE LANTERN(1.6m) | 命中 0 / 0 / 0 | 2/3・3/3・4/4(1発の威力は同じ 7/11/15) |
| ARCANE LANTERN(6m) | 2/3・3/4 | 変わらず |
| RANGE MARK(6m、CRUISE SHOT 3発) | (1.6m では差なし) | 21 → 24(Lv1)/ 27(Lv9)= +8%/+24% の丸め |
| PREDATOR Lv1(240秒・ボスへ 563 撃) | (40秒で 0 回) | 回復 4 回(0.5秒に1回の判定 × 約1% の見込み 4.8 回) |

### 気づいた・残り
- 「死神に倒されました(復活できません)」の帯(NetDebugUI のトースト)が小さい画面で脱落の板の順位に重なっていた → 修正済み
- 試験の終わりに JOIN のログへ「Session close failed (session not found)」= HOST が先に部屋を閉じた後の後片付けの警告(害なし・既存)
- 未: 同時脱落・HOST 切断の再確認 / 30 言語の新しい画面の撮影 / 新しい文(ID 11470〜11488)のエステルの訳 / お知らせ 469・ストアの文 / ビルドの手順書
- 実機: すべて**未確認**(Android・iPhone の実機での 2〜8 人、iPhone の表示、AdMob の診断の中身)

## 第3段(2026-12-11 夜)
| 区分 | 内容 |
|---|---|
| 不具合の修正 | VERSUS で脱落して観戦中(順位・MILE は HOST が確定済み)の JOIN が、HOST の切断で「負け・持ち帰り 0」になっていた(HostLostWhileDown)→「このまま走る」「ホームへ戻る」のどちらでも「終了して RESULT へ」と同じに終える。試験: P3 を 50 秒で脱落 → 110 秒で HOST を強制終了 → P3 は #3/3 で 44 MILE(= 42 + 順位ボーナス)を保存(前は 0)。走っている JOIN は今までどおり「このまま走る」で 1 人で続く |
| お知らせ 469 | 8 行(ID 11489〜11496)。N469h(iOS の LOCAL PLAY)は iOS だけに出す。日付は仮(`2026/12/--`) |
| ビルドの止め | ReleaseBuildGuard を iOS の製品版にも(翻訳の反映待ち・お知らせの日付が仮)。広告・課金の確認は Android だけのまま |
| 訳の準備 | Tools/loc/make_keys58.py → keys_extra58.tsv(27 件。日本語は C# から読む) |
| 資料 | [BUILD_PLAN.md](BUILD_PLAN.md)(初回と更新の分け方・版の対応表・保存・手順・戻す方針)/ [STORE_TEXT.md](STORE_TEXT.md)(Play・App Store の文の下書き ja/en) |

## 第4段(2026-12-11 夜・続き)
| 区分 | 内容 |
|---|---|
| 日本語の確認(エステル) | 27 文のうち 14 文を直した(「名前」→「コードネーム」に統一、通報は「通報メールの下書きを開くだけ」と分かる文に、ブロックは「この端末でのみ」、不適切は「判定された」、iOS の LOCAL PLAY は「一時的に利用できません」)。11489 だけ脱落の板(11459「死神に捕まり脱落」)に合わせて「捕まる」のまま。英語の仮の文(LocSafety.En)も合わせた |
| ストアの文 | エステルの直しを反映(ja 349 / en 484 文字)。[STORE_TEXT.md](STORE_TEXT.md) |
| iOS の LOCAL PLAY の入口 | ボタン以外の入口が無いことをコードで確認(LOCAL を選ぶのは MULTIPLAYER の最初の画面のボタンだけ。LanDiscovery も iOS では始めない) |
| 訳 | Tools/loc/make_queue58.py → エステルへ 3 言語ずつ 10 通(29 言語 × 27 文) |
| 引き継ぎの試験の失敗(tr4/5/7/8) | **この更新の不具合ではない(試験の入れ方の問題)**。試験が入れた記録(BEST 23,456m)で常設チャレンジ「REACH 10 KM」(+30 MILE)が後から達成になり、起動時に読んだ MILE(0)+30 が入れた MILE(123,456)を上書きしていた。11-07(APK 447)のチャレンジ追加からの物。本物の遊びでは保存を裏から書き換えないので起きない。試験の入れ方を直した(記録が言う達成を「達成済み(復元)」として先に入れる) |
| 訳の反映 | 29 言語 × 27 文 = 783 行(形式・{0}・英字の語・日本語の混入の確認で問題 0)→ merge_add.py 58 で 29 言語に +27。LocPendingReview.Pending を空に(製品版のビルドを止めるのは、お知らせ 469 の日付が仮のままの1点だけ) |
| 画面の確認(PC) | -qaSafety を 8 言語(ja/en/ar/de/th/zh-Hans/my/ru)で: ALL CHECKS PASSED・例外 0。ブロックの一覧・「…」の小窓・通報の後の画面ははみ出し無し。お知らせ 469 を en(Android)/ja(iOS の見せ方)/ar で -qaTitleNotes: ALL CHECKS PASSED |
| 回帰(PC、Tools/qa/regress.sh 全部) | 31 件中 27 件合格(保存・引き継ぎ・広告/購入の模擬・ログイン特典・CONTINUE・縦画面・RESULT・リトライ・ボス・停止戦・報酬・20km 通し・fps など)。失敗の4つ: 引き継ぎ tr4/5/7/8 → 試験の入れ方の問題(上)、直して再実行で合格(tr8 の「端末のランキングの送信待ちが残る」は tr8 が別の新しい保存で始まるので当てはまらない → B の保存の段階だけで確認するよう直した。再ビルド後の確認は次の段)/ rank_cont → 再実行で合格(1回目は初めての脱出の案内で 30 秒に間に合わなかった)/ records(ランキングの模擬)8 件 → 10-27 に「テスト用データのランは production だけ除外」へ変えた後に試験が古いまま(この更新はランキングの送信を変えていない。コードネームの部分 N は合格)。**どれもこの更新の不具合ではない** |
| 製品版のコンパイル | ReleaseCompileCheck.RunAll: windows/android/ios OK |

## 第5段(2026-12-11 夕・マスターの方針: 12/12 の初回公開の直後に 469 をできるだけ早く審査へ)
まとめは [RELEASE_469.md](RELEASE_469.md)(版・確認・検証の結果・リスク・混在する期間の案内・マスターに行ってもらう事)。

| 区分 | 内容 |
|---|---|
| お知らせ 469 | 日付を 2026/12/12 に。日付は表示だけ(版の日付。配るのが遅れても直さなくてよい) |
| iOS | `IosVersion` を Version 1.0.1 / Build 10 に。初回公開用にブランチ `release/ios-1.0.0`(= 44497cdd、Build 9)を作って push。IosReleaseAudit の 1.0.0 決め打ちをやめた |
| Android | `build_closedtest.ps1 -Production -Check`(パスワード不要)ですべて OK。versionCode 469(ProjectSettings は 468 のまま、スクリプトが +1)。468 の AAB は触らない |
| 試験の直し | ランキング(records)を今の仕様へ(テスト用データは production だけ除外・受付の無い記録は送らない)/ 引き継ぎ tr8 / rank_cont(初めての脱出の説明と押したままの競合) |
| 試験の入口 | `-netAutoHostOutMany 秒:番号,番号`(開発版だけ。HOST が同じフレームで脱落させる) |
| ストアの文 | ja/en で確定。App Store 用の全文(iOS の LOCAL PLAY の行つき)を STORE_TEXT.md に |

### 結果(自動試験 / PC の複数クライアント / 実機)
- 自動試験: 回帰 31 件中 29 件 PASS → rank_cont は試験を直して PASS、halt は 468 からある揺れ(ボスのコードは変更なし)。引き継ぎ tr1〜tr8・records・カード 3 種 PASS。製品版のコンパイル windows/android/ios OK
- PC の複数クライアント: 同じフレームの脱落(4 人)・全員同時の脱落(2 人)・WORLD EFFECT とマルチの画面の縦横 PASS(例外 0)
- 実機: **すべて未確認**(468 → 469 の上書き更新、Build 9 → 10、Android ↔ iPhone の混在、通報のメール、本番広告・課金、ノッチ)
- 気づき: 全員同時の脱落の試験で、JOIN の試験のプロセスが結果を書いた後もホームに残り、スクリプトの時間切れで終了した(試験の道具の終わり方。結果・保存は書かれていた)

## 第6段(2026-12-11 夜・マスターの依頼: 各画面の初回ガイド)
まとめは [guide/REPORT_GUIDE.md](guide/REPORT_GUIDE.md)。版は上げない(469 / iOS 1.0.1 Build 10 に含める)。

| 区分 | 内容 |
|---|---|
| 画面 | ホーム・ガチャ・デッキ編集・カード合成・マップ選択・キャラ選択・マルチ(最初/モード/部屋)・ランキング・プロフィール・WORLD EFFECT(ラン中は止めない小さな吹き出し) |
| 決まり | 初めて開いた時だけ 1〜3 手順。スキップ/次へ。ガチャを引かせない・MILE を使わせない・合成させない。iOS は LOCAL PLAY を案内しない。お知らせ・確認・遷移・通信・購入の間は待つ |
| 再表示 | 設定「ガイドをもう一度見る」、ランキング/プロフィール/マルチの窓の「?」 |
| 保存 | `Guide.<画面>` 12 個(進行・Int)。既存のセーブはそのまま(無い = まだ) |
| 文 | 31 文(11497〜11527)、エステルの確認 → 29 言語の訳 |
| 試験 | 主 98/98 × 3 サイズ、再起動 14/14、30 言語 × 縦横 780/780、MP の WORLD EFFECT、製品版のコンパイル 3 つ OK。実機は未確認 |
| 資料(マスターの採用の後) | ストアのリリースノート(ja/en、Google Play・App Store)に初回ガイドの1行。英語は 500 に入るようエステルが全体を直した(Google Play ja 407 / en 490)。BUILD_PLAN.md の保存の項目に印 12 個。ガイドの機能はここで完了(新しい機能は足さない) |

## 第7段(2026-12-12・マスターの依頼: 走行中の操作ヒント)
まとめは [hint/REPORT_HINT.md](hint/REPORT_HINT.md)。版は上げない(469 / iOS 1.0.1 Build 10 に含める)。初回公開用の 468 / Build 9 は触っていない。

| 区分 | 内容 |
|---|---|
| 表示 | ラン中ずっと、右下(一時停止の左)に半透明の小さな板。表示だけ(タップ・フリック・長押しは板の上でもそのまま操作)。キャラ・敵・吹き出しと重なると薄くする。縦「上下2段」は下の段の上の右、縦でボスの HP の欄が出ている間はその上 |
| 行 | 攻撃 / ジャンプ / 二段ジャンプ / 下の操作(キャラごとに急降下攻撃・下攻撃・結界・魔法使いは高度)/ 帰還(帰還できる時だけ)。PC・パッドは今の入力機器とキー設定の名前 |
| 隠す | カード選択・一時停止・設定・板・RESULT・ボスの演出・練習・必殺技の演出・初回ガイド・脱落後・WORLD EFFECT の詳細・設定 OFF |
| 設定・保存 | 設定「操作ヒントを表示する」OFF/ON。`ControlHintsV1`(設定・Int、無い = ON → 既存のプレイヤーも ON)。引き継ぎのファイルには入れない |
| 文 | 12 文(11528〜11539)、エステルの確認(4 件を直す)→ 29 言語の訳。お知らせ 469 に 1 行。ストアの文は変えていない |
| 試験 | -qaHint: 主 68/68 × 3 サイズ、キャラ 14 人、再起動 5/5 × 2、30 言語 × 3 サイズ × 4 機器 360/360、縦の見せ方 3 つ、マルチ 4 人(世界カードあり/なし)、製品版のコンパイル 3 つ OK、回帰 35 件中 34 件 PASS(halt は 468 からある揺れ、再試験 PASS)。実機は未確認 |

## 第8段(2026-12-13・マスターの指示: 469 の予定日の変更とリリースノート)
| 区分 | 内容 |
|---|---|
| 予定日 | 469 のアップデート予定日を 2026/12/13 に変更(製品版のコンパイル RunAll: windows/android/ios OK)。お知らせ 469 の日付を 2026/12/13 に(`PatchNotesUi.Notes`)。RELEASE_469.md・BUILD_PLAN.md も直した(過去の記録の日付はそのまま) |
| ストアの文 | 「走行中の操作ヒント」の1行を追加(STORE_TEXT.md)。Google Play ja 458 / en 493 文字。Google Play の英語の短縮はエステルの確認待ち |
| 版 | Android versionCode 469 / iOS 1.0.1 Build 10 のまま。ProjectSettings の AndroidBundleVersionCode は 12/12 01:09 のビルドの後 469 のままだった → 468 に戻した(ビルドのスクリプトが +1 して 469 で作るため。ProjectSettings はコミットしない) |
| 再ビルド | 469 の AAB・APK はマスターが作り直す(`Builds/Production/OneMoreMile_v469.aab` は 12/12 01:25 の古い物で、上書きされる。APK と build.txt は無かった) |

## 第8段の追加(2026-12-13・469 の本番ビルドの事前確認で NG 2 件)
| 区分 | 内容 |
|---|---|
| NG | ① ProjectSettings の Android の定義に `OMM_ADS_PROD` が残っていた ② `AndroidKeystoreName` が空ではなかった(ほかに versionCode 469・bundleVersion `2026-12-12 0109` も残っていた。versionCode は先に 468 に戻し済み) |
| 原因 | **2026-12-12 01:30:02 に Windows Update(`MoUsoCoreWorker.exe`)が PC を自動で再起動した**(システムのイベント 1074 → 109「Power Action Reboot」→ 13 → 01:30:42 起動)。その時 469 の本番ビルドは AAB を作り終えて(01:25)APK の Gradle の途中(ログの最後 01:29:08「Building Gradle project」)。Unity が途中で止められたので、`BuildAndroid.BuildRelease` の finally(定義・鍵の場所・番号を戻す)も、`build_closedtest.ps1` の finally(パスワードの消去・ProjectSettings の確認)も動かなかった。設定は AAB のビルドの時に Unity が ProjectSettings に書き出していたので、そのまま残った。スクリプトの不具合ではない |
| 直したこと | ProjectSettings を控えてから(`Unity/2ndAction/Builds/SettingsBackup/`、git に入らない)、`OMM_ADS_PROD` だけを外し(`OMM_ADMOB;OMM_UNITY_IAP;OMM_IAP_TANGLE` はそのまま)、`AndroidKeystoreName` を空に。versionCode 468 はそのまま。ほかの設定は変えていない(差分は 2 行だけ)。鍵のファイルは触っていない |
| パスワードの消し残り | 後片付けが動かなかったので、Library の Gradle のファイル 3 件・Unity のビルドの計画 1 組(8 件)・Gradle の翻訳済みスクリプト 4 件にパスワードが残っていた(どれもこの PC の中だけ、git に入らない物)。`build_closedtest.ps1` の後片付けの関数をそのまま 1 回だけ実行して消した(消した後の数え直しで 0 件。値は見ていない・どこにも書いていない)。ビルドのログ(%TEMP%)にパスワードの行は無かった |
| 確認 | `build_closedtest.ps1 -Production -Check`(パスワード不要): **すべて OK**(定義・鍵の場所は空・versionCode は 469 になる・お知らせも 469)。注意 1 件 = 古い `OneMoreMile_v469.aab`(12/12 01:25、APK なし)が上書きされる |
| 残っていた設定(2026-12-13 マスターの指示で元へ) | `androidUseCustomKeystore: 1`・`AndroidKeyaliasName: upload` も控え(`Builds/SettingsBackup/`)を取ってから、コミットされている元の値 `0`・空 に戻した(差分 2 行だけ。versionCode 468・ほかの設定はそのまま)。`-Production -Check` すべて OK |
| 次から | ビルドの前に Windows Update を一時停止するか、アクティブ時間をビルドの時間にかける(30〜40 分の間に再起動されないように)。スクリプトの大きな改修はしていない |
| 資料の鍵の場所 | GitHub の今の資料とツールのコメントの鍵のファイルの場所を `<KEYSTORE_PATH>` に置き換えた(6 ファイル 13 か所)。実際の鍵のファイルは移動・削除していない。Git の過去の履歴は変えていない(マスターの指示) |
