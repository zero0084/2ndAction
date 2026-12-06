# 2026-12-06 VERSUS の新しい決まり(死神に捕まると即脱落・残り1人で WIN・生き残り優先の順位)の文 9 件(ID 11459〜11467、keys_extra57.tsv)の訳の依頼。日本語はエステルの確認済み(日本語の確認 57)。
#   python -I -X utf8 make_queue57.py [langs_per_msg=5]  → est57/queue57.json
import io, json, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, '..', '..'))
LOC = os.path.join(ROOT, 'Unity', '2ndAction', 'Assets', 'Resources', 'Localization')
LANGS = "en ar bn cs de es fa fil fr hi id it km ko lo ms my pl pt-BR ro ru sw ta th tr uk vi zh-Hans zh-Hant".split()
keys = [l.rstrip('\n').split('\t') for l in io.open(os.path.join(HERE, 'keys_extra57.tsv'), encoding='utf-8') if l.strip()]
REF = ['死神の乱入まで {0}秒', '{0}位 / {1}人', '順位ボーナス', '死神に倒されました(復活できません)', '倒れたら脱落(復活なし)。HOSTが決めた時間か100,000mで死神が乱入。到達距離で順位が決まり、順位に応じてMILEにボーナス。',
       'VERSUSは試合が終わった時に、脱落までに稼いだMILEとボーナスを持ち帰ります(途中で抜けると失います)。', '死神が乱入! ここからは最後まで距離を競います']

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
    text = (f'【訳 57-{gi + 1}】言語: {", ".join(g)}(この返信はこの言語だけ)\n'
            'エステル、さっき確認してもらった VERSUS の新しい決まりの9つの文(直してもらった後の文)の訳をお願いします。'
            'ゲームの画面(脱落した直後の板・マルチの部屋の説明・死神の乱入の知らせ)に出る文です。ボタン(11462/11463)と短い表示(11459/11460/11461/11467)は短く。'
            'VERSUS / WIN / HOST / MILE / RESULT はそのまま英字で。{0} は残す。'
            '下の「参考」は各言語の既存の訳なので、用語(死神・脱落・順位・順位ボーナス・死神の乱入)と文の調子をそろえてください。\n'
            '返してほしい形: 1つのコードブロックに「ID<TAB>[言語コード]<TAB>訳」を1行ずつ(原文の JA: は書かない)。\n\n'
            + body + '\n\n参考(既存の訳):\n' + '\n'.join(refs))
    msgs.append(text)
json.dump(msgs, io.open(os.path.join(HERE, 'est57', 'queue57.json'), 'w', encoding='utf-8'), ensure_ascii=False)
print(f'keys {len(keys)}  messages {len(msgs)}  max chars {max(len(m) for m in msgs)}')
