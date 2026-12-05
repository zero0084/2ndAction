# iOS の ATT 対応(A案)と Build 9(2026-12-05 夜)

> **2026-12-06 追記:** Unity Cloud #7 の Build 9 の IPA の監査は [iOS_Build9_Audit.md](iOS_Build9_Audit.md)(判定 ②)。

マスターの決定(IPA 監査 [iOS_IPA_Audit.md](iOS_IPA_Audit.md) の A案)に基づく修正の記録。Unity Cloud のビルド・アップロード・提出はしていない。

## 何を変えたか

| ファイル | 変更 | 影響 |
|---|---|---|
| `Assets/Editor/IosTracking.cs`(新) | iOS のビルド後処理(順番 3)。<br>① Info.plist に `NSUserTrackingUsageDescription`(英語 = 既定)<br>② `en.lproj` / `ja.lproj` の `InfoPlist.strings`(英語・日本語の文言)を、アプリ本体の Resources にフォルダーの参照として追加<br>③ `AppTrackingTransparency.framework` を UnityFramework に弱リンク<br>④ Unity がまとめたプライバシーマニフェストの `"Gameplay content"` を `NSPrivacyCollectedDataTypeGameplayContent` に直す(宣言は消さない)<br>⑤ Apple の識別子でない種類名が残っていればビルドを止める | iOS のビルドだけ(Editor のコード) |
| `Assets/Editor/IosVersion.cs` | `BuildNumber` を 8 から **9** に | iOS のビルドだけ |
| `Assets/Scripts/Monetization/AdMobAdService.cs` | **iOS だけ**、前回の同意で広告 SDK を先に始める処理をやめ、UMP の手順(同意・IDFA の説明・ATT)が終わってから始める | iOS だけ(`#if !UNITY_IOS`)。Android は今までどおり |
| `Assets/Editor/IosVersionCheck.cs` / `IosReleaseAudit.cs` | 点検を ATT ありの前提に変えた(文言・lproj・フレームワーク・マニフェストを確かめる) | 確認用 |

- 変えていない物: 広告ユニット・表示の条件・報酬、UGS の環境(production)、iPhone 専用、Version 1.0.0、Android・Windows の設定、ProjectSettings.asset(コミットしない運用のまま)。
- `GoogleMobileAdsSettings` の ATT の文言の欄は**空のまま**。プラグインと二重に書かないため。

### ATT の文言
- 英語(既定): "Your data will be used to show you more relevant ads. If you don't allow this, you'll still see ads, and the game and its rewards stay the same."
- 日本語: 「より関連性の高い広告を表示するために使用します。許可しなくても広告は表示され、ゲームの内容や報酬は変わりません。」
- 英語と日本語以外の言語では、英語が出る(Info.plist の既定)。
- ゲームの言語の判定は端末の言語の設定を見ている(`[NSLocale preferredLanguages]`)ので、lproj を足しても変わらない。
- App Store の言語の欄は、アプリの中の lproj から「English、Japanese」と表示されるようになる見込み。

## ATT と UMP の連携

```
起動
 └ ConsentInformation.Update(毎回)
    └ LoadAndShowConsentFormIfRequired(毎回 1 回だけ呼ぶ)
        ├ EEA などで GDPR の同意が未決定 → GDPR のメッセージ(この起動では IDFA の説明は出ない)
        ├ それ以外で ATT が未決定 → AdMob で公開した IDFA の説明メッセージ → iOS の ATT のダイアログ
        └ どちらも不要 → すぐ完了
    └ 完了の通知 → CanRequestAds() が true なら広告 SDK を始める(iOS は、ここまで始めない)
```

- **ATT のダイアログを出すのは UMP。** ゲームのコードからは `requestTrackingAuthorization` を呼ばない。
  - 前提は、**AdMob で IDFA の説明メッセージを公開すること**(マスターの作業。下)。
  - 公開していないと ATT のダイアログは出ない。ATT が未決定のままなので IDFA は 0 のまま。
- **表示の順番 [Google]:**
  - EEA で GDPR がまだ決まっていない人には、先に GDPR のメッセージが出る。
  - GDPR に同意済みの人と EEA の外の人には、IDFA の説明 → ATT が出る。
  - EEA の人は、最初の起動で GDPR、次の起動で IDFA の説明と ATT の順になる。
  - GDPR を断った人に IDFA の説明が出るかは、Google の資料に書かれていない(**未確認**)。
- **何度も出ないか:**
  - ATT のダイアログは iOS が 1 回しか出さない [Google/Apple]。
  - UMP の IDFA の説明は、ATT が未決定の時だけ出る [Google]。
  - アプリは 1 回の起動で 1 回しか呼ばない。
- **許可の前に始めない:**
  - 初回の起動では、UMP の手順が終わるまで広告 SDK を始めない(`CanRequestAds` は、最初の Update までは false [Google])。
  - 今回の修正で、2 回目以降の起動でも iOS では手順の後に始める。ATT のダイアログが出たままアプリを閉じた場合も、許可の前には始めない。
  - UMP の完了の通知が ATT のダイアログを閉じた後に来るかは、Google の資料に書かれていない(**実機で確認**)。
  - ダイアログを閉じる前に来たとしても、ATT が未決定の間は IDFA が 0 になる [Apple]。
- **断った時:**
  - IDFA は使われない。iOS が 0 を返し、GMA は IDFA を広告のリクエストに含めない [Apple/Google]。
  - 広告の読み込み・表示、リワードの報酬、ゲームの進行は、許可と関係なく今までどおり。報酬は SDK の報酬の通知だけで渡す。
- **許可と報酬を引き換えにしない:**
  - コードでは、許可の状態をどこでも読んでいない。
  - 文言にも「許可しなくてもゲームと報酬は同じ」と書いた。
  - AdMob の説明メッセージの文にも、特典を書かないこと(Apple 5.1.2(i))。

## Apple の仕様との照合

| Apple の決まり | 対応 |
|---|---|
| トラッキングするなら、ATT で許可を得る(5.1.2(i)) | IDFA の説明 → ATT のダイアログ(UMP) |
| 許可が無い間、IDFA は 0 | 許可の前に広告 SDK を始めない(iOS) |
| 用途の文言を、明確に完全に書く(5.1.1(ii)) | 英語・日本語。何のためか、断った時どうなるか |
| 許可の前の説明の画面は可。データの使い方を正直に書くこと | AdMob の IDFA の説明メッセージ(マスターが文を確認) |
| 許可に特典を付けない・許可を機能の条件にしない(5.1.2(i)) | 付けていない(コードは許可の状態を読まない) |
| 申告は組み込んだ SDK を含む | 「トラッキングに使うデータ: デバイス ID」(iOS_IPA_Audit.md の D 章) |
| プライバシーマニフェストの種類名は Apple の識別子 | Unity Leaderboards の誤りを、署名の前に直す |

## Unity Leaderboards のマニフェスト

- **誤り:** `com.unity.services.leaderboards` 2.3.4(この PC の最新。2026-04-13)の `Runtime/PrivacyInfo.xcprivacy` に、`<string>Gameplay content</string>` がある。
  - CHANGELOG に、この誤りを直したという記述は無い。
  - この PC からは新しい版があるかを確かめていない。パッケージの更新は公開の直前には行わない方針。
- **直し方:**
  - Unity は、各パッケージのマニフェストを `UnityFramework/PrivacyInfo.xcprivacy` に 1 つにまとめて Xcode プロジェクトに書き出す。
  - **署名の前(Xcode プロジェクトの段階)**に、IosTracking が `NSPrivacyCollectedDataTypeGameplayContent` に置き換える。
  - Unity Cloud でも同じビルド後処理が動く。
  - 宣言は消さない。同じ種類(ゲームプレイのコンテンツ、Linked、トラッキングなし、アプリの機能)の宣言が 2 つになるが、内容は同じ。
- **パッケージの中身は書き換えていない**(Library/PackageCache の中)。

## マスターが AdMob で行う設定

1. **IDFA の説明メッセージ(必須):**
   - AdMob →「プライバシーとメッセージ」→「IDFA」→「メッセージを作成」→「アプリを選択」で iOS の One More Mile を選ぶ。
   - 言語を選ぶ(例: 既定の言語は英語、追加の言語に日本語)。
   - 文を確認する。データの使い方を正直に書き、特典や「許可すると〜がもらえる」は書かない。
   - **「公開」**する。下書きのままだと ATT のダイアログは出ない。
2. **GDPR(欧州の規制)のメッセージ:** iOS の One More Mile が対象に入っていて、「公開」になっているか。
3. ATT のダイアログの文言は、アプリの Info.plist の物が使われる。AdMob で入力する場所は無い(Google の案内でも Info.plist で設定)。
4. Unity Cloud の再ビルド後、TestFlight で確認する:
   - **一度アンインストールしてから**入れる(ATT は 1 回しか出ないため)。
   - 説明 → ATT のダイアログの順で出るか。
   - 「許可しない」でも広告が出て、リワードの報酬が入るか。
   - 2 回目の起動で何も出ないか。
   - 端末の言語を日本語・英語にした時の文言。

## ローカルでの確認(Build 9、2026-12-05 23:00〜23:15、この PC、Unity 6000.6.10f1)

| 確認 | 結果 |
|---|---|
| 本番広告の版の Xcode 書き出し(`IosVersionCheck -iosProdAds`) | **合格**。Info.plist: 1.0.0 / **9** / UIDeviceFamily [1] / GADApplicationIdentifier 本番 / `NSUserTrackingUsageDescription` = 英語の文言 / SKAdNetwork あり。ビルドに入った広告ユニット: 本番のリワードとインタースティシャル、Google のテスト用ユニットの参照 **0**(`[IosAdsVerify] OK: production ads`) |
| ATT の部品(`IosTracking.Inspect`) | **合格**。`en.lproj` / `ja.lproj` の `InfoPlist.strings`(UTF-16、文言は 1 字単位で一致)、両方ともアプリ本体の Resources の段に入っている。`AppTrackingTransparency.framework` は UnityFramework の Frameworks の段に**弱リンク**で入っている |
| プライバシーマニフェスト | **合格**。`UnityFramework/PrivacyInfo.xcprivacy` の `"Gameplay content"` を `NSPrivacyCollectedDataTypeGameplayContent` に直した(GameplayContent の宣言は 2 つ。ほかの宣言は変えていない)。Apple の識別子でない種類名は 0 |
| 製品版のコンパイル(ReleaseCompileCheck) | 合格(AdMobAdService の iOS の変更を含む) |
| iOS の公開前の点検(IosReleaseAudit) | **NG 0 / WARN 0**([ios_audit.md](ios_audit.md))。Version/Build 1.0.0 / 9 |
| Android の製品版の点検(ProductionConfigAudit) | NG 0 / WARN 1(この PC の iOS の定義がテスト広告である、という今までと同じ想定どおりの WARN)。Android の ID・定義は変わっていない |
| ProjectSettings.asset | 4 つの確認の前後で、作業の前の控えとバイト単位で同じ |
| Mac での compile・署名・pod install・実機での ATT のダイアログ・UMP の表示の順番 | **未確認**(Windows のため。Unity Cloud と TestFlight で確認) |

- 途中で 1 回、点検用のコードのコンパイルエラー(Unity の Xcode の API に無い関数)を直した。
- 止めたはずの前回の実行が裏で残っていたので、自分で起動した Unity とシェルだけを PID 指定で止めてから、1 本だけでやり直した。
