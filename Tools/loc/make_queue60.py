# 2026-12-12 走行中の操作ヒントの文 12 件(ID 11528〜11539、keys_extra60.tsv)の訳の依頼。日本語はエステルの確認済み(日本語の確認 60、4 件の直しを反映)。
#   python -I -X utf8 make_queue60.py [langs_per_msg=5]  → est60/queue60.json
import io, json, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, '..', '..'))
LOC = os.path.join(ROOT, 'Unity', '2ndAction', 'Assets', 'Resources', 'Localization')
LANGS = "en ar bn cs de es fa fil fr hi id it km ko lo ms my pl pt-BR ro ru sw ta th tr uk vi zh-Hans zh-Hant".split()
keys = [l.rstrip('\n').split('\t') for l in io.open(os.path.join(HERE, 'keys_extra60.tsv'), encoding='utf-8') if l.strip()]
REF = ['攻撃', 'ジャンプ', '下攻撃', '上へフリック', '下へフリック', '画面を3秒長押し', 'マウスの左ボタンを3秒長押し', '{0}を3秒長押し',
       '条件達成! 帰還すると確定します', '帰還の印', '急降下の極み', '遊び方', '操作']

def table(code):
    t = json.load(io.open(os.path.join(LOC, code + '.json'), encoding='utf-8'))
    return dict(zip(t['k'], t['v']))

per = int(sys.argv[1]) if len(sys.argv) > 1 else 5
groups = [LANGS[i:i + per] for i in range(0, len(LANGS), per)]
body = '\n'.join(f'{k[0]}\tJA: {k[3]}\t({k[2]})' for k in keys)
msgs = []
for gi, g in enumerate(groups):
    refs = []
    for c in g:
        t = table(c)
        refs.append(f'[{c}] ' + ' | '.join(f'{j} → {t[j]}' for j in REF if j in t))
    head = (f'【訳 60-{gi + 1}】言語: {", ".join(g)}(この返信はこの言語だけ)\n'
            + ('エステル、確認ありがとう。4 件の直し(11529・11531・11533・11539)はすべて入れました。\n'
               '下の 12 の文(JA:)の訳をお願いします。走行中に画面の右下に小さく出る操作ヒント(2 列の表: 左が入力、右が効果)なので、とにかく短く。'
               '11530〜11538 は名詞句か短い動詞句で、文末の句点は付けない。11531 は「{0}(空中で再度)」、11533 は「{0}(空中)」の形で、{0} には「上へフリック」「下へフリック」やキーの名前([W] [↑] など)が入るので、'
               '{0} を先頭に置き、条件を後ろの括弧に(言語として不自然なら語順は変えてよい)。11538 の「帰還」は長押しで走りを終えて持ち帰る操作(参考の「帰還すると確定します」と同じ語)。'
               '11528 は設定の行の短い見出し、11529 はその下の小さな注記、11539 はお知らせの 1 行。OFF は英字のまま。\n'
               '下の「参考」は各言語の既存の訳なので、攻撃・ジャンプ・下攻撃・上へフリック・下へフリック・帰還の語はそろえてください。\n'
               if gi == 0 else
               'エステル、ありがとう。同じ 12 の文(60-1 と同じ JA と注意書き)を、次の言語でお願いします。{0} はそのまま、OFF は英字のまま、とにかく短く。\n')
            + '返してほしい形: 1つのコードブロックに「ID<TAB>[言語コード]<TAB>訳」を1行ずつ(原文の JA: は書かない)。\n\n')
    text = head + (body + '\n\n' if gi == 0 else '') + '参考(既存の訳):\n' + '\n'.join(refs)
    msgs.append(text)
json.dump(msgs, io.open(os.path.join(HERE, 'est60', 'queue60.json'), 'w', encoding='utf-8'), ensure_ascii=False)
print(f'keys {len(keys)}  messages {len(msgs)}  max chars {max(len(m) for m in msgs)}')
