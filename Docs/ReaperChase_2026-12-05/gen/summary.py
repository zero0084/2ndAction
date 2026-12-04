# 依頼L: 修正前後の要約(条件別・キャラ別)。python -I -X utf8 gen/summary.py <before_dirs> <after_dirs>
import csv, os, sys
from collections import defaultdict
def load(ds):
    out = {}
    for d in ds.split(','):
        with open(os.path.join(d, 'reaper_chase.tsv'), encoding='utf-8') as f:
            out.update({(r['char'], r['cond'], r['kmh']): r for r in csv.DictReader(f, delimiter='\t')})
    return out
b, a = load(sys.argv[1]), load(sys.argv[2])
pairs = [k for k in a if k in b]
def agg(keyf, title):
    g = defaultdict(list)
    for k in pairs: g[keyf(k)].append(k)
    print(f'| {title} | 組 | 一度も届かない 前→後 | 画面外の平均秒 前→後 | 上乗せの最大 m/s | 最初の捕捉の最大秒(後) |')
    print('|---|---|---|---|---|---|')
    for gk in sorted(g):
        ks = g[gk]
        nb = sum(int(b[k]['reached']) == 0 and int(b[k]['strikes']) == 0 for k in ks)
        na = sum(int(a[k]['reached']) == 0 for k in ks)
        ob = sum(float(b[k]['offSec']) for k in ks) / len(ks); oa = sum(float(a[k]['offSec']) for k in ks) / len(ks)
        ex = max(float(a[k]['extraMps']) for k in ks); fc = max(float(a[k]['firstCaptureSec']) for k in ks)
        print(f'| {gk} | {len(ks)} | {nb} → {na} | {ob:.1f} → {oa:.1f} | {ex:.1f} | {fc:.1f} |')
    print()
agg(lambda k: k[1], '条件'); agg(lambda k: k[0], 'キャラ')
print(f'修正後の全行: {len(a)}、届かなかった行: {sum(int(r["reached"]) == 0 for r in a.values())}、画面外>0: {sum(float(r["offSec"]) > 0 for r in a.values())}')
