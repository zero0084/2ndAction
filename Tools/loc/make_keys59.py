# 2026-12-11 夜 初回アップデート 469 の各画面の初回ガイドの文(ID 11497〜11527、LocGuide.cs)を C# から読んで keys_extra59.tsv を作る(日本語は C# が元)
#   python -I -X utf8 make_keys59.py
import io, os, re

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.abspath(os.path.join(HERE, '..', '..', 'Unity', '2ndAction', 'Assets', 'Scripts'))
FILES = [os.path.join(SRC, 'Tutorial', 'LocGuide.cs')]

CTX = {
    11497: ('ui', '設定の行の名前(左の短い見出し)'),
    11498: ('button', '設定のボタン: 全部の画面のガイドを、もう一度見られるようにする'),
    11499: ('ui', '設定のボタンの下の説明'),
    11500: ('guide', 'ホームのガイド 1/3(ガチャの札を光らせる)'),
    11501: ('guide', 'ホームのガイド 2/3(デッキ編集の札)'),
    11502: ('guide', 'ホームのガイド 3/3(出発の札)'),
    11503: ('guide', 'ガチャのガイド 1/2({0}=1回の MILE、500)。MILE を初めて 500 持った時にホームで出す'),
    11504: ('guide', 'ガチャのガイド 2/2(提供割合のボタン)'),
    11505: ('guide', 'デッキ編集のガイド 1/3(所持カードの一覧)'),
    11506: ('guide', 'デッキ編集のガイド 2/3(デッキの枠、{0}=12)。ランの途中のカード選択の候補はデッキから出る'),
    11507: ('guide', 'デッキ編集のガイド 3/3(デッキの切り替えの帯、{0}=8)'),
    11508: ('guide', 'カード合成のガイド 1/3(一覧)'),
    11509: ('guide', 'カード合成のガイド 2/3(メインカード・素材カードの枠)'),
    11510: ('guide', 'カード合成のガイド 3/3(合成のボタン)。使ったカードは無くなる'),
    11511: ('guide', 'マップ選択のガイド 1/3'),
    11512: ('guide', 'マップ選択のガイド 2/3(出発のボタン)'),
    11513: ('guide', 'マップ選択のガイド 3/3(疾走出発のボタン。一人で遊ぶ時だけ)'),
    11514: ('guide', 'キャラクター選択のガイド 1/3(左右に送るキャラの並び)'),
    11515: ('guide', 'キャラクター選択のガイド 2/3(性能の板。ライフ・パワー・速度・COMBO は画面の項目名)'),
    11516: ('guide', 'キャラクター選択のガイド 3/3(決定のボタン)'),
    11517: ('guide', 'マルチプレイの最初の画面(Android/Windows)。LOCAL PLAY / ONLINE PLAY は英字のまま'),
    11518: ('guide', 'マルチプレイの最初の画面(iOS: LOCAL PLAY が無いので案内しない)'),
    11519: ('guide', 'マルチのモードの画面 1/2(CO-OP は英字のまま)'),
    11520: ('guide', 'マルチのモードの画面 2/2(VERSUS は英字)。死神=後ろから迫る敵、最後尾=いちばん後ろを走る人'),
    11521: ('guide', 'マルチの「部屋を作成/部屋に参加」の画面'),
    11522: ('guide', 'ランキングのガイド 1/2(参加しないでもよい)'),
    11523: ('guide', 'ランキングのガイド 2/2(参加すると公開される物)'),
    11524: ('guide', 'プロフィールのガイド 1/2(戦績)'),
    11525: ('guide', 'プロフィールのガイド 2/2(バッヂの枠)'),
    11526: ('guide', 'マルチのラン中に1回だけ、WORLD EFFECT の行の近くに数秒出す小さな吹き出し(ボタン無し)'),
    11527: ('notes', 'お知らせ 469 の1行(箇条書き)。「ガイドをもう一度見る」は 11498 のボタン名と同じ訳にする'),
}

pat = re.compile(r'public const string \w+ = "((?:[^"\\]|\\.)*)";\s*// ID (\d+)')
found = {}
for f in FILES:
    for line in io.open(f, encoding='utf-8-sig'):
        m = pat.search(line)
        if m and 11497 <= int(m.group(2)) <= 11527:
            found[int(m.group(2))] = m.group(1).replace('\\"', '"')
missing = [i for i in CTX if i not in found]
if missing: raise SystemExit(f'missing ids: {missing}')
with io.open(os.path.join(HERE, 'keys_extra59.tsv'), 'w', encoding='utf-8', newline='\n') as w:
    for i in sorted(CTX):
        w.write(f'{i}\t{CTX[i][0]}\t{CTX[i][1]}\t{found[i]}\n')
print(f'keys_extra59.tsv: {len(CTX)} rows')
