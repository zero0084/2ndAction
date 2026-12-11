# 2026-12-11 初回アップデートの新しい文 27 件(ID 11470〜11496、keys_extra58.tsv)の訳の依頼。日本語はエステルの確認済み(日本語の確認 58)。
#   python -I -X utf8 make_queue58.py [langs_per_msg=3]  → est58/queue58.json
import io, json, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, '..', '..'))
LOC = os.path.join(ROOT, 'Unity', '2ndAction', 'Assets', 'Resources', 'Localization')
LANGS = "en ar bn cs de es fa fil fr hi id it km ko lo ms my pl pt-BR ro ru sw ta th tr uk vi zh-Hans zh-Hant".split()
keys = [l.rstrip('\n').split('\t') for l in io.open(os.path.join(HERE, 'keys_extra58.tsv'), encoding='utf-8') if l.strip()]
REF = ['コードネーム', '定型メッセージ', '設定', 'お問い合わせ', '死神に捕まり脱落', '脱落', '観戦する', '死神が乱入！ 捕まると即脱落！',
       '設定・広告なしパス・ランキングの登録は引き継がれません。', '・カード・MILE・解放したキャラクター・進行・設定・コードネーム']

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
    head = (f'【訳 58-{gi + 1}】言語: {", ".join(g)}(この返信はこの言語だけ)\n'
            + ('エステル、確認ありがとう。直してもらった後の27の文(下の JA:)の訳をお願いします。11489 だけ、脱落の板の文(死神に捕まり脱落)に合わせて「死神に捕まると即脱落」にしました。'
               '通報・ブロックの小窓/設定/お知らせ 469 に出る文です。ボタン(11470〜11472/11474/11481)と見出し(11476/11484)は短く。'
               'VERSUS / WIN / MILE / RESULT / ID / LOCAL PLAY / ONLINE PLAY / Wi-Fi / iOS とカード名(ARCANE LANTERN・RETURN BLADE・SPLIT PACT)は英字のまま。'
               '「できないことを約束しない」意味(この端末でのみ・下書きを開くだけ・不適切と判定された)は訳でも残してください。'
               '下の「参考」は各言語の既存の訳なので、用語(コードネーム・定型メッセージ・設定・お問い合わせ・脱落・観戦)と文の調子をそろえてください。\n'
               if gi == 0 else
               'エステル、ありがとう。同じ27の文(58-1 と同じ JA と注意書き)を、次の言語でお願いします。英字の語・カード名はそのまま、「この端末でのみ」「下書きを開くだけ」「不適切と判定された」の意味は残す。\n')
            + '返してほしい形: 1つのコードブロックに「ID<TAB>[言語コード]<TAB>訳」を1行ずつ(原文の JA: は書かない)。\n\n')
    text = head + (body + '\n\n' if gi == 0 else '') + '参考(既存の訳):\n' + '\n'.join(refs)
    msgs.append(text)
json.dump(msgs, io.open(os.path.join(HERE, 'est58', 'queue58.json'), 'w', encoding='utf-8'), ensure_ascii=False)
print(f'keys {len(keys)}  messages {len(msgs)}  max chars {max(len(m) for m in msgs)}')
