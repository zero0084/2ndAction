# -*- coding: utf-8 -*-
# 2026-12-01 終焉ノ路の MILE ×2 / 敵の攻撃 ×1.1 のマルチの確認。python ldmp_1201.py <nat4 の出力フォルダ> [coop|versus]
#  ① 報酬の重複: 同じ撃破(id)の報酬が 1 人に 2 回入っていないか([NET][REWARD] kill id=... reward applied)
#  ② 倍率: 報酬 1 回ごとの runMile の増え方 ÷(base ÷ 分配の人数)≒ 2(カードの MILE 倍率が無い時)
#  ③ VERSUS: 撃破報酬は本人(mine=True)だけ。分け前(mine=False)が無い
#  ④ JOIN の被弾(HOST が確定): 敵の攻撃の量(src ごと)と落下の量
import collections, os, re, sys

D = sys.argv[1]; mode = sys.argv[2] if len(sys.argv) > 2 else 'coop'
rx = re.compile(r'\[NET\]\[REWARD\] kill id=(\d+) reward applied share=1/(\d+) mine=(True|False) base=([0-9.]+) runMile=(\d+)')
print(f'== {os.path.basename(D)} ({mode})')
for f in sorted(os.listdir(D)):
    if not f.endswith('.log') or not f.startswith('p'): continue
    ids = collections.Counter(); prev = None; ratios = []; mine_t = mine_f = 0
    for line in open(os.path.join(D, f), encoding='utf-8', errors='replace'):
        m = rx.search(line)
        if not m: continue
        i, sh, mine, base, rm = int(m.group(1)), int(m.group(2)), m.group(3) == 'True', float(m.group(4)), int(m.group(5))
        ids[i] += 1
        if mine: mine_t += 1
        else: mine_f += 1
        exp1 = base / max(1, sh)
        if prev is not None and exp1 >= 5: ratios.append((rm - prev) / exp1)
        prev = rm
    dups = [i for i, c in ids.items() if c > 1]
    rs = sorted(ratios)
    med = rs[len(rs) // 2] if rs else -1
    print(f'{f}: rewards {sum(ids.values())} (kills {len(ids)}), duplicated ids {len(dups)} {dups[:5]}, mine {mine_t} / shared {mine_f}, runMile delta / (base/share) median {med:.2f} (n={len(rs)})')
    if mode == 'versus' and mine_f > 0: print(f'  !! VERSUS shared rewards found on {f}')
host = os.path.join(D, 'p1_host.log')
if os.path.exists(host):
    dm = collections.defaultdict(collections.Counter)
    for line in open(host, encoding='utf-8', errors='replace'):
        m = re.search(r'Damage P(\d) src=(\S+?)(?:\(host-judged\))? fall=(True|False) amount=(\d+)', line)
        if not m: continue
        src = m.group(2).replace('HPZero:', '').split(':')[0].split('#')[0]
        dm[('fall' if m.group(3) == 'True' else src)][int(m.group(4))] += 1
    print('HOST-judged JOIN damage (source: amount x count):')
    for k, c in sorted(dm.items()): print(f'  {k}: ' + ' '.join(f'{a}x{n}' for a, n in sorted(c.items())))
