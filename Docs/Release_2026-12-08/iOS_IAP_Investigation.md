# iOS 1.0.0 Build 9 の課金(広告なしパス)調査(2026-12-08)

Apple の初回審査で Guideline 2.1(追加情報の要求)が届き、「アプリ内課金で何が買えるか」を聞かれた件の調査。
**調査だけ。コード・ビルド・App Store Connect は変えていない。**

## 結論
**Build 9 にはアプリ内課金が無い。** iOS では広告(リワード/インタースティシャル)だけで、広告なしパスは購入も表示もできない作り。
これは不具合ではなく、2026-11-22(Build 7)に「iOS は広告だけ、購入は入れない」として意図的に外したもの。
Apple には「このバージョンにアプリ内課金はありません」と答えるのが事実どおり。

## 対象のソース
| | コミット | 課金まわりの差 |
|---|---|---|
| Build 9(Unity Cloud Default iOS #7) | `44497cdd`(iOS_Build9_Audit.md に記録) | — |
| 現在 | `1827708b` | **無し**(Monetization/・SettingsPanel・SaveTransferUi・DataDeletionUi・Packages/manifest.json は 44497cdd から変わっていない。差は対戦・死神・宣伝用ツールだけ) |

以下はどちらにも当てはまる。

## 確認事項への答え
根拠: [ソース] = 44497cdd のコード / [IPA] = Build 9 の IPA 監査(iOS_Build9_Audit.md・iOS_IPA_Audit.md)

### 1. Build 9 で購入ボタンは出る設計か → 出ない設計
- iOS の製品版は `Monetization.Mode = Store`、広告は `AdMobAdService`、**購入の仕組み `Store` は null**。[ソース] MonetizationServices.cs `Boot()`。購入の実装 `UnityIapStoreService` は `#if UNITY_ANDROID && OMM_UNITY_IAP` の中だけにある。
- `Store == null` なので `PurchaseSetupComplete = false` になり、設定画面の「広告なしパス」と「購入の復元」の欄は出ない。[ソース] SettingsPanel.cs の `PassRows`。製品版では `DevGate.On = false`。
- パスの画面(`MonetizationUi.OpenPass`)の入口は設定画面のその欄だけ。[ソース]
- IPA に `UnityIapStoreService` が無いことを確認済み。[IPA]
- 実機で欄が出ないことは**未確認**。

### 2. Android と iOS の差
| 項目 | Android(製品版) | iOS Build 9 |
|---|---|---|
| 広告(リワード/インタースティシャル) | あり | あり |
| 広告なしパスの購入 | あり(Google Play Billing、Unity IAP 5.4.4) | **無し** |
| 購入の復元 | あり | **無し**(ボタンも出ない) |
| パスの特典(広告停止・MILE 2倍・無料ガチャ・ログイン特典) | 購入者のみ | **誰にも付かない**(`NoAdsPass.Owned` は Store が無いと常に false) |
| レシート検証 | GooglePlayTangle(OMM_IAP_TANGLE) | 無し |

### 3. Unity IAP / StoreKit の購入処理 → iOS は未実装
- パッケージ `com.unity.purchasing 5.4.4` はプロジェクトに入っていて、IPA にも含まれる。ただしゲームのコードは iOS でストアの問い合わせや購入を一度も呼ばない。[ソース][IPA]
- IPA が StoreKit をリンクしているのは、Unity と Google Mobile Ads が使うため。[IPA]
- パッケージの自動初期化が iOS で StoreKit に何かするかは、静的には「呼ぶコードが無い」ところまでしか確かめていない。[推測]

### 4. 購入済みの判定・広告停止・復元
| | Android | iOS Build 9 |
|---|---|---|
| 購入済みの判定(ストア確認+端末の控え) | 実装済み | 未実装(控えがあっても Store が無いので無効、2026-11-25 の監査で意図的に) |
| 広告停止(ゲームオーバー広告・報酬広告を読まない) | 実装済み(共通コード) | 共通コードはあるが、Owned が常に false なので働かない |
| 購入の復元 | 実装済み(FetchPurchases) | 未実装 |
| 支払い待ち・後から届く購入 | 実装済み | 未実装 |

### 5. App Store Connect に登録すべき製品
**Build 9 には登録しない**(買う手段がバイナリに無い。登録した課金アイテムをこのバージョンの審査に付けると、食い違いになる)。

iOS に入れる時(次のビルド以降)の案:
| 項目 | 案 | 根拠・注意 |
|---|---|---|
| 製品 ID | `noads_pass`(Android と同じ) | コードは 1 つの ID(`MonetizationConfig.NoAdsProductId`)で両方を扱える。Apple の製品 ID は作成後に変えられず、削除しても再利用できない |
| タイプ | **非消耗型(Non-Consumable)** | Android も非消費型(`ProductType.NonConsumable`) |
| 参照名 | 例: No Ads Pass | 利用者には見えない |
| 価格 | 日本 **¥300** を基準に | Android の Play Console の登録は JPY 300 / USD 1.89 / TWD 65 / KRW 2,800 / HKD 14.90(5 地域、Release_2026-11-19)。Apple は決まった価格点から選ぶので、他の国では Android と同じ額にならないことがある(¥300 を基準にして、他国は Apple の自動換算を勧める) |
| 表示名・説明 | 特典 4 つ(広告停止・MILE 2倍を広告なしで・1日3回無料ガチャ・ログイン特典) | 30 言語の訳はエステルのレビューを通す |
| 審査用 | 購入画面のスクリーンショット+審査メモ | 初めての課金アイテムは、それを実装した新しいバイナリと一緒に審査に出す |
| 前提 | 有料アプリ契約・口座・税の情報 | マスターの作業(状況はアイリーンには見えない) |

## 6. Build 9 で Apple に説明できる内容(返信の案)
審査への返信はマスターが送る。事実だけで書いた案:

> This version (1.0.0, build 9) does not offer any in-app purchases. The app is free to download and is supported by ads (Google AdMob): an optional rewarded video ad that doubles the in-game currency (MILE) earned after a successful run, an optional rewarded ad for a free card draw (up to 3 per day), and an interstitial ad after a game over. In-game currency and cards cannot be bought with real money. There are no subscriptions, no paid content and no external payment links.
>
> (日本語: このバージョンにアプリ内課金はありません。無料で、広告で収益を得ます。広告は、任意で見るリワード広告(ラン成功後の MILE 2倍、1日3回までの無料カード)と、ゲームオーバー後のインタースティシャル広告です。ゲーム内の通貨やカードは現金では買えません。サブスクリプション、有料のコンテンツ、外部の支払いへのリンクはありません。)

送る前にマスターが確かめること:
- App Store Connect でこのアプリに課金アイテムを作っていないか。作っていたら、このバージョンに付けない。
- 返信の広告の説明が実際と合っているか。報酬広告の中身は GameManager.Monetization.cs と AdRewards の仕様どおりに書いた。

## 7. 購入できない原因と、iOS に入れる時の作業
**原因:** 不具合ではなく、Build 7(2026-11-22)で iOS を「広告だけ」と決めたため。購入の実装は Android 限定の条件(`UNITY_ANDROID && OMM_UNITY_IAP`)の中にあり、iOS では作られない。

Build 9 のままでも、パスに触れる文言が 3 か所出る(どれも条件なしで iOS にも出る)。審査担当が「買える物がある」と受け取るおそれがある:
- データの削除の画面(DataDeletionUi.cs 59・72 行目): 「広告なしパスの購入は消えません」「削除した後も『購入を復元』で使えます」。iOS には復元のボタンが無いので、文言とも食い違う。
- 設定のデータ移行の注記(SettingsPanel.cs 715 行目)とファイル読み込みの警告(SaveTransferUi.cs 269 行目): 「広告なしパスは引き継がれません」。
- プライバシーポリシーの本文(公開ページ): 購入は「Google Play を利用して」とだけ書かれている(2026-12-05 の iOS_Production.md で指摘済み。直したかは未確認)。

iOS で購入できるようにする作業(Android と仕様をそろえる場合):
1. **コード**
   - `UnityIapStoreService` の条件を iOS にも広げる。
   - `Monetization.Boot` で iOS にも Store を作る。
   - `PurchaseSetupComplete` に iOS の条件を足す。
2. **レシート検証**: Android は GooglePlayTangle。iOS は別の方式になる(Unity IAP 5 の iOS は StoreKit 2。方式は導入時に Unity の資料で確かめる)。検証の準備が無い間は買わせない、という今の安全装置を iOS にも。
3. **復元**: Apple の審査は、非消耗型に「購入を復元」のボタンを求める。画面はあるので、iOS の復元処理(Apple のアカウントの購入履歴の確認)をつなぐ。
4. **リリースの点検の更新**: IosReleaseAudit・ReleaseBuildGuard・IosVersionCheck は今「iOS に購入が無い」前提。ReleaseCompileCheck も通す。
5. **App Store Connect(マスター)**
   - 有料アプリ契約・口座・税の情報。
   - 課金アイテム `noads_pass`(非消耗型、¥300 基準)と審査用スクリーンショット。
   - Sandbox テスター。
   - App Privacy の「購入」の申告。
6. **文言・ポリシー**: 上の 3 か所。ポリシーに iOS の購入(App Store)を書く。
7. **新しいビルド(Build 10 以降)**: TestFlight + Sandbox で、購入・キャンセル・復元・再インストール後の復元・機種変更・保留(ファミリーの承認)を確かめる。
8. **ファミリー共有**: 入れるかどうかを決める(作成後は外せない)。

## 実装済み / 未実装 / 実機確認が必要
| 区分 | 内容 |
|---|---|
| 実装済み | Android の購入・判定・広告停止・復元・支払い待ち・レシート検証。<br>iOS の広告。<br>iOS でパスの欄を出さない処理 |
| 未実装 | iOS の購入・購入済みの判定・広告停止(効く場面が無い)・復元・レシート検証。<br>iOS 向けの文言の出し分け(上の 3 か所) |
| 実機での確認が必要 | Build 9 で設定にパスの欄が出ないこと(IPA の静的確認だけ)。<br>Unity IAP パッケージが iOS の起動時に StoreKit へ何もしないこと([推測]) |
