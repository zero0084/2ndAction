# 依頼L マルチ: run/mp_*/p1_host.log の RPLROW(HOST が測った追われる人の間合い)と RPLME(追われる人自身の実速度)を 1 表へ
#  python -I -X utf8 gen/mprows.py [名前の絞り込み] → mp_rows.tsv + 画面へ要約
import glob, os, re, sys
base = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
flt = sys.argv[1] if len(sys.argv) > 1 else ''
kv = lambda s: dict(re.findall(r'(\w+)=(\S+)', s))
rows = []
for d in sorted(glob.glob(os.path.join(base, 'run', 'mp_*'))):
    name = os.path.basename(d)[3:]
    if flt and flt not in name: continue
    me = {}
    for log in glob.glob(os.path.join(d, 'p*.log')):
        for line in open(log, encoding='utf-8', errors='replace'):
            m = re.search(r'RPLME (\d+) (\w) (\d+) (.*)$', line)
            if m: me[m.group(1)] = kv(m.group(4))
    h = os.path.join(d, 'p1_host.log')
    if not os.path.exists(h): continue
    for line in open(h, encoding='utf-8', errors='replace'):
        m = re.search(r'RPLROW (\d+) (.*)$', line)
        if not m: continue
        r = kv(m.group(2)); k = m.group(1)
        r['run'] = name; r['actualKmh'] = me.get(k, {}).get('actualKmh', ''); r['extraMps'] = me.get(k, {}).get('extraMps', '')
        rows.append(r)
cols = ['run', 'subjRole', 'mode', 'cond', 'kmh', 'actualKmh', 'extraMps', 'subjKmhSeen', 'gapMean', 'gapMax', 'gapLast5', 'offSec', 'longestOff', 'strikes', 'reached', 'targetWrong', 'jumpMax', 'staleSec', 'reaper']
with open(os.path.join(base, 'mp_rows.tsv'), 'w', encoding='utf-8', newline='') as f:
    f.write('\t'.join(cols) + '\n')
    for r in rows: f.write('\t'.join(str(r.get(c, '')) for c in cols) + '\n')
for r in rows:
    print(' '.join(f"{r.get(c, '')}" for c in cols))
print(f'{len(rows)} rows')
