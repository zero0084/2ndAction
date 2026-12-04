# 依頼J 集計: judged*.tsv → summary.md(報告書に貼る表)。python -I -X utf8 gen/summary.py
import csv, os, sys
from collections import Counter, defaultdict

base = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from rules import PRIORITY

TAB = chr(9); NL = chr(10)
def tsv(p):
    with open(os.path.join(base, p), encoding='utf-8') as f:
        return list(csv.DictReader(f, delimiter=TAB))

solo, mp, fe = tsv('judged.tsv'), tsv('judged_mp.tsv'), tsv('judged_fe.tsv')
V = ['PASS', 'FAIL', 'NOT TESTED', 'BLOCKED', 'N/A']
out = []
def table(title, rows, key):
    out.append(f'### {title}')
    c = defaultdict(Counter)
    for r in rows: c[key(r)][r['verdict']] += 1
    out.append('| ' + ' | '.join(['区分'] + V + ['計']) + ' |')
    out.append('|' + '---|' * (len(V) + 2))
    tot = Counter()
    for k in sorted(c):
        tot.update(c[k])
        out.append('| ' + ' | '.join([k] + [str(c[k][v]) for v in V] + [str(sum(c[k].values()))]) + ' |')
    out.append('| **計** | ' + ' | '.join(str(tot[v]) for v in V) + f' | {sum(tot.values())} |')
    out.append('')

table('ソロ(カード × Lv1/5/9 = 600 行)カテゴリ別', solo, lambda r: r['category'])
table('マルチ HOST/JOIN の一致(600 行)', mp, lambda r: 'HOST/JOIN')
table('FINAL EVOLUTION(200 枚)', fe, lambda r: 'FE')

# 1 枚 1 行(最も悪い判定: FAIL > NOT TESTED > BLOCKED > PASS)
rank = {'FAIL': 0, 'NOT TESTED': 1, 'BLOCKED': 2, 'PASS': 3, 'N/A': 4}
per = {}
for r in solo:
    v = per.get(r['id'])
    if v is None or rank[r['verdict']] < rank[v]: per[r['id']] = r['verdict']
out.append('### 1 枚ごと(Lv1/5/9 のうち最も悪い判定)')
out.append('| ' + ' | '.join(V) + ' |'); out.append('|' + '---|' * len(V))
cc = Counter(per.values()); out.append('| ' + ' | '.join(str(cc[v]) for v in V) + ' |'); out.append('')

out.append('### 重点カード(エステルの優先順)')
out.append('| カード | Lv | 判定 | 実測と仕様 |'); out.append('|---|---|---|---|')
for cid in PRIORITY:
    for r in solo:
        if r['id'] == cid:
            out.append(f"| {r['name']} | {r['lv']} | {r['verdict']} | {(r['checks'] + (' / 未: ' + r['not_measured'] if r['not_measured'] else '')).replace('|', '/')[:260]} |")
out.append('')

out.append('### FAIL の一覧')
fl = [r for r in solo if r['verdict'] == 'FAIL']
if not fl: out.append('なし')
for r in fl: out.append(f"- {r['name']}({r['id']})Lv{r['lv']}: {r['checks'][:240]}")
fm = [r for r in mp if r['verdict'] == 'FAIL']
for r in fm: out.append(f"- マルチ {r['id']} Lv{r['lv']}: {r['why']} {r['notes'][:160]}")
ff = [r for r in fe if r['verdict'] == 'FAIL']
for r in ff: out.append(f"- FE {r['id']}: {r['why']}")
out.append('')

out.append('### NOT TESTED の理由(行数)')
c = Counter(r['why'] or '—' for r in solo if r['verdict'] == 'NOT TESTED')
for k, n in c.most_common(): out.append(f'- {n}: {k}')
out.append('')

with open(os.path.join(base, 'summary.md'), 'w', encoding='utf-8', newline='') as f:
    f.write('# 依頼J 集計(gen/summary.py が judged*.tsv から作る)' + NL + NL + NL.join(out) + NL)
print(NL.join(out[:40]))
