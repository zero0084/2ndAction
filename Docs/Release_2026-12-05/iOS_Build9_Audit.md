# iOS Build 9 の IPA 最終監査(Unity Cloud Default iOS #7、2026-12-06)

対象: `1374391521299-one-more-mile-default-ios-7.ipa`(コミット 44497cdd、OMM_ADS_PROD、1.0.0 / Build 9)。IPA を展開して読んだだけ。ビルド・アップロード・設定の変更はしていない。
比べた物: Build 8 の IPA(Cloud #6、[iOS_IPA_Audit.md](iOS_IPA_Audit.md))と、手元の Build 9 の書き出し([iOS_ATT.md](iOS_ATT.md))。

根拠の種類: **[IPA]** = この IPA の中身 / **[ソース]** = コミット 44497cdd のコード / **[Google]** **[Apple]** = 公式資料 / **[推測]** = 根拠が間接的。
判定: PASS(根拠を確認済み)/ FAIL(修正が必要)/ NOT TESTED(実機などで未確認)/ BLOCKED(マスターの作業・判断が必要)

---

## 結論(先に)

**② Build 9 のまま、App Store Connect の設定・申告だけで提出できる**(TestFlight の実機確認(F 章)で問題が出ないことが条件)。

- Build 8 で見つけた問題は、2 つとも IPA の中で解消を確認した:
  - ATT が無かった問題: 文言(英語・日本語)とフレームワークが入った。
  - マニフェストの `"Gameplay content"`: 正式な識別子に直った。
- Build 8 と比べて、新しく増えた問題は無い。違いは ATT の部品、マニフェストの 1 行、Build 番号だけ。
- 残りは IPA では確かめられない物だけ。実機での表示の順番、ATT を拒否した時の動作、広告、ONLINE がそれに当たる → F 章。

---

## A. IPA の基本情報 — PASS

| 項目 | 判定 | 内容 **[IPA]** |
|---|---|---|
| Bundle ID | PASS | com.zero0084.action2nd(プロファイルの application-identifier と一致) |
| Version / Build | PASS | CFBundleShortVersionString 1.0.0 / CFBundleVersion **9** |
| iPhone 専用 | PASS | UIDeviceFamily = [1] |
| 署名・配布 | PASS | プロファイル「OneMoreMile-AppStore」(端末の指定なし、2027-11-14 まで)。get-task-allow = false(プロファイルと実行ファイルの署名の両方)。beta-reports-active = true(TestFlight 可) |
| Release のビルド | PASS | boot.config の wait-for-native-debugger = 0。開発版だけの型(QaSweep、MockAdService、MockStoreService、FileSaveStore、MemorySaveStore、EndgameDebug、QaArgs)は global-metadata に名前すら無い。Build 8 と同じ |
| ビルド環境 | PASS | Xcode 26.5(17F42)、iOS SDK 26.5、MinimumOSVersion 15.0 |
| 組み込まれた SDK | PASS | Google Mobile Ads 13.13.0 と UMP 3.1.0(UnityFramework に静的リンク)。Unity の各サービスは Build 8 と同じ版。ほかの第三者の SDK は無い |
| UGS の環境 | PASS | UnityServicesProjectConfiguration.json の environment-name = production。**[ソース]** 製品版は production に固定 |

## B. ATT 対応の確認結果

| 項目 | 判定 | 根拠 |
|---|---|---|
| NSUserTrackingUsageDescription がある | **PASS** | **[IPA]** Info.plist(英語 = 既定)に、IosTracking.DescEn と同じ文 |
| 日本語・英語の説明文 | **PASS** | **[IPA]** `en.lproj/InfoPlist.strings` と `ja.lproj/InfoPlist.strings`(UTF-16)。IosTracking.cs の DescEn と DescJa に **1 字単位で一致**(機械で比較)。署名の一覧(CodeResources)にも、言語ごとの資源として載っている。CFBundleDevelopmentRegion = en |
| AppTrackingTransparency.framework | **PASS** | **[IPA]** UnityFramework が `/System/Library/Frameworks/AppTrackingTransparency.framework` を**弱リンク**(LC_LOAD_WEAK_DYLIB)。Build 8 には無かった |
| リンクの設定 | **PASS** | 弱リンクで問題ない。最低 iOS 15.0 なので、どの端末にもこのフレームワークはある。UMP と GMA は UnityFramework の中にあるので、リンク先も合っている |
| UMP から ATT の許可画面へ進む作り | **PASS(実機は NOT TESTED)** | 下の「実行時の流れ」 |
| 許可の前にトラッキングを始めない | **PASS(実機は NOT TESTED)** | **[ソース]** iOS では UMP の手順が終わるまで広告 SDK を始めない(`#if !UNITY_IOS`)。**[Apple]** 許可されるまで IDFA はすべて 0。**[IPA]** GMA の中にも、すべて 0 の IDFA と ATTrackingManager を扱う処理がある |
| 拒否してもゲームが使える | **PASS(実機は NOT TESTED)** | **[ソース]** ゲームのコードは ATT の状態をどこでも読まない。広告の読み込みは `CanRequestAds()`(GDPR の同意)だけで決まり、報酬は SDK の報酬の通知だけで渡す。**[Google]** 拒否されても広告の要求は続けてよく、IDFA は要求に入らない |

### 実行時の流れ(コードと SDK の照合)
1. 起動のたびに `ConsentInformation.Update` → `ConsentForm.LoadAndShowConsentFormIfRequired` **[ソース]**。
2. UMP 3.1.0 の中には、IDFA の説明の画面から ATT を求める命令 `request_idfa_consent` がある **[IPA]**。ほかに次の物もある:
   - ATT の状態を画面に渡す `UMP_setTransparencyAuthorizationStatus`
   - `ATTrackingManager` / `requestTrackingAuthorizationWithCompletionHandler:` / `trackingAuthorizationStatus` の参照
   - Info.plist の `NSUserTrackingUsageDescription` を確かめる処理
   - つまり **ATT のダイアログを出すのは UMP**(Google の説明どおり)。
3. GMA と UMP は、ATTrackingManager をクラスの名前の文字列で探して使う **[IPA]**。リンクの時に直接参照する方式ではない(Build 8 ではリンクが無くてもビルドが通った)。そのため、フレームワークが読み込まれていないと見つからないおそれがある **[推測]**。Build 9 はフレームワークをリンクしたので、起動時に必ず読み込まれる **[IPA]**。
4. **[Google]** 説明の画面は ATT が「未決定」の時だけ読み込まれる。説明の画面の次に ATT のアラートが出る。アラートは 1 回だけ出る。
5. **[Google]** EEA などで GDPR が未決定の人には、GDPR のメッセージが優先される(前回の調査)。その人には、次の起動で IDFA の説明と ATT が出る。
6. 手順が終わった後、`CanRequestAds()` が true なら広告 SDK を始める **[ソース]**。
- **IPA だけでは決められない物(実機で確認が必要):**
  - AdMob で公開した IDFA の説明メッセージが、この iOS アプリに配信されること
  - 説明の画面の後に ATT のダイアログが実際に出ること
  - 完了の通知が、ATT のダイアログを閉じた後に来ること
  - GDPR を断った人に IDFA の説明が出るか

## C. プライバシーマニフェストの確認結果 — PASS

**[IPA]** PrivacyInfo.xcprivacy は 4 つ。Build 8 と比べると、GMA・UMP・UnityRuntime の 3 つは**バイト単位で同じ**。UnityFramework の 1 つだけが **1 行**違う(下)。

| マニフェスト | NSPrivacyTracking | NSPrivacyTrackingDomains | 集めるデータ(NSPrivacyCollectedDataTypes) |
|---|---|---|---|
| GoogleMobileAdsResources.bundle(GMA 13.13.0) | 記載なし | 記載なし | **DeviceID: Linked、Tracking = true**(第三者の広告・開発者の広告・分析)<br>AdvertisingData・ProductInteraction・CoarseLocation: Linked、Tracking = false<br>PerformanceData・CrashData・OtherDiagnosticData: Not linked |
| UserMessagingPlatformResources.bundle(UMP 3.1.0) | 記載なし | 記載なし | CoarseLocation・PerformanceData・ProductInteraction: Not linked、アプリの機能 |
| UnityFramework.framework(Unity の各パッケージの分をまとめた物) | false | 記載なし | CoarseLocation・GameplayContent・UserID・EmailAddress・OtherUserContactInfo・OtherUsageData: Linked<br>CustomerSupport: Linked(目的: その他)<br>CrashData: Not linked<br>すべて Tracking = false |
| UnityRuntime.framework | 記載なし | 記載なし | なし(API の理由だけ) |

- **Unity Leaderboards の修正: PASS。** Build 8 の `<string>Gameplay content</string>` が、`<string>NSPrivacyCollectedDataTypeGameplayContent</string>` に変わった(diff はこの 1 行だけ)。宣言は消えていない(GameplayContent の宣言は 2 つ、内容は同じ)。
- **正しくない種類名: 0。** 4 つのマニフェストのすべての種類名が、`NSPrivacyCollectedDataType…` の形。
- NSPrivacyTracking が GMA に無いことについて:
  - GMA は「トラッキングのドメイン」を申告していない。そのため、ATT の許可が無い時に iOS が通信を止める対象も無い。
  - それでも、DeviceID に Tracking = true の申告はある。だから**トラッキングありとして扱う(ATT あり)のが正しい**という前回の判断は変わらない。
- 使う API の理由(UserDefaults、FileTimestamp、SystemBootTime、DiskSpace)はすべて記載あり。Build 8 と同じ。

## D. 本番広告・UMP の確認結果

| 項目 | 判定 | 根拠 |
|---|---|---|
| AdMob の本番アプリ ID | **PASS** | **[IPA]** GADApplicationIdentifier = ca-app-pub-2863190967263764~1910097904 |
| リワードの本番 ID | **PASS** | **[IPA]** global-metadata で …/2045829270 が 2 回(定数の欄+コードが使う文字列)。手元の本番広告の書き出しと同じ数 |
| インタースティシャルの本番 ID | **PASS** | **[IPA]** …/6532915373 が 2 回(同上) |
| Google のテスト広告 ID が配信に使われない | **PASS** | **[IPA]** テスト ID(…/1712485313、…/4411468910)は 1 回だけ = 定数の欄の既定値。テスト広告の書き出しでは回数が逆(テスト 2 回・本番 1 回)になる。Build 8 と同じ数。Unity Cloud のログ `[IosAdsVerify] OK: production ads`(マスターの報告) |
| UMP SDK が入っている | **PASS** | **[IPA]** UMP 3.1.0(UserMessagingPlatformResources.bundle、UMPConsentInformation など) |
| 開発用の UMP の設定(地域の偽装・同意のリセット) | **PASS** | **[ソース]** `UNITY_EDITOR || DEVELOPMENT_BUILD` の中だけ。**[IPA]** QaArgs の型が無い = 入っていない |
| 広告なしパスの購入欄が出ない | **PASS(実機は NOT TESTED)** | **[IPA]** UnityIapStoreService が無い → Monetization.Store = null → 購入欄を出さない(Build 8 と同じ) |
| SKAdNetwork | PASS | **[IPA]** 50 件(Build 8 と同じ) |
| AdMob の IDFA の説明メッセージ・GDPR メッセージ | **PASS(マスターの報告)** | 公開済み(日本語・英語/Android・iOS)。アイリーンは管理画面を見ていない。実際に出るかは F 章で確認 |
| app-ads.txt | BLOCKED(前回と同じ) | 審査の条件ではない。独自ドメインが要る |

## E. App Store Connect「App のプライバシー」の入力案(確定はマスター)

Build 9 のマニフェストは Build 8 と内容が同じ(種類名の直しだけ)なので、**前回の案([iOS_IPA_Audit.md](iOS_IPA_Audit.md) の D 章)から変える所は無い。** App Store Connect の画面の順に並べ直した。

### 手順 1: データの収集
「はい、このアプリからデータを収集します」

### 手順 2: 収集するデータの種類(チェックを入れる物)
| 区分 | 種類 |
|---|---|
| 位置情報 | おおよその場所 |
| ユーザコンテンツ | ゲームプレイのコンテンツ |
| 識別子 | ユーザ ID、デバイス ID |
| 使用状況データ | 製品の操作、広告データ、その他の使用状況データ |
| 診断 | クラッシュデータ、パフォーマンスデータ、その他の診断データ |

### 手順 3: 種類ごとの答え
| 種類 | 利用目的 | ユーザーに関連付け | トラッキングに使う | 出どころ・確信度 |
|---|---|---|---|---|
| **デバイス ID** | 第三者の広告、開発者の広告、分析 | **はい** | **はい** | GMA(Tracking = true)。高 |
| ユーザ ID | アプリの機能、分析 | はい | いいえ | UGS の匿名プレイヤー ID・ランキングのコードネーム。高 |
| おおよその場所 | アプリの機能、第三者の広告、開発者の広告、分析 | はい | いいえ | IP からの推定(Unity・GMA)。高 |
| 製品の操作 | 第三者の広告、開発者の広告、分析、アプリの機能 | はい | いいえ | GMA(Linked)・UMP(Not linked)→ 関連付けありに合わせる。高 |
| 広告データ | 第三者の広告、開発者の広告、分析 | はい | いいえ | GMA。高 |
| その他の使用状況データ | アプリの機能、分析 | はい | いいえ | Unity Authentication の申告。中 |
| ゲームプレイのコンテンツ | アプリの機能 | はい | いいえ | ランキング・ラン開始の受付・マルチの部屋。高 |
| クラッシュデータ | 分析、アプリの機能 | いいえ | いいえ | GMA・Unity。高 |
| パフォーマンスデータ | 第三者の広告、開発者の広告、分析、アプリの機能 | いいえ(※) | いいえ | GMA・UMP。**中**(※ 慎重にするなら「はい」) |
| その他の診断データ | 第三者の広告、開発者の広告、分析 | いいえ | いいえ | GMA。高 |

- **入れない物:** メールアドレス・その他の連絡先・カスタマーサポート(Unity のマニフェストにはあるが、メールでのサインインを使わない **[ソース]**。確信度は中。入れても誤りではない)、購入(iOS に購入なし)、正確な位置、連絡先、写真、健康、金融、閲覧履歴など。
- **トラッキングの欄:** 「トラッキングに使用されるデータ」はデバイス ID だけになる。これで、アプリに ATT のダイアログがあることと一致する。
- **未確認として残す物:**
  - パフォーマンスデータの「関連付け」
  - Google の開示の説明は 13.12.0 時点の物で、13.13.0 で変わった点は未確認
- プライバシーポリシーの URL を入力する。本文は前回の E 章の修正文(A案前提 = ATT ありの文)のままで使える。

## F. マスターによる実機テスト項目(TestFlight)

### 準備
- **広告は「テスト端末」で見る。** AdMob →「設定」→「テスト端末」に iPhone を登録する。iOS は **IDFA** で登録する **[Google]**。
  - 注意: ATT で「許可しない」を選ぶと IDFA はすべて 0 になる **[Apple]**。その状態ではテスト端末として認識されないおそれが高い **[推測]**。
  - **広告の確認は、ATT を「許可」にした状態で行う。** 拒否の状態では、広告を押さない(読み込みと表示だけ見る)。
  - 拒否の状態で報酬まで試す時の別案があり、一時的に使ってよい: AdMob の「テストアプリ」(アプリの版ごとのテストモード)で、版 1.0.0 をテストモードにする。
  - ただしテストモードの間、その版の広告は収益が出ない。**公開の前に必ずオフにする**(オフを忘れると、公開した 1.0.0 の収益が 0 になる)。
  - テスト広告が出るまで、最長 1 時間ほどかかることがある **[Google]**。
- 端末の「設定 → プライバシーとセキュリティ → トラッキング →『App からのトラッキング要求を許可』」を **オン** にする。オフだと ATT のダイアログは出ない(自動で拒否の扱いになる)。

### 確認(優先順)
| # | 確認 | 期待する結果 |
|---|---|---|
| 1 | 初回起動で IDFA の説明メッセージが出るか | AdMob で作った説明の画面(日本では日本語)。EEA の端末では先に GDPR の画面が出て、説明の画面は**次の起動**で出る |
| 2 | Apple 標準の ATT 許可画面が出るか | 説明の画面で進むと、iOS のダイアログに Build 9 の文言(端末の言語が日本語なら日本語、英語なら英語)が出る |
| 3 | 許可・拒否のどちらでも起動・プレイできるか | どちらでもホームに進み、ランを遊べる。ダイアログを出したままアプリを閉じても、次の起動で固まらない |
| 4 | 広告が読み込めるか | 「許可」+テスト端末で、インタースティシャルとリワードに「Test Ad」の表示が出る。拒否の時も広告の流れは止まらない |
| 5 | リワードの報酬 | 最後まで見ると報酬が入る。途中で閉じると入らない。報酬は許可・拒否で変わらない |
| 6 | 2 回目以降の起動 | 説明の画面も ATT のダイアログも出ない(EEA の端末は上の 1 のとおり 2 回目まで)。設定の「プライバシーの設定」の行は EEA の時だけ出る |
| 7 | ONLINE PLAY(production) | 部屋を作る・入る・走れる。ランキングの表示。試験の記録は production に残るので、残すかどうかはマスターの判断(前回の F 章の 9) |

### もう一度試す方法(ATT を「未決定」に戻す)
1. アプリを削除してから、TestFlight で入れ直す **[Google]**。UMP の同意の記録も一緒に消える。
2. それでもダイアログが出ない時:
   - 上の「App からのトラッキング要求を許可」がオンか確かめる。
   - 「設定 → 一般 → 転送または iPhone をリセット → リセット →『位置情報とプライバシーをリセット』」を行う。端末の**全アプリ**の位置・プライバシーの許可が初期状態に戻るので注意。
3. 「設定 → プライバシーとセキュリティ → トラッキング」で、アプリごとの切り替えはいつでもできる。ただし、これでダイアログが再び出ることはない。

## G. 正式審査への提出可否

| 項目 | 判定 | 内容 |
|---|---|---|
| ATT の部品(文言・言語・フレームワーク) | **PASS** | B 章 |
| ATT の実行時の流れ | **NOT TESTED** | 作りは正しい(B 章)。実機で F 章の 1〜3 を確認 |
| プライバシーマニフェスト | **PASS** | C 章 |
| 本番広告・UMP・UGS production | **PASS** | D 章・A 章 |
| 広告・報酬・ONLINE の実機の動作 | **NOT TESTED** | F 章の 4〜7 |
| App のプライバシーの申告 | **BLOCKED(マスターの入力)** | E 章 |
| 暗号の輸出規制の質問 | **BLOCKED(マスターの回答)** | Info.plist に ITSAppUsesNonExemptEncryption が無い **[IPA]** → 提出時に聞かれる。標準の暗号(HTTPS、Relay・LOCAL の DTLS/TLS)だけ。免除に当たるかの回答はマスターが確認する |
| 年齢区分・プライバシーポリシーの URL・サポート URL | **BLOCKED(マスターの入力)** | 前回の F 章 |
| Build 8 と比べて新しい問題 | **PASS** | なし |

### 審査メモ(App Review Information の Notes)に書いておくとよい文(案)
> This app uses App Tracking Transparency. On first launch, an explanation screen (Google UMP) is shown, followed by the system ATT prompt. Users in the EEA/UK see the GDPR consent message first and the ATT prompt on the next launch. If "Allow Apps to Request to Track" is turned off in Settings, the prompt does not appear. Ads and game rewards are the same whether or not tracking is allowed.

---

**最終判定: ② Build 9 のまま、App Store Connect の設定・申告修正のみで提出可能。**
- 条件は、TestFlight で F 章の 1〜3(説明の画面 → ATT のダイアログ、許可・拒否のどちらでも遊べる)を確かめること。
- もし実機で ATT のダイアログが出ない場合は、先に AdMob の IDFA の説明メッセージの対象アプリと公開の状態を確かめる(アプリの修正は要らない見込み)。それでも出ない時に、原因を調べて Build 10 を検討する。
