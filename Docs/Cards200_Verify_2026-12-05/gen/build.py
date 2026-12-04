# -*- coding: utf-8 -*-
import csv, sys, collections
sys.path.insert(0, '.')
from data_a import A
from data_b import B
S = sys.argv[1]
OUT = sys.argv[2]
ids = {}
for line in open(S + '/ids.tsv', encoding='utf-8'):
    p = line.rstrip('\n').split('\t')
    ids[p[0]] = dict(name=p[1], rarity=p[2], sort=int(p[3]))
maps = {}
for line in open(S + '/maps.tsv', encoding='utf-8'):
    nm, mp = line.rstrip('\n').split('\t')
    maps[nm.replace('**','').strip()] = mp
rows = A + B
cnt = collections.Counter(r[0] for r in rows)
dup = [k for k, v in cnt.items() if v > 1]
missing = sorted(set(ids) - set(cnt)); extra = sorted(set(cnt) - set(ids))
print('rows', len(rows), 'dup', dup, 'missing', missing, 'extra', extra)
assert not dup and not missing and not extra
for r in rows:
    assert len(r) == 13, (r[0], len(r))
    for f in r:
        assert '\t' not in f and '\n' not in f, r[0]
hdr = ['id','name','rarity','map','category','spec_rule','exp_lv1','exp_lv5','exp_lv9','conditions','cooldown_or_cap','demerit','fe_spec','multiplayer_note','source','confidence']
byid = {r[0]: r for r in rows}
order = sorted(ids, key=lambda k: ids[k]['sort'])
conf = collections.Counter(); cats = collections.Counter(); nomap = []
with open(OUT, 'w', encoding='utf-8', newline='') as f:
    f.write('\t'.join(hdr) + '\n')
    for k in order:
        r = byid[k]; meta = ids[k]
        mp = maps.get(meta['name'])
        if mp is None: nomap.append(k); mp = '?'
        out = [k, meta['name'], meta['rarity'], mp] + list(r[1:])
        conf[r[12]] += 1; cats[r[1]] += 1
        f.write('\t'.join(out) + '\n')
print('nomap', nomap); print(conf); print(cats)
