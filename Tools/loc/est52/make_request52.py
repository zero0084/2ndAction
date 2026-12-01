import io, json, os
HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.abspath(os.path.join(HERE, '..', '..', '..', 'Unity', '2ndAction', 'Assets', 'Resources', 'Localization'))
LANGS = "ar bn cs de en es fa fil fr hi id it km ko lo ms my pl pt-BR ro ru sw ta th tr uk vi zh-Hans zh-Hant".split()
OLD_DESC = "通常のボス関門で、確率(8%/Lv)でボスがもう1体加わる。ボス撃破MILE+50%/Lv。10kmごとの専用ボスとラストダンジョンのボスラッシュには加わらない"
REF = ["荒野街道", "自然洞窟", "天空回廊", "LAST CORRIDOR", "ラスダン", "ラストダンジョンの解放"]
keys = [l.rstrip('\n').split('\t') for l in io.open(os.path.join(HERE, '..', 'keys_extra52.tsv'), encoding='utf-8') if l.strip()]
rows, desc = [], []
for c in LANGS:
    d = json.load(io.open(os.path.join(SRC, c + '.json'), encoding='utf-8'))
    t = dict(zip(d['k'], d['v']))
    rows.append(c + '\t' + '\t'.join(t.get(k, '-') for k in REF))
    desc.append(c + '\t' + t.get(OLD_DESC, '-'))
src = '\n'.join(f"{k[0]}\t{k[3]}\t({k[2]})" for k in keys)
text = """エステル、ラスダンの正式な名前が決まりました。日本語は「終焉ノ路」(しゅうえんのみち。「ノ」はカタカナで統一)です。各言語の名前を、マップ名としてそろえてほしいです。

【原文(ID・日本語・使う場所)】
""" + src + """

【名前の決まり】
・意味: 「終焉」= 世界/物語の終わり、「路」= 道。最後のマップで、走り抜ける長い道(古代の回廊が崩れ、奈落を越え、最後の道へ)。
・ほかのマップ名とそろえる: 荒野街道 = Wasteland Road / 自然洞窟 = Natural Cave / 天空回廊 = Sky Corridor(下の既存の訳を参照)。英語は「〇〇 Road」のように短く印象的に。各言語で同じ意味の名前に。
・短い枠(ガチャ/カードの分類のタブ。ほかは「荒野」「洞窟」「天空」程度の長さ)にも同じ名前が出ます。ラテン文字なら 18 文字くらいまでに収めたいです。大文字/小文字は、その言語の既存のマップ名と同じ書き方で。
・旧名(LAST CORRIDOR / ラスダン = LAST DUNGEON)の訳はもう使いません。11128・11129 の中の名前も 11127 と同じ訳にしてください。
・11129 は、下の「旧文の訳」の「ラストダンジョン」の部分だけを新しい名前へ置き換えてください(ほかは変えない。数字・%・/Lv・MILE はそのまま)。

【既存の訳(参考)】順に: 荒野街道 / 自然洞窟 / 天空回廊 / LAST CORRIDOR / ラスダン / ラストダンジョンの解放
""" + '\n'.join(rows) + """

【11129 の旧文の訳(この中の名前だけ置き換え)】
""" + '\n'.join(desc) + """

【返してほしい形】1つのコードブロックに、タブ区切りで「言語コード<TAB>ID<TAB>訳」。29言語×3行=87行。そのあと、英語の名前を選んだ理由を1〜2行で。
言語: """ + ', '.join(LANGS) + "\n"
io.open(os.path.join(HERE, 'request52.txt'), 'w', encoding='utf-8').write(text)
json.dump(text, io.open(os.path.join(HERE, 'req52.json'), 'w', encoding='utf-8'), ensure_ascii=False)
print(len(text))
