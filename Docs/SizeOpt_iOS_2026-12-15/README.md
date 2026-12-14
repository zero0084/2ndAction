# iOS 1.0.1 (Build 11) 容量の最適化(2026-12-15)

マスター承認: 軽量化を入れた 1.0.1 / Build 11。ビルドと Apple への提出はエステルが Unity Cloud から行う。

## 調べたこと(Unity Cloud と同じ、新しい場所での iOS の取り込み)
- 画像 3,005 枚(GitHub の main)に iOS の個別の設定は無く、自動の形式: ASTC 6x6 が 2,939 枚、ASTC 4x4(高画質の指定)が 64 枚、無圧縮 2 枚(ロゴ・NEW の印)。
  - Android の第1・第2段階(4x4 → 5x5)より、iOS は最初から軽い。iOS にその変更は入れない(4x4 に戻すこともしない)。
- iOS の画像の見積もりは約 689 MB。うち BossAnim が約 320 MB(Android は最大 1024 に縮めているが、iOS は元の大きさ 1700px まで)。

## 試して入れなかったもの
- BossAnim を iOS も最大 1024 に: 約 149 MB 減るが、iPhone の画面の大きさで比べて普段 −2.4 dB、ボス戦の一番の寄りで約 −7 dB(基準 5 dB 以内)。ボスごとの拡大率も違うため不採用。
- BossAnim を ASTC 8x8 に(解像度・PPU はそのまま): 大きいボス 5 種 × 3 コマを実際に iOS の取り込みで比べ、元の大きさで 6x6 から −3.6〜−4.7 dB、SSIM 0.949〜0.981(基準 0.99)。細かい鱗・輪郭がはっきり甘くなるため不採用。
- ほかの大きな絵(1 枚 1 MB 未満)、カードの枠(いろいろな画面で UI として出し、大きさがはっきりしない)、死神三姉妹(1.8 MB)、4x4 の 64 枚(3.7 MB)は触らない。

## 入れたもの
- `Assets/Editor/TextureImportRulesIos.cs`(新): iPhone の取り込みの設定だけを決める。今は `Resources/CardCategoryIcons/` の 7 枚を最大 256・ASTC 6x6(今と同じ形式)に。元の絵・Default・Android・Windows の設定は変えない。新しい取り込み(Unity Cloud)でも掛かる。
  - 表示はカードの幅の 13.5%(詳細の拡大でも約 50 単位 = iPhone で 60〜100px)、デッキの欄 38・合成 34 単位。Android も 256。
  - 1 枚 705,600 B → 30,512 B、7 枚で約 4.73 MB 減(iOS の取り込みの実測)。
  - 表示の大きさ(100 / 60 / 40px、ミップマップなし)で、今の 1256px より理想に近い(+4〜+9 dB。縮小のざらつきが減る)。
- 7 枚の .meta: iPhone の欄だけ(overridden 1 / maxTextureSize 256 / textureFormat 50 = ASTC 6x6)。
- `IosVersion.BuildNumber` = 11(Version 1.0.1 のまま、iPhone 専用のまま)。
- お知らせ: 効果が小さいので新しい項目は足さない(既存の 469 のまま)。

## 確認
- ReleaseCompileCheck.RunAll: windows / android / ios とも OK。
- IosReleaseAudit: NG 0 / WARN 0(Version / Build 1.0.1 / 11、iPhone 専用、ATT、AdMob の ID、本番ユニット)。
- ProductionConfigAudit: NG 0 / WARN 1(この PC の iOS の定義はテスト広告 = いつもどおり。本番広告 OMM_ADS_PROD は Unity Cloud の App Store 用の設定で足す)。
- 取り込みの決まりを掛け直して 0 枚(設定が保たれる)。
