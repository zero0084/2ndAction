# 初回アップデートのビルドの準備(2026-12-11)

> **2026-12-11 夕の更新(マスターの方針: 12/12 の初回公開の直後に 469 をできるだけ早く審査へ):** 今の状態と、出す時の確認・リスク・混在する期間の案内は [RELEASE_469.md](RELEASE_469.md)。下の 4 の表は今の状態に直した。

> **2026-12-13 の変更(マスター):** 469 のアップデート予定日を **2026/12/13** に変更(お知らせ 469 の日付も 2026/12/13)。versionCode 469 / iOS 1.0.1 Build 10 はそのまま。

**Google Play へのアップロード・App Store への提出・公開の操作・UGS production の変更はしていない(マスターの最終承認の後)。鍵・パスワードはここにも Git にも書かない。**

## 1. 初回公開用と更新用の分け方

| | 初回公開(12/12) | 更新(この作業) |
|---|---|---|
| Android | AAB 468 = タグ `release/android-v468`(89e700b0)。`Builds/Production/OneMoreMile_v468.*` は触らない | AAB 469(main)。出力は `OneMoreMile_v469.*` で 468 を上書きしない |
| iOS | Version 1.0.0 / Build 9 = タグ `release/ios-build9`(44497cdd)= **ブランチ `release/ios-1.0.0`**(同じ所。Unity Cloud の初回公開用の設定はこれへ向ける) | **Version 1.0.1 / Build 10**(main の `IosVersion.cs`) |
| 通信の版 | OMM-NET-25 | OMM-NET-26 |

- 初回公開のビルドを作り直す必要が出たら、main ではなく上のタグから作る(main には更新の変更が入っている)。
- **Unity Cloud(iOS)の確認が要る:** App Store 用のビルドの設定が `main` を追っている場合、次にビルドを回すと更新の中身の Build になる。
  初回公開の Build 9 を作り直す可能性がある間は、App Store 用の設定をブランチ `release/ios-1.0.0`(2026-12-11 に作って push 済み。中身は Build 9 と同じ 44497cdd)に向け、更新用の設定(main)を別に作る。マスターの画面で行ってほしい。

## 2. 版の対応表(マルチの互換)

| 端末の版 | 通信の版 | 一緒に遊べる相手 |
|---|---|---|
| Android 468 / iOS Build 9(初回公開) | 25 | 25 どうし(Android ↔ iOS も可) |
| Android 469 / iOS Build 10(更新) | 26 | 26 どうし(Android ↔ iOS も可) |
| 25 と 26 | — | **一緒に遊べない**。接続の承認で "VERSION MISMATCH"、部屋の一覧(LAN/ONLINE)では版違いの部屋として出る |

- 今回の変更(通報・ブロック・名前のフィルター・UI・カード・iOS の表示・各画面の初回ガイド)は**通信の中身を変えていない**ので版は 26 のまま(VERSUS の新ルールで 25 → 26 に上げた時のまま)。
- ブロックは相手の参加の印(NetPlayer.ParticipantKey、版 26 で既にある)をこの端末で使うだけ。
- 古い版を使っている人へ: お知らせ 469 の N469g と、ストアの文の最後の1行で「全員を最新版に」と案内する。既存の「新しいバージョンがあります」の案内(N451c)も出る。
- ランキング(Cloud Code)は版に関係なく同じ。production のサーバーのフィルター(12/08 反映)はそのまま。

## 3. 保存・データ引き継ぎ
- 新しい保存の項目は次の 14 個だけ(どれも SaveKeys に登録済み)。
  | 項目 | 分類 | 型 | 中身 | データ引き継ぎ |
  |---|---|---|---|---|
  | `Safety.BlockListV1` | 設定 | 文字列 | ブロックの一覧 | 入れない(端末ごとの物) |
  | `Guide.Home` `Guide.Gacha` `Guide.Deck` `Guide.Fusion` `Guide.Stage` `Guide.Character` `Guide.MultiTop` `Guide.MultiMode` `Guide.MultiRoom` `Guide.Ranking` `Guide.Profile` `Guide.World`(12 個) | 進行 | 整数 | 各画面の初回ガイドを出した印。1 = 出した・0 = まだ(「ガイドをもう一度見る」で 0)。**無い = まだ** | 入る(引き継いだ先でも同じガイドは出ない。チュートリアルの印と同じ扱い) |
  | `ControlHintsV1` | 設定 | 整数 | 走行中の操作ヒント。1 = 出す・0 = 出さない。**無い = 出す**(既存のプレイヤーも初期は ON) | 入れない(設定の扱い。端末ごと) |
- 初回ガイドの印は 469 で初めて書く。468 の保存には無い → 469 へ更新すると、各画面を初めて開いた時に 1 回ずつ出る(仕様)。設定の「ガイドをもう一度見る」は 12 個をまとめて 0(まだ)に戻すだけ(ほかの保存には触れない)。
- 製品版の世代の移行(開発版 → 製品版で進行を一度だけ初期化)は 468 の時点で済んでいる。468 → 469 では起きない。。
- セーブの形式(schema)・既存の項目は変えていない。468 の保存のままで 469 を起動できる(既存の項目を読むだけ)。
- 実機の上書き更新(468 → 469 / Build 9 → 10)は**未確認**(実機の試験の項目)。

## 4. ビルドの前の確認(残り)
| 項目 | 状態 |
|---|---|
| 新しい文 27 件(ID 11470〜11496)の 29 言語の訳 | **済み**(エステルの確認の後に反映。訳待ち 0) |
| 各画面の初回ガイドの 31 文(ID 11497〜11527)の 29 言語の訳 | **済み**(エステルの確認の後に反映。訳待ち 0。guide/REPORT_GUIDE.md) |
| お知らせ 469 の日付 | **2026/12/13**(2026-12-13 にアップデート予定日に合わせて 12/12 から変更。表示だけ。RELEASE_469.md の 1) |
| 製品版のコンパイル | `ReleaseCompileCheck.RunAll`(Windows・Android の AdMob/課金入り・iOS)OK |
| Android versionCode | 469。事前確認(`-Check`)ですべて OK(ProjectSettings は 468 のまま = スクリプトが +1 して 469 で作る。468 の AAB は上書きしない) |
| iOS | **Version 1.0.1 / Build 10**(マスターの方針)。IosReleaseAudit の版の確認も 1.0.0 決め打ちをやめた |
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
iOS は Unity Cloud の更新用の設定(main)でビルド。ログで `BuildIOS: version 1.0.1 buildNumber 10` を確かめる。ログで `[IosAdsVerify] OK: production ads` と、ReleaseBuildGuard で止まっていないことを確かめる。

## 6. 戻す方針(問題が出た時)
| 状況 | 対応 |
|---|---|
| 469 の配信後に重い不具合 | Google Play は段階的公開(例 10% → 50% → 100%)にしておき、問題が出たら**公開を停止**(配った端末は戻らない)。直した 470 を出す。468 へ戻す配信はできない(versionCode は上げるしかない) |
| iOS Build 10 に重い不具合 | 段階的リリース(7日)を使い、問題が出たら一時停止。直した Build 11 を出す |
| マルチが混ざって遊べない | 仕様どおり(25 と 26 は分ける)。お知らせ・ストアの文で案内 |
| サーバー(UGS) | 今回は production を変えない。戻す物は無い |
| 保存 | 新しい項目を足しただけ(ブロックの一覧 1 + 初回ガイドの印 12)。470 で元に戻しても 469 の保存はそのまま読める(知らない項目は読まないだけ) |
