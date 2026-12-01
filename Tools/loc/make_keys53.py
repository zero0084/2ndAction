# 2026-12-01 カード200枚化の訳の入力(keys_extra53.tsv)と、エステルへの依頼文(est53/req_<n>.txt)を作る。
#   python -I make_keys53.py [chunk=93] [langs_per_msg=2]
# 原文は NewCards.cs(説明/効果の行/FE の題/FE の説明)と FeExtraTable.cs(既存38枚 + ULTIMATE の FE の題/説明)から読む(文を二重に持たない)。
# ID: 11130〜11179 説明 / 11180〜11229 効果の行 / 11230〜11279 FE の題 / 11280〜11329 FE の説明 / 11330〜11368 既存の FE の題 / 11369〜11407 既存の FE の説明
import io, json, os, re, sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, '..', '..'))
W = os.path.join(ROOT, 'Unity', '2ndAction', 'Assets', 'Scripts', 'Cards', 'Weapons')
LANGS = "en ar bn cs de es fa fil fr hi id it km ko lo ms my pl pt-BR ro ru sw ta th tr uk vi zh-Hans zh-Hant".split()

def strs(line):
    return re.findall(r'"((?:[^"\\]|\\.)*)"', line)

src = io.open(os.path.join(W, 'NewCards.cs'), encoding='utf-8').read()
cards = []
for m in re.finditer(r'C\((\d+), "([a-z_]+)", "([^"]+)", "([^"]+)", (\d), \w, \w, EffectType\.\w+,\s*"((?:[^"\\]|\\.)*)",\s*"((?:[^"\\]|\\.)*)",\s*"((?:[^"\\]|\\.)*)", "((?:[^"\\]|\\.)*)"\)', src):
    cards.append(dict(no=int(m.group(1)), id=m.group(2), name=m.group(3), ja=m.group(4), desc=m.group(6), beh=m.group(7), fet=m.group(8), fed=m.group(9)))
assert len(cards) == 50, len(cards)
fx = io.open(os.path.join(W, 'FeExtraTable.cs'), encoding='utf-8').read()
rows = re.findall(r'R\(("[a-z_]+"|UltimateId), \w+, "([^"]+)", "([^"]+)"\)', fx)
assert len(rows) == 39, len(rows)

keys = []
for i, c in enumerate(cards): keys.append((11130 + i, 'card', f'カード {c["name"]} の説明(カード詳細/ガチャ/図鑑。長い文は折り返す)', c['desc']))
for i, c in enumerate(cards): keys.append((11180 + i, 'card', f'カード {c["name"]} の効果の行(カード詳細の Lv ごとの1行。{{0}}{{1}}{{2}} は数値/属性名が入る。短く)', c['beh']))
for i, c in enumerate(cards): keys.append((11230 + i, 'card', f'カード {c["name"]} の FINAL EVOLUTION の名前(60秒の限界突破。短い題。2〜4語)', c['fet']))
for i, c in enumerate(cards): keys.append((11280 + i, 'card', f'カード {c["name"]} の FINAL EVOLUTION の説明(1〜2行)', c['fed']))
for i, (rid, t, d) in enumerate(rows):
    keys.append((11330 + i, 'card', f'既存カード {rid.strip(chr(34))} の FINAL EVOLUTION の名前(短い題)', t))
for i, (rid, t, d) in enumerate(rows):
    keys.append((11369 + i, 'card', f'既存カード {rid.strip(chr(34))} の FINAL EVOLUTION の説明(1〜2行)', d))
keys.append((11408, 'card', 'ELEMENT WEAVE の効果の行の {1} に入る語(まだ属性カードを持っていない時。「カードの弾に属性(持っている属性)確率25%」)', '持っている属性'))
for j, w in enumerate(['炎の属性', '氷の属性', '雷の属性', '風の属性', '血の属性']): keys.append((11409 + j, 'card', 'ELEMENT WEAVE の効果の行の {1} に入る属性の名前(短く)', w))
with io.open(os.path.join(HERE, 'keys_extra53.tsv'), 'w', encoding='utf-8', newline='\n') as f:
    for k in keys: f.write(f'{k[0]}\t{k[1]}\t{k[2]}\t{k[3]}\n')

# 参考: 既存の訳(用語をそろえる)
LOC = os.path.join(ROOT, 'Unity', '2ndAction', 'Assets', 'Resources', 'Localization')
REF = ['Shield', 'BREAK', 'MILE', '主攻撃', '攻撃速度', '最大HPのハートを封印する', '空中ジャンプ', '追加攻撃', '連続ヒット', '属性', '炎上', '冷え', '出血']

chunk = int(sys.argv[1]) if len(sys.argv) > 1 else 93
per = int(sys.argv[2]) if len(sys.argv) > 2 else 2
os.makedirs(os.path.join(HERE, 'est53'), exist_ok=True)
groups = [LANGS[i:i + per] for i in range(0, len(LANGS), per)]
parts = [keys[i:i + chunk] for i in range(0, len(keys), chunk)]
msgs = []
for gi, g in enumerate(groups):
    for pi, p in enumerate(parts):
        body = '\n'.join(f'{k[0]}\tJA: {k[3]}\t({k[2]})' for k in p)
        text = (f'【訳 53-{gi + 1}-{pi + 1}】言語: {", ".join(g)}(この返信はこの言語だけ)\n'
                '新しいカード50枚と FINAL EVOLUTION の文です。ゲームの既存の用語(Shield / BREAK / MILE / Lv / km/h / FINAL EVOLUTION / カード名の英字)はそのまま。'
                '{0}{1}{2} はそのまま残す。%・数値・秒(s)・m はそのまま。カード名(英大文字)は訳さない。【契約】は各言語で「契約」の意味の短いラベル。\n'
                '返してほしい形: 1つのコードブロックに「ID<TAB>[言語コード]<TAB>訳」を1行ずつ(原文の JA: は書かない)。\n\n' + body)
        msgs.append(text)
json.dump(msgs, io.open(os.path.join(HERE, 'est53', 'queue53.json'), 'w', encoding='utf-8'), ensure_ascii=False)
print(f'keys {len(keys)}  messages {len(msgs)} ({len(groups)} language groups x {len(parts)} parts)  max chars {max(len(m) for m in msgs)}')
