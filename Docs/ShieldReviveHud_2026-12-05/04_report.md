# 依頼K 守り・復活の状態表示 報告(2026-12-05 アイリーン)

確認の段階: **自動試験合格(PC 開発版)/ PC 上の複数クライアントで確認(LOCAL・ONLINE)/ Android 実機は未確認**

## 1. 作った物
| 場所 | 内容 | 状態の出どころ(本物の状態だけ) |
|---|---|---|
| キャラの周りの膜(ShieldFx) | 膜は 1 枚。色は**次に消費される完全防御**: 一時(金)→ 通常(青白)→ 血の盾(赤)。外周の点は最大 3 個(4 枚以上は +)。防いだ瞬間 0.15 秒の白い光、点は 0.25 秒で消える。0 枚で膜が消え割れる演出 | pc.ShieldCharges / TempShieldCount / BLOOD ARMOR・FE VAMPIRE・BLOOD AEGIS の数(消費順はコードで確認: 一時 → 通常 → 血) |
| 他の人の膜 | 届いている「Shield あり」だけで薄い膜+外周の輪。無敵(カード)は白い輝き。種類・枚数は届かないので出さない | NetPlayer.CardStateVar の bit |
| カード欄の印(RunBuildHud) | PHOENIX 赤金の炎の羽根 / ONE MORE CHANCE 金の砂時計 / LAST CHANCE ひび割れ盾 / SECOND WIND 風の渦 / SECOND RISE 上昇矢印 ほか、守りのカード 11 種 | SurvivalStatus(各カードの本物の残り・待ち時間・使用済み) |
| 状態 | 使える=明るく 2.4 秒周期で 75〜100% / 待ち=暗いカラー+進み具合の棒(数で測れる時だけ)/ 発動中=光+欄の金枠+残り時間の金の棒 / 使用済み=灰色+斜線+欄を暗く / マルチで効かない=灰色+✕ | |
| PHOENIX の FE 緊急復活 | 印の左上に小さな金の星(ソロだけ。✦ の字は字体に無く出なかったので、星の形を絵として描く) | FinalEvolution.PhoenixTokenReady |
| シンプル表示 | HP 欄の下に最大 3 つ(復活・致死回避を優先、発動中→使える→待ち、超過は +N)。Shield と血の盾は HP 欄に数があるので出さない。非表示では出さない。カスタムは既存の設定のまま | |

- 数値・発動条件・復活の順番・通信の中身は変えていない(読むだけ)。表示のための独自のタイマー/回数は持たない
- ONE MORE CHANCE はマルチでは効かない仕様(ソロ専用)→ マルチ中は灰色+✕(以前は Lv が 0 になって印が出なかった → 先に「マルチ」を判定)
- CONTINUE: 中断前と再開後で印と Shield の数が一致(試験 8)

## 2. 撮影(8 つの状態)
最終版: run/solo8/(横 1920×1080・縦 578×1026)、run/mp_coop_local5・mp_versus_online5/shots/(HOST と JOIN の画面)

| 依頼の状態 | 撮影(solo8 は land_/port_ の両方) |
|---|---|
| ① Shield 0/1/2/3 | 1_shield3 / 1_shield2 / 1_shield1 / 1_shield0 |
| ② 防御成功・再充填 | 2_block(白い光+点が消える)/ 2_recharged |
| ③ 一時の盾・血の盾 | 3_blood_temp_normal / 3_normal_blood / 3_blood / 3_blood_used / 3_arcane_only |
| ④ PHOENIX 前/発動/後 | 4_phoenix_before / 4_phoenix_fired / 4_phoenix_after / 4_phoenix_fe(FE 緊急復活の星) |
| ⑤ ONE MORE CHANCE 前/発動/後 | 5_omc_before / 5_omc_active(金の枠+金の棒)/ 5_omc_used |
| ⑥ 複数所持 | 6_multi_Standard / Simple / Hidden / Custom、6_second_wind_fired、6_second_rise_fired |
| ⑦ 縦横 × 通常/高速 | 7_speed100 / 500 / 900(land と port) |
| ⑧ HOST/JOIN の一致 | mp_*5/shots/shk_1_full・2_blocked・3_noShield・4_cardInvincible(HOST_P1 / JOIN_P2) |
| (追加)CONTINUE | 8_before_suspend / 8_after_continue |

review/: エステルに見せた一覧(第 2 回 sheet1〜2、第 3 回 v2_sheet1〜4)

## 3. エステルの確認
- 第 1 回(実装前): 02_estelle_design.md
- 第 2 回(実装後): 03_estelle_review1.md。「方向性は採用、見やすさの調整後に完了」→ 指摘 7 件をすべて反映(下)

| 指摘 | 対応 |
|---|---|
| 印が小さい | 0.36 → 0.47(1.3 倍)、黒い丸+明るい縁の下地 |
| 膜の色が白っぽい | 外周の色の彩度を上げた(通常 0.4/0.72/1、一時 1/0.72/0.12)、濃さ 0.45 → 0.62 |
| 膜がキャラの後ろにも残る | 展開/防御/割れの輪がその場に置かれ、走るキャラから取り残されていた → 膜の中心に付いていくように |
| 使用済みと待ちが同じ暗さ | 使用済みに斜線、待ちは暗いカラー(色相は残す) |
| ONE MORE CHANCE 発動中が分かりにくい | 残り時間の棒を金で太く |
| 再充填の棒が読めない | 太さ 0.12 → 0.18、青白く |
| シンプル表示の優先 | Shield/血の盾を除き、使用済み・無効を省略 |
| PHOENIX 使用後もカードが残る | カード欄は「取った物の一覧」で減らない既存の作り(カード自体は外れている = CardLevel 0)。灰色+斜線で使用済みと分かる |

- 第 3 回(最終): 05_estelle_review2.md。**「完了で良い」**。消費順は実際のコード(一時 → 通常 → 血)を優先する判断で了承。任意の候補 3 件(FE の星のコントラスト / 明るい背景での再充填の溝 / 明るい場面での他の人の無敵の輝き)はブロッカーではないので今回は触らない

## 4. 試験(build C = 開発版 Windows、-fileSave で本物の保存に触れない)
| 試験 | 結果 | 段階 |
|---|---|---|
| ソロ QaSweep -qaSurvHud(状態を作る→撮影→本物の状態と描いた物を照合。横/縦・HUD 4 種・100/500/900km/h・CONTINUE) | **63 合格 / 0 失敗 / 例外 0**(run/solo8) | 自動試験合格 |
| CO-OP LOCAL NetAutoTest -netAutoSurvHud | HOST・JOIN とも 4 場面で膜/点/他の人の膜・輝き/印が一致、ONE MORE CHANCE は両方 Disabled(run/mp_coop_local5) | PC 上の複数クライアントで確認 |
| VERSUS ONLINE(development 環境の Relay) | 同上(run/mp_versus_online5) | PC 上の複数クライアントで確認 |
| CO-OP ONLINE / VERSUS LOCAL | 同上(run/mp_coop_online2・mp_versus_local4、見た目調整の前の版。状態の受け渡しは変えていない) | PC 上の複数クライアントで確認 |
| 製品版のコンパイル(ReleaseCompileCheck) | 下の §6 | |

判定の例(HOST と JOIN の SHK 行): 1_full shield=3 film=Normal dots=3 remoteFilms=1 / 2_blocked dots=2 / 3_noShield shield:Waiting@0.46 / 4_cardInvincible remoteGlows=1(同じ時刻に両方で同じ値)

## 5. Android 実機で見てほしい所(未確認)
- 小さい画面での印の大きさ(特に縦画面)、明滅の速さ(2.4 秒周期)、900km/h での膜の見え方
- FE 緊急復活の金の星の見え方、明るい背景での再充填の溝、マルチで他の人の無敵の白い輝き(エステルの任意の 3 件)
