# 2026-12-01 カード200枚化の訳の依頼(エステル)。原文は最初の2通で1回だけ送り、その後は「言語と ID の範囲」だけの短い依頼を順に送る。
#   python -I make_req53.py → src_1.txt / src_2.txt(原文。1行 = ID<TAB>日本語)/ queue.json(短い依頼)
import io, json, os, re
HERE = os.path.dirname(os.path.abspath(__file__))
keys = [l.rstrip('\n').split('\t') for l in io.open(os.path.join(HERE, '..', 'keys_extra53.tsv'), encoding='utf-8') if l.strip()]
LANGS = "en ar bn cs de es fa fil fr hi id it km ko lo ms my pl pt-BR ro ru sw ta th tr uk vi zh-Hans zh-Hant".split()
names = [re.search(r'カード (.+?) の説明', k[2]).group(1) for k in keys if 11130 <= int(k[0]) <= 11179]
old = [re.search(r'既存カード (.+?) の FINAL', k[2]).group(1) for k in keys if 11330 <= int(k[0]) <= 11368]
HEAD = ('【IDの意味】11130〜11179 = 新しいカード50枚の説明(カード詳細/ガチャ/図鑑。折り返して表示)/ 11180〜11229 = 同じ50枚の効果の行(カード詳細の Lv ごとの1行。短く)/ '
        '11230〜11279 = 50枚の FINAL EVOLUTION の名前(60秒の限界突破。短い題)/ 11280〜11329 = その説明(1〜2行)/ '
        '11330〜11368 = 既存カード39枚(下の順)の FINAL EVOLUTION の名前 / 11369〜11407 = その説明 / 11408〜11413 = ELEMENT WEAVE の効果の行の {1} に入る語(持っている属性 / 炎の属性 / 氷 / 雷 / 風 / 血)\n'
        '新しい50枚(ID の順): ' + ', '.join(names) + '\n既存39枚(ID の順): ' + ', '.join(old) + '\n'
        '【決まり】ゲームの用語(Shield / BREAK / MILE / Lv / km/h / FINAL EVOLUTION / ULTIMATE / カード名の英大文字)はそのまま。{0}{1}{2} はそのまま残す。'
        '%・数値・秒・m はそのまま。【契約】は各言語で「契約」の意味の短いラベル(【】も残す)。FE の名前は短く印象的に。効果の行は短く。説明は意味を落とさず自然に。\n')
parts = [keys[0:142], keys[142:]]
for i, p in enumerate(parts):
    head = (f'エステル、新しいカード50枚(と既存39枚の FINAL EVOLUTION)の文を29言語へ訳してほしいです。まず原文を2通で送ります({i + 1}/2)。'
            'この通には「受け取りました」とだけ返してください。そのあと、言語と ID の範囲を指定して1通ずつお願いします。\n' + (HEAD if i == 0 else '') + '原文(ID<TAB>日本語):\n')
    io.open(os.path.join(HERE, f'src_{i + 1}.txt'), 'w', encoding='utf-8').write(head + '\n'.join(f'{k[0]}\t{k[3]}' for k in p))
rng = [keys[0:95], keys[95:190], keys[190:]]
q = []
for g in [LANGS[i:i + 2] for i in range(0, len(LANGS), 2)]:
    for p in rng:
        q.append(f'【訳】言語: {", ".join(g)} / ID {p[0][0]}〜{p[-1][0]}({len(p)}件)。先に送った原文と決まりのとおりに。'
                 f'返してほしい形: 1つのコードブロックに「ID<TAB>[言語コード]<TAB>訳」を1行ずつ({len(p) * len(g)}行。言語ごとに続けて)。途中で切れたら、次の通で続きから。')
json.dump(q, io.open(os.path.join(HERE, 'queue.json'), 'w', encoding='utf-8'), ensure_ascii=False)
print([len(io.open(os.path.join(HERE, f'src_{i + 1}.txt'), encoding='utf-8').read()) for i in range(2)], len(q))
