# 依頼K 下調べ(コードの読み取りのみ・2026-12-05)

## 今ある物
- 膜: Cards/Weapons/ShieldFx.cs が既に青い泡(通常)/金の泡(一時)を自分だけに描く。展開/防御/割れ/回復を数の差で検出。濃さは GameSettings.AuraIntensity/GlowIntensity
- HP 欄に「Shield N」(GameManager.cs:5551)。血の盾は MapCardsHud のしずく
- 軽減(CardDefense.MulFor)は小さな輪(CardDefense.cs:60)= 完全防御と別の見た目は既にある

## 状態の出どころ(本物の状態)
- 通常 Shield: pc.ShieldCharges / ShieldCapacity / ShieldRechargeProgress(0〜1)
- 一時: TempShieldCountOf(LastBastion|Overflow)(枚ごとの残りは非公開)
- 完全に消すもの: BLOOD ARMOR(gm.BloodShieldHearts)/ FE VAMPIRE BloodShield / COMBO BLOOD AEGIS(CardProcs.BloodAegisCharges)
- 軽減だけ: ARCANE ARMOR(CardWeapons.ArmorCharged、溜まり途中・3秒の待ちは非公開)/ AEGIS WINGS / VANGUARD / HEAVY / REVENGE
- 復活の順: ONE MORE → FE 緊急 → PHOENIX
  - PHOENIX: PhoenixCharges>0 / 使用済み PhoenixConsumedCount>0
  - FE 緊急: FinalEvolution.PhoenixTokenReady + Remaining("phoenix")
  - ONE MORE CHANCE: Lv>0 && !OneMoreChanceUsed / 発動中 pc.OneMoreActive(10 秒)。**マルチでは効かない(SoloOnly)**
  - LAST CHANCE: LastChanceArmed(再装填は HP>1 ハート かつ 20 秒)
  - SECOND WIND: MaxDistance >= SecondWindReadyDistance(全長 = max(1000, 10000−500×(Lv−1)) m)
  - SECOND RISE: SecondRiseUsed(1 ランに 1 回)/ 発動中 SecondRiseActive
  - LAST BASTION / REVENGE: 待ちの時刻は非公開
- CONTINUE: PHOENIX 消費・SECOND WIND の距離・LAST CHANCE・SECOND RISE・ONE MORE・FE は保存。Shield は満タンへ、一時/血の盾/ARCANE は空
- マルチ: 他の端末へ届くのは NetPlayer.CardStateVar(無敵・Shield の有無・PHOENIX の回復量)と DefenseVar だけ。数は届かない

## RunBuildHud の空き
- 枠の下辺の中央(COMBO の点と Lv の間)= 進み具合の細い棒
- デッキカードの左上の内側 = 小さな印
- 使用中: 右下 Lv / 左下 COMBO の点 / 外周 FE 金枠 / 右上の外 FE 印 / 上中央の外 FE 残り時間
- HudPrefs.Mode Standard/Simple/Hidden/Custom。シンプルと非表示ではカード欄が出ない(Shield/復活用の Item はまだ無い)

## 使える絵
- Resources/Effects/flamefeather.png(羽根)・Resources/UI/GachaSkin/feather.png・Resources/UI/Combo/blood_aegis.png・ring/orb・SpriteGlow/SpriteAdd
- カードの絵 Art/Icons/CardIcons/{shield,phoenix,one_more_chance,…}.png
- 砂時計の専用の絵は無い(作る必要)
