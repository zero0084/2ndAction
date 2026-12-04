# 依頼L 下調べ: 現在の追跡の仕組み(コードの読み取りのみ・2026-12-05、試験はまだ)

対象: Scripts/Reapers/ReaperBase.cs(Update / UpdateRetreat / UpdateReturn / CaptureStrike)、値は Resources/Reapers/{Eldest,Second,Youngest}Data.asset(3姉妹とも同じ値)

## 毎フレームの計算(HOST / ソロだけ。JOIN の死神は HOST の位置が届くだけ)
- actual = (今の論理X − 前フレームの論理X) / dt(0〜600 に切る。後ろへの移動は 0)
- cruise(追う基準の速さ):
  - 追われているのが**この端末のプレイヤー**(ソロ / HOST 自身)= `CurrentAutoRunSpeed`(巡航の走行速度)。
    **攻撃の踏み込み・突進など、走行以外で前へ進んだ分は入らない**
  - **他の端末のプレイヤー**(HOST から見た JOIN)= actual(実際の移動。踏み込みも通信の位置の飛びも入る)
- Stunned(被弾で止まっている): 自分の端末 = IsReacting / 他の端末 = 「FollowSpeed > 3 かつ actual < FollowSpeed×0.35」
  → **JOIN の位置の同期が一瞬止まると「被弾で止まった」と見なされ、死神は actual + 4m/s で詰める**(要測定)
- FollowSpeed は cruise を遅れて追う: 加速の時 τ=1.5 秒、減速の時 τ=0.25 秒(指数)
- 間合いの基準: LeftEdgeGap = プレイヤーから画面左端まで(HOST 自身はカメラの実測、他の端末は既定の視野 targetHorizontalHalfWidth − offsetX)
  - 落ち着く位置 target = 0.6 × LeftEdgeGap、引き離された線 escapeLine = 0.9 × LeftEdgeGap
- 速さ = FollowSpeed + approach + catchup
  - approach(じわじわ詰める)= 0.4 m/s × (1 + 0.6 × 登場からの分) → 5 分で 1.6 m/s、10 分で 2.8 m/s
  - catchup(再追跡)= escapeLine より離れた時間が 2.5 秒を超えると 1.5 秒かけて強さ r が 0→1、速さ = min(70, r × 0.75 × (Gap − target))
    - escapeLine より内側に入ると escapedTimer は 2 倍速で減る → r も下がる
    - 250m より離れたら待たずに r = 1
- プレイヤーを追い越さない(captureGap 1.3m で止まる)。Gap ≤ 1.3 で Captured → 0.45 秒の予告 → 大鎌、外れたら 1 秒後にまた
- ボス戦中は画面左端の外へ退避(追跡の時間も止める)、終わったら前の間合い(最低でも target)へ戻ってから再開

## 仮説(測って確かめる)
- H1 **ソロ/HOST 自身は、攻撃の踏み込みの前進が追う基準に入らない** → 踏み込みを平均 v_extra m/s 足し続けると、間合いは escapeLine 付近まで広がり、
  そこで再追跡と「内側で r が下がる」が釣り合って**画面左端あたりに居続ける(無制限には広がらないが、捕まらない)**。
  捕まらないかどうかは v_extra と approach(0.4〜2.8 m/s)の大小で決まる → 踏み込みの大きいキャラで v_extra を測る
- H2 **HOST 自身と JOIN で基準が違う**: JOIN は踏み込みも actual に入る(1.5 秒遅れで追従)→ 同じ動きでも JOIN の方が引き離しにくい = HOST が有利
- H3 JOIN の位置の同期の止まり → Stunned 扱いで詰められる / 戻った時の位置の飛び → actual が跳ねて FollowSpeed が上がる(その後プレイヤーより速い死神が残る?)
- H4 LeftEdgeGap: JOIN は既定の視野から(画面の縦横・端末で違う可能性)
- H5 フレームレート: 指数の追従は dt に正しく依存、escapedTimer も dt。actual は1フレームの差分なので低 fps で粗いだけ(要確認)

## 既存の試験
- Reapers/ReaperChaseAutoTest.cs(2026-09-29)— 中身を確認して流用する
- マルチは [ReaperChase] の 1 秒ごとの記録(開発版、マルチだけ)
