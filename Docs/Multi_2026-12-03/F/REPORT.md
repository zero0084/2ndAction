# 依頼F: VERSUS の死神の3択・時間表示の確認・追加の確認(2026-12-03)

確認用 APK 463(表示 2026-12-03 1209)。Google Play へは提出していない。
「自動試験」= 同じ PC の Windows 開発版(サンドボックス・-fileSave)を2つ起動した HOST/JOIN の本物の接続。Android 実機ではまだ確かめていない(Docs/NextApk_DeviceCheck.md)。

## 1. 修正内容
| 内容 | 場所 |
|---|---|
| 死神の時間の選択肢を **5分 / 10分 / なし** に(20分・30分を削除)。既定は10分のまま | Balance/MultiplayerRules.cs `reaperMinuteOptions` |
| 旧設定の移行: 保存値が選択肢に無い(20/30 など)→ 10分。なし(0)・5・10 はそのまま。読んだ時に直して保存し、記録 `[NET] REAPER TIME setting migrated` を出す。schema は上げない | MultiplayerRules.NormalizeReaperMinutes、NetRunLauncher.SelectedReaperMinutes |
| 保存の表(SaveKeys)に `net.reaperMin` を登録(設定の分類) | Save/SaveKeys.cs |
| ロビー(VERSUS の選択画面・HOST の部屋・JOIN の部屋)に `TIME LIMIT: 12 MIN` を表示(英語のまま、新しい訳の文言は無し) | Net/NetDebugUI.cs |
| 「なし」を選んでいる時は「この時間になると…死神が乱入します」の説明を出さない(当てはまらないため。文言は足していない) | Net/NetDebugUI.cs |
| 通信の版 20 → **21**(死神の時間の意味が変わり、旧版の HOST は 20/30分を配れるため。旧版とは同じ部屋に入れない) | Net/LanDiscovery.cs |
| 試験の道具: `-lanRoomShots` に `-lanMode versus`(死神の切り替えと JOIN の同期を記録・撮影) | Net/LanAutoTest.cs |

「なし」は死神が出ないだけで、12分の上限はそのまま(下の 2-3 で確認)。100,000m の死神は規則上残るが、12分(最高速でも約20km)では届かない。
走行中の TIME / TIME LIMIT / TIME UP の表示は既に正しく出ていたので変更なし。

## 2. 試験結果(すべて例外 0)
### 2-1 ロビーと HOST/JOIN の同期・旧設定の移行(lobby/)
| 試験 | HOST の保存値 | 結果 |
|---|---|---|
| L20_land(1280×720) | 20 | `migrated 20 min -> 10 min`、部屋は 10分。切り替え 0→5→10、JOIN は 10→なし→5→10 を全段受け取り、同じ表示 |
| L0_port(450×1000) | 0(なし) | 移行なし・なしのまま。JOIN は なし→5→10→なし |
| L5_land(1280×720) | 5 | 移行なし・5分のまま。JOIN は 5→10→なし→5 |
| (全回の JOIN) | 30 | `migrated 30 min -> 10 min`。ただし JOIN は HOST の値を使う(自分の値は使わない) |
ロビーには HOST・JOIN とも `TIME LIMIT: 12 MIN` が出る(画像 lobby/*/0x_*.png)。

### 2-2 時間表示(hud_land / hud_port、上限を 90秒に縮めて撮影)
- 横 1280×720・縦 450×1000 の両方で、上の欄の `TIME m:ss`、残り 60/30/10秒の `TIME LIMIT`、時間切れの `TIME UP` と距離、RESULT が切れずに出る(shots/)。
- 縦は `VERSUS 2P  REAPER 3:39  TIME 0:10` の3つが並んでも収まる。

### 2-3 本物の12分走行(real12、2人・死神なし・上限の上書きなし)
- HOST `TIME UP elapsed=720.00s`、JOIN `720.01s` → HOST が `VERSUS TIME UP` で終了。
- 順位表は2台で同じ: #1 P2 9,767.3m / #2 P1 9,596.8m。MILE は順位ボーナス込みで両方保存済み(P2 +1,088、P1 +1,853)。
- 生き残らせるため HP を20秒ごとに満タンへ戻した(`-netAutoCondHpAt`。試験だけの操作)。
- 残り 60/30/10秒の予告と TIME UP の画面を撮影(real12/shots)。

### 2-4 死神「5分」(vs_reaper5)と CO-OP 100km(coop_100k)
- VERSUS 5分: 300.9秒で死神が乱入(`forced by the VERSUS reaper time`)。HOST(P1)は大鎌で脱落(復活なし)。その後、死神は JOIN を追い、HOST の判定で JOIN に1回命中。外れた13回は JOIN がカード選択中か無敵中(既存の規則)。JOIN は 515秒に脱落し、全員脱落で終了。順位表・MILE は2台で同じ。
- CO-OP 100km: P1 は死神で脱落、P2 は DOWN → 全員終了。前回(依頼E の coop2_100k)と同じ結果。

### 2-5 通信遅延がある時の JOIN の属性・状態異常(lag150)
CO-OP 2人・`-netLatency 150 -netJitter 30`(両方)・JOIN が FLAME BLADE/FROST EDGE/WARD ORBIT/THUNDER STRIKE/TORNADO、6分。
| | 静かなダメージ | 行動の停止(冷気/凍結/雷) | 押し |
|---|---|---|---|
| JOIN が送った数 | 70(631ダメージ) | 42 | 5 |
| HOST が掛けた数 | 20(190ダメージ) | 27 | 1 |
HOST の「掛けた 48 + 対象が既に無い 69 + 倒れた人から 0 = 117」で、JOIN の送った 117 と一致(失われた要求・二重に掛かった要求なし)。
捨てられた要求は全件、HOST で既に倒されていた敵あて(記録の照合で 156/156)。遅延の分だけ「倒した後に届く継続ダメージ」が増えるだけで、生きている敵への効果は届いている(遅延なしの前回は対象無し 20%、今回 59%)。

### 2-6 HOST での二重処理が無いこと(コードの確認+2-5 の数の一致)
- HOST が JOIN の命中を受ける経路(`NetApplyRemoteHit → ProcessHit`)は、HOST 自身のカード判定(ElementSystem/CardProcs の `OnPlayerHit`)を通らない。JOIN のカードは JOIN の端末で1回だけ判定され、結果だけが届く。
- 同じ要求(hitSeq)は HOST が1回しか受けない(重複は `duplicate hitSeq` で捨てる。今回 0件)。

### 2-7 旧版と新版の互換(proto)
旧版の HOST(`-lanProtocol 20` = APK 462 と同じ版)+ 新版の JOIN(21):
- 一覧に `v20 VERSION MISMATCH`、参加不可(joinable=False)。
- 無理に参加させても HOST が `Rejected … 'OMM-NET-21' != 'OMM-NET-20'` で断り、JOIN は `Join failed (VERSION MISMATCH)`。
ONLINE も同じ版の比べ方(OnlineServices.Room.VersionOk)。

### 2-8 製品版のコンパイル・APK
- ReleaseCompileCheck.Run: 成功(エラー 0)。
- APK 463: ビルド成功。エミュレーターで APK 462 の上に入り、既存の保存のまま起動(`Existing schema 3->3`、ゲームの例外 0)。控え 2ndAction_463_20261203-1209.apk。

## 3. 見つけた点(今回は直していない・判断待ち)
1. **長い VERSUS で、RESULT の大きな「距離」と順位表の距離が違う**(以前から。12-02 の記録でも同じ)。順位表・TIME UP は実際の位置の距離、画面左上と RESULT の大きな距離は「マルチのボス戦の区間を除いた距離」(2026-11-27 から)。ボス戦が入ると差が出る(12分の試験で 9,000m と 9,767m)。順位はどちらで決めるのがよいか、表示をそろえるか、ご判断ください。
2. **縦画面で幅の狭い画面(短辺 720px 未満)では、部屋の画面の右端が切れる**(以前から。CO-OP も同じ)。小窓は「短辺÷720」で拡大するため、1080×2400 など普通のスマホでは横画面と同じ幅(640)になり切れない(横 1280×720 で切れないことを確認)。古い小さな端末向けに直すかはご判断ください。
3. VERSUS で、カード選択中の人に死神の大鎌が当たらない(既存の規則)。死神が長く追い続けることがあるが、今は12分で必ず終わる。

## 4. 記録
key_shots/ に主な画面(ロビー・TIME LIMIT・TIME UP・RESULT の横/縦、12分の TIME UP)。各フォルダの summary.txt(lobby/ と proto/ は記録の要約)。走行の記録(*.log)・保存・全画像は PC のこのフォルダにだけ置いた(大きいため Git に入れない)。
