# iOS 初回審査 Guideline 2.1(Information Needed)②〜⑥ の調査(2026-12-08)

対象: **iOS 1.0.0 Build 9(コミット 44497cdd)**。⑦ 課金は [iOS_IAP_Investigation.md](iOS_IAP_Investigation.md)、① 実機の録画はマスターが後日。
**調査だけ。コード・ビルド・審査の状態・サーバーは変えていない。**
根拠: **[ソース]** 44497cdd のコード / **[IPA]** Build 9 の IPA 監査(../Release_2026-12-05/iOS_Build9_Audit.md ほか)/ **[実測]** マスターの端末で見た事実 / **[推測]** 確かめていない。
44497cdd から今のソースまでに、以下に関わる差は無い(差は対戦の死神・宣伝用ツールだけ)。

---

## 結論: Build 9 のまま通るか
**通る見込みはあるが、確実ではない。大きなリスクは 2 つ。**

1. **ユーザー生成コンテンツ(基準 1.2)**
   - コードネーム(自由入力、16 文字まで)が、世界のランキングと ONLINE の部屋で他人に見える。
   - 不適切な語のフィルター・通報・ブロックは**無い**。[ソース]
   - Apple が 1.2 を当てはめると、新しいビルドが必要になる。
2. **LOCAL PLAY が iOS で動かないおそれ**
   - 部屋の自動発見に UDP のブロードキャストを使っている。
   - iOS 14 以降、ブロードキャストの送受信には Apple の multicast の権限(entitlement)が要るが、無い。NSLocalNetworkUsageDescription も無い。[IPA]
   - そのため、自動発見は動かない見込み。[推測] iOS の実機では LOCAL も ONLINE も確かめていない。

ほかはビルドを変えずに直せる(ポリシーの本文、AdMob の設定、審査メモの書き方)。詳しくは 3 章。

---

## 1. 調査結果

### ② ゲームの目的・対象者
- **概要:** 横スクロールの自動ランナー型アクション。
  - キャラは自動で走り、プレイヤーはフリックでジャンプと攻撃を行う。
  - 敵とボスを倒し、どこまで遠くへ走れるかを競う。
  - ランの途中で得るカードでキャラを強くする(ローグライト)。
  - 途中で「脱出」すると、集めた MILE(ゲーム内通貨)を持ち帰れる。倒れると失う。
- **規模**(Build 9 に入っていることを確認)[ソース]:
  - 操作できるキャラ 14 人
  - マップ 4 つ(荒野街道・自然洞窟・天空回廊・終盤の隠しマップ)と練習用の闘技場
  - カード 200 枚
  - ソロのランキング(参加は任意)
  - 最大 8 人のマルチ(LOCAL / ONLINE、協力 CO-OP と対戦 VERSUS)
  - 30 言語
- **想定プレイヤー:**
  - スマホで短い時間に遊ぶアクション・ローグライトの好きな人。ポリシーは 13 歳以上。
  - 年齢区分の回答は App Store Connect にあり、アイリーンには見えない。
- **特徴と価値:**
  - 片手のフリックだけで遊べる。
  - 「もう 1 マイル」を目指す、持ち帰りか続行かの判断。
  - カードの組み合わせによる育成。
  - 友だちとの協力と対戦。
  - 課金なし(iOS)で全部遊べる。

### ③ 利用方法
**起動からソロのランまで** [ソース]
1. 起動 → タイトル → ホーム(部屋の絵)。
   - 初回は、UMP の説明の画面と iOS の ATT のダイアログが出る。[実測]
2. ホームのキャラの欄からキャラを選ぶ。最初は黒剣士だけ。
3. NEXT STAGE の欄からマップを選ぶ。最初は荒野街道だけ。
4. デッキの画面でカードを選ぶ(最大 12 枚)。カードはガチャで集める。ガチャは MILE で引くか、1 日 3 回まで広告で引く。提供割合の表示あり。
5. ホームの扉から出発する。

**ランの中**
- キャラは自動で走る。
- 操作:
  - 上フリック: ジャンプ(空中でもう一度で二段ジャンプ)
  - 前/後ろへフリック: その方向へ攻撃
  - 空中で下フリック: 急降下攻撃
  - タップ: 攻撃
- 初回は操作のガイドが出る。[ソース] Tutorial
- レベルが上がるとカードの 3 択。
- 約 1 km ごとにボス戦がある。最初のボスを倒すと「脱出」が使えるようになる。
- 脱出は、画面を **3 秒長押し**。持ち帰った MILE は RESULT の画面に出る。
- 倒れると FAILED になり、そのランの MILE と記録は失う。
  - FAILED の結果画面では、インタースティシャル広告が出る(起動から 5 分経ってから、前の広告から 5 分あけて)。
- 脱出に成功すると、任意のリワード広告で MILE が 2 倍になる。

**ONLINE**
1. ホーム → マルチ → ONLINE PLAY → CO-OP か VERSUS を選ぶ。
2. 部屋を作るか、一覧から参加する(QUICK JOIN あり)。
   - 部屋の名前は自動の「ROOM xxxx」。入力欄は無い。[ソース]
   - 部屋は公開のみ(参加コードなし)。
3. HOST が「ゲーム開始」→ マップを選ぶ → 出発。**1 人でも開始できる**。[ソース]
4. 部屋の中の会話は定型文だけ(自由入力なし、文の番号だけを送る)。[ソース] QuickChat
- 通信は Unity Relay を通る(DTLS)。

**LOCAL**
- 同じ Wi-Fi の端末同士で遊ぶ(自動発見+IP の手入力)。iOS では動かないおそれがある(結論 2)。

**ログイン・アカウント**
- ログインもアカウント作成も**不要**。メールやパスワードは無い。
- Unity Authentication の匿名サインインが、端末ごとの匿名のプレイヤー ID を作る。[ソース] OnlineServices
- サインインは、次の機能を使った時だけ。オフラインでもソロは遊べる。
  - ONLINE
  - ランキングの参加・表示
  - データの削除
- **アカウントの削除あり**: 設定 → データとプライバシー → データの削除。
  - 消す物: サーバーのランキングの記録、送った記録の履歴、匿名のプレイヤー ID。
  - production で削除できることを 2026-10-27 に確認済み。

**ユーザー生成コンテンツ**
- コードネーム(最大 16 文字の自由入力)。
  - ランキングに参加する時と、ONLINE の部屋で、他の人に見える。
  - 制御文字を取り除くだけで、言葉のフィルターは無い。[ソース] omm_set_name.js
  - 「本名などの個人情報は入れないでください」と表示している。
- ランキングへの参加は任意(公開に同意した時だけ)。
- 自由なチャットは無い。
- **通報・ブロック・不適切な語のフィルターは無い。**
  - 運営側は、UGS の管理画面で記録を消せる。
  - 問い合わせ用のメールアドレスは、設定とポリシーに載っている。

**審査担当者が試すのに必要な条件**
- ログイン情報は不要。デモアカウントも不要。
- 最初から遊べるのは、黒剣士・荒野街道・ソロ・ONLINE・ランキング。
  - ほかのキャラとマップは、走った距離などで解放される。終盤の隠しマップは、長く遊ぶと出てくる。
- ONLINE は 1 台でも部屋を作って開始できる。参加まで試すには 2 台必要。LOCAL は同じ Wi-Fi の 2 台が必要。
- 広告: Build 9 ではリワード広告が読み込めず、「広告を準備中です」と出ることがある。[実測]
  - 原因は、AdMob 側の審査と紐付けの前で配信が制限されていることと見ている(cbab6fad の調査)。
  - 広告が出なくても、ゲームは止まらない。

### ④ 外部サービス
| 用途 | サービス(正式名称) | Build 9 の版 |
|---|---|---|
| 広告 | **Google Mobile Ads SDK**(Google AdMob、iOS 用) | 13.13.0 [IPA] |
| 同意 | **Google User Messaging Platform(UMP) SDK** | 3.1.0 [IPA] |
| 認証 | **Unity Authentication**(匿名サインイン) | 3.8.1 |
| ランキング | **Unity Leaderboards** | 2.3.4 |
| ランキングのサーバー処理(記録の受付・名前・削除) | **Unity Cloud Code**(4 本) | 2.10.4 |
| データ保存(ランの受付、90 日) | **Unity Cloud Save**(Cloud Code から) | — |
| オンラインの部屋 | **Unity Multiplayer Services**(Sessions/Lobby) | 2.4.1 |
| 通信の中継 | **Unity Relay**(DTLS) | 同上 |
| 中継の地域選び | Unity QoS | 1.5.1 |
| 基盤 | Unity Gaming Services Core / Wire | 1.18.0 / 1.6.2 |
| 日付の確認(広告ガチャの 1 日の回数) | Google の接続確認の URL(connectivitycheck.gstatic.com、応答の時刻だけを読む) | — |

- 使っていない物: Unity Analytics / Cloud Diagnostics / Performance Reporting(すべて無効)。Firebase、Facebook、Adjust などほかの SDK も無い。[IPA]
- UGS の環境は **production に固定**。[ソース][IPA]
- **広告は本番の設定**(OMM_ADS_PROD)。[IPA]
  - アプリ ID: `…~1910097904`
  - リワード: `…/2045829270`
  - インタースティシャル: `…/6532915373`
  - Google のテスト用ユニットの参照は 0。
- 外部のリンク: プライバシーポリシー(sites.google.com)と、お問い合わせのメール。

### ⑤ 地域差
- **国で機能を分ける処理は無い。**[ソース] 国・地域を読むコードが無い。
- **言語:**
  - 30 言語(ja, en, zh-Hans, zh-Hant, ko, id, ms, vi, th, fil, my, km, lo, hi, bn, ta, fr, de, es, pt-BR, it, pl, uk, ru, tr, cs, ro, ar, fa, sw)。
  - 端末の言語で自動に選び、設定で変えられる。
  - 遊べる内容は全言語で同じ。アラビア語・ペルシャ語は右から左に表示する。
- **広告:**
  - UMP の同意の画面は、法律で必要な地域だけに出る。どの地域で出すかは Google の判定と AdMob の設定で決まる(EEA・英国など)。
  - その地域では、設定に「広告のプライバシー」の行が出る。
  - ATT のダイアログは全地域で出る。EEA・英国では、同意の後の次の起動で出る。
  - 配信される広告の量は、地域と AdMob で変わる。
- **オンライン:**
  - 地域の制限は無い。Relay は近い地域を自動で選ぶ。
  - サーバーに届かない国では使えない(中国本土で Google・Unity のサービスに届くかは未確認[推測])。
- **iOS Build 9 での実際の制限:**
  - iPhone 専用。
  - 課金なし。
  - LOCAL は動かないおそれあり。
  - 配信する国は App Store Connect の設定次第で、アイリーンには見えない。
    - 中国本土は、ゲームの配信に政府の許可番号が要る。そのため、配信の対象から外すのが普通(マスターの確認が必要)。

### ⑥ 権利関係
- **絵:** マスターの申告と、ダウンロードの記録・C2PA で確認。[AssetProvenance_2026-10-07]
  - キャラ・敵・ボス・背景・UI・エフェクトは、ほぼすべて ChatGPT(画像生成)と Grok で作った物。マスター自身が作った物と、アイリーンがマスターの ChatGPT で作った物がある。
  - 加工(切り出し・透過・並べ替え)はプロジェクトのツールで行った。
- **音:** ゲームの音 291 件を権利管理表に記録。[AudioProvenance_2026-10-23]
  - 効果音: プロジェクトのスクリプトで作った物と、ChatGPT で作った物(33 件)。
  - BGM:
    - ChatGPT で作曲した MIDI を、MuseScore 4 と音源 MS Basic(MIT ライセンス)で音にした物。
    - スクリプトで作った物。
  - 外部の曲・市販の素材集は使っていない。
- **外部のライセンス:**
  - MS Basic SoundFont(MIT)と、各ライブラリ(Newtonsoft.Json などの MIT、Unity Companion License、Google Mobile Ads)。
  - ゲーム内の「ライセンス」の画面に本文を載せている。
- **フォント:**
  - 文字は Unity に組み込みのフォントと、端末の OS のフォント。フォントのファイルは配っていない。
  - エンドロールの大きな文字は Palatino Linotype を元に描いた絵。使ってよいかは**未確認**(前からの課題)。
- **第三者の著作物・商標:**
  - 既存の作品のキャラ・名前・ロゴ・音楽は使っていない(確認できた範囲)。
  - タイトル「One More Mile」は一般の英語の言い回し。商標の調査はしていない。
- **規制のあるサービス:** **提供していない。**
  - 賭け事・現金の賞品・暗号資産・医療・金融・出会い・VPN は無い。
  - ガチャはゲーム内で稼いだ MILE か広告で引く。現金では引けない。提供割合を表示している。

---

## 2. Apple に答えられる確定情報
- 課金なし(⑦)。ログイン不要(匿名の ID だけ)。アプリ内でアカウントを削除できる。
- 外部サービスの一覧(④ の表)。広告は本番の AdMob。UGS は production。
- 国で機能を分けていない。30 言語。同意の画面は法律が求める地域だけ。
- 素材は自作と AI 生成(ChatGPT・Grok)。外部のライセンスは MS Basic(MIT)と各ライブラリだけで、ゲーム内に表示している。
- 規制のあるサービスなし。ガチャは現金と無関係で、提供割合を表示している。

## 3. 未確認事項と審査のリスク
| # | 内容 | リスク | ビルドを変えずにできること |
|---|---|---|---|
| R1 | コードネームの UGC に、フィルター・通報・ブロックが無い(基準 1.2) | **高** | (a) 正直に書いた上で、メールでの通報と 24 時間以内の削除を約束する。<br>(b) サーバーの Cloud Code(omm_set_name / omm_submit_run)に不適切な語のフィルターを足す。production の変更なので、マスターの承認が要る。<br>これらで足りないと言われたら、新しいビルド(通報・非表示)が必要 |
| R2 | LOCAL PLAY が iOS で動かないおそれ(multicast の権限・ローカルネットワークの説明文が無い) | **中〜高** | iPhone 2 台で確かめる。動かない場合: (a) 審査メモで「LOCAL は同じ Wi-Fi の 2 台が必要」と書く(動かない物を動くとは書かない)。(b) Apple に multicast の権限を申請する。(c) 次のビルドで iOS の LOCAL を隠す。どれにするかはマスターが決める |
| R3 | iOS の実機で ONLINE を確かめていない | 中 | TestFlight で、1 台で部屋を作り、開始できるかを確かめる |
| R4 | Build 9 でリワード広告が読み込めない(MILE 2 倍と広告ガチャが「準備中」) | 低〜中 | 審査メモに書く。AdMob 側の承認の後に出る見込み |
| R5 | プライバシーポリシーの本文が iOS と合っていない(購入は Google Play、削除は問い合わせから、IDFA/ATT) | 中(5.1.1) | **マスターが公開ページを直す**(ビルド不要)。直したかは未確認 |
| R6 | 年齢区分・配信する国(中国本土)・App のプライバシーの回答 | 中 | App Store Connect でマスターが確かめる |
| R7 | iOS のライセンス画面の見出しが「Applies to: Android, Windows」のまま | 低 | 次のビルドで直す |
| R8 | エンドロールの文字(Palatino 由来)と、拳銃士の走りのコマ(マスター提供の GIF、出どころは Grok と見ているが未確認)の権利 | 低(審査では見えにくい) | マスターが出どころを確かめる |

## 4. Apple への英文案と日本語訳
審査への返信は、マスターが App Store Connect から送る。[ ] の所はマスターが確かめてから。

### 英文
> Thank you for your review. Below is the information requested for One More Mile 1.0.0 (build 9). In-app purchase information (item 7) is answered separately: this version has no in-app purchases. A screen recording on a physical device (item 1) will follow.
>
> **2. Purpose and audience**
> One More Mile is a side-scrolling auto-runner action game. The character runs automatically; the player swipes to jump and attack, defeats enemies and bosses, and tries to run as far as possible. Cards collected during play strengthen the character (roguelite). After the first boss, the player can "escape" to keep the in-game currency (MILE) earned in that run, or keep running and risk losing it. The game includes 14 characters, 4 maps plus a practice arena, 200 cards, an optional solo leaderboard, and online/local multiplayer (up to 8 players, co-op and versus). It is intended for players aged 13 and over who enjoy short action sessions on a phone.
>
> **3. How to use the app**
> - No login or account creation is required. On first launch, a consent/explanation screen (Google UMP) and the system App Tracking Transparency prompt are shown.
> - Solo play: Home screen → choose a character (character panel) → choose a map (NEXT STAGE) → choose cards in the deck screen → tap the door to start. Controls: swipe up to jump (swipe up again in the air for a double jump), swipe left/right to attack in that direction, swipe down in the air for a dive attack, tap to attack. A short tutorial explains the controls on the first run. Boss battles occur about every 1 km. After the first boss is defeated, holding a finger on the screen for 3 seconds escapes the run and shows the RESULT screen.
> - At the start, the swordsman and the first map (Wasteland Road) are available; other characters and maps unlock by distance reached in play.
> - Online play: Home → Multi → ONLINE PLAY → choose CO-OP or VERSUS → create a room or join one from the list. The host can tap "Start Game" alone, so online play can be tried with one device; joining requires a second device. Rooms have automatic names ("ROOM xxxx"). In-room communication is limited to preset phrases; there is no free-text chat.
> - [Local play requires two devices on the same Wi-Fi network.]
> - Unity Authentication creates an anonymous player ID on the device only when online features (online play, leaderboard, data deletion) are used. No email, password or personal information is collected. The account and server data can be deleted in the app: Settings → Data & Privacy → Delete Data.
> - User-generated content is limited to an optional nickname (up to 16 characters) shown on the leaderboard (only if the player opts in) and to other players in online rooms. There is no free-text chat. Players can report inappropriate nicknames to [contact email], and we remove them within 24 hours.
> - Rewarded ads may not be available yet in this build while the AdMob account is pending approval; in that case the game shows "Ad is loading. Please try again in a moment" and continues normally.
>
> **4. Third-party services**
> - Google Mobile Ads SDK (Google AdMob) 13.13.0: rewarded and interstitial ads (production ad units).
> - Google User Messaging Platform SDK 3.1.0: consent (GDPR) and the ATT explanation.
> - Unity Gaming Services, production environment:
>   - Authentication: anonymous sign-in.
>   - Leaderboards: solo rankings.
>   - Cloud Code and Cloud Save: leaderboard submission, nickname updates and account deletion.
>   - Multiplayer Services (Sessions/Lobby) and Relay: online rooms and encrypted relay connections.
>   - QoS: relay region selection.
> - connectivitycheck.gstatic.com: only the server time is read, to reset the daily ad limit.
> - No analytics or other tracking SDKs are included.
>
> **5. Regional differences**
> No features are restricted by country. The app supports 30 languages; the language is chosen from the device setting and can be changed in Settings, and gameplay is identical in all languages. The consent screen is shown only in regions where it is legally required (such as the EEA and UK), and ad availability varies by region. Online play is available wherever Unity services can be reached; the relay region is chosen automatically.
>
> **6. Rights and content**
> All game content was created by the developer, including artwork generated with AI tools (ChatGPT, Grok) under the developer's direction. The developer also made the sound effects and music: some with AI tools and scripts, and some by rendering AI-composed MIDI with MuseScore and the MS Basic SoundFont (MIT license). No third-party characters, trademarks or copyrighted music are used. Open-source licenses (MIT, Unity Companion License, Google Mobile Ads) are shown in Settings → Licenses. The app does not provide gambling, real-money prizes, cryptocurrency or any other regulated service. The in-game card draw uses only in-game currency earned by playing, or a rewarded ad; it cannot be bought with real money, and the drop rates are shown in the game.

### 日本語訳
> ご確認ありがとうございます。One More Mile 1.0.0(ビルド 9)について、求められた情報をお知らせします。アプリ内課金(7)は別に回答しています。このバージョンにアプリ内課金はありません。実機の画面の録画(1)は後日お送りします。
>
> **2. 目的と対象**
> 横スクロールの自動ランナー型アクションゲームです。キャラは自動で走り、プレイヤーはスワイプでジャンプと攻撃をして、敵とボスを倒しながら、どこまで遠くへ走れるかに挑みます。プレイ中に集めるカードでキャラを強くします(ローグライト)。最初のボスの後は「脱出」して、そのランで得たゲーム内通貨(MILE)を持ち帰るか、失う危険を負って走り続けるかを選べます。キャラ 14 人、マップ 4 つと練習用の闘技場、カード 200 枚、任意のソロランキング、オンライン/ローカルのマルチ(最大 8 人、協力と対戦)があります。短い時間でアクションを楽しみたい 13 歳以上の方を想定しています。
>
> **3. 使い方**
> - ログインやアカウント作成は不要です。初回の起動で、同意と説明の画面(Google UMP)と、iOS の ATT のダイアログが出ます。
> - ソロ: ホーム → キャラを選ぶ(キャラの欄)→ マップを選ぶ(NEXT STAGE)→ デッキの画面でカードを選ぶ → 扉をタップして出発。操作は次のとおりです。上スワイプでジャンプ(空中でもう一度で二段ジャンプ)、左右のスワイプでその方向へ攻撃、空中で下スワイプで急降下攻撃、タップで攻撃。初回のランでは操作の説明が出ます。約 1 km ごとにボス戦があり、最初のボスを倒した後は、画面を 3 秒長押しすると脱出して RESULT の画面になります。
> - 最初は剣士と最初のマップ(荒野街道)が使えます。ほかのキャラとマップは、走った距離で解放されます。
> - オンライン: ホーム → マルチ → ONLINE PLAY → CO-OP か VERSUS → 部屋を作るか、一覧から参加します。HOST は 1 人でも開始できるので、1 台で試せます。参加を試すには 2 台目が要ります。部屋の名前は自動(「ROOM xxxx」)です。部屋の中の会話は定型文だけで、自由入力のチャットはありません。
> - [ローカルは、同じ Wi-Fi の 2 台が必要です。]
> - Unity Authentication は、オンラインの機能(オンラインプレイ、ランキング、データの削除)を使った時だけ、端末に匿名のプレイヤー ID を作ります。メール・パスワード・個人情報は集めません。アカウントとサーバーのデータは、アプリの中(設定 → データとプライバシー → データの削除)で削除できます。
> - ユーザー生成コンテンツは、任意のコードネーム(16 文字まで)だけです。ランキング(参加した場合だけ)と、オンラインの部屋で他の人に見えます。自由なチャットはありません。不適切なコードネームは [問い合わせのメール] へ通報でき、24 時間以内に削除します。
> - このビルドでは、AdMob アカウントの承認待ちのため、リワード広告がまだ出ない場合があります。その場合は「広告を準備中です。少し待ってからお試しください」と出て、ゲームはそのまま続きます。
>
> **4. 外部のサービス**
> - Google Mobile Ads SDK(Google AdMob)13.13.0: リワード広告とインタースティシャル広告(本番の広告ユニット)。
> - Google User Messaging Platform SDK 3.1.0: 同意(GDPR)と ATT の説明。
> - Unity Gaming Services(production 環境):
>   - Authentication: 匿名のサインイン。
>   - Leaderboards: ソロのランキング。
>   - Cloud Code と Cloud Save: ランキングへの記録の送信、コードネームの変更、アカウントの削除。
>   - Multiplayer Services(Sessions/Lobby)と Relay: オンラインの部屋と、暗号化した中継の通信。
>   - QoS: 中継の地域の選択。
> - connectivitycheck.gstatic.com: 1 日の広告の回数を切り替えるため、サーバーの時刻だけを読みます。
> - 分析やトラッキングの SDK は入っていません。
>
> **5. 地域差**
> 国によって使えない機能はありません。30 言語に対応しています。言語は端末の設定から選ばれ、設定で変えられます。遊べる内容は全言語で同じです。同意の画面は、法律が求める地域(EEA・英国など)だけで出ます。広告の配信は地域で異なります。オンラインは、Unity のサービスに接続できる所ならどこでも使え、中継の地域は自動で選びます。
>
> **6. 権利と内容**
> ゲームの内容は、すべて開発者が作りました。絵は、開発者の指示で AI(ChatGPT・Grok)を使って作った物を含みます。効果音と音楽も開発者が作りました。AI とスクリプトで作った物と、AI が作曲した MIDI を MuseScore と MS Basic SoundFont(MIT ライセンス)で音にした物があります。第三者のキャラ・商標・著作権のある音楽は使っていません。オープンソースのライセンス(MIT、Unity Companion License、Google Mobile Ads)は、設定 → ライセンスに表示しています。賭け事・現金の賞品・暗号資産などの規制のあるサービスは提供していません。ゲーム内のカードのガチャは、遊んで得たゲーム内通貨か、リワード広告だけで引けます。現金では買えず、提供割合はゲーム内に表示しています。

### 送る前にマスターが決める・確かめること
1. **R1:** 「メールでの通報と 24 時間以内の削除」を約束してよいか。約束しない場合は、その文を消す(ただし 1.2 で差し戻されやすくなる)。
2. **R2:** LOCAL を iPhone 2 台で確かめる。動かない場合は、[ ] の文を「Local play is not supported on iOS in this version.」に変えるかどうか。この場合、ゲームの中には LOCAL のボタンが残る。
3. **[contact email]:** ゲームとポリシーに載っている問い合わせ先に差し替える。
4. **R5:** ポリシーの公開ページを iOS に合わせたか。
