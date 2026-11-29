# -*- coding: utf-8 -*-
# 2026-11-29 依頼⑦の続き: 4人マルチの三姉妹戦の集計(sis4.py に「人ごとの攻撃できた/できなかった理由」を足した版)
#  姉妹ごと: 秒・HP・人ごとの命中数とダメージ(HOST の Damage の記録)
#  人ごと(区切りごと): 戦闘範囲にいた秒 present / 近接が届く所にいた秒 reach / 狙われた秒 targeted / カード選択 choosing / 未着 late
#  判定: 命中 0 の時に、(a) 着く前・選択中に倒れた(=他の人が早く倒した)か、(b) いたのに届く所にいなかった(=距離/配置)か、(c) 届く所にいたのに当てていない か
#  python -I -X utf8 Tools/net/sis5.py <試験のフォルダ>
import re, sys, os, glob
D = sys.argv[1]
def ts(line):
    m = re.search(r'utc=(\d\d):(\d\d):(\d\d\.\d+)', line)
    return int(m.group(1)) * 3600 + int(m.group(2)) * 60 + float(m.group(3)) if m else None
host = os.path.join(D, 'p1_host.log')
if not os.path.exists(host):
    print('no host log'); sys.exit(0)
L = open(host, encoding='utf-8', errors='replace').read().splitlines()
chars = {}
for f in sorted(glob.glob(os.path.join(D, 'p*_*.log'))):
    t = open(f, encoding='utf-8', errors='replace').read()
    m = re.search(r'NATBUILD (\S+) char=(\S+) growth=(G\d) mastery=(\d)', t)
    pn = re.search(r' me=(P\d) ', t)
    if pn: chars[pn.group(1)] = (m.group(2) + ' ' + m.group(3) + ('★' + m.group(4) if m.group(4) != '0' else '')) if m else '?'
last_t = None; sis = {}; order = []; share = []
for ln in L:
    t = ts(ln)
    if t is not None: last_t = t
    m = re.search(r'\[NET\]\[BOSS\] Spawn id=(\d+) type=ReaperSisterBoss.*hp=(\d+)/(\d+)', ln)
    if m: sis[m.group(1)] = {'t0': last_t, 'hp': int(m.group(3)), 'hits': {}, 'dmg': {}, 'end': None}; order.append(m.group(1)); continue
    m = re.search(r'\[NET\]\[BOSS\] Damage id=(\d+) attacker=(P\d) dmg=(\d+) hp=(\d+)/', ln)
    if m and m.group(1) in sis:
        s = sis[m.group(1)]; p = m.group(2); s['hits'][p] = s['hits'].get(p, 0) + 1; s['dmg'][p] = s['dmg'].get(p, 0) + int(m.group(3))
        if int(m.group(4)) == 0 and s['end'] is None: s['end'] = last_t
        continue
    m = re.search(r'\[NET\]\[BOSS\] (Death|Despawn) id=(\d+)', ln)
    if m and m.group(2) in sis and sis[m.group(2)]['end'] is None: sis[m.group(2)]['end'] = last_t
    m = re.search(r'SISSHARE (\S+) share=(\S+) switches=(\d+) travelFrames=(\d+)(.*)', ln)
    if m and 'sisAlive=' in ln: last_stats = re.search(r'moves=(\d+) sisAlive=([\d.]+) sisBroken=([\d.]+)', ln).groups()
    if m:
        per = {}
        for pm in re.finditer(r'(P\d)\[alive=([\d.]+) present=([\d.]+) choosing=([\d.]+) down=([\d.]+) late=([\d.]+) reach=([\d.]+) targeted=([\d.]+)', m.group(5)):
            per[pm.group(1)] = dict(zip(['alive', 'present', 'choosing', 'down', 'late', 'reach', 'targeted'], map(float, pm.groups()[1:])))
        share.append((m.group(1), m.group(2), int(m.group(3)), per))
P = ['P1', 'P2', 'P3', 'P4']
# 2026-11-29: 各端末の三姉妹戦の地面の高さ(NAT の gnd、接地中の最頻値)。開発用ワープの後は端末ごとに地形の高さがずれることがある(KnownIssues)。
#  参加者の画面の姉妹は HOST の高さで立つので、地面が HOST から 3m 以上ずれた参加者は、近接が上下に外れる(試験の環境の問題)
gnd = {}
from collections import Counter
for f in sorted(glob.glob(os.path.join(D, 'p*_*.log'))):
    t = open(f, encoding='utf-8', errors='replace').read()
    a = t.find('ReaperSister'); seg = t[a:a + 400000] if a >= 0 else ''
    g = re.findall(r' NAT utc=\S+ .*? me=(P\d) role=\w+ x=[\d.]+ y=[-\d.]+ gnd=([-\d.]+) grounded=1 ', seg)
    if g: gnd[g[0][0]] = float(Counter(x[1] for x in g).most_common(1)[0][0])
gdiff = {p: gnd[p] - gnd.get('P1', 0.0) for p in gnd}
print('players: ' + '  '.join(f"{p}={chars.get(p, '?')} (地面 {gdiff.get(p, 0):+.1f}m)" for p in P))
names = ['solo Eldest', 'solo Second', 'solo Youngest', 'group Eldest', 'group Second', 'group Youngest']
print('sister\thp\tsec\thits ' + '/'.join(P) + '\tdamage ' + '/'.join(P))
for i, k in enumerate(order):
    s = sis[k]; sec = (s['end'] - s['t0']) if s['end'] and s['t0'] else -1
    print(f"{names[i] if i < 6 else k}\t{s['hp']}\t{sec:.1f}\t" + '/'.join(str(s['hits'].get(p, 0)) for p in P) + '\t' + '/'.join(str(s['dmg'].get(p, 0)) for p in P))
# 区切り(solo0/solo1/solo2/group)ごとの人の状態と命中
phase_sis = {'solo0': order[0:1], 'solo1': order[1:2], 'solo2': order[2:3], 'group': order[3:6]}
tot = {p: {'present': 0, 'reach': 0, 'targeted': 0, 'choosing': 0, 'late': 0, 'alive': 0, 'hits': 0} for p in P}
verdicts = []
for ph, sw, swc, per in share:
    ids = phase_sis.get(ph, [])
    row = []
    for p in P:
        v = per.get(p)
        if not v: continue
        hits = sum(sis[i]['hits'].get(p, 0) for i in ids if i in sis)
        for k in ('present', 'reach', 'targeted', 'choosing', 'late', 'alive'): tot[p][k] += v[k]
        tot[p]['hits'] += hits
        why = ''
        if hits == 0:
            if abs(gdiff.get(p, 0.0)) >= 3.0: why = 'ground height differs from HOST (dev warp) -> test artifact'
            elif v['present'] < 1.5: why = 'not there (late/choosing) -> killed by others first'
            elif v['reach'] < 0.5: why = 'there but never in melee reach -> position'
            else: why = 'in reach but no hit'
            verdicts.append((ph, p, why))
        row.append(f"{p} present={v['present']:.1f}/{v['alive']:.1f} reach={v['reach']:.1f} tgt={v['targeted']:.1f} choose={v['choosing']:.1f} late={v['late']:.1f} hits={hits}{(' <' + why + '>') if why else ''}")
    print(f"[{ph}] share={sw} switches={swc} | " + ' | '.join(row))
print('sisters (HOST): moves=%s alive=%ss broken=%ss' % last_stats if 'last_stats' in dir() else 'sisters: -')
print('total: ' + ' | '.join(f"{p}({chars.get(p, '?')}) present={tot[p]['present']:.1f} reach={tot[p]['reach']:.1f} ({(tot[p]['reach'] / tot[p]['present'] * 100) if tot[p]['present'] > 0 else 0:.0f}%) tgt={tot[p]['targeted']:.1f} hits={tot[p]['hits']}" for p in P))
for f in sorted(glob.glob(os.path.join(D, 'p*_*.log'))):
    txt = open(f, encoding='utf-8', errors='replace').read()
    a = txt.find('type=ReaperSisterBoss'); b = txt.find('LAST DUNGEON CLEAR', a if a >= 0 else 0)
    seg = txt[a:b] if a >= 0 else ''
    hps = [int(x) for x in re.findall(r' NAT utc=\S+ t=\S+ .*? hp=(-?\d+)/\d+', seg)]
    drops = [hps[i - 1] - hps[i] for i in range(1, len(hps)) if hps[i] < hps[i - 1] and hps[i] >= 0]
    clear = re.search(r'LAST DUNGEON CLEAR via \w+: (.*)', txt)
    ch = re.search(r'(ONE MORE MILE\? HOST chose \w+|HOST chose \w+)', txt)
    pa = re.search(r'PRESSAUDIT (.*)', txt)
    sd = re.search(r'SISDMG (.*)', txt)
    if sd: print('   ' + sd.group(1)[:300])
    print(f"{os.path.basename(f)}: HP lost during the sisters {sum(drops)} ({len(drops)} drops) | clear: {clear.group(1)[:60] if clear else '-'} | {ch.group(1) if ch else '-'} | exc={txt.count('Exception')}")
    if pa: print('   ' + pa.group(1)[:600])
