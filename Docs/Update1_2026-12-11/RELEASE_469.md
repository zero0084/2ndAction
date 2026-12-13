# 469 / iOS 1.0.1 (Build 10) を出す準備(2026-12-11)

マスターの方針(2026-12-11): **12/12 の初回公開(Android 468 / iOS Build 9)の直後に、469 をできるだけ早く審査へ出す。**

> **2026-12-13 の変更(マスター):** 469 のアップデート予定日を **2026/12/13** に変更。ゲーム内のお知らせ 469 の日付も 2026/12/13 にした(`PatchNotesUi.Notes`)。ストアのリリースノートに「走行中の操作ヒント」を追加(STORE_TEXT.md)。Android versionCode 469 / iOS 1.0.1 Build 10 は変えない。
**Google Play・App Store への提出、公開の操作、UGS production の変更はしていない(マスターの承認の後)。鍵・パスワードはここにも Git にも書かない。**

## 1. 版
| | 初回公開(触らない) | 更新 |
|---|---|---|
| Android | AAB 468(タグ `release/android-v468` = 89e700b0、`Builds/Production/OneMoreMile_v468.*`) | **469**(main)。出力 `Builds/Production/OneMoreMile_v469.*`(468 を上書きしない) |
| iOS | Version 1.0.0 / Build 9(タグ `release/ios-build9` = 44497cdd、**ブランチ `release/ios-1.0.0`** を同じ所に作った) | **Version 1.0.1 / Build 10**(main の `IosVersion.cs`) |
| 通信の版 | 25 | **26** |
| お知らせ | 468(日付 2026/12/05) | **469(日付 2026/12/13。2026-12-13 に 12/12 から変更)** |

### お知らせの日付の扱い
- 日付は**表示だけ**(何とも比べない。「新しいお知らせ」の印は版の番号で決まる)。
- 468 も仕上げた日(12/05)で、公開(12/12)と違う。469 も「版の日付」として 12/12 にした。**配るのが遅れても直さなくてよい**(版の日付として正しい)。直したい時は `PatchNotesUi.Notes` の 469 の date だけを変えて、最終ビルドの前にコミット。
- 2026-12-13: マスターの指示で、469 のアップデート予定日 2026/12/13 に合わせて日付を 2026/12/13 に変えた。
- 仮の日付(`--` を含む)のままだと製品版のビルドが止まる(ReleaseBuildGuard)。今は 12/13 なので止まらない。
- 2026-12-13: 12/12 01:30 の Windows Update の自動の再起動で前回のビルドが途中で止まり、一時設定(OMM_ADS_PROD・鍵の場所・番号)が ProjectSettings に残っていた → 直して `-Production -Check` すべて OK(STATUS.md 第8段の追加)。**ビルドの前に Windows Update を一時停止**しておく。

## 2. ビルドの前の確認(この PC で済んだ物)
| 項目 | 結果 |
|---|---|
| Android の事前確認(`build_closedtest.ps1 -Production -Check`、パスワード不要) | **すべて OK**: Unity 6000.6.10f1 とツール / 鍵のファイルと別名 upload / 定義 OMM_ADMOB;OMM_UNITY_IAP;OMM_IAP_TANGLE / レシート検証の鍵 / **versionCode 469 = お知らせ 469** / 空き 311 GB |
| 製品版のコンパイル(ReleaseCompileCheck.RunAll: Windows・Android(広告/課金入り)・iOS) | **OK**(第7段の操作ヒントの後に RunAll で windows/android/ios OK、hint/logs/compile_all.log。第6段の後も OK) |
| ストアのリリースノート | 2026-12-13: ja/en(Google Play・App Store)に「走行中の操作ヒント」の1行を追加(STORE_TEXT.md)。Google Play ja 458 / en 493 文字(改行 2 文字でも ja 467 / en 500。500 まで)。日本語と App Store の英語はゲーム内のお知らせ 11539 の確認済みの文。**Google Play の英語は 500 に入れるため短くした案で、エステルの確認はまだ** |
| 30 言語 | 新しい 27 文(通報・ブロック等)と、各画面の初回ガイドの 31 文(ID 11497〜11527)、走行中の操作ヒントの 12 文(ID 11528〜11539)は 29 言語の訳を反映済み(どれもエステルの確認)。訳待ち 0(ReleaseBuildGuard が止めない) |
| 広告 | Android は本番広告(BuildProduction が OMM_ADS_PROD を付ける。前回 468 と同じ)。iOS は Unity Cloud の App Store 用の設定に OMM_ADS_PROD(468 の時と同じ。ログの `[IosAdsVerify] OK: production ads` で確認) |
| 課金 | Android: 広告なしパス(買い切り)の購入・復元が有効(レシート検証の鍵あり)。iOS: 課金なし(Build 9 と同じ。文言も iOS 用) |
| 通信の版 | 26(`LanDiscovery.MultiplayerProtocolVersion`)。この更新で通信の中身は変えていない |
| セーブの互換 | 形式(schema)は変えていない。新しい保存の項目は `Safety.BlockListV1`(ブロックの一覧、設定の扱い=引き継ぎのファイルに入らない)と、初回ガイドの印 `Guide.<画面>` 12 個(進行・Int、1 = 出した・無い = まだ。引き継ぎのファイルに入る)、操作ヒントの設定 `ControlHintsV1`(設定・Int、無い = 出す)の 14 個だけ(一覧は BUILD_PLAN.md の 3)。468 の保存を 469 が読むのは、既存の項目を読むだけ |

## 3. 検証の結果(自動試験 / PC の複数クライアント / 実機 を分ける)
### 自動試験(PC、Windows の開発版・専用の保存)
| 項目 | 結果 |
|---|---|
| 回帰の全試験(Tools/qa/regress.sh、31 件、qa/regress_final) | **29 件 PASS / 2 件 FAIL** → 下の 2 件を調べた |
| ・rank_cont(FAIL → 試験を直して **PASS**) | 初めての脱出の説明が「押したまま」の間に出ると、閉じた後は一度離すまで脱出しない(誤操作の防止・製品の正しい動き)。試験が押したままで待っていた。説明を出した扱いにしてから押すよう試験を直した(qa/regress_final2) |
| ・halt(FAIL・**468 からある揺れ**) | natural_cave のボスが向いたまま後ろへ走るフレームが 80〜87/600(基準 10% 未満)。12/01 の記録でも 0〜87/600 と揺れている。ボス/敵のコードは 468 から変えていない → この更新の不具合ではない(直すなら別件) |
| 引き継ぎ(tr1〜tr8、ブロックの一覧は引き継がない) | 試験の入れ方を直して再ビルド後に **全部 PASS** |
| ランキング(records) | 今の仕様(テスト用データは production だけ除外・受付のあるランだけ送る)に合わせて **PASS** |
| 通報・ブロック・名前のフィルター(-qaSafety) | **PASS**(8 言語の撮影。フィルターは Unity 上でもサーバーと 1433/1433 一致。ブロックの一覧は読み直し(再起動と同じ)で残る) |
| お知らせ 469(-qaTitleNotes、en Android / ja iOS の見せ方 / ar) | **PASS** |
| カード ARCANE LANTERN / RETURN BLADE / SPLIT PACT | 第1〜2段で修正と確認。最終の測り直しは下の PC の表 |
| 回帰の全試験(第6段の最終、33 件 = 31 + ガイド 2、guide/regress) | **32 件 PASS**、rank_cont は穴に落ちた時の試験の押し方の揺れ → 試験を直して再試験 PASS。halt も PASS |
| 回帰の全試験(第7段の最終、35 件 = 33 + 操作ヒント 2、hint/regress) | **34 件 PASS**、halt は 468 からある揺れ(natural_cave 83〜84/600)→ halt だけの再試験 PASS |
| 走行中の操作ヒント(第7段、-qaHint) | **PASS**: 主 68/68 × 3 サイズ(横 1280×720・縦 450×800・1920×1080)、キャラ 14 人の行と実際の技、再起動 5/5 × 2、30 言語 × 3 サイズ(360×640 を含む)× 指/キー/パッド/マウス 360/360、縦の3つの見せ方。詳しくは [hint/REPORT_HINT.md](hint/REPORT_HINT.md) |
| 各画面の初回ガイド(第6段、-qaGuide) | **PASS**: 主 98/98 × 3 サイズ(1280×720・縦 450×800・1920×1080)、再起動 14/14、30 言語 × 縦横で 780/780 手順が入る・安全な範囲・光る所を隠さない。詳しくは [guide/REPORT_GUIDE.md](guide/REPORT_GUIDE.md) |

### PC の複数クライアント(LOCAL / ONLINE は UGS development)
| 項目 | 結果 |
|---|---|
| VERSUS 2/3/4/8 人、LOCAL/ONLINE、TIME UP | 第1〜2段で **PASS**(8 人 TIME UP で順位 1〜8・生存者が先) |
| HOST 切断で脱落済みの人の順位・MILE を保つ | 第3段で直して **PASS**(3位/3人で 44 MILE を保存。直す前は 0) |
| 走っている JOIN の HOST 切断 | 一時停止 →「このまま走る」で 1 人で続く(**PASS**) |
| CO-OP 4 人 8 分 | 第1段で **PASS**(復活 2 回・例外 0) |
| 脱落の板/RESULT に通知が重ならない(480×270・HUD 3 種) | 第2段で **PASS** |
| ブロック(定型メッセージを隠す・後から入った人には効かない) | 第1〜2段で **PASS** |
| 縦画面の参加者 | 4 人のうち 1 人を縦で **PASS** |
| 同じフレームの脱落(4 人: P3・P4 を同時 → P2 → P1) | **PASS**: 同時の 2 人は距離の順(P4 105m = 3位、P3 101m = 4位)、P2 はカード選択中の脱落で 2位、P1 は距離が短くても最後の生存で WIN。各自の画面の順位・MILE が HOST の表と一致・例外 0(開発版だけの試験の入口 -netAutoHostOutMany を追加) |
| 全員が同時に脱落(2 人) | **PASS**: WIN なし(両方 win=False)・距離の順(P2 #1、P1 #2)・「VERSUS RUN OVER (last player out)」。例外 0 |
| WORLD EFFECT とマルチの画面(VERSUS 3 人・世界カード 3 枚・P3 は 15 秒で脱落) | **PASS**: 横 1280×720(en/ar/ja)・縦 450×800(de/th/my)で WORLD EFFECT の行と詳細、脱落の板、HUD の順位がはみ出し無し。脱落した人の世界カードは「合算の対象外」になり World Lv 17 → 14。例外 0 |
| 操作ヒントとマルチ(VERSUS 4 人・横 640×360 ×2/縦 360×640/縦 450×800、世界カードあり/なし) | **PASS**: 参加者の表示・WORLD EFFECT の行と重なり 0、WORLD EFFECT の詳細を開いている間は隠れる、脱落後は出ない。例外 0 |
| WORLD EFFECT の初回の吹き出し(VERSUS 3 人、ja/en/ar) | **PASS**: ラン中に出て、ランを止めない・詳細/8 秒で消える・例外 0 |
| カード(1.6m / 6m、Lv 1/5/9) | **PASS**: ARCANE LANTERN は 1.6m で命中 12/13/14(カード無し 10)、6m も当たる。RETURN BLADE は 1.6m で 12/14/15。6m は 0 だが、行きの届く距離(約 4.3m)の外のため(仕様どおり・前から同じ)。SPLIT PACT は 13 命中・威力が前と同じ |

### 実機(**未確認。PASS として扱わない**)
| 項目 | 状態 |
|---|---|
| Android 468 → 469 の上書き更新(保存・MILE・カード・ブロックの一覧が残る) | 未確認(468 が Play に出た後、内部テストのトラックで確かめるのが確実) |
| iOS Build 9 → Build 10 の更新(データ維持) | 未確認(TestFlight で Build 9 → 10 を上書き) |
| Android ↔ iOS の混在(26 どうし) | 未確認(iOS 1.0.1 が TestFlight に出てから) |
| 実機での通報のメールの下書き(Gmail / iOS メール) | 未確認 |
| 本番広告の表示・課金の購入/復元(469) | 未確認(468 と同じ設定・同じコード) |
| 縦横の実機の見え方(ノッチ・セーフエリア) | 未確認 |
| 各画面の初回ガイドの実機(タッチ・Android の戻る・ノッチ・実物のパッド・更新後に既存データで 1 回ずつ出る) | 未確認 |
| 操作ヒントの実機(指のフリック・長押しに干渉しない、端末の大きさ・ノッチ、実物のパッドの名前、更新後に既存データで ON) | 未確認 |

## 4. 公開の上のリスク
| リスク | 影響 | 対策 |
|---|---|---|
| **25 と 26 が混ざる期間**(468 の人と 469 の人、Android と iPhone) | マルチの部屋に入れない(VERSION MISMATCH と「両方を最新版に」の文が出る。壊れはしない) | Android は Play のアプリ内アップデートの案内が出る(468 にある)。iOS は案内が無い → お知らせの文(下の 5)を SNS/サイトへ |
| **iOS の審査が遅れる** | Android 469 と iPhone 1.0.0 の間でマルチができない期間が長くなる | 下の 5 の文で「iPhone は審査の後」と書く |
| 469 の不具合 | 469 を配った端末は戻せない(versionCode は上げるしかない) | Play は段階的公開(例 10%→50%→100%)にして、問題が出たら停止 → 470 を出す |
| 実機未確認の項目(上) | 上書き更新でのデータ維持など | 内部テスト / TestFlight で先に確かめてから本番トラックへ |
| ランキング | 版に関係なく同じ表(Cloud Code は変えていない) | なし |

## 5. 混在する期間の案内(SNS・サイト用の下書き。エステルの確認前)
### ja
```
【One More Mile アップデートのお知らせ】
マルチプレイ改善アップデート(Android 版 469 / iPhone 版 1.0.1)を順次配信します。
新しいバージョンと以前のバージョンでは、マルチプレイで一緒に遊べません。部屋に入れない時は、全員が最新版に更新しているか確認してください。
iPhone 版は App Store の審査の後に配信します。配信までの間、Android 版の新しいバージョンと iPhone 版ではマルチプレイで遊べません。ご迷惑をおかけします。
ソロのプレイ・ランキングは、どのバージョンでもこれまでどおり遊べます。
```
### en
```
[One More Mile Update]
The Multiplayer Update (Android version 469 / iPhone version 1.0.1) is rolling out.
Players on the new version can't play multiplayer with players on older versions. If you can't join a room, make sure everyone has updated to the latest version.
The iPhone version will be released after App Store review. Until then, the new Android version and the iPhone version can't play multiplayer together. We apologize for the inconvenience.
Solo play and the rankings work as before on every version.
```

## 6. マスターに行ってもらう事(承認の後)
1. **Android**: `build_closedtest.ps1 -Production`(パスワードはその画面で入力)→ `verify_closedtest.ps1 -VersionCode 469`。手順は [BUILD_PLAN.md](BUILD_PLAN.md) の 5。
2. **Unity Cloud(iOS)**: 初回公開用の設定を**ブランチ `release/ios-1.0.0`** に向ける(main のままだと次のビルドが 1.0.1 になる)。更新用の設定(main)を別に作り、OMM_ADS_PROD を付けて Build 10 を作る。ログで `BuildIOS: version 1.0.1 buildNumber 10` と `[IosAdsVerify] OK: production ads` を確認。
3. **App Store Connect**: Build 9 の審査が終わるまで、Build 10 は TestFlight まで(提出しない)。
4. 審査へ出す前に、上の「実機」の項目のうち上書き更新とデータ維持だけは内部テスト / TestFlight で確かめるのがおすすめ。
