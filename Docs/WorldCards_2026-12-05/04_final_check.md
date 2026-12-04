# 世界共有カード 最終確認(FINAL EVOLUTION とマルチ / 第2段階の ONLINE)

2026-12-05 / 通信の版 OMM-NET-25(変更なし)。マスターの方針: マルチでは FINAL EVOLUTION を候補に出さない(正式仕様)。世界共有の FE 増幅・新しい FE 同期は入れない。

確認の段階: **自動試験合格** / **PC上の複数クライアントで確認** / **Android実機で確認(未確認)**

## 1. 見つけた問題と最小の修正

| | 内容 | 修正 |
|---|---|---|
| 問題 | マルチでも Lv9 から 5,000m 走ると FE が **READY** になっていた → ラン中のカード一覧に金の枠の脈動と ★、READY の音。選べないのに選べるように見えた(確認 3) | `FinalEvolution.Update`: 候補に出せない時(`OffersAllowed` = false = マルチ)は READY にしない。資格(Eligible)は元から何も表示しない |
| 守り | LEVEL UP の選択の処理が `fe|<能力>` を受け取ると、候補の経路を通っていなくても発動する作りだった(通常は候補が 0 なので届かない) | `FinalEvolution.ActivateFromChoice`: マルチなら発動しない。GameManager はこれを呼ぶ |

- 変更は `Cards/FinalEvolution.cs`(上の 2 点 + 試験用の `DebugAgeEligibility`、開発版のみ)と `GameManager.cs`(1 行)だけ。ソロの動きは変えていない
- 新しい FE の同期は入れていない。マルチの FE を将来解禁する時は、個人の能力の同期を含めて別途設計

## 2. 確認 1〜5 の結果

| 確認 | 方法 | 結果 | 段階 |
|---|---|---|---|
| 1 CO-OP・VERSUS で FE が候補に出ない | 全端末で Lv9(本物の取得と同じ口)→ 資格から 6,000m 走ったことにする → 本物の3択の組み立て(`ComposeChoice`、LEVEL UP/ボス報酬と共通)に通常の候補を渡す | CO-OP 2人・VERSUS 2人・ONLINE 3人の全 7 端末で 候補 0・3択の中の FE 0・`OffersAllowed=False` | 自動試験合格・PC複数 |
| 2 別の経路から発動しない | (a) 選択の処理へ直接 `fe|attack_up` / `fe|phoenix` を渡す → 発動しない(全 7 端末)。(b) コードの調査: `Activate` を呼ぶのは選択の処理と開発用(DEBUG パネル・終盤ワープ・自動試験)だけで、開発用はすべて `#if UNITY_EDITOR || DEVELOPMENT_BUILD`。PHOENIX の緊急復活は FE が ACTIVE の時だけ。マルチは中断データを書かないので CONTINUE から FE の状態が戻ることも無い | 発動 0・ACTIVE 0 | 自動試験合格・PC複数 + コード確認 |
| 3 READY の表示で誤解させない | 上の試験で 6,000m 後も段階は `Eligible`(READY にならない)→ 金の枠・★・READY の音・FE の残り時間の表示はどれも出ない(どれも READY/ACTIVE の時だけ描く) | HOST/JOIN とも Eligible のまま | 自動試験合格・PC複数 |
| 4 ソロの FE は全200枚で従来どおり | `-qaFe2`(全カードを本物の LEVEL UP の3択で 資格→5,000m→READY→候補→発動→効果→終了→READY→2回目→AWAKENED→保存→10回反復)、`-qaCards200 -c2Only E`、`-qaFinalEvo` | qaFe2: 200 枚 PASS・**fe2_cards.tsv が 12-02 の基準と全 200 行一致**。cards200 E: ALL PASSED。qaFinalEvo: ALL PASSED(ソロでは自然に READY になる) | 自動試験合格 |
| 5 世界共有カードの通常効果はマルチで合算 | 同じ試験で第1・第2段階の世界カードを混ぜ、独立の計算(`gen/wc_model.py`)と照合 | 下の表 | 自動試験合格・PC複数 |

- qaFinalEvo は以前の FE の長さ(`-feSeconds 0`)で書かれた試験。現在の 60 秒のままだと 3 件(長さ・終わる時刻の前提)が合わないのは試験の前提の違いで、`-feSeconds 0` では全件合格(`run4/solo_fe1_unified60` に参考として残す)

## 3. 第2段階の ONLINE(UGS **development** の Relay)

| 試験 | 内容 | 結果 | 段階 |
|---|---|---|---|
| wc_on2a | ONLINE 3人 CO-OP(Relay asia-northeast1・DTLS・版 25)。第2段階 4枚+TOUGH/HORDE を開始/選択中/改造申告で追加、DANGER 合算 Lv27 → 上限、撃破の報酬、出た後の敵の HP、FE | PASS 29 / FAIL 0。第2段階の危険の値 72/72 回(全端末)一致、例外 0 | 自動試験合格・PC複数(ONLINE) |
| wc_on2b | ONLINE 2人。BOSS RUSH を JOIN だけ → ボスの MILE 倍率 2.75 = (1+4.5)/2 を両方が受け取る(二重取りなし) | PASS 18 / FAIL 0 | 自動試験合格・PC複数(ONLINE) |
| wc_fec / wc_fev | LAN 2人 CO-OP / VERSUS(世界カード+FE) | PASS 12 / 12、FAIL 0 | 自動試験合格・PC複数 |

## 4. 製品版
- `ReleaseCompileCheck.Run`: exit 0・error 0(66 アセンブリ)
- 開発版(別製品名)の Windows ビルドで試験。保存は `-fileSave` だけ

## 5. Android実機で確認(未確認)
- 実機どうしの LAN / ONLINE で FE の READY 表示が出ないこと(PC と同じコード)
- 第1段階の報告の 6 の項目(WORLD EFFECT の表示のタップ・縦画面・長い言語)

## 6. 守ったこと
Google Play への提出、production、UGS 本番環境は変更していません。ONLINE は UGS development だけ。
