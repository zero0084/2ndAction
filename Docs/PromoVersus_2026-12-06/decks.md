# デッキ・キャラ・カード Lv の一覧(4人 VERSUS「4つの戦術、勝つのは誰だ！？」2026-12-06)

設定ファイル: `decks.json`(撮影で `-netAutoNatBuildFile` に渡したもの)。ゲームの数値やカードの性能は一切変えていません。

## 4人で共通の条件
- キャラ: 全員 **黒剣士(swordsman)**、キャラカードなし
- カード: デッキ 12 枚(ゲームのデッキ上限 12)、全カード **Lv9**(育成段階 9 = `-netAutoNatGrowth 9`)、熟練(Mastery)なし
- 操作: 全員 同じ自動操作(`-netAutoNatural 1`、プロフィール1: 反応 0.12 秒・カードは常に左端を選ぶ)。無敵/HP補充/ワープ/強制撃破なし
- 補助(自動ジャンプ・攻撃の補助): ゲームの既定(ON)のまま 4 人とも同じ
- ステージ: 荒野街道(wasteland_road)、VERSUS 4人、死神の乱入 5 分(部屋のルール)、制限時間 12 分(現行の正式ルール)
- 200 枚の中から選び、4 人とも `Docs/Cards200_Verify_2026-12-05/mp_effect_class.tsv` で D(マルチで効かない)に当たるカードは無し
- 4P の WORLD EFFECT は世界全体(4P 自身も含む)にかかる。除外した世界カード: boss_challenge / sky_siege / crossroads(12枚の枠に入らないため)

## 各デッキのねらい
- **1P スピード特化 ⚡ 「速さで勝つ！」**: 移動速度・ジャンプ・高速時の攻撃強化で、とにかく前へ
- **2P 攻撃特化 ⚔️ 「倒して進む！」**: 攻撃力・攻撃速度・追加攻撃で、前の敵を素早く倒して止まらない
- **3P 防御特化 🛡️ 「耐えて生き残る！」**: 最大HP・シールド・回復・復活で、被弾しても脱落しない
- **4P 世界干渉特化 🌐 「世界ごと変える！」**: WORLD EFFECT(世界共有カード)12枚で、全員の世界の敵を増やし・強くする

## カード(表示名 / id / 分類 / Lv9 の効果)
### 1P スピード特化(vs_speed)

| カード | id | 分類 | Lv9 の効果 |
|---|---|---|---|
| SPEED UP | `speed_up` | Movement | 移動速度 +27% |
| CLOSE CALL | `close_call` | Movement | 移動速度 +18% / 被弾後の無敵(秒) +0.45 |
| DIVE BOOST | `dive_boost` | Movement | 急降下の着地の後2.5秒 移動速度+26%・攻撃+39% |
| OVERDRIVE | `overdrive` | Movement | OVERDRIVE中の攻撃 +27% / OVERDRIVE中の攻撃速度 +18% / 移動速度 +18% / 115km/h以上を維持 → OVERDRIVE発動まで1.8秒 |
| MOMENTUM | `momentum` | Movement | 150km/hでの攻撃 +36% |
| SONIC EDGE | `sonic_edge` | Attack | 130km/h以上で攻撃+47%・BREAKの溜まり+42% |
| JUMP POWER UP | `jump_power_up` | Movement | ジャンプ力 +27% |
| JUMP COUNT UP | `jump_count_up` | Movement | ジャンプ回数 +9 |
| SKY RUNNER | `sky_runner` | Movement | 空中での攻撃力 +27% / ジャンプ力 +18% |
| AEGIS WINGS | `aegis_wings` | Movement | 空中ジャンプ+1・離陸後の最初の空中の被弾-60% / ジャンプ回数 +1 |
| SEEKER WINGS | `seeker_wings` | Movement | 空中ジャンプ+1・空中の主攻撃で追尾魔法 威力12 / ジャンプ回数 +1 |
| LANDING WINGS | `landing_wings` | Movement | 空中ジャンプ+1・空中で当てて着地 → 次の地上の主攻撃のBREAK+50% / ジャンプ回数 +1 |
### 2P 攻撃特化(vs_attack)

| カード | id | 分類 | Lv9 の効果 |
|---|---|---|---|
| ATTACK UP | `attack_up` | Attack | 攻撃力 +80% |
| ATTACK SPEED UP | `attack_speed_up` | Attack | 攻撃速度 +27% |
| DOUBLE ATTACK | `double_attack` | Attack | 追加攻撃の確率 +27% |
| RAPID EDGE | `rapid_edge` | Attack | 前攻撃・後攻撃の速度 +45% |
| SONIC BLADE | `sonic_blade` | Attack | 飛ぶ斬撃 威力10・基本飛距離4.8m(速度で延長) |
| COMBO MASTER | `combo_master` | Attack | 連続攻撃の締めの衝撃 威力24・幅3.1m |
| CHAIN EXPLOSION | `chain_explosion` | Attack | 撃破時の爆発 威力19・半径2.3m(連鎖は3段まで) |
| PIERCING BLADE | `piercing_blade` | Attack | 近接: 後方4体へ追加攻撃 威力14 / 飛び道具 貫通+3 |
| SHOCKWAVE | `shockwave` | Attack | 衝撃波 威力11・幅2.9m(飛び道具は半径1.7m) |
| BOSS KILLER | `boss_killer` | Attack | ボスへの攻撃 +72% |
| MOB KILLER | `mob_killer` | Attack | 雑魚への攻撃力 +45% / 敵撃破・BONUSのMILE +90% |
| LONG BLADE | `long_blade` | Attack | 攻撃範囲 +45% |
### 3P 防御特化(vs_defense)

| カード | id | 分類 | Lv9 の効果 |
|---|---|---|---|
| HEART UP | `heart_up` | Defense | 最大HP(ハート) +9 |
| SHIELD | `shield` | Defense | Shieldの最大数 +3 / Shield回復の短縮(秒) +13.5 |
| VAMPIRE | `vampire` | Heal | 命中時の吸収 +5% / 吸収確率 +40% |
| PREDATOR | `predator` | Heal | 吸収確率 +36% / ボス命中時にも撃破時の1/4の確率で回復・ボスへの命中による吸収量2倍 |
| IRON WILL | `iron_will` | Defense | 満HPの攻撃 +45% / 最大HP(ハート) +3 |
| SECOND WIND | `second_wind` | Heal | 被弾でHP30%以下 → ハート3回復・再発動まで6,000m |
| OVERHEAL | `overheal` | Heal | 回復量(ハート) +3 / 満タンで溢れた回復は Shield 1つに(最大数+1まで) |
| PHOENIX | `phoenix` | Heal | 復活時のHP ハート5(2秒無敵) |
| LAST CHANCE | `last_chance` | Defense | 被弾でハート1つ以下 → 無敵2.35秒 |
| PERFECT GUARD | `perfect_guard` | Defense | Shield で防いだ後の無敵 1.3秒 / このカードだけでも Shield を1つ持てる |
| HEAVY ARMOR | `heavy_armor` | Risk | 最大HP(ハート) +5 / ハート2つ以上の被弾をハート1つ分軽く / ジャンプ力 -27% |
| LAST BASTION | `last_bastion` | Defense | HP30%以下で一時シールド3枚(8秒)・再発動まで60秒 |
### 4P 世界干渉特化(vs_world)

| カード | id | 分類 | Lv9 の効果 |
|---|---|---|---|
| GREED | `greed` | Risk | 移動速度 +36% / 敵の出現頻度 +72% |
| NO TURNING BACK | `no_turning_back` | Risk | 移動速度 +45% / 敵の出現頻度 +90% |
| MORE ENEMIES | `more_enemies` | Risk | 敵の出現頻度 +90% / 敵撃破・BONUSのMILE +27% |
| TOUGH ENEMIES | `tough_enemies` | Risk | 敵HP +135% / 敵撃破・BONUSのMILE +135% / 敵撃破EXP +45% |
| FAST ENEMIES | `fast_enemies` | Risk | 敵の行動速度 +36% / 敵撃破・BONUSのMILE +135% / 敵撃破EXP +45% |
| MONSTER RUSH | `monster_rush` | Risk | 敵の出現頻度 +90% / 獲得EXP +135% |
| ELITE ENEMIES | `elite_enemies` | Risk | 精鋭の出現率 +36% / 敵撃破・BONUSのMILE +270% |
| HORDE | `horde` | Risk | 敵の出現頻度 +135% / 敵撃破・BONUSのMILE +45% / 敵撃破EXP +45% |
| HELL MODE | `hell_mode` | Risk | 敵撃破・BONUSのMILE +450% / 敵HP +108% / 敵の行動速度 +36% / 敵の出現頻度 +72% / ボス撃破MILE +270% |
| PANDEMONIUM | `pandemonium` | Risk | 敵撃破・BONUSのMILE +540% / ボス撃破MILE +540% / 敵HP +135% / 敵の行動速度 +45% / 敵の出現頻度 +108% / ボスHP +90% / 精鋭の出現率 +18% |
| BOSS RUSH | `boss_rush` | Risk | ボス撃破MILE +450% / ボスがもう1体加わる確率 72% |
| DANGER BOUNTY | `danger_bounty` | Risk | 雑魚が高火力敵になる確率 +27% / 敵撃破・BONUSのMILE +135% / 敵撃破EXP +90% |
