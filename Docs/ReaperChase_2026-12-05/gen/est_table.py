# 依頼L エステルの追加検証: run/<dir>/reaper_chase.tsv を条件・速さごとに要約
import csv, sys, os, collections
base = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
for d in sys.argv[1:]:
    p = os.path.join(base, 'run', d, 'reaper_chase.tsv')
    if not os.path.exists(p): print(d, 'none'); continue
    rows = list(csv.DictReader(open(p, encoding='utf-8'), delimiter='\t'))
    g = collections.defaultdict(list)
    for r in rows: g[(r['cond'], r['kmh'], r.get('fps', ''))].append(r)
    print(f'## {d} ({len(rows)} rows)')
    for k, rs in sorted(g.items()):
        f = lambda c: [float(r[c]) for r in rs if r.get(c, '') not in ('', '-')]
        nr = sum(1 for r in rs if int(r['reached']) == 0)
        fc = [x for x in f('firstCaptureSec') if x >= 0]
        print(f"{k[0]} {k[1]} fps{k[2]} n={len(rs)} noReach={nr} strikes={sum(int(r['strikes']) for r in rs)} reached={sum(int(r['reached']) for r in rs)} "
              f"off={sum(f('offSec')):.1f} longestOff={max(f('longestOff') or [0]):.1f} firstCapMax={max(fc or [-1]):.1f} gapMax={max(f('gapMax')):.1f} "
              f"maxNoReach={max(f('maxNoReach') or [0]):.1f} gapAfterCap={max(f('gapMaxAfterCap') or [0]):.1f} extra={max(f('extraMps')):.1f}")
