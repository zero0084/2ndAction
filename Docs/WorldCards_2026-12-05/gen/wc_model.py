# 世界共有カードの期待値(ゲームのコードとは別に書いた計算)と、試験のログの照合。
#   python -I -X utf8 gen/wc_model.py <run フォルダ> [...]   → 各フォルダの判定を出す
#   python -I -X utf8 gen/wc_model.py --table                 → 代表の組み合わせの期待値の表
# 仕様: Docs/WorldCards_2026-12-05/01_design.md + マスター決定(2026-12-05)
#   ・各人の寄与はソロの上限で止める(出現 +100% / 行動 +60% / 精鋭 40%)→ 足す → 曲線(Knee まではそのまま、超えた分は半分)→ 安全上限
#   ・安全上限: 敵HP ×8 / 出現 ×3.0 / 行動 ×2.0 / 精鋭 60% / ボスHP ×5
#   ・報酬: 来た順に積み、その寄与が実際に世界を強くした割合だけ付く
import sys, os, re, glob, math, collections

# カードの値(catalog2/cards.tsv の effects 欄、全部 PerLevel)
CARDS = {
    'greed':          [('Speed', .04), ('Spawn', .08)],
    'more_enemies':   [('Spawn', .10), ('Mile', .03)],
    'tough_enemies':  [('Hp', .15), ('Mile', .15), ('KillExp', .05)],
    'fast_enemies':   [('Action', .04), ('Mile', .15), ('KillExp', .05)],
    'monster_rush':   [('Spawn', .10), ('ExpGain', .15)],
    'elite_enemies':  [('Elite', .04), ('Mile', .30)],
    'horde':          [('Spawn', .15), ('Mile', .05), ('KillExp', .05)],
    'boss_challenge': [('BossHp', .10), ('BossMile', .40)],
    'hell_mode':      [('Mile', .50), ('Hp', .12), ('Action', .04), ('Spawn', .08), ('BossMile', .30)],
    'no_turning_back':[('Speed', .05), ('Spawn', .10)],
    'pandemonium':    [('Mile', .60), ('BossMile', .60), ('Hp', .15), ('Action', .05), ('Spawn', .12), ('BossHp', .10), ('Elite', .02)],
    # 第2段階(Editor/CardBalanceV3.cs の定義から。危険は Lv そのもの)
    'boss_rush':      [('BossMile', .50), ('BossRush', 1.0)],
    'danger_bounty':  [('Danger', 1.0), ('Mile', .15), ('KillExp', .10)],
    'sky_siege':      [('Sky', 1.0), ('KillExp', .15), ('Mile', .08)],
    'crossroads':     [('Cross', 1.0), ('Mile', .12), ('ExpGain', .08)],
}
STATS = ['Hp', 'Spawn', 'Action', 'Elite', 'BossHp', 'BossRush', 'Danger', 'Sky', 'Cross']
SOLO_CAP = {'Hp': 1e9, 'Spawn': 1.0, 'Action': 0.6, 'Elite': 0.4, 'BossHp': 1e9, 'BossRush': 9, 'Danger': 9, 'Sky': 9, 'Cross': 9}
KNEE = {'Hp': 4.0, 'Spawn': 1.0, 'Action': 0.6, 'Elite': 0.4, 'BossHp': 2.0, 'BossRush': 9, 'Danger': 9, 'Sky': 9, 'Cross': 9}
CAP = {'Hp': 7.0, 'Spawn': 2.0, 'Action': 1.0, 'Elite': 0.6, 'BossHp': 4.0, 'BossRush': 18, 'Danger': 18, 'Sky': 18, 'Cross': 18}   # ×8 / ×3 / ×2 / 60% / ×5
REF = {'Hp': .15, 'Spawn': .10, 'Action': .04, 'Elite': .04, 'BossHp': .10, 'BossRush': 1, 'Danger': 1, 'Sky': 1, 'Cross': 1}
REWARDS = ['Mile', 'KillExp', 'BossMile', 'ExpGain']

def curve(s, x):
    if x <= 0: return 0.0
    y = x if x <= KNEE[s] else KNEE[s] + (x - KNEE[s]) * 0.5
    return min(y, CAP[s])

def slope_before(s, x):
    # x の手前の伸び(0 では 1)
    if x <= 1e-9: return 1.0
    if x > KNEE[s] + 1e-9:
        return 0.5 if curve(s, x) < CAP[s] - 1e-9 or curve(s, x - 1e-3) < CAP[s] - 1e-9 else 0.0
    return 1.0

def seg_eff_stat(s, x, cd, d):
    """寄与 d(ソロの上限で入った分 cd)が、合計 x の位置から世界を強くした割合"""
    if cd > 1e-9:
        e = (curve(s, x + cd) - curve(s, x)) / cd
        if cd < d - 1e-9: e = (e * cd + slope_before(s, x + cd) * (d - cd)) / d
        return e
    return slope_before(s, x)

def compute(segs):
    """segs: [(pn, card, from, to)] 来た順。返り値: eff{stat}, raw{stat}, rew{kind}, nominal{kind}, contributors"""
    per = collections.defaultdict(lambda: collections.defaultdict(float))
    x = collections.defaultdict(float); raw = collections.defaultdict(float)
    rew = collections.defaultdict(float); nom = collections.defaultdict(float)
    for pn, card, a, b in segs:
        if b <= a or card not in CARDS: continue
        n = b - a
        w_sum = w_eff = 0.0
        for kind, v in CARDS[card]:
            if kind not in STATS: continue
            d = v * n
            before = min(per[pn][kind], SOLO_CAP[kind]); per[pn][kind] += d; after = min(per[pn][kind], SOLO_CAP[kind])
            cd = after - before
            e = seg_eff_stat(kind, x[kind], cd, d)
            x[kind] += cd; raw[kind] += d
            w = d / REF[kind]; w_sum += w; w_eff += w * e
        se = w_eff / w_sum if w_sum > 1e-9 else 1.0
        for kind, v in CARDS[card]:
            if kind in REWARDS: nom[kind] += v * n; rew[kind] += v * n * se
    eff = {s: curve(s, x[s]) for s in STATS}
    contrib = sum(1 for pn in per if any(v > 0 for v in per[pn].values()))
    return eff, dict(raw), dict(rew), dict(nom), contrib

# ---------------------------------------------------------------- 期待値の表
def table():
    rows = []
    def add(name, segs):
        eff, raw, rew, nom, c = compute(segs)
        rows.append((name, c, ' '.join(f"{s}x{1 + eff[s]:.3f}" if s != 'Elite' else f"Elite{eff[s] * 100:.0f}%" for s in STATS if raw.get(s, 0) > 0),
                     ' '.join(f"{k}+{rew.get(k, 0):.3f}/{nom.get(k, 0):.3f}" for k in REWARDS if nom.get(k, 0) > 0)))
    for card in CARDS:
        add(f"{card} Lv9 x1(ソロと同じ)", [(1, card, 0, 9)])
        add(f"{card} Lv9 x2", [(p, card, 0, 9) for p in (1, 2)])
        add(f"{card} Lv9 x3 (Lv27)", [(p, card, 0, 9) for p in (1, 2, 3)])
        add(f"{card} Lv9 x8 (Lv72)", [(p, card, 0, 9) for p in range(1, 9)])
    for r in rows: print('\t'.join(str(v) for v in r))

# ---------------------------------------------------------------- ログの照合
NUM = r'-?[0-9.]+(?:E-?\d+)?'
def kv(line):
    return dict(re.findall(r'(\w+)=(\[[^\]]*\]|"[^"]*"|\S+)', line))
def flist(s): return [float(v) for v in s.strip('[]').split(',') if v != '']

def analyze(d):
    out = []; ok = True
    def chk(cond, msg):
        nonlocal ok
        out.append(('PASS ' if cond else 'FAIL ') + msg)
        if not cond: ok = False
    logs = sorted(glob.glob(os.path.join(d, 'p*.log')))
    host = [l for l in logs if 'host' in os.path.basename(l)]
    if not host: return False, ['no host log']
    H = open(host[0], encoding='utf-8', errors='replace').read().splitlines()
    # 1) HOST の合算 = 期待値(寄与の順に再生)
    segs = []; removed = set(); checked = 0; bad = 0
    last_state = None
    for line in H:
        m = re.search(r'\[World\] seg P(\d+) (\w+) (\d+)->(\d+) claim=(\d+) why=(\w+) rt=(' + NUM + ')', line)
        if m: segs.append((int(m[1]), m[2], int(m[3]), int(m[4]), m[6], float(m[7]))); continue
        m = re.search(r'\[World\] P(\d+) removed from the world sum', line)
        if m: removed.add(int(m[1])); segs = [s for s in segs if s[0] != int(m[1])]; continue
        if 'WCSTATE' in line and 'role=HOST' in line:
            k = kv(line)
            if k.get('pend') != '0': continue
            eff, raw, rew, nom, c = compute([(s[0], s[1], s[2], s[3]) for s in segs])
            ge = flist(k['eff']); gr = [float(v) for v in k['rew'].split('/')]
            exp_e = [eff[s] for s in STATS]; exp_r = [rew.get('Mile', 0), rew.get('KillExp', 0), rew.get('BossMile', 0), rew.get('ExpGain', 0)]
            diff = max([abs(a - b) for a, b in zip(ge[:9], exp_e)] + [abs(a - b) for a, b in zip(gr, exp_r)])
            checked += 1
            if diff > 2e-3: bad += 1; out.append(f"  mismatch t={k.get('t')} game eff={ge[:9]} rew={gr} model eff={[round(v, 4) for v in exp_e]} rew={[round(v, 4) for v in exp_r]}")
            last_state = (k, exp_e, exp_r, c)
    chk(checked > 0 and bad == 0, f"HOST の合算 = 期待値(独立の計算): {checked - bad}/{checked} 回の記録が一致")
    # 1b) 数に入れる人: 生存/協力のダウンは残す、切断(Out)/脱落(Eliminated)/脱出(Escaped)は外す(最後の記録の表で)
    # 1c) 第2段階: 危険の値(DANGER/SKY/CROSSROADS/BOSS RUSH)が、届いた世界の Lv から決まる(HOST と JOIN の両方。マルチは自分のカードだけで決めない)
    s2n = s2bad = 0
    for lg in logs:
        for line in open(lg, encoding='utf-8', errors='replace'):
            if 'WCSTATE' not in line or 'heavy=' not in line: continue
            k = kv(line)
            if k.get('pend') != '0': continue
            e = flist(k['eff']) + [0.0] * 9
            rush, dg, sky, cr = e[5], e[6], e[7], e[8]
            want = {'rushLv': rush, 'heavy': min(.30, .03 * dg) if dg > 0 else 0.0, 'air': .05 * sky if sky > 0 else 0.0,
                    'airF': 1 + .10 * sky if sky > 0 else 1.0, 'decKm': min(50.0, max(10.0, 50 - 4 * cr)) if cr > 0 else 50.0,
                    'decGap': max(.5, 1 - .05 * cr) if cr > 0 else 1.0}
            s2n += 1
            bad = [(n, k.get(n), round(v, 4)) for n, v in want.items() if n in k and abs(float(k[n]) - v) > 2e-3]
            if bad:
                s2bad += 1
                if s2bad <= 5: out.append(f"  stage2 mismatch {os.path.basename(lg)} t={k.get('t')} eff={e[5:9]} {bad}")
    if s2n: chk(s2bad == 0, f"第2段階の危険の値 = 世界の Lv からの計算: {s2n - s2bad}/{s2n} 回(全端末)")
    lastH = [l for l in H if 'WCSTATE' in l and 'role=HOST' in l]
    states = {}
    if lastH:
        k = kv(lastH[-1])
        states = dict(re.findall(r'P(\d+):(\w+)', k['recs']))
        tr = dict(re.findall(r'P(\d+):(\S+)', k['tracks'].strip('[]')))
        for pn, st in sorted(states.items()):
            if pn not in tr: continue
            want_x = st in ('Out', 'Eliminated', 'Escaped')
            chk((tr[pn] == 'x') == want_x, f"P{pn} は {st} → 合算から{'外す' if want_x else '外さない'}(tracks {tr[pn]})")
    if last_state:
        k, e, r, c = last_state
        out.append(f"  最後: sum={k['sum']} eff={[round(v, 3) for v in e]} rew={[round(v, 3) for v in r]} contrib={k['contrib']}(model {c}) tracks={k.get('tracks')}")
        chk(int(k['contrib']) == c, f"寄与している人数 {k['contrib']} = {c}")
    # 2) JOIN の値 = HOST の値(同じ seq)
    hseq = {}
    for line in H:
        if 'WCSTATE' in line:
            k = kv(line); hseq[k['seq']] = (k['eff'], k['rew'], k['gate'])
    for jl in logs:
        if jl == host[0]: continue
        J = open(jl, encoding='utf-8', errors='replace').read().splitlines()
        n = same = 0
        for line in J:
            if 'WCSTATE' not in line: continue
            k = kv(line)
            if k['seq'] in hseq and k['seq'] != '0':
                n += 1
                he, hr, hg = hseq[k['seq']]
                if flist(he) == flist(k['eff']) and hr == k['rew']: same += 1
        if n: chk(same == n, f"{os.path.basename(jl)}: HOST と同じ世界の値 {same}/{n}")
    # 3) 増加の確かめ: raw(出来事なし)は 1 Lv ずつ 8 秒以上空ける / choice と始めはすぐ
    unv = [s for s in segs] + []
    allsegs = []
    for line in H:
        m = re.search(r'\[World\] seg P(\d+) (\w+) (\d+)->(\d+) claim=(\d+) why=(\w+) rt=(' + NUM + ')', line)
        if m: allsegs.append((int(m[1]), m[2], int(m[3]), int(m[4]), m[6], float(m[7])))
    by = collections.defaultdict(list)
    for s in allsegs:
        if s[4] == 'unverified': by[s[0]].append(s)
    for pn, lst in by.items():
        gaps = [b[5] - a[5] for a, b in zip(lst, lst[1:])]
        chk(all(s[3] - s[2] == 1 for s in lst) and all(g >= 7.9 for g in gaps), f"P{pn} 確かめられない増加: {len(lst)} 回とも +1 Lv、間隔 {[round(g, 1) for g in gaps]}")
    whys = collections.Counter(s[4] for s in allsegs)
    out.append(f"  受け付けた寄与: {dict(whys)}")
    # 4) 敵の HP は出た後に変わらない(HOST/JOIN とも)
    for l in logs:
        L = open(l, encoding='utf-8', errors='replace').read().splitlines()
        seen = {}; changed = []
        for line in L:
            if 'WCSTATE' not in line: continue
            for tok in kv(line).get('enemies', '[]').strip('[]').split():
                p = tok.split(':'); i, hp = p[0], p[1].rstrip('e')
                if i in seen and seen[i] != hp: changed.append((i, seen[i], hp))
                seen.setdefault(i, hp)
        chk(not changed, f"{os.path.basename(l)}: 出た後の敵の HP が変わらない({len(seen)} 体){' 変化 ' + str(changed[:5]) if changed else ''}")
    # 4b) HOST と JOIN で同じ敵の最大 HP が同じ(精鋭は出た後に HP が上がる → 送る時の値)
    hp_host = {}
    for line in H:
        if 'WCSTATE' in line:
            for tok in kv(line).get('enemies', '[]').strip('[]').split():
                q = tok.split(':'); hp_host[q[0]] = q[1].rstrip('e')
    for l in logs:
        if l == host[0]: continue
        n = same = 0; diff = []
        for line in open(l, encoding='utf-8', errors='replace'):
            if 'WCSTATE' not in line: continue
            for tok in kv(line).get('enemies', '[]').strip('[]').split():
                q = tok.split(':')
                if q[0] in hp_host:
                    n += 1
                    if hp_host[q[0]] == q[1].rstrip('e'): same += 1
                    elif len(diff) < 4: diff.append((q[0], hp_host[q[0]], q[1]))
        if n: chk(same == n, f"{os.path.basename(l)}: HOST と同じ敵の最大 HP {same}/{n}{' ' + str(diff) if diff else ''}")
    # 5) HP を見る雑魚: 出た時の HP = その時の EnemyHpFor
    for line in H:
        if 'WCPROBE' in line:
            k = kv(line)
            if k['elite'] == 'False': chk(k['maxHp'] == k['goblinHpNow'], f"probe {k['i']} maxHp {k['maxHp']} = 出た時の敵HP {k['goblinHpNow']} (hpMul {k['hpMul']})")
    # 6) 撃破の報酬: MILE = 基本 × (自分の MILE 倍率 + 敵に付いた世界の MILE)、EXP = 曲線(自分の枠 + 世界の EXP)
    stamp = {}; expmul = {}
    for line in H:
        if 'WCKSPAWN' in line:
            k = kv(line); stamp[(k['i'], k['for'])] = [float(v) for v in k['stamp'].split('/')]; expmul[(k['i'], k['for'])] = float(k['expMul'])
    base_exp = {}
    for l in logs:
        L = open(l, encoding='utf-8', errors='replace').read().splitlines()
        pre = {}
        for line in L:
            if 'WCKILL0' in line and 'bucketKill' in line:
                k = kv(line); pre[k['i']] = (float(k['bucketKill']), float(k['mileMul']), k['me'])
            elif re.search(r'WCKILL i=', line):
                k = kv(line)
                if k['i'] not in pre: continue
                bucket, mm, me = pre[k['i']]
                st = stamp.get((k['i'], me), [0, 0, 0])
                if int(k['kills']) != 1:
                    st_me = states.get(me.lstrip('P'), 'Alive')
                    if st_me != 'Alive' and int(k['kills']) == 0: out.append(f"  INFO {me} kill {k['i']}: 撃破なし({st_me} のため。試験の想定どおり)"); continue
                    chk(False, f"{me} kill {k['i']}: 撃破数 {k['kills']}"); continue
                mx, mb = float(k['mileExact']), float(k['mileBase'])
                share = int(k['share'])  # CO-OP は撃破の MILE を人数で分ける(各端末に全員分の撃破が 1/人数 ずつ届く)
                want = (mm + st[0]) / share
                chk(mb > 0 and abs(mx / mb - want) < 2e-3 * max(1, want), f"{me} kill {k['i']}: MILE 倍率 {mx / mb if mb else 0:.4f} = (自分 {mm} + 世界 {st[0]}) / {share}人")
                wk = int(k['worldKills'])
                allalive = all(v == 'Alive' for v in states.values())
                chk(wk == (share if sum(st) > 0 else 0) if allalive else ((wk > 0) == (sum(st) > 0)), f"{me} kill {k['i']}: 世界の報酬が付いた撃破 {wk} (stamp {st}, 分配 {share})")
                em = max(0.25, 1 + soft_exp(bucket + st[1])) * expmul.get((k['i'], me), 1.0)  # 精鋭は EXP ×2
                if me not in base_exp: base_exp[me] = float(k['exp']) / em
                else: chk(abs(float(k['exp']) - base_exp[me] * em) < 0.02 * max(1, base_exp[me] * em), f"{me} kill {k['i']}: EXP {k['exp']} = 基本 {base_exp[me]:.3f} × 曲線({bucket}+{st[1]}) {base_exp[me] * em:.3f}")
    # 7) ボス: ボスの MILE 倍率 = 自分 + 世界、ボス戦の間は扉(世界の EXP)が閉じる
    bstamp = None; bspawn_t = None; bshare = 1
    for line in H:
        if 'WCBOSSSPAWN' in line: bstamp = [float(v) for v in kv(line)['stamp'].split('/')]; bspawn_t = float(kv(line)['t'])
        if re.search(r'WCKILL i=', line): bshare = int(kv(line)['share'])
    for l in logs:
        for line in open(l, encoding='utf-8', errors='replace'):
            if re.search(r'WCBOSS role=', line):
                k = kv(line)
                if float(k['bossBase']) > 0:
                    share = int(k.get('share', '2' if 'coop' in d else '1')) if 'share' in k else bshare
                    r_ = float(k['bossExact']) / float(k['bossBase']); want = (float(k['bossMileMul']) + (bstamp[2] if bstamp else 0)) / share
                    chk(abs(r_ - want) < 2e-3 * max(1, want), f"{k['me']} boss: MILE 倍率 {r_:.4f} = (自分 {k['bossMileMul']} + 世界 {bstamp[2] if bstamp else 0}) / {share}人")
                    chk(int(k['worldBoss']) == (1 if bstamp and sum(bstamp) > 0 else 0), f"{k['me']} boss: 世界の報酬が付いた撃破 {k['worldBoss']}")
    # 7b) ボスがいる間は世界の EXP の扉が閉じる(MONSTER RUSH の獲得 EXP は掛からない)、いない間は開いている
    for l in logs:
        nb = nbad = no = nobad = 0
        for line in open(l, encoding='utf-8', errors='replace'):
            if 'WCSTATE' not in line: continue
            k = kv(line)
            if k['boss'] != '-':
                if bspawn_t is not None and abs(float(k['t']) - bspawn_t) < 0.3: continue  # 出した直後の 1 フレーム(扉は次の Update で閉じる)
                nb += 1
                if k['gate'] != '0' or float(k['expGainNow']) != 0: nbad += 1
            else:
                no += 1
                if k['gate'] != '1': nobad += 1
        if nb: chk(nbad == 0, f"{os.path.basename(l)}: ボス戦の間は扉が閉じる {nb - nbad}/{nb}")
        out.append(f"  {os.path.basename(l)}: ボスのいない記録 {no} 回のうち扉が閉じていた {nobad} 回(ボス撃破の後の報酬/再開の間は閉じたまま)")
    for line in H:
        if 'WCBOSSSPAWN' in line: out.append('  ' + line[line.index('WCBOSSSPAWN'):].strip())
    # 8) 雑魚の上限
    for line in H:
        if 'WCCAP' in line:
            k = kv(line); st = line.split()[1] if False else re.search(r'WCCAP (\w)', line)[1]
            want = {'a': ('False', '1', '0'), 'b': ('True', '0', '0'), 'c': ('True', '0', '1')}[st]
            chk((k['held'], k['byFrontAllowed'], k['byHard']) == want, f"cap {st}: living {k['living']} nearFront {k['nearFront']} held={k['held']} (期待 {want[0]}) 先頭で許可={k['byFrontAllowed']} 全体上限={k['byHard']}")
    return ok, out

def soft_exp(x, k1=1.8, k2=4.5, s2=0.5, s3=0.2):
    if x <= k1: return x
    if x <= k2: return k1 + (x - k1) * s2
    return k1 + (k2 - k1) * s2 + (x - k2) * s3

if __name__ == '__main__':
    if len(sys.argv) > 1 and sys.argv[1] == '--table': table(); sys.exit()
    for d in sys.argv[1:]:
        ok, out = analyze(d)
        print(f"== {os.path.basename(d.rstrip('/'))}: {'OK' if ok else 'NG'}")
        for o in out: print('  ' + o)
