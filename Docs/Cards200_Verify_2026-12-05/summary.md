# 依頼J 集計(gen/summary.py が judged*.tsv から作る)

### ソロ(カード × Lv1/5/9 = 600 行)カテゴリ別
| 区分 | PASS | FAIL | NOT TESTED | BLOCKED | N/A | 計 |
|---|---|---|---|---|---|---|
| auto-attack | 17 | 0 | 6 | 58 | 0 | 81 |
| conditional | 52 | 0 | 35 | 21 | 0 | 108 |
| constant-stat | 50 | 0 | 15 | 4 | 0 | 69 |
| defense-heal-revive | 25 | 0 | 24 | 32 | 0 | 81 |
| element | 84 | 0 | 6 | 3 | 0 | 93 |
| map-rule | 3 | 0 | 6 | 0 | 0 | 9 |
| other | 3 | 0 | 0 | 39 | 0 | 42 |
| reward-economy | 54 | 0 | 19 | 44 | 0 | 117 |
| **計** | 288 | 0 | 111 | 201 | 0 | 600 |

### マルチ HOST/JOIN の一致(600 行)
| 区分 | PASS | FAIL | NOT TESTED | BLOCKED | N/A | 計 |
|---|---|---|---|---|---|---|
| HOST/JOIN | 600 | 0 | 0 | 0 | 0 | 600 |
| **計** | 600 | 0 | 0 | 0 | 0 | 600 |

### FINAL EVOLUTION(200 枚)
| 区分 | PASS | FAIL | NOT TESTED | BLOCKED | N/A | 計 |
|---|---|---|---|---|---|---|
| FE | 200 | 0 | 0 | 0 | 0 | 200 |
| **計** | 200 | 0 | 0 | 0 | 0 | 200 |

### 1 枚ごと(Lv1/5/9 のうち最も悪い判定)
| PASS | FAIL | NOT TESTED | BLOCKED | N/A |
|---|---|---|---|---|
| 90 | 0 | 44 | 66 | 0 |

### 重点カード(エステルの優先順)
| カード | Lv | 判定 | 実測と仕様 |
|---|---|---|---|
| EXP CONVERTER | 1 | PASS | OK 撃破EXP ×0.900(仕様 ×0.9、ソロ) / OK 撃破MILE ×1.300(仕様 ×1.3、端数込みの正確な値) |
| EXP CONVERTER | 5 | PASS | OK 撃破EXP ×0.500(仕様 ×0.5、ソロ) / OK 撃破MILE ×2.500(仕様 ×2.5、端数込みの正確な値) |
| EXP CONVERTER | 9 | PASS | OK 撃破EXP ×0.250(仕様 ×0.25、ソロ) / OK 撃破MILE ×3.700(仕様 ×3.7、端数込みの正確な値) |
| ULTIMATE | 1 | PASS | OK BUFF buffTotal=5(仕様 5) / OK BUFF atk_ratio=1.1(仕様 1.1) / OK BUFF kmh_ratio=1.06(仕様 1.06) / OK BUFF gauge_mul=1(仕様 1) / OK BUFF atkspd_mul=1.08(仕様 1.08) |
| ULTIMATE | 5 | PASS | OK BUFF buffTotal=8(仕様 8) / OK BUFF atk_ratio=1.15(仕様 1.15) / OK BUFF kmh_ratio=1.09(仕様 1.09) / OK BUFF gauge_mul=1.16(仕様 1.16) / OK BUFF atkspd_mul=1.12(仕様 1.12) |
| ULTIMATE | 9 | PASS | OK BUFF buffTotal=12(仕様 12) / OK BUFF atk_ratio=1.2(仕様 1.2) / OK BUFF kmh_ratio=1.12(仕様 1.12) / OK BUFF gauge_mul=1.32(仕様 1.32) / OK BUFF atkspd_mul=1.15(仕様 1.15) |
| BERSERK DRIVE | 1 | PASS | OK HP40% 1撃 21(仕様 21.0 = ×1.05) / OK HP20% 1撃 22(仕様 22.0 = ×1.1) / OK HP100% 1撃 20(仕様 20.0 = ×1) / OK HP40% 攻撃速度 ×1.020(仕様 ×1.02、動作時間の倍率。回数 16/16) / OK HP20% 攻撃速度 ×1.040(仕様 ×1.04、動作時間の倍率。回数 16/15) |
| BERSERK DRIVE | 5 | PASS | OK HP40% 1撃 25(仕様 25.0 = ×1.25) / OK HP20% 1撃 29(仕様 28.8 = ×1.44) / OK HP100% 1撃 20(仕様 20.0 = ×1) / OK HP40% 攻撃速度 ×1.100(仕様 ×1.1、動作時間の倍率。回数 17/16) / OK HP20% 攻撃速度 ×1.200(仕様 ×1.2、動作時間の倍率。回数 18/15) |
| BERSERK DRIVE | 9 | PASS | OK HP40% 1撃 28(仕様 28.4 = ×1.42) / OK HP20% 1撃 32(仕様 32.0 = ×1.6) / OK HP100% 1撃 20(仕様 20.0 = ×1) / OK HP40% 攻撃速度 ×1.180(仕様 ×1.18、動作時間の倍率。回数 18/16) / OK HP20% 攻撃速度 ×1.330(仕様 ×1.33、動作時間の倍率。回数 19/15) |
| ADRENALINE | 1 | PASS | OK HP40% 攻撃速度 ×1.030(仕様 ×1.03、動作時間の倍率。回数 16/16) / OK HP20% 攻撃速度 ×1.060(仕様 ×1.06、動作時間の倍率。回数 16/15) / OK HP100% 攻撃速度 ×1.000(仕様 ×1、動作時間の倍率。回数 15/15) / OK HP20% 1撃 20(仕様 20.0 = ×1) |
| ADRENALINE | 5 | PASS | OK HP40% 攻撃速度 ×1.150(仕様 ×1.15、動作時間の倍率。回数 18/16) / OK HP20% 攻撃速度 ×1.300(仕様 ×1.3、動作時間の倍率。回数 19/15) / OK HP100% 攻撃速度 ×1.000(仕様 ×1、動作時間の倍率。回数 15/15) / OK HP20% 1撃 20(仕様 20.0 = ×1) |
| ADRENALINE | 9 | PASS | OK HP40% 攻撃速度 ×1.270(仕様 ×1.27、動作時間の倍率。回数 20/16) / OK HP20% 攻撃速度 ×1.420(仕様 ×1.42、動作時間の倍率。回数 21/15) / OK HP100% 攻撃速度 ×1.000(仕様 ×1、動作時間の倍率。回数 15/15) / OK HP20% 1撃 20(仕様 20.0 = ×1) |
| INFERNO | 1 | PASS | OK 発動 ElementSystem.BurnProcs=+2,ElementSystem.BurnProcs=+1(長い測定 79撃) / OK 延焼の段 2(仕様 2、並べた敵の倒れた数 3/7) / OK 延焼の1段目 10(仕様 10〜11、式 8+2.5×Lv の .5 は切り捨て側=表の値より 1 小さい)/ 中心が半径+0.35m の敵にも 10(体の端が円に入れば当たる) |
| INFERNO | 5 | PASS | OK 発動 ElementSystem.BurnProcs=+3 / OK 延焼の段 3(仕様 3、並べた敵の倒れた数 4/7) / OK 延焼の1段目 20(仕様 20〜21、式 8+2.5×Lv の .5 は切り捨て側=表の値より 1 小さい)/ 中心が半径+0.35m の敵にも 20(体の端が円に入れば当たる) |
| INFERNO | 9 | PASS | OK 発動 ElementSystem.BurnProcs=+2 / OK 延焼の段 4(仕様 4、並べた敵の倒れた数 5/7) / OK 延焼の1段目 30(仕様 30〜31、式 8+2.5×Lv の .5 は切り捨て側=表の値より 1 小さい)/ 中心が半径+0.35m の敵にも 30(体の端が円に入れば当たる) |
| SONIC BLADE | 1 | PASS | OK 発動 CardProcs.SonicSlashes=+10,CardProcs.SonicSlashes=+7 / OK 斬撃の最大到達 8.20m(仕様 8.2m)[100km/h:5.4 125km/h:6.8 150km/h:8.2 175km/h:8.2 200km/h:8.2] |
| SONIC BLADE | 5 | PASS | OK 発動 CardProcs.SonicSlashes=+10,CardProcs.SonicSlashes=+7 / OK 斬撃の最大到達 9.00m(仕様 9m)[100km/h:6.2 125km/h:7.6 150km/h:9.0 175km/h:9.0 200km/h:9.0] |
| SONIC BLADE | 9 | PASS | OK 発動 CardProcs.SonicSlashes=+10,CardProcs.SonicSlashes=+7 / OK 斬撃の最大到達 9.80m(仕様 9.8m)[100km/h:7.0 125km/h:8.4 150km/h:9.8 175km/h:9.8 200km/h:9.8] |

### FAIL の一覧
なし

### NOT TESTED の理由(行数)
- 56: 状態の値は仕様と照合(一致)、効果の条件を作る実測が無い
- 36: 判定規則なし(条件を作る実測が無い)
- 9: 一部の項目だけ実測(合格)。全項目の実測が済むまで PASS にしない(エステルの方針)
- 9: 状態の値は仕様と照合(—)、効果の条件を作る実測が無い
- 1: 未測定

