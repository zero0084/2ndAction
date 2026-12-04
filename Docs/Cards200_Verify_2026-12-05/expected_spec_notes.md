# Cards200 Verify — expected_spec notes (2026-12-05)

`expected_spec.tsv` は **仕様書・設計書だけ** から組み立てた 200 枚の期待値表。実装との突き合わせ用の「独立した答え」。

- 行数: 200(id は `Unity/2ndAction/Assets/Resources/Cards/*.asset` のファイル名と一致を検証済み)
- 列: id, name, rarity, map, category, spec_rule, exp_lv1, exp_lv5, exp_lv9, conditions, cooldown_or_cap, demerit, fe_spec, multiplayer_note, source, confidence
- confidence: **HIGH 94 / MED 35 / LOW 71 / NONE 0**
- category: reward-economy 39 / conditional 36 / element 31 / defense-heal-revive 27 / auto-attack 27 / constant-stat 23 / other 14 / map-rule 3
- map: 共通 49 / 荒野街道 42 / 自然洞窟 39 / 天空回廊 42 / 終焉ノ路 28

## 0. 使っていないもの(禁止ルール)

- ゲームのコード(`Unity/2ndAction/Assets/Scripts/**`)は一切読んでいない。
- 実装からの自動出力(`Docs/Cards200_2026-12-01/card_list_200.md`, `card_list_200.xlsx`, `catalog/cards.tsv`, `Docs/Cards_2026-11-06/catalog.*`, `Docs/CardExpansion_2026-10-31/catalog`, `Docs/CardCatalog_2026-10-30`)は **id・名前・マップの対応だけ** に使い、Lv の値や式には使っていない。
- `.asset` から読んだのは `cardName` / `rarity` / `sortOrder` / element の種類だけ(並び順と名前の照合用)。数値フィールドは読んでいない。
- `Docs/Cards_2026-11-06/qa/newcards_values.tsv` は QA の実装出力なので値に使っていない。

## 1. 出典ごとの使い方

| 略号 | ファイル | 使い方 |
|---|---|---|
| V3 | `Docs/CardBalanceV3_2026-10-04.md` | 99 枚の元の式。§1〜§8 の規則(Lv から毎回計算、A/C/速度/攻速/射程の枠ごとの曲線、EXP 枠の合算→曲線、ハートの封印、能力ごとの Lv9 上限)を基準にした。**§9-1「99枚の最終一覧」は黒剣士の実測値で純粋な仕様ではない**ため、照合用として使い、例外は PANDEMONIUM の Lv ごとの値だけ(→ MED)。 |
| EB | `Docs/ElementBalance_2026-10-30/report.md` §1 + `cards_before_after.md` | 属性 20 枚と吸血系の最新値。V3 より新しいので優先。Lv1/Lv9 だけが書かれていて式がないカードは、Lv5 を直線補間した(「直線補間」と明記、26 か所)→ MED。INFERNO / TORNADO / ABSOLUTE ZERO は式があるので計算値。cards_before_after は出力物の可能性があるが、再設計そのものの記録なので採用。 |
| CE | `Docs/CardExpansion_2026-10-31/report.md` §1 / `design.md` §2 | 拡張 12 枚。report §1 の「最終値」が design より優先。FE は ×1.8。 |
| NB | `Docs/Cards_2026-11-06/new_cards_art_brief.md`(効果欄)/ `request.md` §6-9 / `Docs/Report_2026-11-06.md` §4 | 共通 18 枚の唯一の仕様。Lv ごとの値が無いものが多い → LOW。 |
| MC2 | `Docs/Cards_2026-11-06/map_cards_v2.md` | マップカード 20 枚。Lv1/5/9 が明記 → HIGH。`map_cards_v1.md` は v2 に置き換えられたので不使用。 |
| C200 | `Docs/Cards200_2026-12-01/estelle/req01.txt` / `estelle/names01.tsv` / `REPORT.md` §2-3 / `VERIFY.md` | 新 50 枚。req01 は定性のみ。数値は STEEL CAGE(5/9/14、FE 17)と全体ルール(自動射撃の間隔は最短 0.6 秒、間隔短縮は合計 55% まで、防御軽減は合計 60% まで・最低 1 ダメージ)だけ。 |
| FE2 | `Unity/2ndAction/Docs/FinalEvolution2_2026-10-05.md` §6 | カードごとの FE(amplify / bonuses / 専用)。 |
| FE60 | `Docs/MapFinale_2026-10-24/report.md` §3 | FE の持続は全カード共通で実時間 60 秒。各行に「旧○秒」を併記。 |
| F12 | `Docs/Fix12_2026-10-28/card_hp_report.md` §4 | HP 上限 99。全回復は最大 HP が増えた時だけ(案A採用)。封印とハートの付与スケジュール。 |
| その他 | Rewards 第3弾 §3(ATTACK UP 曲線)/ Fix8(WANTED 賞金 60+30×Lv)/ Ultimate100・Ultimate2 / Multi_2026-12-02・12-03(H, I を含む) | 個別のカードとマルチの注記に使用。 |
| 不使用 | CardMastery / CardSystemFix / CardBalanceSurvey / CardMap `all_cards.md` | 古い、またはメタ育成の資料で値は無い。all_cards.md は分類表としてだけ参照。 |

マルチの注記は、V3 / EB 時点の制限 → Multi_2026-12-03(§3、H B1〜B8、I B7)での修正、という時間順で書いた。FE はどのカードもマルチでは無効。

## 2. LOW / NONE のカード

**NONE: 0 枚**(200 枚すべてに何らかの仕様記述がある)

**LOW: 71 枚** — 効果の内容はあるが、Lv ごとの数値または式が仕様にない。

- 新 50 枚のうち 49 枚(STEEL CAGE 以外。req01 は定性のみ。exp_lv1 には「数値の仕様なし(req01は定性のみ)」、Lv5/Lv9 には「未規定」と記載):
  follow_blade, break_seal, cruise_shot, crossfire, finish_mark, intercept_seal, crescent_gun, siege_pact, vanguard_charm, herd_splitter, combo_echo, pierce_tuning, guard_ring, shot_ward, ward_orbit, echo_crystal, bloodfrost, ground_anchor, impact_charm, sealed_armor, mirror_shield, crystal_moon, orbit_pact, guiding_light, wind_reader, familiar_pact, seeker_wings, range_mark, return_blade, star_rain, dive_ward, aegis_wings, tailwind, landing_wings, leap_pact, cruise_cast, arcane_lantern, focus_mark, split_pact, sword_array, shadow_spike, convergence, synergy_blade, deflect_pact, arcane_armor, retarget_seal, casting_pact, element_weave, recast
- 共通 18 枚のうち 16 枚(NB に Lv ごとの伸び方がない):
  combo_pay, hunt_pay, road_pay, survival_pay, combo_training, hunt_training, road_training, survival_training, danger_bounty, sky_siege, crossroads, high_stakes, chain_bounty, iron_marathon, trophy_hunt, horizon
- V3 のうち 6 枚(効果の説明はあるが Lv の式がない):
  shockwave, aerial_blade, counter, chain_explosion, combo_master, ground_breaker

**MED: 35 枚** — EB の Lv5 補間(属性・吸血系)、ATTACK UP の Lv5(Lv 係数の表が無い)、PIERCING BLADE の近接、PANDEMONIUM(実測表から)、BOSS PAY / BOSS TRAINING ほか。一覧は TSV の `confidence=MED` で抽出できる。

## 3. 仕様書どうしの食い違い(25 件)

「最新」は日付が新しい文書、または後の文書が前の文書を名指しで置き換えているもの。TSV には最新の側を書き、古い値は spec_rule か demerit 欄に「旧」と添えた。

1. **HEART UP の上限** 20 → **99**(Fix12 2026-10-28 が HP 上限を 99 に統一)。
2. **ATTACK UP**: V3 の +5%/Lv → **Lv9 で +80%** の曲線(Rewards 第3弾、10-11 に採用)。Lv5 は Lv 係数の表が無いので MED。
3. **IRON WILL のハート**: V3 の「3Lvごと」 → **Lv1/4/7**(Fix12 §4 の付与スケジュール)。
4. **GLASS CANNON / DEATH'S CONTRACT の封印**: Lv9 で 5 個(Fix12/V3 の規則) vs V3 §9-1 実測表の 4 個。実測表は仕様ではないため規則の側を採用。
5. **取るたびの隠れた全回復** → **最大 HP が増えた時だけ全回復**(Fix12 案A)。
6. **FE の持続時間**: カードごと(FE2) → **全カード 60 秒**(MapFinale 10-24)。AWAKENED の +10% も同時に廃止。
7. FE2 本文の HEART UP の記述は上限 20 のまま(FE2 は 10-05 で Fix12 より古い)→ 99 を採用。
8. **属性/吸血系の値の改定**: V3 → **EB 10-30**(VAMPIRE、BLOOD RUSH +8%、OVERHEAL、PREDATOR、属性の付与率など)。属性攻撃の分け前 0.75、雷の総ダメージ ×0.5、炎の重ねボーナス(雑魚 +50% / ボス +15%)も EB の値。
9. **TEMPEST** 55〜95% → **30〜54%**(EB)。
10. **JUDGMENT BOLT** ×2.75〜4.75 → **×2.2〜3.8**(EB)。
11. **VOLT SURGE** の間隔 0.4 秒 → **専用の間隔**(EB)。
12. **SHATTER STRIKE** のボス条件: design は 4 重ね、report は **3 重ね**(report の方が新しい)。
13. **GLACIER GUARD** の発動: 凍結のみ → **凍結 または 冷気 3 重ね**(EB report)。
14. **名前の変更**: OVERLOAD → VOLT SURGE、SKYBREAKER → UPDRAFT、MONO ELEMENT → ELEMENTAL FOCUS(EB/CE)。id はそのまま。
15. **ENDLESS GROWTH** ★4 → **★3**(CE report §1。asset も ★3)。
16. **STEEL CAGE**: req01 は「最大 HP −15%」、REPORT はハートの封印。威力は 8/11/14 → **5/9/14**、FE 17 は変更なし(REPORT が新しい)。
17. **FAMILIAR PACT / LEAP PACT の代償**: req01 は最大 HP −15%、REPORT は封印方式に統一したとも読め、どちらが正か確定しない。
18. **WANTED の賞金** 20+10×Lv → **60+30×Lv**(Fix8)。
19. **マルチで JOIN が受ける制限**(V3 §9-11、EB、C200 REPORT §7 の「JOIN には属性・追加攻撃・復活が乗らない」) → **Multi_2026-12-03**(§3、H B1〜B8、I B7)で JOIN も有効に修正。TSV の multiplayer_note は修正後を正とした。
20. **ULTIMATE** の前進量とボスへの割合: Ultimate100 → **Ultimate2** の値。
21. **EXP 系**: V3 の Lv ごとの生の値と、EXP 枠を合算して曲線(1:1 で +180% まで、+450% まで傾き 0.5、その先 0.2、下限 ×0.25)を通した実効値が違う。TSV にはそのカード 1 枚だけを持った場合の倍率を書いた(他の EXP カードと重ねた時の値は曲線で変わる)。
22. **TAILWIND の id**: v1 の未使用カードと新 50 枚の #34 が同じ id。新 50 枚の方を採用。
23. **レアリティ**: CardRarity_2026-10-09 の推奨(EXECUTIONER ★2→★1、LONG HAUL 3→2、MOMENTUM 4→3、COMBO MASTER 4→3)は **未適用**で、asset は旧レアリティのまま。HEART UP は rarity_table の ★1 に対して asset は ★3(Report_2026-11-06 の「HEART UP を★3へ」を採用)。TSV の rarity は asset の値。
24. **V3 §9-1 の最終一覧は黒剣士の実測**で、規則から計算した値と一部ずれる(4 も同じ原因)。規則の側を採用。
25. **PANDEMONIUM** は Lv ごとの値が実測表にしか無い → MED。

## 4. 仕様が無い・あいまいな主な点(実装と比べるときの注意)

1. 新 50 枚(49 枚)は Lv ごとの数値が無い。FOLLOW BLADE、GUARD RING、WARD ORBIT、SWORD ARRAY、ARCANE LANTERN など。全体の上限(0.6 秒 / 55% / 60%)だけが照合できる。
2. 共通の PAY / TRAINING 8 枚: 効果はあるが Lv で何が伸びるかの記述が無い。
3. 共通のリスク系・複合系 8 枚(DANGER BOUNTY、SKY SIEGE、CROSSROADS、HIGH STAKES、CHAIN BOUNTY、IRON MARATHON、TROPHY HUNT、HORIZON)も同様。
4. CHAIN EXPLOSION、SHOCKWAVE、AERIAL BLADE、COUNTER、COMBO MASTER、GROUND BREAKER は V3 に Lv の式が無い。
5. ATTACK UP の Lv5(Lv 係数の表が無い)。
6. PIERCING BLADE: 近接攻撃での扱いが不明確。
7. TORNADO の Lv5 のヒット数(仕様は「3〜5回」だけで、Lv との対応が書かれていない)。
8. OVERHEAL: EB は Lv1 +1 / Lv9 +3 ハートだけで、どの Lv で +2 になるかの記述が無い(V3 は Lv4-6 +1・Lv7-9 +2)。
9. FE: 以前は FE が無かった 38 枚(共通 18 + マップ 20)は、カードごとの FE の仕様が無い(「全カード 60 秒」だけ)。新 50 枚の FE は「Lv13 相当の amplify」という全体ルールだけ。
10. STEEL CAGE / FAMILIAR PACT / LEAP PACT の代償(最大 HP −15% か封印か)。

## 5. 作り方(再生成)

TSV は、スクラッチパッドの `gen/data_a.py`(V3 99 枚 + character_ultimate)、`gen/data_b.py`(CE 12 / NB 18 / MC2 20 / C200 50)、`gen/build.py` から作った。build.py は次を確認する。

- id が 200 個あり、重複が無く、asset のファイル名と一致する
- 各行が 16 列ある
- 値の中にタブや改行が無い

並びは asset の sortOrder の順。これらのスクリプトは一時的な作業ファイルで、プロジェクトには含めていない。
