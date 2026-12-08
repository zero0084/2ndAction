# コードネームのサーバー側の安全対策(Build 9 を変えない対策)2026-12-08

目的: Apple Guideline 1.2(ユーザー生成コンテンツ)への対応を、**iOS Build 9 のアプリを変えずに**サーバーだけで行う。
**development に実装して本物の環境で試験し、2026-12-08 にマスターの承認を受けて production へ反映した**(7 章。異常なし、戻しは不要だった)。

根拠の書き方: **[自動試験]** 手元の試験 / **[dev 実測]** development の本物の UGS で確かめた / **[prod 読取]** production を読むだけで確かめた / **[推測]**

---

## 1. 作った物

| 物 | 内容 |
|---|---|
| **名前のフィルター** `Tools/ugs/moderation/name_filter.js`(元の1か所) | 不適切な語・連絡先(URL・メール・8桁以上の番号)・運営や公式を名乗る名前を見つける。<br>・正規化: NFKC(全角・半角カナ)、小文字、カタカナ→ひらがな、ラテン文字の発音記号を外す、記号・空白を除く、1→i などの置き換え、3文字以上の繰り返しを縮める。<br>・語は英・日・中・韓・西/葡/仏/独/伊/露/土/インドネシアのよくある強い語の最小限。誤検出を避けるため、短い語(ass, sex, しね など)は「1語として単独の時だけ」。<br>・既知の誤検出: 地名 Scunthorpe など(運営が個別に判断) |
| **Cloud Code の変更** | `omm_set_name`(名前の変更)と `omm_submit_run`(記録の送信)が、フィルターに引っかかる名前を**空で保存**する。アプリは空の名前を「-」と表示する(Build 9 のまま効く)。**記録(距離)は残す**。<br>返す値はこれまでと同じ("ok" / "accepted" など)。ログには理由の種類だけを出し、名前は出さない |
| **運営の制限** | Cloud Save のカスタムデータ `omm_moderation` / `rules` に、プレイヤーごとの制限と追加の NG 語を置く。<br>・**hide**: その人の名前をいつも空にする(記録は載る)<br>・**ban**: hide に加えて、載っている記録を全部の表から消し、新しい記録を受け付けない("rejected" / "restricted")<br>・**追加の語**: 配置し直さずに NG 語を足せる<br>プレイヤーは読めない(Access Control で拒否 = 403 [dev 実測])・書けない(既存の拒否 + 401 [dev 実測]) |
| **新しい Cloud Code** `omm_moderation_apply` | hide/ban の人の名前と、渡された PlayerId の一覧のうちフィルターに引っかかる名前を、**今すぐ空に書き直す**。<br>Leaderboards の管理の API には記録を書き直す道が無い(development で 404)ため、Cloud Code の権限で書く。<br>プレイヤーが呼んでも害は無い(運営の一覧の人と、フィルターに引っかかる名前しか変えない。何度呼んでも同じ) |
| **Access Control** `Tools/ugs/access/omm_moderation.ac` | プレイヤーによる Cloud Save のカスタムデータの読み取りを拒否。アプリはカスタムデータを使っていない(コードで確認)ので影響なし |
| **管理の道具** `Assets/Editor/UgsDevDeploy.Moderation.cs`(エディターだけ。ビルドに入らない) | BatchModScan(全員の表示名の書き出し、読むだけ)/ BatchModShow / BatchModSet(hide・ban・clear、アカウントの無効・有効)/ BatchModWords / BatchModApply。<br>production に書く操作は `-ugsProdConfirm production -ugsProdConfirm2 OMM-PRODUCTION-MODERATION` の2つが要る |
| 試験 | `Tools/ugs/test/moderation_local_test.js`(手元、78項目)/ `moderation_dev_test.js`(development の本物、段 a→hide→ban→words→clean)/ `Tools/ugs/moderation/scan_names.js`(書き出した名前を同じフィルターで調べる) |

## 2. 試験の結果

**手元 [自動試験]:** 新しい試験 78 項目、すべて合格。既存の `cloudcode_local_test.js`(ランの受付・記録の検査)もすべて合格(回帰なし)。

**development の本物 [dev 実測]**(アプリと同じ道: 匿名サインイン → Cloud Code → Leaderboards の読み出し)

| 確かめたこと | 結果 |
|---|---|
| 不適切な名前で記録を送る → 記録は載り、名前は空 | 合格 |
| きれいな名前への変更 → そのまま表示 / 不適切な名前への変更 → 空(アプリへの返事は "ok" のまま) | 合格 |
| 半角カナ(ｼﾈ)、URL を名前にする → 空 | 合格 |
| 運営が hide → 載っている名前が**すぐ空**、記録は残る。きれいな名前に変えても空のまま | 合格 |
| 運営が ban + アカウント無効 → 記録が全部の表から消える。新しい記録は "restricted" で拒否。新しいサインインは 401 | 合格 |
| 運営が clear + アカウント有効 → サインインでき、きれいな名前が戻る | 合格 |
| 運営が足した語(試験の語)→ その語を含む名前が空 | 合格 |
| 既存の 12 人の名前を調べ直し(きれいな名前)→ 変更 0 | 合格 |
| プレイヤーが運営の一覧を読む → 403 / 書く → 401 | 合格 |
| 試験のプレイヤーのデータとアカウントを最後に削除 / 試験の語を削除 | 済み |

**既存のランキングのデータ [prod 読取]**(2026-12-08、読むだけ)
- production: 記録 **6 件**(荒野街道 4、自然洞窟 1、天空回廊 1、ラスダン 0)、表示名のある記録は 6 件。**フィルターに引っかかる名前は 0 件**。目で見ても問題のある名前は無い。
- development: 記録 16 件(試験のデータ)、引っかかる名前は 0 件。
- 名前の一覧はリポジトリの外(一時フォルダ)にだけ書き出し、コミットしていない。

## 3. Android・Windows への影響
- **アプリのコード(製品版に入る物)は変えていない。** 変えたのはサーバーのスクリプト、Access Control、エディター専用の道具、試験だけ。製品版のコンパイルの確認(ReleaseCompileCheck)は不要と判断した(製品版に入るファイルの変更なし)。
- サーバーは全機種で共通なので、production へ反映すると **Android・Windows の名前にも同じフィルターが効く**(意図どおり)。
- アプリへの返事は今までと同じ形("ok" / "accepted" / "not_better" / "duplicate" / "rejected")。**ban の人だけ "rejected"**。アプリは "rejected" を送り直さず、手元の記録・報酬はそのまま(既存の動き)。
- 送信と名前の変更のたびに、運営の一覧の読み込みが 1 回増える(数十ミリ秒の見込み[推測])。読めない時は組み込みの語だけで判定を続ける(止まらない)[自動試験]。
- 新しい Access Control はカスタムデータの読み取りだけを拒否する。アプリはカスタムデータを読まない(全コードを検索して確認)。
- **アカウントを無効にした人**は、どの機種でも ONLINE・ランキング・**アプリ内のデータ削除**が使えなくなる(サインインできないため。アプリは「ONLINE SERVICE UNAVAILABLE」と出して落ちない [ソース])。削除の依頼はメールで受け、運営が消す。

## 4. ONLINE の部屋(既存のサーバー機能で対応できるか、確かめ直した)
- 部屋の中のコードネームは、端末どうしで直接やり取りする(Netcode の同期の値)。**サーバー(Sessions/Lobby/Relay)には名前が載らない** [ソース]。そのため、**サーバーで部屋の名前を絞ることはできない**。
- 部屋の名前は自動の「ROOM xxxx」、会話は定型文だけ(自由入力なし)。
- **サーバーでできること:** 通報で相手が特定できた時に、その人の**アカウントを無効にする**(サインインできない → ONLINE に入れない)。[dev 実測] 無効にした後の新しいサインインは 401。
  - 限界: 部屋は一時的で、名前と PlayerId の対応はサーバーに残らない。特定できるのは、同じ名前がランキングに載っている時などに限られる。匿名のアカウントなので、アプリを入れ直せば新しい ID になる。
- 部屋の名前の絞り込み・ブロック・アプリ内の通報ボタンは、新しいビルドが必要(公開後の更新で)。

## 5. 通報の受け付けと運営の手順(マスター決定: 既存のお問い合わせを使う)
1. 利用者: **設定 → このゲームについて → お問い合わせ「メールを送る」**(Build 9 にある。件名・版・端末は自動で入る)で、相手のコードネーム・マップ・日時を書いて送る。
2. 運営: `BatchModScan -ugsModEnv production`(読むだけ)で名前から PlayerId を探す。`scan_names.js` で同じ名前・似た名前も確かめる。
3. 名前だけの問題 → **hide**。繰り返す・悪質 → **ban**(必要なら `-ugsModAccount disable`)。足りない語 → **BatchModWords** で追加し、`BatchModApply -ugsModCheckFile` で既存の名前を調べ直す。
4. 通報した人へ返信する。期限は約束しない(運営の体制が整ってから決める。Apple にも 24 時間は約束しない)。
- production への書き込みなので、初回はマスターの承認を受けてから。運用として任せるかもマスターが決める。

**ポリシー・サポートページに足す文(最終版。ページの編集・公開はマスター)**
- 自動の非表示は**ランキングだけ**に効く(オンラインの部屋の名前には効かない)ので、そう読める書き方にした。期限は約束しない。
- 経路の表記はアプリの実際の文字と同じ(日本語: 設定 → このゲームについて → お問い合わせ「メールを送る」/ 英語: Settings → About This Game → Contact "Send Email")。

日本語:
> **不適切なコードネームの通報について**
> ランキングに表示されるコードネームのうち、不適切な語や連絡先(URL・メールアドレス・電話番号など)を含むもの、運営や公式を名乗るものは、サーバーで自動的に非表示(「-」と表示)にしています。
> ランキングやオンラインの部屋で不適切なコードネームを見つけた場合は、アプリの「設定 → このゲームについて → お問い合わせ」の「メールを送る」から、次の内容をお知らせください。
> ・そのコードネーム
> ・見た場所(ランキングのマップ名、またはオンラインの部屋)
> ・見た日時(分かる範囲で)
> メールアプリが開かない場合は、同じ画面に表示されるアドレスへお送りください。
> 内容を確認のうえ、コードネームの非表示、ランキングの記録の削除、アカウントの利用の制限を行うことがあります。

English:
> **Reporting inappropriate codenames**
> Codenames on the leaderboard that contain offensive words or contact details (such as URLs, email addresses, or phone numbers), or that claim to be official, are hidden automatically by our server (shown as "-").
> If you see an inappropriate codename on the leaderboard or in an online room, please report it from Settings → About This Game → Contact ("Send Email") in the app, with:
> - the codename
> - where you saw it (the leaderboard map, or an online room)
> - when you saw it (if you know)
> If your email app does not open, please send your report to the address shown on the same screen.
> After review, we may hide the codename, remove leaderboard records, or restrict the player's account.

## 6. production への反映の手順(2026-12-08 に実行。結果は 7 章)
今の production [prod 読取]: `omm_set_name`・`omm_submit_run` は旧版(リポジトリと違う)、`omm_moderation_apply` は無し、Access Control は 2 つ(新しい 1 つが無い)。ランキングの表の設定は変えない。

1. Access Control: `UgsDevDeploy.BatchDeployProduction -ugsProdConfirm production -ugsProdConfirm2 OMM-PRODUCTION-DEPLOY -ugsProdStep access`(カスタムデータの読み取りの拒否を 1 つ足すだけ)
2. Cloud Code: 同じ入り口で `-ugsProdStep cloudcode`(2 本を更新、1 本を追加。`omm_start_run`・`omm_delete_player` は変わらない)
3. `UgsProdAudit.BatchAudit` で、全部がリポジトリと同じになったことを確かめる。
4. 既存の名前の調べ直し: `BatchModScan -ugsModEnv production` → `scan_names.js`(今は 0 件の見込み)。
5. マスターの端末で: コードネームをきれいな名前に変えて、ランキングにそのまま出ることを確かめる(Android と iPhone)。
- **戻し方:** 前の版のスクリプトはコミット 27835136 にある。そのファイルに戻して同じ手順 2 で配置し直す。Access Control の 1 文は残しても害は無い。
- 影響: 今の 6 件の名前は変わらない見込み(0 件が引っかかる)。反映した後の新しい名前から効く。

## 7. production への反映の結果(2026-12-08、マスター承認の後)
**反映の前**
- 差分を確かめた: 今の production の omm_set_name / omm_submit_run はコミット 27835136 の版(UgsProdAudit で「リポジトリと違う」を確認)。変わるのは、スクリプト 2 本の更新(フィルターと制限の読み込み)、1 本の追加(omm_moderation_apply)、Access Control 1 文の追加だけ。omm_start_run・omm_delete_player・ランキングの表は変えない。
- 戻すための旧版のファイル(27835136 の 2 本)を手元に用意した。戻し方は 6 章のとおり。
- 反映する物と同じファイルで development を配置し直し、試験(段 a・clean)に合格してから進めた(コミット 393e52e2)。
  - その時、名前のフィルターの正規表現の文字の範囲を、文字コードの書き方(バックスラッシュ+u)に直した(文字そのものが入っていて、編集で崩れうるため。動きは同じ)。

**反映**(画面ありのエディター、UgsDevDeploy.BatchDeployProduction)
1. access: deny-player-cloudsave-custom-reads を追加(既存の 2 文は同じ)。
2. cloudcode: omm_set_name(版 2)・omm_submit_run(版 5)を更新、omm_moderation_apply(版 1)を作成。ほか 2 本は変わらず。
3. UgsProdAudit(読むだけ): 5 本すべて「リポジトリと同じ」、Access Control 3 文。

**反映の後の確認(production の本物)** 試験のプレイヤーは製品版と同じ値(buildKind release / env production)で送り、トークンの環境が production であることも確かめた。

| 確かめたこと | 結果 |
|---|---|
| 既存の 6 件の記録(距離・名前・キャラ・オート/疾走の印) | **反映の前と全く同じ** |
| 通常の記録の登録(受付 → 送信 → accepted)と取得(表から読む) | 合格 |
| 不適切な名前の記録 → 載るが名前は空 / 名前の変更(きれい → そのまま、不適切 → 空)/ 半角カナ / URL | 合格 |
| 運営の hide → 名前がすぐ空、記録は残る、変えても空 | 合格 |
| 運営の ban + アカウント停止 → 記録が消える、新しい記録は "restricted"、サインインは 401 | 合格 |
| 運営の clear + 有効 → サインインでき、きれいな名前で記録が載る | 合格 |
| プレイヤーが運営の一覧を読む → 403 / 書く → 401 / omm_moderation_apply を呼ぶ → 何も変わらない | 合格 |
| 後片付け: 試験のプレイヤーのデータとアカウント、使い捨てのアカウントを削除。運営の一覧は 0 人・0 語 | 済み |

- 試験の記録は数分だけ production の荒野街道の表に出た(1,010〜1,040m、名前は空か "QA Mod"/"QA Back")。今は消えている。
- **Android・iOS への影響:** アプリは変えていない。アプリへの返事の形は同じで、通常の登録・取得・名前の変更は上の確認のとおり動く。実機(Android・iPhone)でのランキングの確認はマスターの実機確認(iOS_Review_Final_Reply.md の 6 章 D5)で行う。
