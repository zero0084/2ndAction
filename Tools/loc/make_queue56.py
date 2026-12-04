# 2026-12-05 お知らせ 468(正式公開の版)の文 9 件(ID 11450〜11458、keys_extra56.tsv)の訳の依頼。日本語はエステルの確認済み(日本語の確認 56)。
#   python -I -X utf8 make_queue56.py [langs_per_msg=5]  → est56/queue56.json
import io, json, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, '..', '..'))
LOC = os.path.join(ROOT, 'Unity', '2ndAction', 'Assets', 'Resources', 'Localization')
LANGS = "en ar bn cs de es fa fil fr hi id it km ko lo ms my pl pt-BR ro ru sw ta th tr uk vi zh-Hans zh-Hant".split()
keys = [l.rstrip('\n').split('\t') for l in io.open(os.path.join(HERE, 'keys_extra56.tsv'), encoding='utf-8') if l.strip()]
REF = ['終焉ノ路', '死神の乱入まで {0}秒', 'ガチャ', 'チュートリアル完了報酬', 'お知らせ', 'タイトル画面の文字を大きく、見やすくしました。',
       'Android 版で、広告なしパス（買い切り）を購入できるようになりました。設定の「広告なしパス」から購入、または購入の復元ができます。',
       'ガチャで、最後に出発したマップのカードが70%、共通のカードが30%の割合で出るようになりました。割合は「提供割合」で確認できます。']

def table(code):
    t = json.load(io.open(os.path.join(LOC, code + '.json'), encoding='utf-8'))
    return dict(zip(t['k'], t['v']))

per = int(sys.argv[1]) if len(sys.argv) > 1 else 5
groups = [LANGS[i:i + per] for i in range(0, len(LANGS), per)]
msgs = []
for gi, g in enumerate(groups):
    refs = []
    for c in g:
        t = table(c)
        refs.append(f'[{c}] ' + ' | '.join(f'{j} → {t[j]}' for j in REF if j in t))
    body = '\n'.join(f'{k[0]}\tJA: {k[3]}\t({k[2]})' for k in keys)
    text = (f'【訳 56-{gi + 1}】言語: {", ".join(g)}(この返信はこの言語だけ)\n'
            'エステル、さっき確認してもらった「お知らせ」468 の9つの文(直してもらった後の文)の訳をお願いします。'
            'タイトル画面の「お知らせ」に出る、一般のプレイヤー向けの文です。自然で読みやすく。'
            'FINAL EVOLUTION / TOUGH ENEMIES / VERSUS / CO-OP / MILE / Lv はそのまま英字で。数字(50/200/12/5/10/5,000)は残す。'
            '下の「参考」は各言語の既存の訳なので、用語(終焉ノ路・死神の乱入・ガチャ・チュートリアル・お知らせ)と文の調子をそろえてください。\n'
            '返してほしい形: 1つのコードブロックに「ID<TAB>[言語コード]<TAB>訳」を1行ずつ(原文の JA: は書かない)。\n\n'
            + body + '\n\n参考(既存の訳):\n' + '\n'.join(refs))
    msgs.append(text)
json.dump(msgs, io.open(os.path.join(HERE, 'est56', 'queue56.json'), 'w', encoding='utf-8'), ensure_ascii=False)
print(f'keys {len(keys)}  messages {len(msgs)}  max chars {max(len(m) for m in msgs)}')
