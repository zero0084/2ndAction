# 2026-12-11 夜 各画面の初回ガイドの文 31 件(ID 11497〜11527、keys_extra59.tsv)の訳の依頼。日本語はエステルの確認済み(日本語の確認 59)。
#   python -I -X utf8 make_queue59.py [langs_per_msg=3]  → est59/queue59.json
import io, json, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, '..', '..'))
LOC = os.path.join(ROOT, 'Unity', '2ndAction', 'Assets', 'Resources', 'Localization')
LANGS = "en ar bn cs de es fa fil fr hi id it km ko lo ms my pl pt-BR ro ru sw ta th tr uk vi zh-Hans zh-Hant".split()
keys = [l.rstrip('\n').split('\t') for l in io.open(os.path.join(HERE, 'keys_extra59.tsv'), encoding='utf-8') if l.strip()]
REF = ['ガチャ', 'デッキ編集', '出発', '疾走出発', 'カード合成', '提供割合', 'メインカード', '素材カード', '所持カード', '脱落', 'コードネーム',
       'バッヂとチャレンジ', '戦績', 'ランキング', '次へ', 'スキップ', '部屋を作成', '部屋に参加', '速度', '決定', '遊び方',
       '全員の世界カードのLvを合算して敵を強くします。', '死神の乱入まで {0}秒', 'ゲームのバージョンが違うため参加できません。両方を最新版にしてください']

def table(code):
    t = json.load(io.open(os.path.join(LOC, code + '.json'), encoding='utf-8'))
    return dict(zip(t['k'], t['v']))

per = int(sys.argv[1]) if len(sys.argv) > 1 else 3
groups = [LANGS[i:i + per] for i in range(0, len(LANGS), per)]
body = '\n'.join(f'{k[0]}\tJA: {k[3]}\t({k[2]})' for k in keys)
msgs = []
for gi, g in enumerate(groups):
    refs = []
    for c in g:
        t = table(c)
        refs.append(f'[{c}] ' + ' | '.join(f'{j} → {t[j]}' for j in REF if j in t))
    head = (f'【訳 59-{gi + 1}】言語: {", ".join(g)}(この返信はこの言語だけ)\n'
            + ('エステル、確認ありがとう。22件の直しはすべて入れました。ただ 11516 だけ事実が違っていて、キャラ選択の「決定」は出発せず、次のランで使うキャラを決めてホームに戻るだけなので、'
               '「決定すると、次のランはこのキャラで走ります。」にしました(これで問題があれば訳の前に教えて)。\n'
               '下の 31 の文(JA:)の訳をお願いします。各画面の初回ガイドの吹き出し(縦画面の狭いスマホでも出る)なので短く。11497 は設定の行の短い見出し、11498 はボタン(短く)。'
               '11527 の「ガイドをもう一度見る」は 11498 と同じ訳に。MILE / VERSUS / CO-OP / LOCAL PLAY / ONLINE PLAY / WORLD EFFECT / COMBO / Lv / Wi-Fi は英字のまま。{0} はそのまま残す。'
               '下の「参考」は各言語の既存の訳なので、用語(ガチャ・デッキ編集・疾走出発・提供割合・メインカード・素材カード・所持カード・脱落・戦績・バッヂ・死神・世界カード)と文の調子をそろえてください。\n'
               if gi == 0 else
               'エステル、ありがとう。同じ31の文(59-1 と同じ JA と注意書き)を、次の言語でお願いします。英字の語と {0} はそのまま、11527 の「ガイドをもう一度見る」は 11498 と同じ訳。\n')
            + '返してほしい形: 1つのコードブロックに「ID<TAB>[言語コード]<TAB>訳」を1行ずつ(原文の JA: は書かない)。\n\n')
    text = head + (body + '\n\n' if gi == 0 else '') + '参考(既存の訳):\n' + '\n'.join(refs)
    msgs.append(text)
json.dump(msgs, io.open(os.path.join(HERE, 'est59', 'queue59.json'), 'w', encoding='utf-8'), ensure_ascii=False)
print(f'keys {len(keys)}  messages {len(msgs)}  max chars {max(len(m) for m in msgs)}')
