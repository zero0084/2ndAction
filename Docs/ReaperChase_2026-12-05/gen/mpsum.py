# 依頼L マルチ: mp_rows.tsv を実行ごとに要約(届いた回数の最小・最大、平均の間合いの最大、画面外、乗り換え、飛び)
import csv, os, collections, sys
base = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
rows = list(csv.DictReader(open(os.path.join(base, 'mp_rows.tsv'), encoding='utf-8'), delimiter='\t'))
g = collections.defaultdict(list)
for r in rows: g[r['run']].append(r)
fl = lambda v: float(v) if v not in ('', '-') else 0.0
for k, rs in g.items():
    if len(sys.argv) > 1 and not any(a in k for a in sys.argv[1:]): continue
    st = [int(fl(r['strikes'])) for r in rs]
    print(f"{k}: n={len(rs)} strikes {min(st)}-{max(st)} zero={sum(1 for s in st if s == 0)} gapMean<= {max(fl(r['gapMean']) for r in rs):.1f} gapMax<= {max(fl(r['gapMax']) for r in rs):.1f} "
          f"off={sum(fl(r['offSec']) for r in rs):.1f} longestOff={max(fl(r['longestOff']) for r in rs):.1f} targetWrong={sum(fl(r['targetWrong']) for r in rs):.0f} jumpMax={max(fl(r['jumpMax']) for r in rs):.1f} stale={sum(fl(r['staleSec']) for r in rs):.1f}")
