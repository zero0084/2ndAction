# 依頼J 第2弾 報告(2026-12-04・アイリーン)

確認の段階を分けて書きます。
- **自動試験合格**: Windows の開発版で、仕様の値と実測を比べた結果です。
- **PC 上の複数クライアントで確認**: 同じ PC で HOST と JOIN の 2 プロセスを動かした結果です。
- **Android 実機**: 未確認です。

カードの数・レア度・バランスは何も変えていません。production / Google Play / UGS も触っていません。

PASS の数を増やすことは目的にしていません。コードの値やカードの文と一致したことを理由に PASS にした行はありません。

## 0. まとめ

| 区分 | 第1弾 | 第2弾の後 |
|---|---|---|
| ソロ 600 行 | PASS 288 / NOT TESTED 111 / BLOCKED 201 | **PASS 323 / PARTIAL 25 / NOT CONFIRMED 1 / NOT TESTED 50 / BLOCKED 201** |
| マルチ HOST/JOIN 600 行 | 600 行一致 | 一致は変わらず。**中身を分けると、両端末で効果を確認 268 / 片方だけ確認 14 / 数値の一致だけ 312 / 証拠なし 6**(§2) |
| FINAL EVOLUTION 200 枚 | 200 枚 60 秒 | 変わらず(今回は FE に触れていません) |
| 説明の数 | 食い違い 2 枚(5 行) | **直しました**: INFERNO・EXP CONVERTER。追加で TORNADO の Lv6 も直しました(§4) |
| 説明の不足 | — | **足しました**: ULTIMATE の強化の中身、ADRENALINE / BERSERK DRIVE の HP25%以下、SONIC BLADE の飛距離(29 言語の訳はエステルの確認後に反映) |
| BLOCKED 70 枚 | 仕様に数が無い | 暫定仕様として凍結しました。**確認済み 20 枚 / 正式承認待ち 50 枚**(§5) |
| マルチの「世界の値」カード 11 枚 | — | **JOIN が持つと報酬だけ増え、HOST が持つとリスクだけが全員にかかる**。修正案 A/B/C はマスターの判断待ち(§2) |

- ソロの PASS は 288 から 323 に増えました(+35)。増えた分はすべて、第1弾で NOT TESTED だった行です。効果の条件を実際に作って測りました。
- 動作の FAIL は今回も 0 件です。
- 重大な不具合は見つからなかったので、ゲームの動きを変える修正はしていません。

## 1. ソロ(自動試験合格の範囲)

判定は `gen/judge2.py`、結果は `judged2.tsv` です。期待値は仕様から取りました。

第1弾で NOT TESTED だった 111 行の行き先は `not_tested_round2.tsv` です。

| 第1弾 NOT TESTED 111 行 | 行数 |
|---|---|
| PASS | 35 |
| PARTIAL(一部の項目だけ測れた) | 25 |
| NOT CONFIRMED(測ったが発動を確認できない) | 1 |
| NOT TESTED のまま(理由つき) | 50 |

試験の種類は 4 つです。すべて `QaSweep.CardsJ2.cs` で、`-qaCardJ -cjOnly B|Y|Z|K` で動かします。開発版専用です。
- **B**: 本物のボス(オオカミ)
- **Y**: PAY(実際に連続ヒット・撃破・走行・生存を起こす)
- **Z**: 体の値(攻撃判定の幅、ジャンプ、HP、被弾、回復)
- **K**: 条件つきの効果

### 1.1 PASS になったもの(優先の順)

- **ボス戦**
  - BOSS KILLER: 1 撃 22/28/31(基準 20)
  - BOSS CHALLENGE: ボス HP ×1.10/1.50/1.90、MILE ×1.4/3.0/4.6
  - BOSS PAY: ×1.12/1.6/2.08
  - BOSS TRAINING: ボスの EXP +15/75/135%
- **PAY(Lv1)**: COMBO / HUNT / ROAD / SURVIVAL PAY。払う回数と 1 回の量が仕様どおりでした。
- **被弾と回復**
  - HEART UP: 6/10/14 ハート
  - PHOENIX: 復活後 1/3/5 ハート。無敵は約 2 秒でした。
  - OVERHEAL: 回復 +1/+3。満タンで溢れた分は Shield になります。
  - GLACIER GUARD: Shield が戻る間隔 21.1/15.6/12.7 秒(仕様 19/15/11 より短くならない)
  - REVENGE ARMOR: 3.02/4.02/5.02 秒、攻撃 ×1.2/1.3/1.4
  - HEAVY ARMOR Lv5/9: 2 ハートの一撃が 1 ハートになる。ジャンプ力・最大 HP も合っています。
- **体の値**
  - JUMP POWER UP: 高さ 2.22/2.76/3.36m(基準 2.09m。ジャンプ力の 2 乗に合う)
  - JUMP COUNT UP: 3/7/11 回(PARTIAL。§1.2)
- **間隔と確率**: DOUBLE ATTACK の追加の 1 撃 2/39、6/39、7/38。確率の許す幅の中です。

### 1.2 PARTIAL(測れた項目は合格、残りは未測定)

| カード | 測れた | 測れなかった・理由 |
|---|---|---|
| BOSS RUSH | MILE ×1.5/3.5/5.5、もう 1 体の確率 0.09/0.41/0.74(2000 回)、10km の関門には出ない | 関門の本物の進行で 2 体目が出る所は見ていない |
| TREASURE HUNTER | ボス MILE ×1.1/1.5/1.9 | 宝の +30〜270%・距離 MILE は、宝を出す試験を作っていない |
| PANDEMONIUM | ボス HP ×1.9・ボス MILE ×6.4(追加の実測) | 他の項目は第1弾の PASS のまま |
| PHOENIX | 復活・ハート・無敵 | 使った後にランから外れて再び候補に出る所は見ていない |
| OVERHEAL Lv5 | +2 | Lv5 の +2 は仕様からの推定(3Lv ごと) |
| JUMP COUNT UP | 回数 | 空中ジャンプの初速の弱まり(-10%/回) |
| HEAVY ARMOR Lv1 | ジャンプ・HP | 試験の一撃が 2 ハートに届かず、軽減の条件を満たさなかった |
| ATTACK RANGE UP / LONG BLADE | 近接の判定の幅 ×1.15/1.27(RANGE Lv5/9)、×1.05/1.25/1.375(LONG) | 飛び道具の射程。RANGE Lv1 は基準と違う段の値で比べられなかった |
| COMBO EDGE | 10HIT 以上の 1 撃 21/24/27 | 1〜9HIT の途中の段 |
| PREDATOR Lv5/9 | ボスへの攻撃で回復が起きた(10 / 30 点) | 吸収の確率の割合 |

**NOT CONFIRMED**: PREDATOR Lv1。ボスへ 90 撃しても回復 0 点でした。確率が低く、回数が足りません。FAIL ではなく、未確認として残しました。

### 1.3 BLOCKED のまま(仕様に数が無い)

第2弾で実測はしましたが、BLOCKED のままにしたものです。

- **PAY の Lv5/9**: 仕様には Lv1 の値しかありません。実測は次のとおりです。
  - COMBO / HUNT / SURVIVAL PAY: 1/5/9 MILE
  - ROAD PAY: 2/10/18 MILE(1km ごと)
- **TRAINING の 4 枚**: 仕様に数がありません。実測は EXP 20/30/100/30 × Lv で、COMBO TRAINING Lv9 は 180 でした。
  - 第1弾のレビューで「Lv9 の実測 +165」と書いた件は、今回の測り直しで 180(文どおり)と分かりました。
- **HIGH STAKES**: 仕様に数がありません。実測は次のとおりです。
  - ボス MILE ×1.35/2.75/4.15
  - ボス EXP +15/75/135%
  - ボスからの 1 ハートの被弾が平均 1.09/1.56/1.905 ハート(200 回の平均)

### 1.4 NOT TESTED のまま(50 行、21 枚)

理由は 1 行ずつ `not_tested_round2.tsv` に書きました。

- **新しい試験を作れなかったもの**
  - PIERCING BLADE: 1 発が何体に当たるか
  - MOMENTUM: Lv1/5 の速さを変える測定。V3 の 125/175km/h の実測はあります。
  - AIR DOMINION / AIR STRIKE / LAUNCH MASTER: 空中の敵・打ち上げ中の敵
  - HUNTER: 前進・後退の伸びの比べ方が決まっていない
  - BLOOD ARMOR: 満タンでの吸収
  - ELEMENTAL CHAOS: 属性の組み合わせ
  - ONE MORE CHANCE: 本物の BREAK 中の 1 撃
- **マップ専用で Lv9 は第1弾で確認済み、Lv1/5 が未測定のもの**: SONIC EDGE、SKY BREAKER、OVERFLOW WARD、IRON HEART、FINAL DRIVE、ENDLESS GROWTH、ELEMENTAL FOCUS、DIVE BOOST、BREAK FEAST、BREAK DOMINION、AIR COMBO、LAST GAMBLE

## 2. HOST / JOIN(PC 上の複数クライアントで確認)

### 2.1 600 行の分け直し

`gen/mpclass.py` → `mp_effect_class.tsv` です。「数値が一致した」ことと「カードの効果が実際に起きた」ことを分けて数え直しました。

| 分類 | 行 | 意味 |
|---|---|---|
| A | 268 | HOST と JOIN の両方で、カードの効果そのものを確認(1 撃のダメージ・発動の回数・被弾・撃破の報酬が、カードなしと違った) |
| B | 14 | 片方の端末だけで確認 |
| C | 312 | **数値の一致だけ**。能力値は両方に入ったが、試験の中で効果が起きた証拠は無い |
| D | 6 | 証拠なし |

- 第1弾の「600 行一致」は、**HOST と JOIN で同じ値になった** という意味です。効果が起きたことの確認は、A の 268 行だけです。
- 撃破の MILE は ±1 ぶれます(端数の繰り越しと協力の分け前)。そのため差が 2 以上の時だけ、報酬のカードの証拠にしました。
- マルチの試験は出現を止めて、固定の HP のダミーで測っています。**出現率・敵 HP などの「世界の値」は、600 行では一度も働いていません。**

### 2.2 出現率などの「世界の値」カード 11 枚(項目7)

詳しくは `06_mp_world_cards.md` です。実測は Lv9 で、片方の端末だけにカードを持たせました。ログの抜き出しは `run/mp_side_*/cjworld_*.txt` です。

- **出現と敵の強さは HOST のカードだけで決まります。** 出現の決定が HOST だけなのは、コードが意図した作りです。
  - ただし JOIN が持った時の扱いは、コードのコメントで「仕様の確認待ち」のまま(`EncounterDirector.cs:111`)で、未対応です。
- **JOIN が持つ**と、敵は 1 倍のままで、報酬だけ増えます。例: HELL MODE で撃破 1 体の MILE が 5 → 27。
- **HOST が持つ**と、硬い・多い敵に全員が当たりますが、報酬が増えるのは HOST だけです。JOIN は 5 のままでした。
- 修正案です(実装はしていません)。

  | 案 | 中身 | 規模 |
  |---|---|---|
  | A | マルチでは効かないカードにする(SoloOnly) | 小。アイリーンのおすすめ |
  | B | HOST が全員のカードの値を合算して、世界を決める | 中。仕様を決める必要がある |
  | C | 世界の値が実際に働いている時だけ報酬を付ける | 小〜中 |

## 3. FINAL EVOLUTION

今回は FE の試験を追加していません。第1弾の結果(全 200 枚が 60 秒、マルチでは候補に出ない)のままです。

今回の変更は説明文だけで、FE の動きには触れていません。

## 4. 説明の正しさ

数・効き方は変えていません。説明の文だけを、実際の動きに合わせました。生成されたカードの文(`catalog2/cards.tsv`)で確認しました。

| カード | 直したこと | 確認した文 |
|---|---|---|
| INFERNO | 説明も実際と同じ丸め方(RoundToInt)にした | 延焼の威力 Lv1〜9 = 10/13/16/18/20/23/26/28/30(Lv1/5/9 = 10/20/30) |
| TORNADO | 同じ丸めの食い違いを追加で見つけた(Lv6 の説明 13、実際 12) | 6/8/9/10/11/12/14/15/16 |
| EXP CONVERTER | 獲得 EXP を、実際の効き(下限 25%)で表示 | Lv8/9「獲得EXP -75%(効果上限)」。本文「最低でも通常の25%」はそのまま |
| ULTIMATE | 強化の中身と Gauge の行を足した(既存の文は残した) | 「強化中 攻撃+10/15/20%・走行速度+6/9/12%・攻撃速度+8/12/15%」「Gauge蓄積量 ×1.00/1.16/1.32」 |
| ADRENALINE / BERSERK DRIVE | 「HP25%以下の攻撃速度」の行を足した | ADRENALINE Lv9 +42%、BERSERK DRIVE Lv9 +33% |
| SONIC BLADE | 基本の飛距離と、速い時の最大の飛距離を表示 | Lv1「飛距離3.2m(60km/h以下)〜8.2m(150km/h以上)」、Lv9 4.8〜9.8m |

新しい文言は 4 つです(ID 11420〜11423)。
- 日本語はエステルの確認を受けました。
- 29 言語の訳もエステルが付けました。訳の確認は `Tools/loc/collect54.py` で行いました(差し込みの印・かなの残り・Gauge・km/h・%)。その後、反映しています。
- 訳待ちの一覧(`LocPendingReview`)から外しました。
- 英語は `catalog2` の enName/lv9En で確認しました。例: 「Gauge gain ×1.32」「EXP Gain -75%(effect cap)」。

## 5. 正式な仕様の状態(BLOCKED 70 枚)

詳しくは `05_blocked_review.md`、1 枚 1 行の一覧は `provisional_spec.tsv` です。

- 今の値を **暫定的な仕様の候補** として凍結しました。判定は BLOCKED のままで、期待値の表にも入れていません。
- **暫定仕様(確認済み)20 枚**: 実測で効果が出ていて、不自然な点がありません。
- **正式承認待ち 50 枚**:
  - 30 枚は、値・文・似たカードとの整合に論点があります。
  - 20 枚は、論点は無いものの効果がまだ実測されていません。

マスターに決めていただきたいことです(重要な順)。

1. **ARCANE ARMOR** の「-70%」: 軽減の上限が 60% なので、実際は最大 -60% です。
2. **RETURN BLADE** の帰りの威力: 実測の合計が、文から読める値より小さいです。
3. **ARCANE LANTERN**: 命中が 0 発です。原因を調べてから承認するかどうか。
4. **SPLIT PACT** の分身の威力: Lv が上がると合計が減っています。
5. マルチで代償が掛からない報酬カード: **DANGER BOUNTY / CROSSROADS / SKY SIEGE**。
6. 契約の代償: **FAMILIAR PACT / LEAP PACT** は「ハート 1 つ封印」か「最大 HP -15%」か。
7. **VANGUARD CHARM**: 1 回だけ軽減するのか、2〜3 秒間軽減するのか。
8. **FOLLOW BLADE / GUIDING LIGHT** の間隔(0.45 秒 / 0.5 秒)が、自動発射の下限 0.6 秒より短いです。
9. **SIEGE PACT** の Lv1: 単体への量が減ります。
10. Lv の行で同じ効果が 2 回出るカードが 7 枚あります。

## 6. コードの変更

ゲームの動きは変えていません。表示と試験だけの変更です。

| ファイル | 中身 |
|---|---|
| `Cards/CardBehaviorText.cs` | INFERNO / TORNADO の丸め、SONIC BLADE の飛距離の行、ULTIMATE の強化の行 |
| `Data/CardVariant.cs` | EXP の下限の表示(効果上限)、HP25%以下の攻撃速度の行 |
| `Localization/LocPendingReview.cs` | 11420〜11423 を訳待ちから外した |
| `Resources/Localization/*.json`(30 言語) | 11420〜11423 を追加 |
| `Net/NetAutoTest.CardJ.cs` | 試験用。片方の端末だけにカードを持たせる `-netAutoCardJSide`、`CJWORLD` の記録 |
| `QaSweep.CardsJ.cs` / `QaSweep.CardsJ2.cs`(新) | 試験用。開発版だけでコンパイルされます(`#if UNITY_EDITOR \|\| DEVELOPMENT_BUILD`) |

確認したこと:
- ReleaseCompileCheck.Run 成功(`Docs/Multi_2026-12-03/I/rcc_j2.log`、66 アセンブリ)
- 開発版の Windows ビルド成功
- カードの一覧の書き出し(`catalog2/`)

## 7. 触っていないもの

- Android 実機は未確認です。
- Google Play、production、UGS は触っていません。
- 本物のセーブは触っていません。試験はすべて `-fileSave` の別フォルダで行いました。

## 8. ファイル

| ファイル | 中身 |
|---|---|
| `judged2.tsv` / `gen/judge2.py` | 第2弾の判定 |
| `not_tested_round2.tsv` / `gen/nt2.py` | 第1弾の NOT TESTED 111 行の行き先 |
| `mp_effect_class.tsv` / `gen/mpclass.py` | マルチ 600 行の分け直し |
| `06_mp_world_cards.md` | 世界の値のカード(項目7) |
| `05_blocked_review.md` / `provisional_spec.tsv` | BLOCKED 70 枚の暫定仕様 |
| `desc_quality.tsv` | 説明の評価(fix_2026-12-04 の列) |
| `catalog2/` | 直した後のカードの一覧 |
| `run/solo2_*/` | 第2弾のソロの実測(`*.tsv` と `qa_cardj.txt`) |
| `run/mp_side_*/cjworld_*.txt` | HOST/JOIN の世界の値の実測 |
