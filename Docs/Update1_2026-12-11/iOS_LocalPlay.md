# iOS の LOCAL PLAY(2026-12-11 初回アップデート)

## 結論(今回の更新)
iOS だけ LOCAL PLAY を一時的に出しません(ONLINE PLAY は iOS でも使えます)。

- 入口(マルチの最初の画面の LOCAL PLAY のボタンと説明)を出さない — `PlatformCaps.SupportsLocalPlay`(iOS は false)
- ONLINE に接続できない時の案内から「LOCAL PLAY(同じWi-Fi)はこのまま遊べます」を外す(ID 11488 の文)
- 念のため LAN の部屋の知らせ/探索(`LanDiscovery.StartAdvertising/StartDiscovery`)も iOS では始めない
- 開発版は `-storeOs ios` で Windows でも iOS の見せ方を確かめられる

## 理由(iPhone で LOCAL PLAY を動かすのに要る物)
LOCAL PLAY は同じ Wi-Fi の UDP ブロードキャストで部屋を探し(LanDiscovery)、見つけた相手の IP へ直接つなぎます(UTP)。
iOS 14 以降、これには次が要ります。

| 要る物 | 中身 | 今の状態 |
|---|---|---|
| ローカルネットワークの権限の説明 | Info.plist の `NSLocalNetworkUsageDescription`(初回に OS が許可を聞くダイアログの文) | 無い(Editor/IosTracking の PostProcessBuild で足せる) |
| Bonjour の種類 | `NSBonjourServices`(Bonjour を使う場合だけ。今の方式は Bonjour を使わない) | 不要 |
| マルチキャストの entitlement | `com.apple.developer.networking.multicast`。**ブロードキャスト/マルチキャストの送受信に必須**。Apple へ申請して承認が要る(数日〜) | 無い・未申請 |
| 実機の試験 | iPhone 2 台(または iPhone + Android)で部屋の発見・接続・ラン | 未確認(実機なし) |

entitlement の承認と実機の試験が 12/12 の初回公開にも、今回の更新の締め切りにも間に合わないため、依頼の 5 の方針どおり iOS だけ非表示にしました。

## 戻す時(iOS で LOCAL PLAY を出す時)の手順
1. Apple Developer で multicast の entitlement を申請 → 承認
2. プロビジョニングプロファイルを作り直し、Xcode の entitlements に `com.apple.developer.networking.multicast = true`
3. `IosTracking` の PostProcessBuild に `NSLocalNetworkUsageDescription`(30 言語は InfoPlist.strings)を足す
4. `PlatformCaps.SupportsLocalPlay` を iOS でも true に
5. 実機で: 初回の許可ダイアログ・許可しなかった時の案内・iPhone↔Android の発見と接続・8 人

※ 許可しなかった時は部屋が見つからないだけ(落ちない)になるよう、その時に案内の文を足す必要があります(新しい文言 → エステルの確認)。
