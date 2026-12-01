# -*- coding: utf-8 -*-
# 2026-12-01 マルチで「ボスの表示位置とマップ(地形)の位置がずれる」の切り分け。python mp_ground.py <nat4 の出力フォルダ>
#  ① 地形: 各端末の NAT の行(論理X x= と、接地中の地面の高さ gnd=)から、同じ論理X(±0.5m)での地面の高さを HOST と比べる(1km ごと)
#  ② ボス: NATENT(1秒ごと、近くの敵/ボスの id・論理X・高さ)で、同じ時刻(±0.6秒)の同じボスの位置を HOST と比べる
#  ③ ボスと各端末の地面: ボスの高さ − その端末の地面(ボスの足元の論理X に近い自分の接地の記録)
import os, re, sys, collections, bisect, datetime

D = sys.argv[1]
nat = re.compile(r' NAT utc=(\S+) t=([\d.]+) .*? me=(P\d) role=(\w+) x=([-\d.]+) y=([-\d.]+) gnd=([-\d.]+) grounded=1 ')
ent = re.compile(r'NATENT utc=(\S+) me=(P\d) auth=\d(.*)')
def sec(u):
    h, m, s = u.split(':'); return int(h) * 3600 + int(m) * 60 + float(s)
G = {}; E = collections.defaultdict(list)
for f in sorted(os.listdir(D)):
    if not (f.startswith('p') and f.endswith('.log')): continue
    k = f.split('_')[0]; g = []
    for line in open(os.path.join(D, f), encoding='utf-8', errors='replace'):
        m = nat.search(line)
        if m: g.append((float(m.group(5)), float(m.group(7))))
        m = ent.search(line)
        if m:
            t = sec(m.group(1))
            for it in m.group(3).split():
                p = it.split(':')
                if len(p) == 4 and p[1] == 'B': E[k].append((t, int(p[0]), float(p[2]), float(p[3])))
    g.sort(); G[k] = g
print(f'== {os.path.basename(D)}')
host = G.get('p1', []); hx = [p[0] for p in host]
for k, pts in G.items():
    if k == 'p1': continue
    bands = collections.defaultdict(list)
    for x, gy in pts:
        i = bisect.bisect_left(hx, x)
        c = [host[j] for j in (i - 1, i) if 0 <= j < len(host) and abs(host[j][0] - x) <= 0.5]
        if c: bands[int(x // 1000)].append(gy - min(c, key=lambda h: abs(h[0] - x))[1])
    s = '  '.join(f'{b}km:n{len(v)} max{max(abs(d) for d in v):.1f} >=1m {sum(1 for d in v if abs(d) >= 1)}' for b, v in sorted(bands.items()))
    print(f'① ground {k} vs HOST by logical X: {s or "(no overlap)"}')
# ② ボスの位置(同じ時刻・同じ id)
hb = collections.defaultdict(list)
for t, i, x, y in E.get('p1', []): hb[i].append((t, x, y))
for k in sorted(E):
    if k == 'p1': continue
    dx = []; dy = []
    for t, i, x, y in E[k]:
        c = [h for h in hb.get(i, []) if abs(h[0] - t) <= 0.6]
        if not c: continue
        h = min(c, key=lambda h: abs(h[0] - t)); dx.append(x - h[1]); dy.append(y - h[2])
    if dx:
        ax = sorted(abs(v) for v in dx); ay = sorted(abs(v) for v in dy)
        print(f'② boss {k} vs HOST (same id, same time): n={len(dx)} |dx| median {ax[len(ax)//2]:.2f} max {ax[-1]:.2f} / |dy| median {ay[len(ay)//2]:.2f} max {ay[-1]:.2f}')
# ③ ボスの高さ − その端末の地面(ボスの論理X ±1m の自分の接地記録の地面)
for k in sorted(E):
    pts = G.get(k, []); px = [p[0] for p in pts]; d = []
    for t, i, x, y in E[k]:
        j = bisect.bisect_left(px, x)
        c = [pts[q] for q in (j - 1, j) if 0 <= q < len(pts) and abs(pts[q][0] - x) <= 1.0]
        if c: d.append(y - min(c, key=lambda p: abs(p[0] - x))[1])
    if d:
        sd = sorted(d)
        print(f'③ {k} boss y - own ground at the boss X: n={len(d)} min {sd[0]:.1f} median {sd[len(sd)//2]:.1f} max {sd[-1]:.1f}')
