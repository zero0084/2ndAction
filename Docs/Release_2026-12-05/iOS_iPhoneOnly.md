# iOS を iPhone 専用に(2026-12-05)

マスターの方針: 12 月 12 日の公開は **iPhone 専用**で出す(13 インチ iPad のスクリーンショットが要らなくなる)。

## 変えたこと
- **`Assets/Editor/IosVersion.cs`**
  - iOS をビルドする間だけ、`PlayerSettings.iOS.targetDevice` を **iPhone Only** にし、ビルドの後に元の値(今は iPhone+iPad)へ戻す。
    - Version と Build 番号を差し替えているのと同じ仕組み。
    - Unity Cloud でも手元でも必ず通る(ビルドの前の処理 IPreprocessBuildWithReport)。
    - ビルドが途中で失敗した時は、次にエディターが落ち着いた時に戻す。
  - **Build 番号を 7 → 8** に上げた。Version は **1.0.0** のまま。
  - `IPhoneOnly = true`。iPad にも出す時は false にする。その時は 13 インチ iPad のスクリーンショットが必須。
- **`Assets/Editor/IosDeviceFamily.cs`**(新規)
  - 書き出した Xcode プロジェクトの、すべてのターゲットの `TARGETED_DEVICE_FAMILY` を `1`(iPhone)にする。
  - Info.plist にも `UIDeviceFamily = [1]` を明示する。
  - iOS 以外のビルドでは何もしない。
- **`Assets/Editor/IosVersionCheck.cs`**(手元の確認)
  - 次の3点も確かめるようにした。
    - UIDeviceFamily が 1 だけ
    - `TARGETED_DEVICE_FAMILY` がすべて 1
    - 設定の targetDevice が元に戻る
- **変えていない物**
  - ProjectSettings.asset(コミットしない決まりのまま。値も iPhone+iPad のまま)
  - Android と Windows のビルド(上の処理は iOS の時だけ動く)
  - 署名
  - Bundle ID
  - 広告の設定

## 手元での確認(2026-12-05、Unity 6000.6.10f1、iOS の Xcode プロジェクトの書き出しまで)

実行したコマンド:

```
Unity.exe -batchmode -buildTarget iOS -executeMethod IosVersionCheck.Run -quit
```

- 結果: **OK**(終了コード 0)。ビルド成功、エラー 0。
- 書き出した `Builds/iOSVersionCheck/Info.plist` の値:
  - CFBundleShortVersionString = **1.0.0**
  - CFBundleVersion = **8**
  - UIDeviceFamily = **[1]**(iPhone だけ)
- `project.pbxproj` の `TARGETED_DEVICE_FAMILY` は 16 か所すべて `1` で、iPad を表す `2` は無い。
- ビルドの間だけ設定を差し替え、後で戻したことをログで確認した。

  | 設定 | ビルド前 | ビルド中 | ビルド後 |
  |---|---|---|---|
  | Version | `2026-12-05 1451` | 1.0.0 | `2026-12-05 1451` |
  | Build 番号 | 4 | 8 | 4 |
  | targetDevice | iPhoneAndiPad | iPhoneOnly | iPhoneAndiPad |

- ProjectSettings.asset と EditorBuildSettings.asset は、書き出しの前後でバイト単位まで同じ。
- Android の versionCode は 468 のまま。Bundle ID は com.zero0084.action2nd。
- 広告は前回(Build 7)と同じ設定。
  - iOS の本番アプリ ID
  - テスト用の広告ユニット
  - SKAdNetwork あり
- Mac での compile・署名・Unity Cloud のビルド・Apple へのアップロードはしていない(マスターが行う)。

## 注意
- この書き出しで、Unity の今のビルド先(Library の設定)が iOS になった。
  - Android の正式ビルド(`build_closedtest.ps1`)は `-buildTarget Android` で起動するので、そのまま使える。最初に切り替えの時間がかかる。
- Build 8 は、手元の記録(IosVersion の履歴)で使った最大の 7 の次の番号。
  - App Store Connect にもっと大きい番号を上げたことがある場合は、`IosVersion.BuildNumber` をその次の番号に変えてコミットする。
