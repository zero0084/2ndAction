# -*- coding: utf-8 -*-
# 2026-11-30 ラスダンのボス間隔(マルチ)の記録の確認。python ldgap_mp.py <nat4 の出力フォルダ>
#  HOST: 関門の開始([BossRun] Gate / [LDBoss] Gate / [BossRush])と次の関門の決定(NextGate)
#  JOIN: ボスの出現(HOST からの写し [NET][BOSS] Spawn)とその時の最前の距離(NAT の front=)
#  予定(0〜20km 毎 km / 25〜85km 5km ごと / 90〜98km ラッシュ)以外の関門が無いか、HOST と JOIN で出現の回数と距離が合うか
import os, re, sys

D = sys.argv[1]
def expected(k): return 1 <= k <= 98 and (k <= 20 or k % 5 == 0 or k >= 90)

def scan(path):
    gates, nexts, spawns, front, exc, rush = [], [], [], 0.0, 0, []
    for line in open(path, encoding='utf-8', errors='replace'):
        m = re.search(r' front=([0-9.]+)', line)
        if 'NAT utc=' in line and m: front = float(m.group(1))
        m = re.search(r'\[BossRun\] Gate (\d+)m \(multiplayer', line)
        if m: gates.append((int(m.group(1)) // 1000, front))
        m = re.search(r'\[LDBoss\] Gate (\d+)m milestone: (.*?) hp', line)
        if m: gates.append((int(m.group(1)) // 1000, front, m.group(2)[:40]))
        m = re.search(r'\[BossRun\] NextGate (.*?) -> gate (\d+)m', line)
        if m: nexts.append((m.group(1), int(m.group(2)) // 1000))
        m = re.search(r'\[NET\]\[BOSS\] Spawn id=(\d+) type=(\S+) method=(\S+)', line)
        if m: spawns.append((int(m.group(1)), m.group(2), m.group(3), front))
        if '[BossRush]' in line and ('Spawn' in line or 'start' in line.lower()): rush.append(line.strip()[:110])
        if 'Exception' in line: exc += 1
    return gates, nexts, spawns, exc, rush

host = os.path.join(D, 'p1_host.log')
if not os.path.exists(host): print(D, 'no host log'); sys.exit(0)
g, n, s, e, r = scan(host)
ks = sorted(set(x[0] for x in g))
bad = [k for k in ks if not expected(k)]
print(f'== {os.path.basename(D)}')
print(f'HOST gates: {" ".join(str(k) for k in ks)}  off-schedule: {bad or "none"}  exceptions {e}')
print('HOST next-gate decisions: ' + ' | '.join(f'{a} -> {b}km' for a, b in n[:12]))
print(f'HOST boss spawns(own log) {len(s)}; rush lines {len(r)}')
for j in (2, 3, 4):
    p = os.path.join(D, f'p{j}_join.log')
    if not os.path.exists(p): continue
    _, _, sj, ej, _ = scan(p)
    nonsis = [x for x in sj if x[1] != 'ReaperSisterBoss']
    print(f'P{j} JOIN puppet spawns {len(nonsis)}: ' + ' '.join(f'{x[1]}@{x[3]:.0f}' for x in nonsis[:14]) + f'  exceptions {ej}')
