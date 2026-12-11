# 初回アップデートのビルドの準備(2026-12-11)

**Google Play へのアップロード・App Store への提出・公開の操作・UGS production の変更はしていない(マスターの最終承認の後)。鍵・パスワードはここにも Git にも書かない。**

## 1. 初回公開用と更新用の分け方

| | 初回公開(12/12) | 更新(この作業) |
|---|---|---|
| Android | AAB 468 = タグ `release/android-v468`(89e700b0)。`Builds/Production/OneMoreMile_v468.*` は触らない | AAB 469(main)。出力は `OneMoreMile_v469.*` で 468 を上書きしない |
| iOS | Build 9 = タグ `release/ios-build9`(44497cdd) | Build 10(main) |
| 通信の版 | OMM-NET-25 | OMM-NET-26 |

- 初回公開のビルドを作り直す必要が出たら、main ではなく上のタグから作る(main には更新の変更が入っている)。
- **Unity Cloud(iOS)の確認が要る:** App Store 用のビルドの設定が `main` を追っている場合、次にビルドを回すと更新の中身の Build になる。
  初回公開の Build 9 を作り直す可能性がある間は、App Store 用の設定をタグ/専用のブランチ(例 `release/1.0`)に向けるか、更新用の設定を別に作る。マスターの画面で確認してほしい。

## 2. 版の対応表(マルチの互換)

| 端末の版 | 通信の版 | 一緒に遊べる相手 |
|---|---|---|
| Android 468 / iOS Build 9(初回公開) | 25 | 25 どうし(Android ↔ iOS も可) |
| Android 469 / iOS Build 10(更新) | 26 | 26 どうし(Android ↔ iOS も可) |
| 25 と 26 | — | **一緒に遊べない**。接続の承認で "VERSION MISMATCH"、部屋の一覧(LAN/ONLINE)では版違いの部屋として出る |

- 今回の変更(通報・ブロック・名前のフィルター・UI・カード・iOS の表示)は**通信の中身を変えていない**ので版は 26 のまま(VERSUS の新ルールで 25 → 26 に上げた時のまま)。
- ブロックは相手の参加の印(NetPlayer.ParticipantKey、版 26 で既にある)をこの端末で使うだけ。
- 古い版を使っている人へ: お知らせ 469 の N469g と、ストアの文の最後の1行で「全員を最新版に」と案内する。既存の「新しいバージョンがあります」の案内(N451c)も出る。
- ランキング(Cloud Code)は版に関係なく同じ。production のサーバーのフィルター(12/08 反映)はそのまま。

## 3. 保存・データ引き継ぎ
- 新しい保存の項目は `Safety.BlockListV1`(ブロックの一覧)だけ。SaveKeys に「設定」として登録 = 製品版の世代の移行で消えない・データ引き継ぎのファイルには入れない(端末ごとの物)。
- セーブの形式(schema)・既存の項目は変えていない。468 の保存のままで 469 を起動できる(既存の項目を読むだけ)。
- 実機の上書き更新(468 → 469 / Build 9 → 10)は**未確認**(実機の試験の項目)。

## 4. ビルドの前の確認(残り)
| 項目 | 状態 |
|---|---|
| 新しい文 27 件(ID 11470〜11496)の 29 言語の訳 | **エステルの確認待ち**。入るまで製品版のビルドは止まる(ReleaseBuildGuard。今回から iOS の製品版も止まる) |
| お知らせ 469 の日付 | 仮(`2026/12/--`)。配る日に直す。仮のままだと製品版のビルドが止まる |
| 製品版のコンパイル | `ReleaseCompileCheck.RunAll`(Windows・Android の AdMob/課金入り・iOS)OK |
| Android versionCode | 469(手元の記録では 468 が最大。Play Console の最大値は画面で確認してほしい) |
| iOS Build | 10(Version 1.0.0 のまま or 1.0.1 にするかはマスターの判断。App Store は版を上げなくても Build を上げれば出せるが、審査中の 1.0.0 と別の版にする方が分かりやすい) |
| Build 9 の審査 | 最終の回答を送った状態(Docs/Release_2026-12-08)。今の状態は App Store Connect の画面で確認が要る。**審査が終わるまで Build 10 は出さない** |

## 5. ビルドの手順(承認の後、マスターが行う)
Android は前回と同じ(Docs/Release_2026-12-05/README.md)。番号だけ 469。
```powershell
powershell -ExecutionPolicy Bypass -File Tools\ads\build_closedtest.ps1 -Keystore "C:\GameProject\OneMoreMileKeys\onemoremile-upload.jks" -Alias upload -Production -Check
```
```powershell
powershell -ExecutionPolicy Bypass -File Tools\ads\build_closedtest.ps1 -Keystore "C:\GameProject\OneMoreMileKeys\onemoremile-upload.jks" -Alias upload -Production
```
```powershell
powershell -ExecutionPolicy Bypass -File Tools\ads\verify_closedtest.ps1 -VersionCode 469 -Keystore "C:\GameProject\OneMoreMileKeys\onemoremile-upload.jks" -Alias upload -Dir "Unity\2ndAction\Builds\Production" -Prefix OneMoreMile_v
```
iOS は Unity Cloud の App Store 用の設定で main(更新用)をビルド。ログで `[IosAdsVerify] OK: production ads` と、ReleaseBuildGuard で止まっていないことを確かめる。

## 6. 戻す方針(問題が出た時)
| 状況 | 対応 |
|---|---|
| 469 の配信後に重い不具合 | Google Play は段階的公開(例 10% → 50% → 100%)にしておき、問題が出たら**公開を停止**(配った端末は戻らない)。直した 470 を出す。468 へ戻す配信はできない(versionCode は上げるしかない) |
| iOS Build 10 に重い不具合 | 段階的リリース(7日)を使い、問題が出たら一時停止。直した Build 11 を出す |
| マルチが混ざって遊べない | 仕様どおり(25 と 26 は分ける)。お知らせ・ストアの文で案内 |
| サーバー(UGS) | 今回は production を変えない。戻す物は無い |
| 保存 | 新しい項目を足しただけ。470 で元に戻しても 469 の保存はそのまま読める |
