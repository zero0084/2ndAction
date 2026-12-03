# 依頼G(2通目): VERSUS の距離のずれの判定。各端末の VDIST 行(NetAutoTest.VDist.cs)を読む。
#  使い方: python vdist.py <試験フォルダ>   (p*_*.log を読む)
#  ・own = その人の端末の個人の距離、hud = 画面左上、tbl = その端末の順位表、seen = 位置の同期で見えている他人の距離(@ 最後の同期からの ms)
#  ・HOST の表の値と本人の own を同じ時刻(utc)で比べる。差が「速さ × (同期の古さ + 0.3秒) + 2m」以内 = 通信の遅れの一時的な差、
#    それを超える/止まっている時に残る/確定後に残る = 計算の不一致
import re, sys, glob, os, datetime

D = sys.argv[1]
LINE = re.compile(r'utc=(\d\d):(\d\d):(\d\d\.\d+) VDIST ev=(\S+) t=([\d.]+) me=P(\d+) host=(\d) mode=(\S+) own=([\d.-]+) raw=([\d.-]+) game=([\d.-]+) hud=([\d.-]+) spd=([\d.-]+) boss=(\d) segs=(\d+) warps=(\d+) tbl=(\S*) seen=(\S*)(?: res=(\S*))?')

def sec(h, m, s): return int(h) * 3600 + int(m) * 60 + float(s)

dev = {}  # pn -> list of dict
lat = {}  # pn -> この端末が送る通信にわざと足した遅れ(秒、-netLatency + -netJitter)
for f in sorted(glob.glob(os.path.join(D, 'p*_*.log'))):
    fl = 0.0
    for ln in open(f, encoding='utf-8', errors='replace'):
        lm = re.search(r'Latency simulation delay=(\d+)ms jitter=(\d+)ms', ln)
        if lm: fl = (int(lm.group(1)) + int(lm.group(2))) / 1000.0
        m = LINE.search(ln)
        if not m: continue
        g = m.groups()
        tbl = {}
        for e in g[16].split(','):
            mm = re.match(r'P(\d+):([\d.-]+)/([\d.-]+)/(\w+)', e)
            if mm: tbl[int(mm.group(1))] = (float(mm.group(2)), float(mm.group(3)), mm.group(4))
        seen = {}
        for e in g[17].split(','):
            mm = re.match(r'P(\d+):([\d.-]+)@(\d+)ms', e)
            if mm: seen[int(mm.group(1))] = (float(mm.group(2)), int(mm.group(3)))
        res = {}
        if g[18]:
            for e in g[18].split(','):
                mm = re.match(r'P(\d+):([\d.-]+)#(\d+)', e)
                if mm: res[int(mm.group(1))] = (float(mm.group(2)), int(mm.group(3)))
        r = dict(utc=sec(g[0], g[1], g[2]), ev=g[3], t=float(g[4]), me=int(g[5]), host=g[6] == '1', mode=g[7], own=float(g[8]), raw=float(g[9]),
                 game=float(g[10]), hud=float(g[11]), spd=float(g[12]), boss=g[13] == '1', segs=int(g[14]), warps=int(g[15]), tbl=tbl, seen=seen, res=res, file=os.path.basename(f))
        dev.setdefault(r['me'], []).append(r)
        lat[r['me']] = fl

if not dev: print('NO VDIST lines'); sys.exit(1)
hostpn = next((pn for pn, rs in dev.items() if rs and rs[0]['host']), None)
ok = True
print(f'devices: {sorted(dev)}  HOST=P{hostpn}  mode={dev[hostpn][0]["mode"] if hostpn else "?"}')

def own_at(rs, utc):
    # 本人の own を utc で線形補間(範囲外は None)
    for a, b in zip(rs, rs[1:]):
        if a['utc'] <= utc <= b['utc']:
            if b['utc'] == a['utc']: return a['own'], a['spd'], a['own'], b['own']
            k = (utc - a['utc']) / (b['utc'] - a['utc'])
            return a['own'] + (b['own'] - a['own']) * k, max(a['spd'], b['spd']), a['own'], b['own']  # 補間値・速さ・前後の記録(本当の値はこの間)
    return None

for pn in sorted(dev):
    rs = dev[pn]
    running = [r for r in rs if not r['res'] and r['ev'] != 'timeup' and r['tbl'].get(pn, (0, 0, 'Alive'))[2] == 'Alive']  # 脱落後の HUD は順位表の確定値
    # 1) HUD = 個人の距離(走っている間)
    hudbad = [r for r in running if abs(r['hud'] - r['own']) > 0.05]
    # 2) 減らない・実際の位置より多く増えない(own の増え方 ≤ その人の位置の最大の増え方 + 3m。ワープは除く側なので増えない)
    back = jump = 0; maxjump = 0.0; rawmax = rs[0]['raw']
    for a, b in zip(rs, rs[1:]):
        d = b['own'] - a['own']
        if d < -0.01: back += 1
        newmax = max(rawmax, b['raw']); lim = (newmax - rawmax) + 3.0; rawmax = newmax  # 2秒ごとの記録の間に前へ出てから押し戻された分(数 m)は記録に残らない
        if b['warps'] == a['warps'] and d > lim: jump += 1; maxjump = max(maxjump, d - lim)
    # 3) ボス戦の間の増え方
    boss_rows = []
    on = None
    for r in rs:
        if r['ev'] == 'boss_on': on = r
        elif r['ev'] == 'boss_off' and on is not None:
            boss_rows.append((on['own'], r['own'], r['own'] - on['own'], r['raw'] - on['raw'], r['utc'] - on['utc'])); on = None
    segs = max(r['segs'] for r in rs); warps = max(r['warps'] for r in rs)
    pre = [r for r in rs if not r['res'] and r['ev'] != 'timeup']
    tu = [r for r in rs if r['ev'] == 'timeup']
    rawgap = (tu[0] if tu else pre[-1])['raw'] - (tu[0] if tu else pre[-1])['own']
    print(f'\nP{pn} ({rs[0]["file"]}) rows={len(rs)} HUD!=own:{len(hudbad)} decreases:{back} jumps:{jump}(max +{maxjump:.1f}m) bossSegments={segs} warps={warps} raw-own(at time up)={rawgap:.1f}m')
    for a, b, dd, draw, dt in boss_rows:
        print(f'   boss {a:.1f} -> {b:.1f}m: own +{dd:.1f}m (position +{draw:.1f}m) in {dt:.1f}s')
    if hudbad or back or jump: ok = False

    # 4) HOST の表の値 vs 本人の own(同じ時刻)
    if hostpn is not None and pn != hostpn:
        trans = []; bad = []; stopped = []
        for h in dev[hostpn]:
            if h['res'] or pn not in h['tbl']: continue
            tv, fv, st = h['tbl'][pn]
            if st != 'Alive': continue
            x = own_at(rs, h['utc'])
            if x is None: continue
            o, spd, oa, ob = x
            age = h['seen'].get(pn, (0, 0))[1] / 1000.0
            diff = o - tv
            allow = max(spd, 5.0) * (age + 0.3 + lat.get(pn, 0.0)) + 2.0
            # 表の値は「本人の前後の記録の間 − 遅れの分」に入れば一時的な差(本人の値は2秒ごとの記録なので、その間のどこかが本当の値)
            (trans if oa - allow <= tv <= ob + 0.05 else bad).append((h['t'], diff, allow, h['ev']))
            if spd < 0.5: stopped.append(diff)
        mx = max((abs(d) for _, d, _, _ in trans), default=0.0)
        print(f'   HOST table vs own: {len(trans)} within latency (max {mx:.2f}m), {len(bad)} beyond' + (f'; while stopped max |diff| {max(abs(s) for s in stopped):.2f}m ({len(stopped)})' if stopped else ''))
        for t, d, al, ev in bad[:8]: print(f'     t={t:.1f} ev={ev} diff={d:+.2f}m allow={al:.2f}m')
        if bad: ok = False

# 4b) JOIN の端末に届いた順位表(HOST の行も含む)vs 各人の own。JOIN の表は HOST から 1秒ごと+変化時に届くので、許す幅 = 速さ × 2秒 + 3m
if hostpn is not None:
    for d in sorted(dev):
        if d == hostpn: continue
        cnt = 0; mx = 0.0; badj = []; stopped = []; stall = []
        for h in dev[d]:
            if h['res']: continue
            for p, (tv, fv, st) in h['tbl'].items():
                if p == d or st != 'Alive' or p not in dev: continue
                x = own_at(dev[p], h['utc'])
                if x is None: continue
                o, spd, oa, ob = x; diff = o - tv; cnt += 1
                if abs(diff) > abs(mx): mx = diff
                if spd < 0.5: stopped.append(diff)
                if not (oa - (max(spd, 5.0) * (2.0 + lat.get(p, 0.0) + lat.get(hostpn, 0.0)) + 3.0) <= tv <= ob + 0.05):  # ボス戦中は自動の走りが 0 でも踏み込み等で動く(5m/s を下限)
                    # HOST の位置の同期が途切れていた(前後 4秒に HOST から見た古さ > 1秒)= 通信の途切れによる一時的な差
                    st = max((hh['seen'].get(p, (0, 0))[1] for hh in dev[hostpn] if abs(hh['utc'] - h['utc']) < 4.0), default=0)
                    (stall if st > 1000 and tv <= ob + 0.05 else badj).append((h['t'], p, diff, st))
        print(f'\nJOIN P{d} received table vs owners: {cnt} samples, max diff {mx:+.2f}m, beyond {len(badj)}, during a position-sync stall {len(stall)}' + (f' (max {max(x[2] for x in stall):+.1f}m, HOST saw it {max(x[3] for x in stall)}ms old)' if stall else '') + (f', while stopped max |diff| {max(abs(s) for s in stopped):.2f}m' if stopped else ''))
        for t, p, df, st in badj[:6]: print(f'   t={t:.1f} P{p} diff={df:+.2f}m (HOST age {st}ms)')
        if badj: ok = False

# 5) 確定した順位表: 全端末で同じか、各人の確定値と本人の最後の個人の距離
finals = {}
for pn, rs in dev.items():
    rr = [r for r in rs if r['res']]
    if rr: finals[pn] = rr[-1]['res']
if finals:
    same = len({tuple(sorted(v.items())) for v in finals.values()}) == 1
    print(f'\nresult table identical on all devices: {same}')
    if not same: ok = False
    res = next(iter(finals.values()))
    for pn in sorted(res):
        rs = dev.get(pn, [])
        tu = [r for r in rs if r['ev'] == 'timeup']
        elim = res[pn] and any(r['tbl'].get(pn, (0, 0, ''))[2] == 'Eliminated' for r in rs)
        last_own = (rs[-1] if elim else (tu[-1] if tu else (rs[-1] if rs else None)))  # 脱落した人は最後の記録(倒れた後は動かない)
        lo = last_own['own'] if last_own else float('nan')
        shown = [r for r in rs if r['res']]
        hud = shown[-1]['hud'] if shown else float('nan')
        print(f'   #{res[pn][1]} P{pn}: table {res[pn][0]:.2f}m / own at {"elimination" if elim else ("timeup" if tu else "last")} {lo:.2f}m (diff {res[pn][0] - lo:+.2f}) / HUD after result {hud:.2f}m')
        if shown and abs(hud - res[pn][0]) > 0.05: ok = False
        if abs(res[pn][0] - lo) > 0.05: ok = False  # 確定値と本人のゲームの距離(距離の MILE の元)が違う
print('\nVDIST OK' if ok else '\nVDIST NG')
