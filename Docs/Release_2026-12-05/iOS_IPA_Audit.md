# iOS 審査提出前の IPA 監査(Unity Cloud Default iOS #6、2026-12-05)

> **2026-12-05 夜 追記:** マスターが A案(ATT の追加)を採用。修正と Build 9 の確認は [iOS_ATT.md](iOS_ATT.md)。下の内容は Build 8(Cloud #6)の監査の時点の物。

対象: `1374391521299-one-more-mile-default-ios-6.ipa`(コミット d85273a1、OMM_ADS_PROD)。IPA を展開して読んだだけで、ビルド・アップロード・設定の変更はしていない。

根拠の種類: **[IPA]** = この IPA の中身 / **[ソース]** = リポジトリのコード / **[Google]** **[Apple]** = 公式資料(2026-12-05 に読んだ) / **[推測]** = 根拠が間接的。
判定: PASS(根拠を確認済み)/ FAIL(修正が必要)/ NOT TESTED(未確認)/ BLOCKED(情報・判断が必要)

---

## 結論(先に)

**③ ソース修正と IPA の再ビルドが必要**(修正は最小。ゲームの C# のコードは変えずに済む見込み)。

- Google Mobile Ads SDK 13.13.0 のプライバシーマニフェスト **[IPA]** は、**デバイス ID を「トラッキングに使う」(Tracking = true)** と申告している。
- 一方、この IPA には ATT が無い。具体的には、NSUserTrackingUsageDescription が無く、AppTrackingTransparency も組み込まれていない **[IPA]**。
- このまま App Store Connect で「デバイス ID をトラッキングに使う」と申告すると、ATT の許可を取らずにトラッキングすることになり、Apple の審査ガイドライン 5.1.2(i) に反する。
  - 逆に「トラッキングなし」と申告すると、SDK のマニフェストと食い違う。Apple は「アプリに入れたコードの責任は開発者にある」としている **[Apple]**。
- したがって **今の IPA のまま提出してよいとは判断しない。** ATT を足すか(A案)、トラッキングしない構成にするか(B案)を、マスターに決めていただく必要がある(下の B 章)。

---

## A. IPA の解析結果

| 項目 | 判定 | 内容 |
|---|---|---|
| 組み込まれた SDK | PASS | **[IPA]** UnityFramework に Google Mobile Ads **13.13.0**(GoogleMobileAdsResources.bundle)と UMP **3.1.0**(UserMessagingPlatformResources.bundle)を静的リンク。<br>Unity の各サービス(UnityServicesProjectConfiguration.json): Core 1.18.0 / Authentication 3.8.1 / Multiplayer 2.4.1 / Wire 1.6.2 / Leaderboards 2.3.4 / Cloud Code 2.10.4 / QoS 1.5.1 / Purchasing 5.4.4(後述)。<br>ほかの第三者の SDK(Analytics、Firebase、Facebook、Adjust など)は無い |
| PrivacyInfo.xcprivacy の数 | PASS | 4 つ: GoogleMobileAdsResources.bundle / UserMessagingPlatformResources.bundle / UnityFramework.framework(Unity が各パッケージの分を 1 つにまとめた物)/ UnityRuntime.framework |
| **GMA のマニフェスト** | **要対応** | **[IPA]** NSPrivacyTracking と NSPrivacyTrackingDomains の**記載は無い**。<br>集めるデータ: **DeviceID(Linked = true、Tracking = true)**、AdvertisingData・ProductInteraction・CoarseLocation(Linked = true、Tracking = false)、PerformanceData・CrashData・OtherDiagnosticData(Linked = false)。<br>目的: 第三者の広告、開発者の広告、分析 |
| UMP のマニフェスト | PASS | **[IPA]** CoarseLocation・PerformanceData・ProductInteraction(いずれも Linked = false、Tracking = false、App Functionality) |
| Unity(まとめた分)のマニフェスト | PASS(注意 1 件) | **[IPA]** NSPrivacyTracking = false。<br>集めるデータ: CoarseLocation・GameplayContent・UserID・EmailAddress・OtherUserContactInfo・CustomerSupport・OtherUsageData(Linked)、CrashData(Not linked)。<br>**注意:** Unity Leaderboards 2.3.4 のマニフェストに、正しくない種類の名前 `"Gameplay content"` がある(正しくは `NSPrivacyCollectedDataTypeGameplayContent`。正しい名前の行も別にある)。Unity のパッケージの誤りで、アップロード時の検査で警告(ITMS-91056 など)が出るかは**未確認**。再ビルドするなら、同じビルド後処理でこの行だけ消すことを推奨 |
| Info.plist の関連設定 | 下記 | **[IPA]** GADApplicationIdentifier = 本番(…~1910097904)。SKAdNetworkItems は 50 件。**NSUserTrackingUsageDescription は無い**。ITSAppUsesNonExemptEncryption は無い(暗号の質問はアップロードのたびに App Store Connect で答える。F 章) |
| IDFA の利用 | 下記 | **[IPA]** AdSupport.framework を弱リンク(GMA の pod が付ける)。バイナリには ASIdentifierManager / advertisingIdentifier / ATTrackingManager の文字列があるが、AppTrackingTransparency.framework はリンクされていない。<br>**[Apple]** ATT の許可が無い間、IDFA はすべて 0 になる。つまり**今の IPA では IDFA の値は取れない**。<br>ただし、Apple の定義の「トラッキング」は IDFA だけではない(B 章) |
| ATT の実装 | FAIL(B 章) | **[IPA][ソース]** 無い。アプリのコードも ATT の要求を呼ばない |
| 配布の種類 | PASS | **[IPA]** App Store 用の配布プロファイル(端末の指定なし)、get-task-allow = false、beta-reports-active = true(TestFlight 可) |

## B. ATT 対応の要否と根拠 — **BLOCKED(マスターの判断が必要)**

### ATT が必要と判断する根拠
1. **[IPA]** GMA 13.13.0 のマニフェスト: `NSPrivacyCollectedDataTypeDeviceID`、Linked = true、**Tracking = true**、目的は第三者の広告。
2. **[Apple]** トラッキングの定義: 自分のアプリで集めた利用者や端末のデータを、他社のアプリ・サイトで集めたデータと結び付け、広告の配信や効果の測定に使うこと。
   - 「他の開発者のアプリのデータと結び付ける第三者の SDK を入れること」も、**自分がその目的で使っていなくても**トラッキングに当たる。
   - トラッキングする場合は、ATT で許可を得る必要がある。
3. **[Apple]** App のプライバシーの申告には、組み込んだ第三者のコードの扱いも含める。
4. **[Google]** データの開示の説明(13.12.0 時点)では、デバイス ID は「第三者の広告と分析に使われることがある」とあり、ATT の許可の有無で分けていない。
   - 「マニフェストを確かめ、申告を最新に保つのは開発者の責任」とも書かれている。
   - Google の資料には、**ATT が未決定・拒否の時に GMA が何を使い、パーソナライズ広告を出すかは書かれていない**(拒否の時は「IDFA を広告のリクエストに含めない」とだけある)。
5. したがって「IDFA が 0 だからトラッキングなし」と言える公式の根拠は無い。**ATT を出さないことだけを理由にトラッキングなしとはしない。**

### パーソナライズ広告と非パーソナライズ広告
- 今のコード **[ソース]**: `new AdRequest()` をそのまま使い、パーソナライズの制限はしていない。
  - EEA・英国などでは UMP の同意の結果に従う(Google の EU ユーザー同意ポリシー)。
  - それ以外の地域では、制限なしの要求になる。
- iOS では、ATT が許可されない限り IDFA は渡らない。それ以外のデータでの扱いは Google の資料に書かれていない(上の 4)。

### 2 つの案の比較

| | **A案: ATT を足す(推奨)** | B案: トラッキングしない構成にする |
|---|---|---|
| 方法 | 1. Info.plist に NSUserTrackingUsageDescription(英語+日本語)を足し、AppTrackingTransparency.framework をリンクする(**iOS のビルド後処理 = Editor のコードだけ**)<br>2. **AdMob の「プライバシーとメッセージ」で、iOS アプリ用の「IDFA の説明メッセージ」を作って公開する(マスターの作業)**<br>→ 今の UMP の処理(`LoadAndShowConsentFormIfRequired`)が、説明の画面 → ATT のダイアログの順で出す **[Google]** | iOS だけ広告の要求を非パーソナライズ(npa)にするなど、**ゲームのコードを変える**。<br>そのうえで「トラッキングなし」と申告する |
| ゲームのコードの変更 | なし(C# はそのまま。Editor のビルド後処理だけ) | あり(広告の要求の作り方) |
| Android / Windows | 影響なし(iOS のビルド後処理だけ) | iOS だけに限れば影響なし |
| 申告 | 「トラッキングに使うデータ: デバイス ID」と正直に書ける。マニフェストと一致する | GMA のマニフェストの Tracking = true と食い違う。npa にしても GMA がトラッキングしないと示す**公式の根拠が無い** → 審査で問われる、または申告が不正確になるおそれ |
| 収益 | 許可した人はパーソナライズ広告、許可しない人もふつうに広告が出る(Google: 拒否されても広告の要求は続ける) | 下がる見込み |
| 審査で見られる点 | ATT のダイアログが出ること(**IDFA の説明メッセージが公開済みであること**が前提)。許可に報酬を付けないこと(付けていない) | 申告と SDK の動作の整合 |
| 作業量 | アイリーン: 1〜2 時間(ビルド後処理+手元の書き出しで確認)。マスター: AdMob でメッセージを公開、Unity Cloud で再ビルド、TestFlight で一度入れ直して確認 | 半日〜(コードの変更、試験、根拠の調査)。根拠は確定できない見込み |
| 確信度 | 高 | 低 |

- **C: 今の IPA のまま提出 → FAIL。** 「トラッキングあり」で出せば ATT の欠如、「トラッキングなし」で出せばマニフェストとの食い違いになる。
- A案で再ビルドする場合、Build は **9** を推奨。Build 8 はまだ Apple に上げていなければ使い直せるが、混同を避けるため。
- A案の ATT の文言の案(英語を既定、日本語は ja.lproj に置く):
  - en: "Your data will be used to deliver more relevant ads. Ads will still appear if you don't allow this, and the game plays the same either way."
  - ja: 「より関連性の高い広告を表示するために使用します。許可しなくても広告は表示され、ゲームの内容は変わりません。」

## C. AdMob・UMP の確認結果

| 項目 | 判定 | 根拠 |
|---|---|---|
| 本番の広告ユニット ID が入っている | **PASS** | 1. Unity Cloud のログ `[IosAdsVerify] OK: production ads`(マスターの報告)。<br>2. **[IPA]** global-metadata.dat の広告 ID の出現の数が、手元の本番広告の書き出し(コードでテスト ID の参照 0 と確認済み)と**完全に同じ**。iOS 本番の 2045829270 と 6532915373 は 2 回(定数の欄+コードの文字列)、Google のテスト ID は 1 回(定数の欄だけ)。テスト広告の書き出しでは、テスト ID が 2 回・本番が 1 回で逆になる |
| Google のテスト用ユニットがゲームのコードに無い | **PASS** | 上と同じ。テスト ID の文字列は定数の欄の既定値として残るが、どのコードからも使われない |
| アプリ ID | **PASS** | **[IPA]** Info.plist の GADApplicationIdentifier = ca-app-pub-2863190967263764~1910097904 |
| UMP の初期化・同意の取得 | **PASS(実機は NOT TESTED)** | **[ソース]** 起動ごとに `ConsentInformation.Update` → `LoadAndShowConsentFormIfRequired`。`CanRequestAds()` が true の時だけ広告 SDK を始めて広告を読み込む。開発用の地域の偽装と同意のリセットは `DEVELOPMENT_BUILD` だけに入る。Google の手順どおり **[Google]** |
| 同意が必要な地域での処理 | **NOT TESTED** | コードは正しいが、iOS 実機の EEA の画面は未確認。**AdMob で iOS 用の GDPR メッセージが公開されていないと、画面が出ない** |
| 同意やプライバシーの設定をあとで開ける | **PASS(実機は NOT TESTED)** | **[ソース]** `PrivacyOptionsRequirementStatus == Required` の時だけ、設定に「プライバシーの設定」の行が出て、`ShowPrivacyOptionsForm` を開く |
| AdMob で iOS 向けの同意メッセージを公開しているか | **BLOCKED(マスターによる確認が必要)** | 管理画面でしか分からない。GDPR(EEA・英国・スイス)と、A案なら IDFA の説明メッセージ。どちらも **iOS アプリ**を対象にして**公開**になっていること |
| app-ads.txt | **BLOCKED(マスターによる確認が必要)** | 10-25 の調査では未設置。Google サイトはドメインの直下に置けないため、独自ドメインが要る。審査の条件ではないが、無いと広告の配信が減ることがある。App Store の掲載情報の「マーケティング URL / サポート URL」のドメインと合わせる |
| 公開後の AdMob とストアの紐付け | **NOT TESTED(公開後の作業)** | 公開後、AdMob の「アプリの設定 → アプリストアの詳細」で App Store のアプリを選んで紐付ける。紐付けるまでは配信が制限されることがある |
| CocoaPods の読み取り専用化(12/2〜) | **PASS** | **[IPA]** このビルドは GMA 13.13.0 と UMP 3.1.0 を取り込めている。再ビルドでも、同じ版を取得できる見込み **[推測]** |

## D. App Store Connect「App のプライバシー」の申告案(確定はマスター)

**A案(ATT を足す)を採った場合の案。** 根拠は主に **[IPA]** のマニフェスト。迷う物は多めに申告する側に寄せた。

### トラッキングに使用されるデータ
| 種類 | 目的 | 根拠 | 確信度 |
|---|---|---|---|
| 識別子 > デバイス ID | 第三者の広告、開発者の広告、分析 | [IPA] GMA の Tracking = true | 高 |

### ユーザーに関連付けられるデータ
| 種類 | 目的 | 出どころ | 根拠 | 確信度 |
|---|---|---|---|---|
| 識別子 > デバイス ID | 第三者の広告、開発者の広告、分析 | AdMob | [IPA] | 高 |
| 識別子 > ユーザ ID | アプリの機能、分析 | UGS の匿名プレイヤー ID。ランキングのコードネームもここ(Apple の例: 画面に出る名前) | [IPA] Unity / [ソース] | 高 |
| 位置情報 > おおよその場所 | アプリの機能(UGS)、第三者の広告、開発者の広告、分析(AdMob) | IP アドレスからの推定 | [IPA] Unity・GMA | 高 |
| 使用状況データ > 製品の操作 | 第三者の広告、開発者の広告、分析(AdMob)、アプリの機能(UMP) | AdMob・UMP | [IPA] | 高 |
| 使用状況データ > 広告データ | 第三者の広告、開発者の広告、分析 | AdMob | [IPA] | 高 |
| 使用状況データ > その他の使用状況データ | アプリの機能、分析 | Unity Authentication の申告 | [IPA] | 中(Unity の申告どおりに入れる) |
| ユーザコンテンツ > ゲームプレイのコンテンツ | アプリの機能 | ランキングの記録・ラン開始の受付・マルチの部屋 | [IPA] Unity / [ソース] | 高 |

### ユーザーに関連付けられないデータ
| 種類 | 目的 | 出どころ | 確信度 |
|---|---|---|---|
| 診断 > クラッシュデータ | 分析(AdMob)、アプリの機能(Unity) | [IPA] | 高 |
| 診断 > パフォーマンスデータ | 第三者の広告、開発者の広告、分析(AdMob)、アプリの機能(UMP) | [IPA] | 中: マニフェストでは Not linked だが、Google の説明には「ユーザーに関連する性能データ」とある。慎重にするなら「関連付けられる」に移す |
| 診断 > その他の診断データ | 第三者の広告、開発者の広告、分析 | [IPA] GMA | 高 |

### 申告しない物(理由)
- **メールアドレス・その他の連絡先・カスタマーサポート:** Unity Authentication のマニフェストにはあるが、Unity Player Accounts(メールでのサインイン)を使っていない。匿名のサインインだけ **[ソース]**。問い合わせはアプリの外のメール。確信度は中。Unity の申告に合わせて入れても誤りではない。
- 購入: iOS 版に購入は無い **[ソース][IPA]**(下の G)。
- 正確な位置、連絡先、写真、音声、健康、金融、閲覧履歴、検索履歴、機密情報: 扱わない。
- Unity Analytics、クラッシュの送信、Performance Reporting: 無効 **[ソース]**。

### B案の場合
「トラッキングに使用されるデータ」を空にする。根拠が弱いので推奨しない(B 章)。

### 未確認として分けておく物
- パフォーマンスデータの「関連付け」(上)。
- 13.13.0 で Google の開示の説明から変わった点(Google の説明は 13.12.0 時点)。

## E. プライバシーポリシーの修正文(Google サイトにそのまま貼れる文)

- 公開中の本文(最終更新 2026-10-18)と、実装の違い:
  - ① 購入が Google Play だけの説明で、iOS に購入が無いことが書かれていない。
  - ② データの削除が問い合わせだけになっている。実際はアプリ内で消せる。
  - ③ iOS の IDFA と ATT の説明が無い。
  - ④ ランキングは、見るだけでも匿名 ID で接続する。参加すると、ラン開始の受付(90 日)が送られる。
  - ⑤ 時刻の確認先(Google の接続確認用サーバー)が書かれていない。
  - ⑥ Android の広告 ID と UMP の再設定の場所が書かれていない。
- 正しい記述と問い合わせ先はそのまま残した。**A案を前提にした文。** B案にするなら、【iOS】の段落を差し替える必要がある。

---

**OneMoreMile プライバシーポリシー**

最終更新日：2026年12月○日

開発・運営者：マジル旅人

本プライバシーポリシーは、ゲームアプリ「OneMoreMile」（以下「本アプリ」）の Android 版および iOS 版における、ユーザー情報の取得、利用、保存、共有および削除について説明するものです。

**1. 取得・利用する情報**

本アプリでは、利用する機能に応じて以下の情報を取り扱います。

**広告に関する情報**

本アプリは Google AdMob を利用して広告を配信しています。広告の配信、効果測定、不正利用の防止などのため、広告識別子などの端末の識別子、IPアドレスおよびそこから推定されるおおよその位置、端末情報、表示した広告や広告の操作に関する情報、パフォーマンスや不具合の診断情報などが、Google によって収集される場合があります。

【Android】Android の広告 ID が利用される場合があります。広告 ID は端末の設定からリセットまたは削除できます。

【iOS】広告識別子（IDFA）は、App Tracking Transparency（ATT）の確認画面でユーザーが許可した場合にのみ利用されます。許可しない場合も広告は表示されますが、IDFA は利用されません。許可の状態は、端末の「設定」→「プライバシーとセキュリティ」→「トラッキング」からいつでも変更できます。

欧州経済領域（EEA）、英国、スイスなど同意が必要な地域では、Google User Messaging Platform を利用して、広告に関する同意を確認します。同意の内容は、本アプリの「設定」に表示される「プライバシーの設定」から変更できます。

**アプリ内購入に関する情報**

【Android】Google Play を利用して、広告を非表示にする購入機能を提供します。購入処理および購入状態の確認のため、購入トークン等の情報を利用します。クレジットカード番号などの決済情報は本アプリの開発者が直接取得しません。

【iOS】iOS 版には、現在アプリ内購入はありません。

**オンラインプレイに関する情報**

ONLINE PLAY を利用する場合、Unity Gaming Services を通じて匿名のプレイヤーID、IPアドレス、任意に設定したコードネーム、ルーム情報、ゲーム進行に必要な情報などを取り扱います。

**ランキングに関する情報**

ランキングを表示する場合、およびランキングへ参加する場合は、Unity Gaming Services に匿名のプレイヤーIDで接続します。

ランキングへの参加を選択した場合、コードネーム、使用キャラクター、マップ、到達距離、プレイ時間、オートモードや疾走出発の利用状況、記録日時、アプリのバージョンなどを Unity のサービスへ送信します。また、記録の不正を防ぐため、プレイ開始時にマップ、キャラクター、速度の設定、開始時刻、アプリのバージョンなどを送信し、受付の記録として最長90日間保存します。

ランキング上では、コードネーム、距離、キャラクター、一部のプレイ条件などが他のプレイヤーに公開されます。

**端末内に保存する情報**

ゲームの進行状況、設定、所持カード、記録などは原則として端末内に保存します。引き継ぎファイルはユーザーが選択した保存先に書き出されます。

また、本アプリは日付の確認のため、Google の接続確認用サーバー（connectivitycheck.gstatic.com）へ通信し、応答の時刻を利用する場合があります。この通信でゲームデータは送信しません。

**2. 情報の利用目的**

取得した情報は、広告の表示と管理、アプリ内購入の処理（Android 版）、オンラインマルチプレイ、ランキングの運営、不正行為の防止、サービスの安定性維持などに利用します。

**3. 外部サービスと情報の共有**

本アプリでは、以下の外部サービスを利用しています。

Google LLC
- Google AdMob（広告配信）
- Google User Messaging Platform（広告に関する同意管理）
- Google Play Billing（アプリ内購入、Android 版のみ）

Unity Technologies
- Unity Authentication（匿名認証）
- Unity Multiplayer Services（オンラインプレイ）
- Unity Leaderboards（ランキング）
- Unity Cloud Code / Cloud Save（ランキング関連処理、データの削除）

これらのサービスには、機能の提供に必要な情報が送信されます。

また、オンライン対戦やローカル通信では、コードネームやゲーム内の行動など、プレイに必要な情報が他の参加者と共有されます。

各サービスにおける情報の取り扱いについては、提供事業者のプライバシーポリシーもご確認ください。

Google：https://policies.google.com/privacy

Unity：https://unity.com/legal/privacy-policy

**4. ユーザーによる選択**

ランキングへの参加は任意です。参加しない場合、ランキング用のプレイ記録は送信されません。

ONLINE PLAY を利用しない場合、オンラインマルチプレイを目的とした Unity への接続は行いません。

広告に関する同意（EEA・英国・スイスなど）は、本アプリの「設定」の「プライバシーの設定」から変更できます。iOS の広告識別子の利用は端末の「設定」から、Android の広告 ID は端末の設定から、それぞれ変更できます。

**5. データの保存期間**

端末内のゲームデータは、ユーザーによる削除やアプリのアンインストールなどによって削除されます。ただし、端末のバックアップ設定によってはデータが保持される場合があります。

ランキング記録は、記録の削除またはランキングのリセットなどが行われるまで保持される場合があります。プレイ開始時の受付の記録は、最長90日間保存されます。

オンラインセッションのルーム情報は、セッションの存続中に使用されます。

外部サービスに保存されるその他の情報については、各サービスの保存方針および適用法令に従って取り扱われます。

**6. データの削除・お問い合わせ**

本アプリの「設定」→「データとプライバシー」→「データの削除」から、サーバーに保存されたユーザーのデータを削除できます。削除されるのは、ランキングの記録（コードネームを含む）、送信した記録の履歴、匿名のプレイヤーアカウントです。端末内のゲームデータ（進行状況、カード、設定など）はこの操作では削除されません。端末内のデータはアプリのアンインストールで削除できます。

通信できない場合など、アプリ内で削除できない場合は、下記の連絡先からお問い合わせください。対象となるデータの確認方法と削除可能な範囲を案内し、適用法令および各サービスの仕様に従って対応します。

なお、ランキングの「参加をやめる」操作は、今後の記録の送信を停止するものであり、過去に送信した記録を削除する操作ではありません。過去の記録を消す場合は、上記の「データの削除」を利用してください。

Google Play の購入履歴や広告に関するデータなど、Google が管理するデータについては、Google の提供する手続きが適用されます。

**7. 情報の安全管理**

本アプリでは、外部サービスへの通信において、各サービスが提供するセキュリティ機能を利用します。

オンラインマルチプレイでは、暗号化された Relay 通信を利用します。

LOCAL PLAY では、同一ローカルネットワーク内で端末間通信を行うため、信頼できるネットワークでの利用を推奨します。

**8. 対象年齢**

本アプリは13歳以上の利用者を想定して設計しています。13歳未満の子どもを主な対象としていません。

**9. プライバシーポリシーの変更**

本プライバシーポリシーは、アプリの機能変更、外部サービスの変更、法令への対応などにより更新する場合があります。

変更内容は、本ページに掲載します。

**10. お問い合わせ**

開発・運営者：マジル旅人

アプリ名：OneMoreMile

連絡先メールアドレス：tempestars0605@gmail.com

---

貼る前に確かめること:
- 「設定 → データとプライバシー → データの削除」と「プライバシーの設定」の表記が、iOS の画面の文言と同じか(**[ソース]** ではこの名前。各言語の訳では違う表記になる)。
- 「最長90日間」は、11-25 のセキュリティ監査で決めた受付の保存期間 **[ソース]**。
- B案にする場合は、【iOS】の段落を「iOS 版では ATT による許可を求めず、広告識別子（IDFA）は利用しません」に差し替える。ただし B案は推奨しない。

## F. マスターが手動で確認すべき項目

1. **ATT: A案か B案かの決定(必須、BLOCKED)。** A案なら、AdMob で **iOS アプリ用の「IDFA の説明メッセージ」を作って公開**する。
2. AdMob で **iOS アプリ用の GDPR メッセージ**が「公開」になっているか。
3. App Store Connect の「App のプライバシー」(D 章の案を元に)。プライバシーポリシーの URL も入力する。
4. Google サイトのポリシーの更新(E 章)。
5. **暗号の輸出規制の質問**(Info.plist に ITSAppUsesNonExemptEncryption が無いので、提出時に聞かれる)。
   - 本アプリは HTTPS に加え、ONLINE の Relay と LOCAL の通信で暗号化を使う(Unity Transport の DTLS/TLS、標準の暗号方式)。
   - 標準の暗号だけで「免除」に当たるかの回答はマスターが確認する。アイリーンが法的な判断を確定することはできない。
6. 年齢区分の質問(広告あり、オンラインで他の人とやり取りあり。コードネームの公開と、マルチの部屋)。ポリシーの 13 歳以上と食い違わない答え。
7. app-ads.txt(独自ドメイン)と、App Store の掲載情報のマーケティング URL / サポート URL。
8. 公開後: AdMob で App Store のアプリと紐付ける。
9. production のランキングに残る試験の記録 6 件(Docs/Release_2026-12-05/iOS_Production.md 2 章)を、消すかどうか。
10. TestFlight の実機で: 初回起動の同意・ATT の画面(A案)、本番広告の表示、広告が無い時の動作、ONLINE、データの削除。

## G. Apple 審査に出せるか

| 項目 | 判定 | 内容 |
|---|---|---|
| Version 1.0.0 / Build 8 | PASS | **[IPA]** CFBundleShortVersionString 1.0.0、CFBundleVersion 8 |
| Bundle ID | PASS | **[IPA]** com.zero0084.action2nd(プロファイルの application-identifier と一致) |
| iPhone 専用 | PASS | **[IPA]** UIDeviceFamily = [1]。中の SDK のリソースの束は [1, 2] だが、アプリの対象には関係しない |
| Release のビルド | PASS | **[IPA]** get-task-allow = false。boot.config の wait-for-native-debugger = 0。開発版だけの型(QaSweep、MockAdService、MockStoreService、FileSaveStore、MemorySaveStore、EndgameDebug、QaArgs)は global-metadata に**名前すら無い**(DebugPanel の 3 件は BossDiagnostics の DrawDebugPanel などの関数の名前) |
| 本番の UGS | PASS | **[IPA]** UnityServicesProjectConfiguration.json の environment-name = production。**[ソース]** 製品版は production に固定 |
| 未実装の課金の表示 | PASS(実機は NOT TESTED) | **[IPA]** UnityIapStoreService が無い → 購入欄は出ない。<br>com.unity.purchasing 5.4.4 のパッケージの初期化の登録は残るが、購入の画面・商品の問い合わせを呼ぶコードは入っていない。StoreKit のリンクは Unity と GMA が使う物 |
| ATT とトラッキングの申告 | **FAIL** | B 章 |
| マニフェストの "Gameplay content" | NOT TESTED | Unity のパッケージの誤り。アップロード時に警告が出るかは未確認。再ビルドの時に消すことを推奨 |
| Info.plist のその他 | PASS | MinimumOSVersion 15.0、arm64+metal、全画面、縦と横。SKAdNetwork は 50 件 |

**判定: ③ ソース修正と IPA の再ビルドが必要。**
- A案なら、次の順で進める:
  1. アイリーンが Editor のビルド後処理を直す(ATT の文言・フレームワーク、"Gameplay content" の行の削除。Build を 9 に)。
  2. 手元で Xcode に書き出して確認する。
  3. マスターが AdMob で IDFA の説明メッセージを公開する。
  4. Unity Cloud で再ビルドし、TestFlight で確認する。
  5. 申告・ポリシーを更新して提出する。
- 12/12 には間に合う見込み(Apple の審査期間は除く)。
