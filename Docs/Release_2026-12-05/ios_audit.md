# iOS 公開用の点検(自動: IosReleaseAudit、2026-12-05 23:04)

| 区分 | 項目 | 結果 | 内容 |
|---|---|---|---|
| 設定 | Bundle ID | OK | com.zero0084.action2nd |
| 設定 | Version / Build(IosVersion。ビルドの間だけ差し替え) | OK | 1.0.0 / 9 |
| 設定 | iPhone 専用(IosVersion.IPhoneOnly + IosDeviceFamily) | OK | IPhoneOnly=True(ProjectSettings の値 iPhoneAndiPad はビルドの間だけ iPhoneOnly に差し替え) |
| 設定 | この PC の iOS の定義 | OK | ''(本番広告 OMM_ADS_PROD は Unity Cloud の App Store 用の設定だけで足す) |
| 広告 | AdMob の iOS アプリ ID(Info.plist の GADApplicationIdentifier) | OK | ca-app-pub-2863190967263764~1910097904 |
| 広告 | ATT の文言(NSUserTrackingUsageDescription、IosTracking) | OK | en(既定): Your data will be used to show you more relevant ads. If you don't allow this, you'll still see ads, and the game and its rewards stay the same. / ja: より関連性の高い広告を表示するために使用します。許可しなくても広告は表示され、ゲームの内容や報酬は変わりません。。ATT のダイアログは UMP が IDFA の説明メッセージの後に出す |
| 広告 | iOS の本番ユニット(マスター指定の値) | OK | リワード ca-app-pub-2863190967263764/2045829270 / インタースティシャル ca-app-pub-2863190967263764/6532915373 |
| コンパイル | iOS 製品版(本番広告)/ 製品版(テスト広告)/ 開発版 | OK | release_prodads=ok release_testads=ok dev_prodads=ok |
| 広告 | 本番広告の版(OMM_ADS_PROD)で選ばれるユニット | OK | リワード ca-app-pub-2863190967263764/2045829270 / インタースティシャル ca-app-pub-2863190967263764/6532915373 / ios-production |
| 広告 | 本番広告の版: Google のテスト用ユニットを参照するコード | OK | なし(定数の欄の値は残るが、どのコードからも使われない) |
| 広告 | 上の検査が働くことの確認(テスト広告の版では見つかる) | OK | テスト広告の版で 2 か所: MonetizationConfig.get_InterstitialUnit: ca-app-pub-3940256099942544/4411468910, MonetizationConfig.get_RewardedUnit: ca-app-pub-3940256099942544/1712485313 |
| 広告 | テスト広告の版(定義なし = TestFlight の試験用) | OK | リワード ca-app-pub-3940256099942544/1712485313 / インタースティシャル ca-app-pub-3940256099942544/4411468910 |
| 広告 | 開発版は OMM_ADS_PROD を足してもテスト広告 | OK | リワード ca-app-pub-3940256099942544/1712485313(#if OMM_ADS_PROD && !DEVELOPMENT_BUILD) |
| オンライン | UGS の環境(製品版) | OK | IsReleaseBuild=true → 必ず production(起動引数で変えられない)。開発版 = development |
| オンライン | UGS の環境(開発版) | OK | IsReleaseBuild=false → development(production は選べない) |
| オンライン | データ削除のアプリ内の入口(production) | OK | ProductionReady=True |
| 課金 | 広告なしパスの購入の仕組み(UnityIapStoreService) | OK | iOS の製品版に入っていない → Monetization.Store = null → PurchaseSetupComplete=false で購入欄を出さない |
| 課金 | 模擬の広告・購入 | OK | 製品版に無い(開発版だけ) |
| 開発用 | 撮影用/確認用の版の印 | OK | CaptureBuild=false ReleaseProbeBuild=false |
| 開発用 | 開発用の型が製品版に入っていない | OK | 開発版だけの型 35 個(QaSweep/DebugPanel/模擬/試験用の保存 等)は製品版に無い |

NG 0 件 / WARN 0 件。読むだけの点検(Xcode の書き出し・設定の書き換え・本番広告の表示はしていない)。
