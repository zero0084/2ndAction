# 本番設定の点検(自動: ProductionConfigAudit、2026-12-04 23:56)

| 区分 | 項目 | 結果 | 内容 |
|---|---|---|---|
| ビルド設定 | パッケージ名 | OK | com.zero0084.action2nd |
| ビルド設定 | 版(versionCode / versionName) | INFO | 467 / 2026-12-03 2254(本番用のビルドで +1 される) |
| ビルド設定 | 最小 / 対象 SDK | OK | min 26 / target 36(Play の新規アプリは 35 以上) |
| ビルド設定 | スクリプトの方式 | OK | IL2CPP |
| ビルド設定 | 64bit(ARM64) | OK | ARM64 |
| ビルド設定 | 署名(PlayerSettings) | OK | useCustomKeystore=False(設定には鍵を保存しない。本番用のビルドの間だけ環境変数 OMM_UPLOAD_KEYSTORE 等から入れて、終わったら戻す) |
| ビルド設定 | アップロード鍵(この起動の環境) | INFO | 未指定(本番用のビルドはマスターが鍵を指定して実行。指定が無いと BuildProduction は止まる) |
| ビルド設定 | Android の定義 | OK | OMM_ADMOB;OMM_UNITY_IAP;OMM_IAP_TANGLE(本番広告 OMM_ADS_PROD は設定に書かず、本番用のビルドの間だけ足す) |
| ビルド設定 | Development Build(エディターの設定) | INFO | False(本番用/クローズドテスト用のビルドは BuildOptions.None で作るので、この設定は使わない) |
| ビルド設定 | シーン | OK | Main |
| ビルド設定 | インターネット権限 | OK | forceInternetPermission=True(ビルドの時に true にする) |
| 広告 | AdMob アプリ ID(本番・テスト広告の版も同じ) | OK | ca-app-pub-2863190967263764~2717237567 |
| 広告 | GoogleMobileAdsSettings のアプリ ID | OK | ca-app-pub-2863190967263764~2717237567 |
| 広告 | GoogleMobileAdsSettings の iOS アプリ ID | OK | ca-app-pub-2863190967263764~1910097904 |
| 広告 | 本番の広告ユニット | OK | 強制 ca-app-pub-2863190967263764/5403818490 / 報酬 ca-app-pub-2863190967263764/3391276558 |
| 広告 | テストの広告ユニット | OK | Google 公式のテスト用ユニット |
| 広告 | iOS の本番の広告ユニット | OK | 強制 ca-app-pub-2863190967263764/6532915373 / 報酬 ca-app-pub-2863190967263764/2045829270 |
| 広告 | iOS の広告の版(この PC の iOS の定義) | WARN | テスト広告(Google の iOS 用テストユニット)。App Store で公開する版は、Unity Cloud の iOS の設定の定義に OMM_ADS_PROD を足す |
| 課金 | レシートの検証(GooglePlayTangle) | OK | あり |
| ビルドの止め | 翻訳の反映待ち(LocPendingReview) | OK | 0 件 |
| ビルドの止め | プロフィールの訳の下書き | OK | 済み |
| コンパイル | Android 開発版 / 製品版(テスト広告)/ 製品版(本番広告) | OK | dev=ok release_testads=ok release_prodads=ok |
| 広告 | テスト広告の版: 本番広告の切り替え | OK | UseProductionAds=False |
| 広告 | 本番広告の版: 本番広告の切り替え | OK | UseProductionAds=True |
| 広告 | 開発版: 本番広告にならない | OK | 開発版に OMM_ADS_PROD を足しても UseProductionAds=false(#if OMM_ADS_PROD && !DEVELOPMENT_BUILD) |
| オンライン | UGS の環境(製品版) | OK | IsReleaseBuild=true → 必ず production(起動引数で変えられない) |
| オンライン | UGS の環境(開発版) | OK | 開発版は development(production は選べない) |
| オンライン | データ削除のアプリ内の案内(production) | OK | ProductionReady=True |
| 開発用 | 撮影用/確認用の版の印 | OK | CaptureBuild=false ReleaseProbeBuild=false(DevGate.On は製品版で Debug.isDebugBuild=false なので常に false) |
| 開発用 | 開発用の型が製品版に入っていない | OK | 開発版だけの型 36 個(QaSweep/DebugPanel/模擬の広告・課金/試験用の保存 等)は製品版に無い |
| 開発用 | 製品版に残る、名前に Debug/Qa/Mock/Test を含む型 | INFO | ColliderDebugView, DebugRun, GameFeelDebug, IBossBattleDebug, LocDebug, NetDebugUI(中身は Debug.isDebugBuild / DevGate.On で止まる物。下の一覧で確認) |
| 開発用 | 製品版に意図して残す診断 | INFO | FreezeDiagnostics: 処理落ち/位置の飛びを端末のファイル(hitch_log.txt、2MB で古い分へ回す)に記録するだけ。画面の表示は開発版の DEBUG の時だけ。送信しない |

NG 0 件 / WARN 1 件。読むだけの点検(ビルド・設定の書き換え・本番広告の表示はしていない)。
