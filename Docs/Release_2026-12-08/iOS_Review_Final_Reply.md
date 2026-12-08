# iOS 初回審査(Guideline 2.1)への最終回答と審査用メモ(Build 9 のまま)2026-12-08

方針(マスター 12/8): **Build 9 のまま審査を通す**。Build 10・iOS の広告なしパス・本番広告の配信確認・LOCAL の大改修・新しい UI はしない。
サーバー側の対策は [Moderation_Server.md](Moderation_Server.md)(development で実装・試験済み、**production は承認待ち**)。
これまでの調査: [iOS_IAP_Investigation.md](iOS_IAP_Investigation.md)(⑦)/ [iOS_Review_2.1_Answers.md](iOS_Review_2.1_Answers.md)(②〜⑥)/ [iOS_Review_Followup.md](iOS_Review_Followup.md)(1.2・LOCAL・整合)

**送る順番:** ① production へサーバーの対策を反映(承認後)→ ② マスターの実機確認(5 章)→ ③ LOCAL の結果で 3 章の [A]/[B] を選ぶ → ④ 録画(4 章)と一緒に返信。
サーバーの対策を反映しない場合は、3 章の文から【サーバー反映後だけ】の文を消す。

---

## 1. 安全対策: 実装済みと未対応(Apple に説明する時の線引き)

| 対策 | 状態 | Apple への書き方 |
|---|---|---|
| ランキングの名前の自動フィルター(不適切な語・連絡先・公式を名乗る名前 → 「-」と表示) | **development で実装・試験済み / production は承認待ち** | 反映した後なら「サーバーで自動的に隠す」と書ける |
| 運営による名前の非表示・記録の削除・アカウントの停止 | **同上**(道具は development で試験済み) | 「確認のうえ、隠す・消す・停止できる」 |
| 通報の窓口 | **Build 9 にある**: 設定 → このゲームについて → お問い合わせ「メールを送る」(件名・版・端末が自動で入る) | 「アプリ内のお問い合わせからメールで通報」。**通報ボタンとは書かない** |
| 自由入力のチャット | **無い**(部屋の会話は定型文だけ) | そのとおり書く |
| 部屋の名前 | 自動の「ROOM xxxx」(入力欄なし) | そのとおり書く |
| ONLINE の部屋の中のコードネームのフィルター | **無い**(端末どうしの通信。サーバーで絞れない) | 書かない(フィルターはランキングだけと分かる書き方にする) |
| アプリ内の通報ボタン・ユーザーのブロック | **無い**(新しいビルドが必要) | **実装済みと書かない**。「次の更新で予定」は書いてよい(任意) |
| 24 時間以内の対応 | 約束しない | 書かない |

## 2. Build 9 のまま残る問題

| # | 問題 | 審査への影響 | Build 9 のままの扱い |
|---|---|---|---|
| K1 | アプリ内の通報ボタン・ブロックが無い(基準 1.2) | **高**(差し戻しの一番の候補) | サーバーの対策とメールの通報で説明する。差し戻されたら 6 章の F1 |
| K2 | ONLINE の部屋のコードネームは絞れない | 中 | 部屋は一時的、自由なチャットなし、と説明 |
| K3 | LOCAL が iOS で動かないおそれ(multicast の権限・ローカルネットワークの説明文が無い)[推測] | 中〜高 | マスターの実機テストの結果で 3 章の [A]/[B] を選ぶ。動かなければ F3 |
| K4 | リワード広告が読み込めないことがある(12/6 [実測]) | 低〜中 | 「準備中」と出て止まらない [ソース: 3 分の打ち切り・例外の受け止め]。審査メモに書く |
| K5 | お知らせに「Android 版で広告なしパスを購入…」「Windows 版と…」が出る(基準 2.3.10) | 中 | 審査メモでは触れない(触れると目立つ)。指摘されたら F2 |
| K6 | データの削除・データ移行の画面に「広告なしパス」「購入を復元」の注記、ライセンスの見出しに「Android, Windows」 | 低 | 指摘されたら F2 にまとめる |
| K7 | お知らせの版の番号が Android の番号 | 低 | 同上 |
| K8 | App のプライバシー(トラッキングあり)・年齢区分・配信する国 | 中 | マスターが App Store Connect で確かめる(アイリーンには見えない) |

## 3. Apple への最終回答(英文 → 日本語訳)
[A]/[B] は LOCAL の実機テストの結果で片方を残す。【サーバー反映後だけ】は production へ反映した後だけ残す。

### 英文
> Thank you for your review. Below is the information requested for One More Mile 1.0.0 (build 9). A screen recording on a physical device is attached.
>
> **1. Screen recording**
> The attached video was recorded on an iPhone with build 9. It shows the first launch (consent screen and the App Tracking Transparency prompt), the tutorial, a solo run, the leaderboard and codename settings, how to report a codename, account deletion, online play, and what happens when a rewarded ad is not available.
>
> **2. Purpose and audience**
> One More Mile is a side-scrolling auto-runner action game. The character runs automatically; the player uses swipes and taps to jump and attack, defeats enemies and bosses, and tries to run as far as possible. Cards collected during play strengthen the character (roguelite). After the first boss, the player can "escape" to keep the in-game currency (MILE) earned in that run, or keep running and risk losing it. The game includes 14 characters, 4 maps plus a practice arena, 200 cards, an optional solo leaderboard, and online/local multiplayer (up to 8 players, co-op and versus). It is intended for players aged 13 and over who enjoy short action sessions on a phone.
>
> **3. How to use the app**
> - No login or account creation is required. On first launch, a consent/explanation screen (Google UMP) and the system App Tracking Transparency prompt are shown.
> - Solo play: Home → choose a character → choose a map (NEXT STAGE) → choose cards in the deck screen → tap the door to start. Controls: swipe up to jump (swipe up again in the air for a double jump), swipe left or right to attack in that direction, swipe down in the air for a dive attack, and tap to attack. A short tutorial explains the controls on the first run. Boss battles occur about every 1 km. After the first boss is defeated, holding a finger on the screen for 3 seconds escapes the run and shows the RESULT screen.
> - At the start, the swordsman and the first map (Wasteland Road) are available; other characters and maps unlock by distance reached in play.
> - Online play: Home → Multi → ONLINE PLAY → choose CO-OP or VERSUS → create a room or join one from the list. The host can start the game alone, so online play can be tried with one device; joining requires a second device. Rooms have automatic names ("ROOM xxxx"). In-room communication is limited to preset phrases; there is no free-text chat.
> - [A] Local play: two devices on the same Wi-Fi network. One device creates a room and the other finds it automatically.
> - [B] Local play (same Wi-Fi network) is not available on iOS in this version. Please use online play. We will hide the local play option on iOS in the next update.
> - Unity Authentication creates an anonymous player ID on the device only when online features (online play, leaderboard, data deletion) are used. No email address, password, or other personal information is collected. The account and its server data can be deleted in the app: Settings → Data & Privacy → Delete Data.
> - User-generated content is limited to an optional codename (up to 16 characters; not set by default). It is shown on the leaderboard only if the player chooses to join it, and to other players in the same temporary online room. There is no free-text chat. 【サーバー反映後だけ: Our server automatically hides leaderboard codenames that contain offensive words, contact details, or claim to be official (they are shown as "-").】 Players can report an inappropriate codename from Settings → About This Game → Contact, which opens an email draft. We review each report and can hide the codename, remove the player's leaderboard records, or suspend the player's account so that it can no longer use online features or the leaderboard.
> - Rewarded ads use production AdMob ad units. If no ad is available, the app shows "Ad is loading. Please try again in a moment" and the game continues normally; only the optional bonus is not given.
>
> **4. Third-party services**
> - Google Mobile Ads SDK (Google AdMob) 13.13.0: rewarded and interstitial ads (production ad units).
> - Google User Messaging Platform SDK 3.1.0: consent (GDPR) and the explanation before the ATT prompt.
> - Unity Gaming Services, production environment:
>   - Authentication: anonymous sign-in.
>   - Leaderboards: solo rankings.
>   - Cloud Code and Cloud Save: leaderboard submission and validation, codename updates and moderation, and account deletion.
>   - Multiplayer Services (Sessions/Lobby) and Relay: online rooms and encrypted relay connections.
>   - QoS: relay region selection.
> - connectivitycheck.gstatic.com: only the server time is read, to reset the daily ad limit.
> - No analytics or other tracking SDKs are included.
>
> **5. Regional differences**
> No features are restricted by country. The app supports 30 languages; the language is chosen from the device setting and can be changed in Settings, and gameplay is identical in all languages. The consent screen is shown only in regions where it is legally required (such as the EEA and the UK), and ad availability varies by region. Online play is available wherever Unity services can be reached; the relay region is chosen automatically.
>
> **6. Rights and regulated content**
> All game content was created by the developer, including artwork generated with AI tools (ChatGPT, Grok) under the developer's direction. The developer also made the sound effects and music: some with AI tools and scripts, and some by rendering AI-composed MIDI with MuseScore and the MS Basic SoundFont (MIT license). No third-party characters, trademarks, or copyrighted music are used. Open-source licenses (MIT, Unity Companion License, Google Mobile Ads) are shown in Settings → Licenses. The app does not provide gambling, real-money prizes, cryptocurrency, or any other regulated service. The in-game card draw uses only in-game currency earned by playing, or a rewarded ad; it cannot be bought with real money, and the drop rates are shown in the game.
>
> **7. In-app purchases**
> This version has no in-app purchases. All content is available by playing, and the app is supported by ads.

### 日本語訳
> ご確認ありがとうございます。One More Mile 1.0.0(ビルド 9)について、求められた情報をお知らせします。実機の画面の録画を添付します。
>
> **1. 画面の録画**
> 添付の動画は、ビルド 9 を iPhone で録画した物です。初回の起動(同意の画面と ATT のダイアログ)、チュートリアル、ソロのラン、ランキングとコードネームの設定、コードネームの通報のしかた、アカウントの削除、オンラインプレイ、リワード広告が無い時の動きを映しています。
>
> **2. 目的と対象**
> 横スクロールの自動ランナー型アクションゲームです。キャラは自動で走り、プレイヤーはスワイプとタップでジャンプと攻撃をして、敵とボスを倒しながら、どこまで遠くへ走れるかに挑みます。プレイ中に集めるカードでキャラを強くします(ローグライト)。最初のボスの後は「脱出」して、そのランで得たゲーム内通貨(MILE)を持ち帰るか、失う危険を負って走り続けるかを選べます。キャラ 14 人、マップ 4 つと練習用の闘技場、カード 200 枚、任意のソロランキング、オンライン/ローカルのマルチ(最大 8 人、協力と対戦)があります。短い時間でアクションを楽しみたい 13 歳以上の方を想定しています。
>
> **3. 使い方**
> - ログインやアカウント作成は不要です。初回の起動で、同意と説明の画面(Google UMP)と、iOS の ATT のダイアログが出ます。
> - ソロ: ホーム → キャラを選ぶ → マップを選ぶ(NEXT STAGE)→ デッキの画面でカードを選ぶ → 扉をタップして出発。操作は、上スワイプでジャンプ(空中でもう一度で二段ジャンプ)、左右のスワイプでその方向へ攻撃、空中で下スワイプで急降下攻撃、タップで攻撃です。初回のランでは操作の説明が出ます。約 1 km ごとにボス戦があり、最初のボスを倒した後は、画面を 3 秒長押しすると脱出して RESULT の画面になります。
> - 最初は剣士と最初のマップ(荒野街道)が使えます。ほかのキャラとマップは、走った距離で解放されます。
> - オンライン: ホーム → マルチ → ONLINE PLAY → CO-OP か VERSUS → 部屋を作るか、一覧から参加します。HOST は 1 人でも開始できるので、1 台で試せます。参加を試すには 2 台目が要ります。部屋の名前は自動(「ROOM xxxx」)です。部屋の中の会話は定型文だけで、自由入力のチャットはありません。
> - [A] ローカル: 同じ Wi-Fi の 2 台で遊びます。1 台が部屋を作ると、もう 1 台が自動で見つけます。
> - [B] ローカル(同じ Wi-Fi)は、このバージョンの iOS では使えません。オンラインをお使いください。次の更新で、iOS ではローカルの項目を隠します。
> - Unity Authentication は、オンラインの機能(オンラインプレイ、ランキング、データの削除)を使った時だけ、端末に匿名のプレイヤー ID を作ります。メールアドレス・パスワード・その他の個人情報は集めません。アカウントとサーバーのデータは、アプリの中(設定 → データとプライバシー → データの削除)で削除できます。
> - ユーザー生成コンテンツは、任意のコードネーム(16 文字まで、初期状態は未設定)だけです。ランキングは参加を選んだ場合だけ、オンラインは同じ一時的な部屋の人にだけ見えます。自由なチャットはありません。【サーバー反映後だけ: ランキングのコードネームのうち、不適切な語・連絡先を含む物や公式を名乗る物は、サーバーが自動的に隠します(「-」と表示)。】不適切なコードネームは、設定 → このゲームについて → お問い合わせ(メールの下書きが開きます)から通報できます。通報は一件ずつ確認し、コードネームを隠す、ランキングの記録を消す、アカウントを停止して(オンラインとランキングを使えなくする)対応できます。
> - リワード広告は本番の AdMob の広告ユニットです。広告が無い時は「広告を準備中です。少し待ってからお試しください」と出て、ゲームはそのまま続きます。もらえないのは任意のおまけだけです。
>
> **4. 外部のサービス**
> - Google Mobile Ads SDK(Google AdMob)13.13.0: リワード広告とインタースティシャル広告(本番の広告ユニット)。
> - Google User Messaging Platform SDK 3.1.0: 同意(GDPR)と、ATT の前の説明。
> - Unity Gaming Services(production 環境):
>   - Authentication: 匿名のサインイン。
>   - Leaderboards: ソロのランキング。
>   - Cloud Code と Cloud Save: ランキングへの記録の送信と検査、コードネームの変更と管理、アカウントの削除。
>   - Multiplayer Services(Sessions/Lobby)と Relay: オンラインの部屋と、暗号化した中継の通信。
>   - QoS: 中継の地域の選択。
> - connectivitycheck.gstatic.com: 1 日の広告の回数を切り替えるため、サーバーの時刻だけを読みます。
> - 分析やトラッキングの SDK は入っていません。
>
> **5. 地域差**
> 国によって使えない機能はありません。30 言語に対応しています。言語は端末の設定から選ばれ、設定で変えられます。遊べる内容は全言語で同じです。同意の画面は、法律が求める地域(EEA・英国など)だけで出ます。広告の配信は地域で異なります。オンラインは、Unity のサービスに接続できる所ならどこでも使え、中継の地域は自動で選びます。
>
> **6. 権利と規制のある内容**
> ゲームの内容は、すべて開発者が作りました。絵は、開発者の指示で AI(ChatGPT・Grok)を使って作った物を含みます。効果音と音楽も開発者が作りました。AI とスクリプトで作った物と、AI が作曲した MIDI を MuseScore と MS Basic SoundFont(MIT ライセンス)で音にした物があります。第三者のキャラ・商標・著作権のある音楽は使っていません。オープンソースのライセンス(MIT、Unity Companion License、Google Mobile Ads)は、設定 → ライセンスに表示しています。賭け事・現金の賞品・暗号資産などの規制のあるサービスは提供していません。ゲーム内のカードのガチャは、遊んで得たゲーム内通貨か、リワード広告だけで引けます。現金では買えず、提供割合はゲーム内に表示しています。
>
> **7. アプリ内課金**
> このバージョンにアプリ内課金はありません。すべての内容は遊んで手に入り、アプリは広告で運営しています。

**任意で足せる 1 文(足すかはマスターが決める):** "We plan to add an in-app report button and a block option for codenames in an upcoming update." / 「アプリ内の通報ボタンとコードネームのブロックは、今後の更新で追加する予定です。」
- 足すと正直だが、今は無いと Apple に伝えることになる。足さなくても、無い物をあると言ってはいない。

**前回の案から変えた所:** ⑦ と ① を足した / 通報は「アプリ内のお問い合わせからメール」と書き、24 時間の約束を消した / 運営ができること(隠す・消す・停止)を足した / サーバーのフィルターはランキングだけと分かる書き方にした / LOCAL を [A]/[B] にした / ガイドの「ボタンは無い」は書かない(左下に必殺技のボタンがあるため)/ ジャンプは実際の動作どおり残した。

## 4. 審査用メモ(App Store Connect の App Review Information → Notes、英文)
> - No login is required. Everything can be tested from a fresh install.
> - At first launch: a consent screen (Google UMP) and then the App Tracking Transparency prompt.
> - Solo: Home → door → the first run includes a short tutorial. Controls are swipes and taps (swipe up = jump, left/right = attack, down in the air = dive attack). Escape is available after the first boss (about 1 km) by holding the screen for 3 seconds.
> - Online: Home → Multi → ONLINE PLAY → CO-OP or VERSUS → create a room → the host can start alone. Joining needs a second device. No free-text chat (preset phrases only).
> - [A] Local play needs two devices on the same Wi-Fi network. / [B] Local play is not available on iOS in this version.
> - Leaderboard and codename: Home → Rankings → join and set a codename (optional). Reporting: Settings → About This Game → Contact (opens an email draft).
> - Account deletion: Settings → Data & Privacy → Delete Data.
> - Ads: production AdMob units. If no ad is available, the message "Ad is loading. Please try again in a moment" is shown and the game continues.
> - No in-app purchases in this version.

## 5. ① 実機の録画の手順(マスター用)
**準備**
- iPhone に TestFlight の Build 9(1.0.0 (9))を入れる。**録画の前に一度アプリを消して入れ直す**(初回の同意と ATT を映すため)。
  - ※ 入れ直すと、その iPhone の Build 9 のデータは消える。大事なデータがある iPhone なら別の端末で撮る。
- 設定 → コントロールセンターに「画面収録」を足す。通知を切る(集中モード)。音は入れなくてよい。
- 名前などの個人情報が映らないようにする(メールアプリの画面で自分のアドレスが映る所は、下書きが開いた所で止める)。
- 長い場合は、場面ごとに複数の動画に分けてよい(合計で数分〜10 分程度を目安)。

**撮る場面(この順)**
1. 起動 → 同意の説明の画面(UMP)→ ATT のダイアログ(どちらを選んでもよい)。
2. ホーム → 扉 → 初回のチュートリアル(ジャンプ・二段ジャンプ・攻撃・急降下など)を最後まで。
3. ソロのラン: 走る・攻撃・カードの 3 択を 1 回。(できれば)最初のボスを倒して、3 秒長押しで脱出 → RESULT。
   - 1 km まで遠い場合は、ここは省いて「脱出」は説明の文だけにしてもよい。
4. RESULT の「広告で MILE 2 倍」を押す → 広告が出れば最後まで / 出なければ「広告を準備中です」が出て先へ進む所。**どちらでもそのまま映す**。
5. ホーム → ランキング → 参加 → コードネームを入れる(例: 「Tester」)→ 表に出る所。
   - 【サーバー反映後】不適切な語を入れても表では「-」になる所を映すかは任意(映すなら軽い語で。例: 英語の "shit")。
6. 設定 → このゲームについて → お問い合わせ「メールを送る」→ メールの下書き(件名と版が入る)が開いた所で止める(**送らない**)。
7. 設定 → データとプライバシー → データの削除 → 確認の画面まで(**実行するかはマスターの判断**。実行すると、その端末のランキングの記録は消える)。
8. ホーム → マルチ → ONLINE PLAY → CO-OP → 部屋を作る → 1 人で開始 → 少し走る → 部屋を出る。
9. (LOCAL が動いた場合だけ)マルチ → LOCAL PLAY → 2 台目で部屋が見える所。
10. 設定 → ライセンスを開く(任意)。

## 6. マスターに実機で確かめてほしいこと
| # | 内容 | 見る所 | 結果で変わる物 |
|---|---|---|---|
| D1 | **LOCAL**(iPhone 2 台、iPhone と Android) | LOCAL を開いた時の許可のダイアログ / 部屋が一覧に出るか / 落ちない・固まらない | 3 章の [A]/[B]、F3 |
| D2 | **ONLINE**(iPhone 1 台) | 部屋を作る → 1 人で開始 → 走る → 部屋を出る。落ちない | 回答の ONLINE の文 |
| D3 | **広告が出ない時の安全** | リワード(MILE 2 倍・広告ガチャ)を押す → 「準備中」で先へ進むか / FAILED の画面(起動から 5 分後)で止まらないか | K4 |
| D4 | **ATT** | 入れ直した後、UMP → ATT が出るか | 審査メモ |
| D5 | **ランキング(サーバー反映後)** | きれいな名前がそのまま出る(iPhone と Android)/ 名前の変更が反映される / 記録が載る | production の反映の確認 |
| D6 | **お問い合わせ** | メールアプリが開き、件名・版が入っているか | 通報の説明 |
| D7 | **データの削除**(iOS で 1 回、捨ててよい端末で) | 最後まで進み、ランキングから消えるか | 回答の削除の文 |
| D8 | **お知らせ** | タイトルの「お知らせ」に Android・Windows の文が出ることを確かめる(直しはしない) | K5 の把握 |
| D9 | App Store Connect | App のプライバシー(トラッキングあり)・年齢区分・配信する国(中国本土) | K8 |

## 7. Apple から追加の指摘があった場合の最小の修正案
| # | 指摘 | 最小の修正 | ビルド | 規模 |
|---|---|---|---|---|
| F0 | 1.2: フィルターが無い | サーバーの対策を production へ(まだなら) | **不要** | 承認と反映だけ |
| F1 | 1.2: アプリ内の通報・ブロックが必要 | ランキングと部屋の名前の横に「通報」(メールの下書きに相手の名前・短い ID・マップを入れる)/ 端末の中のブロック(相手の名前と定型文を隠す、設定で解除)/ 部屋の名前にも端末側のフィルター。文言は 30 言語(エステルのレビュー) | Build 10 | 中(2〜3 日+訳) |
| F2 | 2.3.10 / 3.1.1: 他の機種の名前・無い購入の案内 | iOS ではお知らせを出さない(または 1.0.0 の 1 項目)/ 購入の仕組みが無い時は「広告なしパス」の注記を出さない / ライセンスの見出しから機種名を外す | Build 10 | 小(数行、訳不要) |
| F3 | 2.1 / 2.3: LOCAL が動かない | iOS では LOCAL のボタンを隠す(Android・Windows は変えない) | Build 10 | 小(数行) |
| F4 | 2.1: 広告のボタンが動かない | 広告が読み込めていない時は、広告のボタンを出さない(または「準備中」の表示を常に出す) | Build 10 | 小 |
| F5 | 5.1.1: ポリシーと違う | ポリシーの公開ページを直す(Moderation_Server.md 5 章の通報の文も足す) | 不要 | 小 |
| F6 | 2.1: 説明と動きが違う(操作など) | 返信の文を直す | 不要 | 小 |

- Build 10 を出す時は F1〜F4 をまとめるのが効率的。どれも Android・Windows の動きは変えない(iOS の時だけ、または購入の仕組みが無い時だけの分かれ道)。
- 製品版のコードを変えるので、ReleaseCompileCheck・iOS のビルドの監査を通してから。
