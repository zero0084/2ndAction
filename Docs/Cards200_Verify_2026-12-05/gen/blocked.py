# 依頼J: BLOCKED(仕様に数が無い)の行に、カードの Lv の文と実測値を並べた参考表 blocked_list.tsv を作る。
# 判定は BLOCKED のまま(Lv の文はコードの数表から作られるので、コードの外の期待値にならない)。
import csv, os
base = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TAB = chr(9)
def tsv(p):
    with open(os.path.join(base, p), encoding='utf-8') as f:
        return list(csv.DictReader(f, delimiter=TAB))
text = {(r['id'], r['lv']): r['impl'] for r in tsv('spec_vs_text.tsv')}
rows = [r for r in tsv('judged.tsv') if r['verdict'] == 'BLOCKED']
with open(os.path.join(base, 'blocked_list.tsv'), 'w', encoding='utf-8', newline='') as f:
    w = csv.writer(f, delimiter=TAB, lineterminator='\n')
    w.writerow(['id', 'name', 'category', 'lv', 'spec', 'card_text_lv', 'checks', 'measured'])
    for r in rows:
        w.writerow([r['id'], r['name'], r['category'], r['lv'], r['expected'], text.get((r['id'], r['lv']), ''), r['checks'], r['measured']])
print(len(rows), 'rows,', len({r['id'] for r in rows}), 'cards')
