# 2026-12-05 世界共有カード(マルチ)の画面の文 20 件(ID 11430〜11449、keys_extra55.tsv)の訳の依頼。
#   python -I -X utf8 make_queue55.py [langs_per_msg=5]  → est55/queue55.json
# 日本語の文はエステルの確認済み(est55 の 日本語の確認 55)。参考に各言語の既存の訳(用語をそろえる)を付ける。
import io, json, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, '..', '..'))
LOC = os.path.join(ROOT, 'Unity', '2ndAction', 'Assets', 'Resources', 'Localization')
LANGS = "en ar bn cs de es fa fil fr hi id it km ko lo ms my pl pt-BR ro ru sw ta th tr uk vi zh-Hans zh-Hant".split()
keys = [l.rstrip('\n').split('\t') for l in io.open(os.path.join(HERE, 'keys_extra55.tsv'), encoding='utf-8') if l.strip()]
REF = ['ボスのHP', '精鋭の出現率', '獲得EXP', '実効攻撃範囲', '画面情報の表示', '撃破数',
       '敵の出現頻度+10%/Lv。敵撃破・BONUSのMILEも+3%/Lv', '両方成功: 両側の能力をすべて継承(同じ能力は強化量を合算)']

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
    text = (f'【訳 55-{gi + 1}】言語: {", ".join(g)}(この返信はこの言語だけ)\n'
            'エステル、さっき確認してもらった世界共有カードの20の文(直してもらった後の文)の訳をお願いします。'
            'WORLD EFFECT / MILE / EXP / Lv / HP / CO-OP / % はそのまま英字で。{0} はそのまま残す。画面が狭いので短く。'
            '11445(合算=足しただけの量)と 11446(実効=実際に効く倍率)は対になる短い1語で。'
            '下の「参考」は各言語の既存の訳なので、用語(精鋭・獲得EXP・撃破・実効など)をそろえてください。\n'
            '返してほしい形: 1つのコードブロックに「ID<TAB>[言語コード]<TAB>訳」を1行ずつ(原文の JA: は書かない)。\n\n'
            + body + '\n\n参考(既存の訳):\n' + '\n'.join(refs))
    msgs.append(text)
json.dump(msgs, io.open(os.path.join(HERE, 'est55', 'queue55.json'), 'w', encoding='utf-8'), ensure_ascii=False)
print(f'keys {len(keys)}  messages {len(msgs)}  max chars {max(len(m) for m in msgs)}')
