# iOS 正式公開(2026-12-12)の本番設定(2026-12-05)

Version **1.0.0** / Build **8** / **iPhone 専用**。新しい機能は入れていない。
Unity Cloud のビルド・Apple へのアップロード・審査への提出・production の変更はしていない。

## 1. 本番広告

| 項目 | 値 |
|---|---|
| アプリ ID(Info.plist の GADApplicationIdentifier) | `ca-app-pub-2863190967263764~1910097904` |
| リワード | `ca-app-pub-2863190967263764/2045829270` |
| インタースティシャル | `ca-app-pub-2863190967263764/6532915373` |

- 3つともマスター指定の値と一致する。値は 11-22 から `MonetizationConfig` / `MonetizationSetup` / `GoogleMobileAdsSettings` に入っていて、今回は値を変えていない。
- **切り替え方:** Unity Cloud の App Store 用 iOS ビルドの設定で、Scripting Define Symbols に `OMM_ADS_PROD` を足す。
  - Development Build は OFF にする。開発版は、定義があっても必ずテスト広告になり、UGS も development になる。
  - TestFlight の試験用の設定には足さない。
- **Android・Windows は変えていない。** Android の定義・ID はそのままで、Windows には広告が無い。

### ビルドのたびの確認(新しく追加。Unity Cloud のログにも出る)

- `[IosAds] plan: …`(ビルドの前): iOS の定義と Development Build から見た予定。
- `[IosAdsVerify] built: profile=… rewarded=… interstitial=… googleTestUnitRefs=N`(ビルドの後)
  - 書き出した Xcode プロジェクトの中のゲームのコード(IL2CPP の出力)を読み、**実際に入った**ユニット ID を出す。
  - Unity Cloud が定義をどの形で渡しても、出来上がった物で判定する。
- 次の場合は**ビルドを失敗にする**。
  - 本番広告なのに、ユニットがテスト用や混ざった組み合わせになっている。
  - 本番広告なのに、Google のテスト用ユニット(`ca-app-pub-3940256099942544/…`)を参照するコードが残っている。
  - `OMM_ADS_PROD` があるのにテスト広告になった。
  - `OMM_ADS_PROD` を Development Build に付けた。
  - 製品版に試験用の定義(OMM_CAPTURE / OMM_RELEASE_PROBE / OMM_PROD_VERIFY)が付いている。
- **App Store に出す版のログで確かめる行:** `[IosAdsVerify] OK: production ads (no Google test ad unit in the game code)`
- テスト広告の版(TestFlight の試験用)は止めない。`profile=test` と出る。

### 広告が読み込めない時
- 読み込めていない時は表示しない。押しても「広告を準備中です」になり、待たずに次へ進む。少し後に読み直す。
- 報酬は、SDK の「報酬を与える」通知でだけ渡す。1回の表示で1回だけ。閉じた・失敗・在庫なし・通知が来ない(180 秒の見張りで終える)場合は渡さない。
- 確認: 既存の自動試験 `-qaMonet`(模擬の広告で、成功・閉じる・失敗・在庫なし・二重の通知・遅れた通知・連打・日付・回数を試す)で、**ALL CHECKS PASSED・例外 0**。
  - 別の製品名の開発版 WindowsDevSandboxC と専用の保存で行った。本物の保存には触れていない。
- 本物の広告 SDK が失敗した時の動きは、iPhone の実機では未確認。11-22 の TestFlight の確認項目 6(機内モード)で確かめる。

## 2. オンライン(UGS)の接続先

| 項目 | 内容 |
|---|---|
| Project ID | `8568059a-fddf-40c3-8e3f-53c041143997`(リポジトリの ProjectSettings と手元の値が同じ。Unity Cloud はリポジトリの値を使う) |
| 環境 | **製品版 = production に固定**(`UgsEnvironment.IsReleaseBuild`。起動引数でも変えられない)。開発版 = development(production は選べない) |
| 使う物 | Authentication(匿名)・Sessions/Lobby・Relay・Leaderboards・Cloud Code・Cloud Save |
| 環境の効く範囲 | `UnityServices.InitializeAsync` の1か所で環境を指定し、全サービスがそれに従う |

- 公開用の製品版(Development Build OFF)が development を使うことは無い。コンパイルした製品版の定数で確認した(下の点検)。
- Unity Cloud の iOS 設定で Development Build が ON だと、development につながる。App Store 用は必ず OFF にする。
- **production の今の状態(2026-12-05 19:0x、読むだけの監査 UgsProdAudit で確認。何も書き換えていない):**
  - 環境 production(ID 55ebb88b-…)。
  - Cloud Code 4 本(omm_delete_player / omm_set_name / omm_start_run / omm_submit_run)は、**公開中の写しがすべてリポジトリのファイルと一致**。11-25 夜の時計のずれの修正も production に入っている(手元のメモでは「承認待ち」だったが、実物は最新)。
  - ランキングの表 4 つ(荒野街道・自然洞窟・天空回廊・LAST CORRIDOR)。高い順・自己ベスト・リセットなし。
  - Access Control は 2 つ: プレイヤーによる Cloud Save の直接書き込みの拒否と、ランキングの直接書き込みの拒否。
  - Secret の一覧は API で読めない(404。前回と同じ)。削除は 10-27 に production で成功しているので、登録はされている。
  - **production の準備として足りない物は無い。** データの移行も不要。
  - **残っている記録 6 件・5 アカウント**(先頭 6 文字: VZpiJO / ajOH3L ×2 / 59u709 / ZvAPpy / fE9mUa)。11-25 に「公開前の削除の候補」として挙げた物と同じで、新しい記録は増えていない。
    - コードネームはマスターの試験の名前(マジル旅人・ルカ・シオ)。公開時に一般のプレイヤーの上位に試験の記録が残る。消すかどうかはマスターの判断で、アイリーンは消していない。
    - 消す場合は、試験のアカウントと照合した物だけを、アプリの「データの削除」(その端末で)か Dashboard で 1 行ずつ消す。一括のリセットは使わない。
- ランキングの表の ID は `omm_best_<ステージ>`(コード)。production の表は 10-27 に作った4つ。

## 3. プライバシー

### UMP(同意)
- 起動ごとに `ConsentInformation.Update` を呼び、必要な地域(EEA・英国など)では同意の画面を出す。広告を要求してよい時だけ SDK を始める。設定に「広告のプライバシー」の行が出る(必要な地域だけ)。
- **マスターの作業(未確認):** AdMob の「プライバシーとメッセージ」で、**iOS アプリ用**の GDPR メッセージを作って公開してあるか。無いと、EEA で同意の画面が出ず、広告がほとんど出ない。

### ATT
- 今のビルドは ATT のダイアログを出さない。NSUserTrackingUsageDescription も無いので、IDFA は取れない(すべて 0)。
- **「ATT を出さない = トラッキングなし」とは判断していない。** 判断の材料と未解決の点は次のとおり。
  - Unity の各サービス(Authentication / Multiplayer / Leaderboards / Cloud Code / Cloud Save / QoS / Wire)のプライバシーマニフェスト: 手元のパッケージの中身を読み、**すべて NSPrivacyTracking = false** と確認した。
  - Google Mobile Ads SDK(iOS、CocoaPods の 13.x)のプライバシーマニフェスト: Windows の手元には SDK の本体が無い(Mac の pod install で入る)ので**未確認**。
    - Google の公式の説明: データの種類は書いてあるが、「トラッキングに使うか」は書かれていない。また「マニフェストを確かめ、申告を最新に保つのは開発者の責任」とある。
  - Apple の定義の「トラッキング」: 自分のアプリのデータを、他社のアプリやサイトのデータと結び付けて、広告のために使うこと。AdMob は「第三者の広告」のためにデータを集める。そのため、SDK がこれに当たるかは SDK のマニフェストと Google の扱いで決まる。
  - **やり方:** Unity Cloud で作った IPA(または Xcode のアーカイブの Privacy Report)で、GoogleMobileAds の `PrivacyInfo.xcprivacy` の `NSPrivacyTracking` と `NSPrivacyTrackingDomains` を読む。
    - IPA をいただければ、アイリーンが読める(IPA は zip)。
  - **判断:**
    - (a) SDK のマニフェストが false の場合: 「トラッキングなし」と申告し、ATT は出さない。今の作りのまま。
    - (b) true の場合: 「ATT を出さずにトラッキングあり」は申告と動作が矛盾する。ATT の対応(許可のダイアログと文言の追加 = 新しい機能)が要るので、マスターの判断が必要。

### App Store Connect の「App のプライバシー」(案。最終の判断はマスター)
SDK が集める物も、アプリが集める物として申告する。迷う物は多めに申告する側に寄せる。

| データの種類 | 集める物 | 目的 | ユーザーに結び付く | 出どころ |
|---|---|---|---|---|
| 識別子: ユーザ ID | UGS の匿名プレイヤー ID | アプリの機能、分析(Unity のマニフェストどおり) | はい | Authentication / Leaderboards / Cloud Save / Cloud Code |
| 識別子: デバイス ID | 広告の識別子など(IDFA は ATT が無いので 0。IDFV など) | 第三者の広告、分析 | 要確認(はい側を推奨) | Google Mobile Ads |
| 位置情報: おおよその場所 | IP から推定 | アプリの機能(UGS)、第三者の広告(AdMob) | はい | UGS(全サービス)/ AdMob |
| ユーザコンテンツ: ゲームプレイのコンテンツ | マルチの部屋・ランキングの記録(距離・キャラ・コードネーム) | アプリの機能 | はい | Multiplayer / Leaderboards |
| 連絡先: その他のユーザの連絡先情報 | ゲーム内の表示名(コードネーム) | アプリの機能 | はい | Authentication のマニフェストが表示名をこの分類にしている |
| 使用状況データ: 製品の操作 | 広告の操作 | 第三者の広告、分析 | 要確認 | AdMob |
| 使用状況データ: 広告データ | 見た広告など | 第三者の広告、分析 | 要確認 | AdMob |
| 診断: クラッシュデータ | SDK のクラッシュの記録 | アプリの機能(Unity)、分析・広告(AdMob) | いいえ(Unity)/ 要確認(AdMob) | Authentication / AdMob |
| 診断: パフォーマンスデータ | 起動時間など | 分析、第三者の広告 | 要確認(Google は「ユーザに関連付けられた」と書く) | AdMob |

- 集めていない物: メールアドレス(Unity Player Accounts を使っていない)、購入(iOS に購入は無い)、連絡先、健康、金融、正確な位置、写真、音声、閲覧履歴、検索履歴。
- Unity Analytics・Cloud Diagnostics(クラッシュの送信)・Performance Reporting は、いずれも**無効**(UnityConnectSettings)。
- 端末の中だけの記録(処理落ちの記録など)は送信しない。
- 「トラッキング」の欄は、上の ATT の判断(a)/(b)で決める。

### プライバシーポリシー(https://sites.google.com/view/onemoremile-privacy 、最終更新 2026-10-18)との食い違い
公開中の本文を読んで、iOS 版と合っていない所を挙げる。本文の修正はマスターの作業。

1. **アプリ内購入:** 「Google Play を利用して…」だけが書かれている。→「iOS 版にはアプリ内購入はありません」を足す。
2. **データの削除:** 「問い合わせから」とだけ書かれている。実際は、アプリ内の「設定 → データとプライバシー → データの削除」で、サーバーのデータとアカウントを消せる(production で確認済み、10-27)。
   - → アプリ内での削除の方法を書く。Apple の審査の基準 5.1.1(v)(アカウントを作るアプリは、アプリ内で削除できること)に関わる。
3. **iOS の広告の識別子:** 「広告 ID」とだけ書かれている。→ ATT の判断の後に、iOS で ATT を求めない(IDFA を使わない)ことを書く。(b) の場合は ATT の説明を書く。
4. **ランキング:** サーバーが発行する「ラン開始の受付」(開始時刻・マップ・キャラ・速さの設定。Cloud Save に保存。90 日)が増えた。今の本文の「Cloud Code / Cloud Save(ランキング関連処理)」の範囲に入るが、項目として足すとより正確。
5. **対象年齢 13 歳以上:** App Store の年齢区分の質問(広告あり・オンラインの交流あり)と食い違わないように答える。

## 4. iOS 版の仕様の確認

| 項目 | 結果 |
|---|---|
| Version / Build | 1.0.0 / 8(IosVersion。ビルドの間だけ差し替え、ProjectSettings は不変) |
| iPhone 専用 | Info.plist の UIDeviceFamily = [1]、TARGETED_DEVICE_FAMILY はすべて 1 |
| 広告なしパスの購入欄 | 出ない。iOS の製品版に購入の仕組み(UnityIapStoreService)が入らない → Store = null → PurchaseSetupComplete = false → 設定のパスの欄を出さない(PassRows)。ほかに入口は無い |
| リワード・インタースティシャルの条件と報酬 | 変えていない。強制は FAILED の結果画面だけで、起動から 5 分・前回から 5 分あける。リワードは MILE 2 倍・広告ガチャ 1 日 3 回 |
| デバッグ操作・試験用表示 | 製品版に無い。開発版だけの型 35 個(QaSweep / DebugPanel / 模擬の広告・購入 / 試験用の保存 など)は、製品版のコンパイル結果にも、書き出した IL2CPP の出力にも無い。撮影用・確認用の印も false |
| ライセンスの表示 | 修正: iOS で Android にしか入らない物(Google Play services の中の OSS など)を付けていた → iOS では付けない(LicensesUi、1 行) |

## 5. ローカルの確認(2026-12-05、この PC、Unity 6000.6.10f1)

| 確認 | 結果 |
|---|---|
| `IosReleaseAudit`(iOS のスクリプトを 3 通りコンパイルして中身を読む) | **NG 0 / WARN 0**([ios_audit.md](ios_audit.md)) |
| 本番広告の版の Xcode 書き出し(`IosVersionCheck -iosProdAds`) | **合格**(2 通り: iOS の定義に足す形 / このビルドだけに渡す形)。ビルドに入ったユニット = リワード …/2045829270・インタースティシャル …/6532915373・ios-production、Google のテスト用ユニットの参照 **0**。Info.plist: 1.0.0 / 8 / GADApplicationIdentifier …~1910097904 / UIDeviceFamily [1] / SKAdNetwork あり / ATT の文言なし。Podfile に GMA 13.x と UMP 3.1.0 |
| テスト広告の版の Xcode 書き出し(`IosVersionCheck`) | 成功。ユニットは Google の iOS 用テストユニット。同じ検査でテスト ID を 6 か所見つける(= 検査が働いている) |
| -qaMonet(広告の失敗・報酬) | ALL CHECKS PASSED・例外 0 |
| 製品版のコンパイル(Windows、ReleaseCompileCheck) | 合格 |
| Android の製品版の点検(ProductionConfigAudit) | NG 0 / WARN 1(この PC の iOS の定義がテスト広告である、という想定どおりの WARN)。Android の ID・定義は変わっていない |
| production の読むだけの監査(UgsProdAudit) | RESULT OK(上の 2 章) |
| ProjectSettings.asset | 確認の前後で同じ(バイト単位)。途中で 1 回、定義を足して戻した時に空の「iPhone:」の欄が残った → 控えから戻し、確認の方法をビルドだけに定義を渡す形に変えた |
| Mac での compile・署名・pod install・実機 | 未確認(Windows のため。Unity Cloud で行う) |
