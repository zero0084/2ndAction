# 依頼I Part3: 仕様かバグかの分類(コードの読み取り+一部は試験)

## 1. LAUNCH MASTER が HOST のカードの値を使う(C9)
- 中身: 打ち上げた敵が「落ちる時だけゆっくり」(MapCardRules.LaunchFallMul)は、敵の動きを計算している端末のカードの Lv を読む。
  マルチでは雑魚/ボスの動きは HOST が計算するので、JOIN が打ち上げた敵にも **HOST の LAUNCH MASTER の Lv** が掛かる(JOIN の Lv は使われない)。
  打ち上げた敵への攻撃の上乗せ(LaunchAttack)は攻撃した人の端末で計算されるので、本人の Lv が使われる(正しい)。
- 分類: **仕様上の制限(軽微)**。敵 1 体の落ちる速さは 1 つしか持てず、誰の値を使うかを決めていない。
  CO-OP では仲間の誰かが持っていれば全員の打ち上げに効く=チームの効果として自然。VERSUS では HOST だけが得をするが、
  影響は「落ちる速さ 10〜30% ゆっくり」(コンボの繋ぎやすさ)だけで、ダメージ・報酬・HP には関わらない。
- 対応: **直さない**(公平性に大きく関わらない)。直すなら「最後に打ち上げた人の Lv」を敵に覚えさせる(通信は不要、HOST の表に各人のカードの Lv が要る)。

## 2. JOIN の継続ダメージが HOST のコンボに入る(C10)
- 中身: JOIN のカードの静かなダメージ(燃焼/出血など)は NetCardProxy で HOST へ送られ、HOST の ElementSystem.DealQuietCore が本物の敵へ掛ける。
  雑魚(EnemyController.ApplyElementDamage)・荒野/洞窟のボス(TakeElementDamage = quietHit)はコンボを数えない。
  **天空回廊の竜(DragonController)と魔人(MajinController)だけ**、TakeDamage(dmg) を「この端末の攻撃(netAttacker 0)」として呼ぶため、
  HOST の COMBO が増える(DragonController.cs:888 / MajinController.cs:639)。撃破/ラストヒットの記録は NetCombat.ResolveAttacker が
  quietAttacker を見るので正しく JOIN になる(依頼H の修正どおり)。
- 分類: **バグ(軽微)**。1人用でも竜/魔人への継続ダメージは COMBO に入る(他のボスと揃っていない)が、マルチでは「他人の継続ダメージで HOST の COMBO が伸びる」。
  COMBO EDGE(攻撃の上乗せ)・COMBO PAY / COMBO TRAINING(10HIT ごとの報酬)を HOST が持っている時だけ HOST が少し得をする。対象は 2 体のボスだけ。
- 対応: **直さない(報告のみ)**。直すなら 2 か所の `netAttacker == 0` に `&& NetCombat.QuietAttackerNow <= 0` を足すだけ(1人用の動きは変わらない)。

## 3. JOIN が倒れると、開いていたレベルアップが消える(R9)
- 中身: 自分が DOWN になると NetMatch.Phase3 が `NetCloseAllChoices("local player DOWN", dropQueued: false)` を呼ぶ。
  待っている分(pendingLevelUpCount)は残すが、**いま開いている 1 枚の選択は、カードを付けずに閉じて、待ちの数にも戻さない** → その 1 回分のレベルアップが消える。
  HOST/JOIN のどちらでも同じ(JOIN だけの問題ではない)。
  ただし CO-OP では選択中の人への被弾の申告は HOST が「choosing card (paused in place)」で受け付けないため、選択中に倒れるのは
  落下・HOST が決める攻撃(落石/大鎌)・死神などに限られ、起きにくい。VERSUS の脱落(Eliminated)は待ちの分も捨てる(脱落した人は選べないので仕様どおり)。
- 分類: **バグ(中程度・HOST/JOIN の差ではない)**。倒れても待ちの分は残す設計なのに、開いていた 1 枚だけが消えるのは食い違い。
- 対応: **直さない(報告のみ)**。公平性(HOST と JOIN の差)の問題ではないため。直すなら NetCloseAllChoices で
  `!dropQueued && levelUpPending && pendingChoiceKind == LevelUp` の時に `pendingLevelUpCount++`(復活の後に同じ選択がもう一度出る)。
