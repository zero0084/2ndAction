# -*- coding: utf-8 -*-
# 2026-11-30 ラスダンのボス間隔 変更前後の成長の比較(BuildLab の events.tsv の km イベント)。python ldgap_grow.py <Docs/LdGap_2026-11-30>
import glob, json, os, re, sys

D = sys.argv[1]
KM = [5, 10, 20, 25, 30, 40, 50, 60, 70, 80, 85, 90]
rows = []
for d in sorted(glob.glob(os.path.join(D, 'grow_*')) + [x for x in glob.glob(os.path.join(D, '*')) if os.path.basename(x).startswith(('ld_', 'wr_'))]):
    ev = os.path.join(d, 'events.tsv'); rs = os.path.join(d, 'result.json')
    if not os.path.exists(ev): continue
    snaps = {}
    for line in open(ev, encoding='utf-8', errors='replace').read().splitlines()[1:]:
        f = line.split('\t')
        if len(f) < 4 or f[2] not in ('km', 'stop_at'): continue
        km = round(float(f[1]) / 1000) if f[2] == 'km' else 90
        v = dict(re.findall(r'(\w+)=([0-9./]+)', f[3]))
        v['t'] = float(f[0]); snaps[km] = v
    r = json.loads(open(rs, encoding='utf-8').read().splitlines()[-1]) if os.path.exists(rs) else {}
    rows.append((os.path.basename(d), snaps, r))

def g(s, k, key, fmt='{}'):
    v = s.get(k, {}).get(key)
    return fmt.format(v) if v is not None else '-'

for name, snaps, r in rows:
    print(f'== {name}: outcome {r.get("outcome")} maxD {r.get("maxDistance", 0):.0f} game {r.get("gameSeconds", 0) / 60:.1f}min bosses {r.get("bossesDefeated")} hits {r.get("hitsTaken")}')
    print('  km   min    Lv   exp      MILE  boss  bonus enemy  MILE/min zones abil stacks lv9 kills hp')
    for k in KM:
        if k not in snaps: continue
        s = snaps[k]
        print(f'  {k:>3} {s["t"] / 60:5.1f} {s.get("Lv", "-"):>4} {s.get("exp", "-"):>7} {s.get("mile", "-"):>6} {s.get("bossMile", "-"):>5} {s.get("bonusMile", "-"):>5} {s.get("enemyMile", "-"):>5} {float(s.get("mile", 0)) / max(0.1, s["t"] / 60):8.0f} {s.get("bonusZones", "-"):>5} {s.get("abil", "-"):>5} {s.get("stacks", "-"):>6} {s.get("lv9", "-"):>3} {s.get("bossKills", "-"):>5} {s.get("hp", "-")}')
# 同じ条件の new / old の差(90km 時点)
by = {n: (s, r) for n, s, r in rows}
for n in list(by):
    if not n.endswith('_new'): continue
    o = n[:-4] + '_old'
    if o not in by: continue
    sn, so = by[n][0], by[o][0]
    for k in (20, 45, 85, 90):
        k2 = k if k != 45 else 45
        if k2 in sn and k2 in so:
            a, b = sn[k2], so[k2]
            def diff(key):
                try: return f'{float(a[key]) - float(b[key]):+.0f} ({float(a[key]) / max(1.0, float(b[key])) * 100:.0f}%)'
                except Exception: return '-'
            print(f'{n[:-4]} @{k2}km new-old: Lv {diff("Lv")} exp {diff("exp")} MILE {diff("mile")} stacks {diff("stacks")} time {(a["t"] - b["t"]) / 60:+.1f}min')
