# YouTube Shorts 版(縦)の編集データ — 作り直し方

対象: 4人 VERSUS 第3版と同じ試合 real9(`run/real9/quad_raw.mkv`、4 人の画面を同じ時計で 2x2 に録画した 1 本)

## 使うもの
| もの | 場所 | 役目 |
|---|---|---|
| 編集の設計図(EDL) | `edl_real9.json` | 区切り・倍率・各自の距離/順位/脱落・死神の位置と時刻(横画面版と同じもの) |
| 映像の組み立て | `Tools/promo_versus/edit_shorts.py` | 4 段の帯・札・死神の㊙・結果発表を描いて 1080×1920/60fps に書き出す |
| 部品 | `Tools/promo_versus/edit.py` | 横画面版の部品(フォント・顔・判子・「？？？」の描き直し)を読み込んで使う |
| 音 | `Tools/promo_versus/audio_shorts.py` | 自作 BGM 2 曲 + 自作の警告音 + 自作の RESULT ジングル |
| 音の仕上げ | `Tools/steam/finalize_audio.py` | AAC 後の真のピークを -1.2 dBTP 以下に |
| 静止画の一覧 | `Tools/promo_versus/stills_shorts.py` | 完成動画から代表的な場面を 1 枚に |

## 手順(Python は codex-runtime の本物を -I -X utf8 で)
```
python Tools/promo_versus/edit_shorts.py edl_real9.json out/v_shorts.mp4 --cause 4=障害物
python Tools/promo_versus/audio_shorts.py edl_real9.json work/sh/bgm_shorts.wav
python Tools/steam/finalize_audio.py out/v_shorts.mp4 work/sh/bgm_shorts.wav out/OneMoreMile_VERSUS4_shorts_v1.mp4 -1.2
```
- 確認用の 1 コマ: `edit_shorts.py edl_real9.json x.mp4 --cause 4=障害物 --still <秒> <png>`
- 一部だけ: `--from <秒> --preview <秒>`

## 変えやすい所(edit_shorts.py の先頭)
| 名前 | 今の値 | 意味 |
|---|---|---|
| `CY0`, `CH` | 88, 267 | 各画面(960×540)から切り出す高さ(元の y 88〜355) |
| `BAND_Y` | 270/580/890/1200 | 帯の上端(帯は 1080×300) |
| `TITLE` / `NOTE` | 「4人VERSUS！ 勝つのは誰だ！？」/ テストプレイの注記 | 上の見出し |
| `TEXT_R` | 930 | 文字の右端(Shorts の右の操作ボタンを避ける) |
| `HOLD` | 2.5 | 最後の画面を止める秒数 |
| `--reveal-name` | なし | 付けると乱入の見出しが「最後尾に死神が迫る！」(付けなければ「？？？」) |
| `--cause N=理由` | 4=障害物 | 死神以外の脱落の理由(real9 の 4P は p4_join.log の NATDIAG「障害物: 壊し切れない」→ HP 0) |

## 死神の狙い先
`run/real9/p1_host.log` の `[NET][TARGET] BOSS ... type=Reaper... Target Px -> Py` を直前の `utc=` の時刻で読む(編集の時に自動)。
real9: 192.9秒 P3 → 198.3秒 P1 → 207.0秒 P3 → 226.8秒 P2 → 241.7秒 なし(録画の秒)。
