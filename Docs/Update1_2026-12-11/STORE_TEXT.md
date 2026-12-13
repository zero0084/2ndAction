# 初回アップデートのストアの文(2026-12-13 更新: 走行中の操作ヒントの1行を追加)

ゲーム内のお知らせ 469(PatchNotesUi、ID 11489〜11496、初回ガイドの 11527、操作ヒントの 11539)と同じ中身を、ストア向けに短くしたもの。
**まだどこにも入力していない**(Google Play Console / App Store Connect への入力はマスターの最終承認の後)。

> **2026-12-13(マスターの指示):** 第7段の「走行中の操作ヒント」をリリースノートに追加。日本語と App Store の英語は、ゲーム内のお知らせ 11539(エステルの確認済みの文)をそのまま使った。**Google Play の英語だけは 500 文字に入れるため短くした(アイリーンの案。エステルの確認はまだ)** → 入力の前にエステルに確認をお願いする。前の確定版(操作ヒントの行なし)は下の「前の版」に残した。

## Google Play「このリリースの新機能」(各言語 500 文字まで)

### ja-JP
```
マルチプレイ改善アップデート
・VERSUS：死神に捕まると即脱落。最後の1人が勝利（WIN）。長く生き残った人ほど上位になります。
・死神の乱入までの時間に「3分」を追加。脱落後は観戦するか、RESULT へ進めます。
・ランキングやマルチプレイの部屋から通報用メールの作成・ブロックが可能に。ブロックした相手のコードネームと定型メッセージは、この端末でのみ非表示になります。
・不適切と判定されたコードネームの登録を拒否し、表示を制限しました。
・脱落時や RESULT に通知が重なる不具合を修正。
・ARCANE LANTERN / RETURN BLADE / SPLIT PACT の不具合を修正。
・各画面を初めて開いたときに、短いガイドを表示するようにしました。設定の「ガイドをもう一度見る」で再表示できます。
・ラン中に操作ヒントを表示するようにしました。設定の「操作ヒントを表示する」で OFF にできます。
※以前のバージョンとはマルチプレイで一緒に遊べません。全員が最新版に更新してください。
```

### en-US(エステルの確認待ち)
```
Multiplayer Update
- VERSUS: Caught by the Reaper? You're out. Last survivor wins; longer survival ranks higher.
- 3-min Reaper option. If out, spectate or view RESULT.
- Draft report emails or block players in rankings/rooms. Blocks hide code names and Quick Chat on this device only.
- Flagged code names: rejected or hidden.
- Fixed alert overlap and ARCANE LANTERN/RETURN BLADE/SPLIT PACT bugs.
- First-time screen guides and run control hints (Settings).
All must update to play together.
```

- 文字数(改行 1 文字で数える / 改行 2 文字で数える): ja 458 / 467、en 493 / 500(どちらも 500 まで)
- 英語で前の版から変えた所: 「rankings and rooms」→「in rankings/rooms」、カード名の区切りを「/」、ガイドの行を「First-time screen guides and run control hints (Settings).」(ガイドの出し直しと操作ヒントの OFF はどちらも設定から)

## App Store「このバージョンの新機能」
Google Play の文に、iOS だけの1行を足す(LOCAL PLAY を一時的に出さないため)。App Store は 4000 文字まであるので、英語は短くせず、ゲーム内のお知らせの英語(11539)をそのまま1行足した。

### ja(そのまま貼る全文)
```
マルチプレイ改善アップデート
・VERSUS：死神に捕まると即脱落。最後の1人が勝利（WIN）。長く生き残った人ほど上位になります。
・死神の乱入までの時間に「3分」を追加。脱落後は観戦するか、RESULT へ進めます。
・ランキングやマルチプレイの部屋から通報用メールの作成・ブロックが可能に。ブロックした相手のコードネームと定型メッセージは、この端末でのみ非表示になります。
・不適切と判定されたコードネームの登録を拒否し、表示を制限しました。
・脱落時や RESULT に通知が重なる不具合を修正。
・ARCANE LANTERN / RETURN BLADE / SPLIT PACT の不具合を修正。
・各画面を初めて開いたときに、短いガイドを表示するようにしました。設定の「ガイドをもう一度見る」で再表示できます。
・ラン中に操作ヒントを表示するようにしました。設定の「操作ヒントを表示する」で OFF にできます。
※以前のバージョンとはマルチプレイで一緒に遊べません。全員が最新版に更新してください。
・iOS 版では、LOCAL PLAY（同じ Wi-Fi でのマルチプレイ）を一時的に利用できません。ONLINE PLAY は引き続き遊べます。
```

### en(full text to paste)
```
Multiplayer Update
- VERSUS: Caught by the Reaper? You're out. Last survivor wins; longer survival ranks higher.
- 3-min Reaper option. If out, spectate or view RESULT.
- Draft report emails or block players from rankings and rooms. Blocks hide code names and Quick Chat on this device only.
- Flagged code names: rejected or hidden.
- Fixed alert overlap and bugs in ARCANE LANTERN, RETURN BLADE, SPLIT PACT.
- First-time screen guides; reset in Settings.
- Control hints are now displayed during runs. Set “Show Control Hints” to OFF in Settings to hide them.
All must update to play together.
- On iOS, LOCAL PLAY (multiplayer over the same Wi-Fi network) is temporarily unavailable. ONLINE PLAY remains available.
```

- 文字数: ja 532 / en 717(4000 まで)

## 決まったこと(マスター 2026-12-11)
- ストアの文は日本語・英語の 2 言語。ほかの言語の欄は、ストアの既定(英語)に任せる。ゲーム内のお知らせは 30 言語のまま
- App Store には iOS の LOCAL PLAY の1行を入れる(上の全文)。文字数: ja 481 / en 612(App Store は 4000 まで)

## エステルの確認(2026-12-11)
- 通報は「その場で完了」と読めないように「通報用メールの作成」(英語 Draft report emails)。ブロックは「この端末でのみ」と範囲を書く。
- 日本語の「死神に倒される」は、ゲーム内の脱落の板(11459「死神に捕まり脱落」)に合わせて「捕まる」にした(アイリーン)。
- 文字数: ja 349 / en 484(500 まで。初回ガイドの1行を足す前。今の数は下)。

## 初回ガイドの1行を追加(2026-12-11 夜、マスターの指示・エステルの確認済み)
- 日本語: ゲーム内のお知らせ 11527 をそのまま、カードの不具合の行の次に追加。
- 英語: 1行足すと 500 を超えるため、エステルが全体を短く直した(用語はゲーム内に合わせて code name / Quick Chat。「設定から出し直せる」は reset in Settings)。
- 文字数(改行込み、改行 1 文字): Google Play ja 407 / en 490(500 まで。改行を 2 文字で数えても en 497)、App Store ja 481 / en 612。

## 前の版(2026-12-11 確定・操作ヒントの行なし): Google Play

### ja-JP
```
マルチプレイ改善アップデート
・VERSUS：死神に捕まると即脱落。最後の1人が勝利（WIN）。長く生き残った人ほど上位になります。
・死神の乱入までの時間に「3分」を追加。脱落後は観戦するか、RESULT へ進めます。
・ランキングやマルチプレイの部屋から通報用メールの作成・ブロックが可能に。ブロックした相手のコードネームと定型メッセージは、この端末でのみ非表示になります。
・不適切と判定されたコードネームの登録を拒否し、表示を制限しました。
・脱落時や RESULT に通知が重なる不具合を修正。
・ARCANE LANTERN / RETURN BLADE / SPLIT PACT の不具合を修正。
・各画面を初めて開いたときに、短いガイドを表示するようにしました。設定の「ガイドをもう一度見る」で再表示できます。
※以前のバージョンとはマルチプレイで一緒に遊べません。全員が最新版に更新してください。
```

### en-US
```
Multiplayer Update
- VERSUS: Caught by the Reaper? You're out. Last survivor wins; longer survival ranks higher.
- 3-min Reaper option. If out, spectate or view RESULT.
- Draft report emails or block players from rankings and rooms. Blocks hide code names and Quick Chat on this device only.
- Flagged code names: rejected or hidden.
- Fixed alert overlap and bugs in ARCANE LANTERN, RETURN BLADE, SPLIT PACT.
- First-time screen guides; reset in Settings.
All must update to play together.
```
