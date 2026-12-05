# Google Play 正式公開用 AAB の準備(2026-12-05)

対象: c2afc318(マルチの世界カード/FE の最終確認)+ お知らせ 468(この準備のコミット)。
**Google Play へのアップロード・production への変更は行っていない。鍵・パスワードはこの文書にも Git にも書かない。**

## 10項目の確認

| # | 項目 | 結果 |
|---|---|---|
| 1 | 最新コードの反映 | c2afc318 + お知らせ 468 のコミット。BuildProduction はその時点の作業ツリーを使う |
| 2 | Play 提出済みの番号 | 手元の記録では upload 鍵の AAB は ct455 / ct458(458 がクローズドテスト)。459〜467 はデバッグ署名の確認用 APK で Play に出していない。Play Console の最大値は画面で未確認 |
| 3 | 次の versionCode とお知らせ | Unity の現在値 467 → BuildProduction が 468 に上げる。PatchNotesUi.Latest = 468(一致しないとビルドが止まる仕組み) |
| 4 | パッケージ名 | com.zero0084.action2nd |
| 5 | API / CPU / 方式 | min 26 / target 36、ARM64 のみ、IL2CPP |
| 6 | 署名 | upload 鍵(alias upload)。証明書 SHA-256 は 3C:56:38:89:32:1D:B7:9A:… で ct458.aab の署名者と同じ |
| 7 | 広告・課金 | 本番の AdMob 広告(アプリ ID・インタースティシャル・リワードとも本番ユニット)。OMM_ADS_PROD はこのビルドだけ付く。広告なしパスは購入・復元とも有効(レシートの検証 OMM_IAP_TANGLE、GooglePlayTangle あり) |
| 8 | 開発機能の除外 | ProductionConfigAudit: NG 0(開発専用 36 型は製品版に入らない、製品版の UGS は production)。WARN 1 は iOS の広告テスト設定で Android には関係しない → [audit.md](audit.md) |
| 9 | 通信プロトコル | 25(OMM-NET-25) |
| 10 | 分割と容量 | AAB は splitApplicationBinary=ON(ビルド中だけ切り替え)。同じ中身のテスト署名 AAB で測定: 合計 516.3MB、base 173.2MB(上限 200MB 未満)、UnityDataAssetPack 341.9MB。前回 ct458 の base は 175.8MB |

## お知らせ 468

- `PatchNotesUi.cs` に 468(2026/12/05)の9行を追加。文と 29 言語の訳はエステルの確認済み(ID 11450〜11458、Tools/loc/keys_extra56.tsv)
- タイトル画面の確認(-qaTitleNotes、開発ビルド、-fileSave): ja / en / ar / my とも ALL CHECKS PASSED、例外 0 → `notes/<言語>/`
- 製品版のコンパイル確認(ReleaseCompileCheck.Run): エラー 0

## Unity の版の修正(2026-12-05、エステルの指摘)

- build_closedtest.ps1 / verify_closedtest.ps1 が Unity 6000.5.6f1 に固定されていた(プロジェクトは 11-26 に 6000.6.10f1 へ更新済み。ct458 は更新前の 11-21 に作った物)
- 新しい `Tools/ads/unity_toolchain.ps1` が `ProjectSettings/ProjectVersion.txt` の版を読み、その版の Unity.exe(ProductVersion の版+リビジョンまで一致)と、付属の OpenJDK / SDK / NDK / build-tools / bundletool / Platform API を探す。無い・版が違う時は止まる(別の版へは切り替えない)。build-tools と bundletool は版の番号を固定せず、入っている物から選ぶ
- 使われる版: **Unity 6000.6.10f1 (40e81493c67d)**、OpenJDK 17.0.21、NDK 27.2.12479018、build-tools 36.0.0、bundletool 1.17.2、Platform API 36
- 同時に見つけた不具合: 6000.6.10f1 の OpenJDK では、パスワードなしで鍵の証明書の指紋を読む方法(入力を NUL)が落ちる → verify が「比較なし」で黙って進むところだった。読み方を直し、鍵を渡したのに読めない時は NG にした
- `_build.txt` に `unity=<版>` を記録し(BuildAndroid.cs、エディターのコードだけ)、verify が ProjectVersion.txt の版と比べる

## ビルドの手順(マスターが行う)

パスワードはアイリーンが入力できないため、マスターの PowerShell で行う。Unity Editor は閉じておく。リポジトリの一番上(C:\GameProject\2ndAction)で実行する。

1. 事前確認(パスワード不要・何も書き換えない。すべて OK になること)

```powershell
powershell -ExecutionPolicy Bypass -File Tools\ads\build_closedtest.ps1 -Keystore "C:\GameProject\OneMoreMileKeys\onemoremile-upload.jks" -Alias upload -Production -Check
```

2. ビルド(パスワードを聞かれる。事前確認はここでも自動で行い、NG があればパスワードを聞く前に止まる)

```powershell
powershell -ExecutionPolicy Bypass -File Tools\ads\build_closedtest.ps1 -Keystore "C:\GameProject\OneMoreMileKeys\onemoremile-upload.jks" -Alias upload -Production
```

- パスワードは画面の入力欄で聞かれる(表示されない・保存されない)
- 出力: `Unity\2ndAction\Builds\Production\OneMoreMile_v468.aab`(Play へ上げる)/ `OneMoreMile_v468.apk`(端末確認用)/ `OneMoreMile_v468_build.txt`(使った設定。パスワードは書かれない)
- 失敗した場合は versionCode が 467 に戻る

## ビルド後の確認(パスワード不要)

```powershell
powershell -ExecutionPolicy Bypass -File Tools\ads\verify_closedtest.ps1 -VersionCode 468 -Keystore "C:\GameProject\OneMoreMileKeys\onemoremile-upload.jks" -Alias upload -Dir "Unity\2ndAction\Builds\Production" -Prefix OneMoreMile_v
```

- 2026-12-05 修正: 広告なしパスは購入できる版を合格とするよう判定を更新(11-19 から Play 決済へ接続済みのため)

## 確認の区別

- 自動試験合格: 上記の監査・お知らせの表示・製品版コンパイル
- Android 実機で確認: 未確認(v468 の APK ができたら端末で起動・広告・購入画面を見る)
