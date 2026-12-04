# 2026-12-04 依頼J 第2弾: 説明の欠けを補う新しい文 4 件(ID 11420〜11423、LocPendingReview)の訳の依頼。
#   python -I -X utf8 make_keys54.py [langs_per_msg=10]  → keys_extra54.tsv と est54/queue54.json
# 日本語の文はエステルの確認済み(Docs/Cards200_Verify_2026-12-05/loc/)。参考に各言語の既存の訳(用語をそろえる)を付ける。
import io, json, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, '..', '..'))
LOC = os.path.join(ROOT, 'Unity', '2ndAction', 'Assets', 'Resources', 'Localization')
LANGS = "en ar bn cs de es fa fil fr hi id it km ko lo ms my pl pt-BR ro ru sw ta th tr uk vi zh-Hans zh-Hant".split()

keys = [
    (11420, 'card', 'ULTIMATE の効果の行(カード詳細の Lv ごとの1行。既存の行の後ろに「 / 」で足す)。必殺技の後の強化中の効果。{0}{1}{2} は数値(%)。短く', '強化中 攻撃+{0}%・走行速度+{1}%・攻撃速度+{2}%'),
    (11421, 'card', 'ULTIMATE の効果の行の一部。Lv で Gauge(必殺技のゲージ)の溜まる量に掛かる倍率。{0} は 1.00〜1.32。短く', 'Gauge蓄積量 ×{0}'),
    (11422, 'card', 'ADRENALINE / BERSERK DRIVE の効果の項目名。後ろに「 +42%」のような数値が付く。既存の「HP50%以下の攻撃速度」と同じ形で', 'HP25%以下の攻撃速度'),
    (11423, 'card', 'SONIC BLADE の効果の行(前の文「飛ぶ斬撃 威力{0}・基本飛距離{1}m(速度で延長)」を置き換える)。{0}=威力 {1}=60km/h以下の飛距離 {2}=150km/h以上の飛距離', '飛ぶ斬撃 威力{0}・飛距離{1}m(60km/h以下)〜{2}m(150km/h以上)'),
]
REF = ['HP50%以下の攻撃速度', '飛ぶ斬撃 威力{0}・基本飛距離{1}m(速度で延長)', '前進{0}m・ボスへ最大HPの{1}%ダメージ・強化{2}秒', '攻撃速度', '走行速度']

with io.open(os.path.join(HERE, 'keys_extra54.tsv'), 'w', encoding='utf-8', newline='\n') as f:
    for k in keys: f.write(f'{k[0]}\t{k[1]}\t{k[2]}\t{k[3]}\n')

def table(code):
    t = json.load(io.open(os.path.join(LOC, code + '.json'), encoding='utf-8'))
    return dict(zip(t['k'], t['v']))

per = int(sys.argv[1]) if len(sys.argv) > 1 else 10
os.makedirs(os.path.join(HERE, 'est54'), exist_ok=True)
groups = [LANGS[i:i + per] for i in range(0, len(LANGS), per)]
msgs = []
for gi, g in enumerate(groups):
    refs = []
    for c in g:
        t = table(c)
        r = ' | '.join(f'{j} → {t[j]}' for j in REF if j in t)
        refs.append(f'[{c}] {r}')
    body = '\n'.join(f'{k[0]}\tJA: {k[3]}\t({k[2]})' for k in keys)
    text = (f'【訳 54-{gi + 1}】言語: {", ".join(g)}(この返信はこの言語だけ)\n'
            'エステル、さっき確認してもらった4つの文の訳をお願いします。ゲームの既存の用語(Gauge / Lv / km/h / m / %)はそのまま。{0}{1}{2} はそのまま残す。数値・%・m・km/h はそのまま。'
            '下の「参考」は各言語の既存の訳なので、用語(攻撃速度・走行速度・飛ぶ斬撃・強化など)をそろえてください。\n'
            '返してほしい形: 1つのコードブロックに「ID<TAB>[言語コード]<TAB>訳」を1行ずつ(原文の JA: は書かない)。\n\n'
            + body + '\n\n参考(既存の訳):\n' + '\n'.join(refs))
    msgs.append(text)
json.dump(msgs, io.open(os.path.join(HERE, 'est54', 'queue54.json'), 'w', encoding='utf-8'), ensure_ascii=False)
print(f'keys {len(keys)}  messages {len(msgs)}  max chars {max(len(m) for m in msgs)}')
