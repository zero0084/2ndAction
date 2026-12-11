# 初回アップデート「マルチプレイ改善アップデート」— 基準ビルドとの差と分類(2026-12-11)

## 基準ビルド(初回公開用。更新用とは分ける)
| ビルド | コミット | タグ | 通信の版 | 状態 |
|---|---|---|---|---|
| Google Play AAB 468(versionName 2026-12-05 1451) | 89e700b0 | `release/android-v468` | OMM-NET-25 | 12/12 初回公開予定 |
| App Store iOS 1.0.0 Build 9 | 44497cdd | `release/ios-build9` | OMM-NET-25 | 初回審査中(2.1 の回答待ち) |
| 更新用(main) | 8759804e〜 | — | 26(新 VERSUS) | この作業 |

- 初回公開のビルドは上のタグから作り直せる。更新用は main。初回公開用の Builds/Production/OneMoreMile_v468.* は触らない。
- 468 以降のコードの変更は VERSUS の新ルール 3 コミット(e56836c3 / d9f0db3c / 94909873)だけ。それ以外は資料・UGS のサーバー(Cloud Code / Access Control)・宣伝動画。
- 版 25 と 26 以降は同じ部屋に入れない(接続の承認で "VERSION MISMATCH"、LAN/ONLINE の部屋の一覧は版違いを別表示)。

## 分類(着手時点)
### 1. VERSUS 新仕様
| 項目 | 状態 | 場所 |
|---|---|---|
| 残り1人で WIN | 実装済み・PC で確認済み(qa1〜3, real6〜9) | NetMatch.VersusLast.cs HostCheckLastStanding |
| 生き残り優先の順位(B案) | 実装済み・PC 確認済み | HostAssignVersusRanks / SortResultsVersusB |
| 12分 TIME UP | 実装済み(依頼F) | NetMatch(MatchLeft / ReqTimeUp) |
| 死神に捕まると即脱落 | 実装済み・PC 確認済み | HostReaperCapture |
| 死神 3/5/10分/なし | 実装済み | MultiplayerRules / NetDebugUI |
| 最後尾から狙う | 実装済み・PC 確認済み(qa3) | NetTargets Strategy.Rearmost |
| 標的切替の即捕獲防止 | 実装済み・PC 確認済み(real6/7) | ReaperBase(Appear し直し) |
| 脱落後 RESULT/観戦/退出 | 実装済み(HOST は部屋を保つため退出なし) | DrawVersusElimPanel |
| 全端末で一致 | HOST が決めて配る(表+SyncVersusFinal)。4台の一致は PC 確認済み | — |
| 同時脱落・全員脱落・切断・HOST 切断・TIME UP と同時 | コード上は対応(切断はボーナスなし、HOST 切断で JOIN に WIN なし)。**今回の試験で再確認** | — |
| 実機 2〜8人 | **未確認** | — |

### 2. コードネームの安全対策(アプリ側)
| 項目 | 状態 |
|---|---|
| サーバー側フィルター(ランキング) | production 反映済み(12/08)。維持 |
| 入力時の検出 | **未実装** → NameFilter.cs(サーバーと同じ語・手順、JS と照合 1433/1433 一致) |
| 部屋の参加者名・部屋名の表示フィルター | **未実装**(部屋名は LAN/ONLINE とも無加工で表示) |
| 通報(ランキング/部屋の参加者) | **未実装**(既存のお問い合わせメールのみ) |
| ブロック・非表示/一覧・解除/保存 | **未実装** |
| 識別子 | ランキング = UGS PlayerId、部屋 = NetPlayer.ParticipantKey(ONLINE "u:"+PlayerId、LOCAL "d:"+端末の乱数)。通信の変更なしで使える |

### 3. マルチの UI
| 項目 | 状態 |
|---|---|
| 脱落の板/RESULT に REAPER・実績の通知が重なる | **未修正**(SPEC の「気づいた点」) |
| WIN・順位・脱落理由 | 脱落の板にあり。RESULT の見せ方を点検 |
| 観戦と退出 | あり(JOIN のみ退出)。分かりやすさを点検 |
| 縦横・HUD モード・誤タップ | **未検証** |

### 4. カード(依頼J の未解決)— コードを読んだ見立て
| カード | 見立て | 区分 |
|---|---|---|
| ARCANE LANTERN | 2m 上から 27° 上向きに出て、1.6m 先の的へ曲がりきれない(回る半径 約2.9m)。遠い的には当たる見込み | 試験条件+近距離で外れる作り。測り直してから判断 |
| RETURN BLADE | 帰りに Hits を戻さず、貫通の減り ×0.75 が帰りの命中にかかる(実測 32/46/90 と計算が一致) | **不具合**(コード) |
| SPLIT PACT | 分身の want を上書きした後に damageScale を合わせ直さず、最初の Update 前に当たると 20 のまま(実測と一致) | **不具合**(コード) |
| RANGE MARK | 的が 1.6m 固定で、条件の 3.5m 以上を一度も満たしていない | 試験条件 |
| PREDATOR Lv1 | 1発あたり 1%・40秒で約45回 → 0回の確率 64% | 試験の回数不足 |

### 5. iOS
| 項目 | 状態 |
|---|---|
| LOCAL PLAY(UDP ブロードキャスト) | iOS の権限(NSLocalNetworkUsageDescription・マルチキャストの entitlement = Apple の承認が要る)が無い。実機は**未確認** |
| パス・購入の復元の文言 | 4か所が iOS でも出る(DataDeletionUi 2・SettingsPanel・SaveTransferUi)+お知らせ 458 |
| Android/Windows 専用のお知らせ | お知らせに OS の区別が無い |
| AdMob の診断 | 失敗の理由がログの文だけ(コード・ResponseInfo・初期化の状態が無い) |
