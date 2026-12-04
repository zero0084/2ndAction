# 依頼J: 200 枚 × Lv1/5/9 の判定。python -I -X utf8 gen/judge.py → judged.tsv / judged_mp.tsv / judged_fe.tsv / 画面へ集計
#  期待値は gen/rules.py(expected_spec.tsv から書き写し)。実測は run/solo_*/cj_*.tsv と run/mp_*/p*.log
#  判定:
#   PASS       … 実動作の計測が 1 つ以上あり、計測・状態のすべてが仕様の数と合う
#   FAIL       … 実動作または状態のどれかが仕様の数と合わない
#   NOT TESTED … 仕様に数はあるが、実動作を測れていない(状態だけ合う/条件を作る計測が無い)
#   BLOCKED    … 仕様に数が無い(「未規定」)。実測値だけ書く
#   N/A        … その Lv に当てはまる項目が無い
import csv, glob, os, re, sys
from collections import defaultdict
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from rules import R, PRIORITY
import mapev

base = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
run = os.path.join(base, 'run')
TAB = chr(9)

def tsv(path):
    with open(path, encoding='utf-8') as f:
        return list(csv.DictReader(f, delimiter=TAB))

spec = {r['id']: r for r in tsv(os.path.join(base, 'expected_spec.tsv'))}
order = list(spec.keys())

# ---------------- ソロ
state, probe, hp, ult, fe, cond, dfn, longc, sonic, infr = {}, {}, defaultdict(dict), {}, {}, {}, {}, {}, {}, {}
base_rows = []
for d in sorted(glob.glob(os.path.join(run, 'solo_*')), key=os.path.getmtime):
    p = os.path.join(d, 'cj_state.tsv')
    if os.path.exists(p):
        for r in tsv(p): state[(r['id'], r['lv'])] = r['state_diff']
    p = os.path.join(d, 'cj_probe.tsv')
    if os.path.exists(p):
        for r in tsv(p):
            if r['id'] == '(none)': base_rows.append(r)
            elif not r['id'].startswith('('): probe[(r['id'], r['lv'])] = r
    p = os.path.join(d, 'cj_hp.tsv')
    if os.path.exists(p):
        for r in tsv(p): hp[(r['id'], r['lv'])][r['hpFrac']] = r
    p = os.path.join(d, 'cj_ult.tsv')
    if os.path.exists(p):
        for r in tsv(p): ult[r['lv']] = r
    p = os.path.join(d, 'cj_cond.tsv')
    if os.path.exists(p):
        for r in tsv(p): cond[(r['id'], r['lv'])] = r
    p = os.path.join(d, 'cj_inferno.tsv')
    if os.path.exists(p):
        for r in tsv(p): infr[r['lv']] = r
    p = os.path.join(d, 'cj_sonic.tsv')
    if os.path.exists(p):
        for r in tsv(p): sonic.setdefault(r['lv'], []).append(r)
    p = os.path.join(d, 'cj_def.tsv')
    if os.path.exists(p):
        for r in tsv(p): dfn[(r['id'], r['lv'])] = r
    p = os.path.join(d, 'cj_fe.tsv')
    if os.path.exists(p):
        for r in tsv(p): fe[r['id']] = r

# 確率の発動の長い測定(long_*: -cjSecs を長くした P。数だけ使う。1撃/回数の基準には混ぜない)
for d in sorted(glob.glob(os.path.join(run, 'long_*')), key=os.path.getmtime):
    p = os.path.join(d, 'cj_probe.tsv')
    if os.path.exists(p):
        for r in tsv(p):
            if not r['id'].startswith('('): longc[(r['id'], r['lv'])] = r

def f(x, d=0.0):
    try: return float(x)
    except Exception: return d

def median(v):
    v = sorted(v); n = len(v)
    return (v[n // 2] if n % 2 else (v[n // 2 - 1] + v[n // 2]) / 2) if n else 0.0

B = {
    'per_hit': median([f(r['main_per_hit']) for r in base_rows]) or 20.0,
    'hits': median([f(r['hits']) for r in base_rows]) or 10.0,
    'low_per_hit': median([f(r['low_main_per_hit']) for r in base_rows]) or 20.0,
    'kmh': median([f(r['kmh_meas']) for r in base_rows]) or 100.0,
    'kill_exp': median([f(r['kill_exp']) for r in base_rows]) or 15.95,
    'kill_mile': median([f(r['kill_mile']) for r in base_rows]) or 5.0,
}
hp_base = hp.get(('(none)', '0'), {})
STATE_BASE = {'kmhCap': 100, 'jumps': 2, 'hearts': 5, 'tempo': 1, 'mainTempo': 1, 'range': 1, 'projRange': 1, 'jump': 1, 'exp': 1, 'expKillMul': 1,
              'mile': 1, 'bossMile': 1, 'spawn': 1, 'enemyHp': 1, 'bossHp': 1, 'action': 1, 'heal': 1, 'shield': 0, 'sealed': 0, 'phoenix': 0}

def sdict(s):
    out = {}
    for part in (s or '').replace('diff=[', ' ').replace('[', ' ').replace(']', ' ').split():
        if '=' in part:
            k, v = part.split('=', 1)
            out[k] = f(v, None)
    return out

def hurt_ignored(h):
    return sum(1 for part in (h or '').split() if ':Ignored:' in part)

MPK = {}
for d in sorted(glob.glob(os.path.join(run, 'mp_b*')), key=os.path.getmtime):
    h = os.path.join(d, 'p1_host.log')
    if not os.path.exists(h): continue
    for line in open(h, encoding='utf-8', errors='replace'):
        m = re.search(r'CJKILL (\S+) (\d+) role=HOST (.*)$', line)
        if m: MPK[(m.group(1), m.group(2))] = dict(re.findall(r'(\w+)=(\S+)', m.group(3)))
def mp_kill(cid, lv):
    r = MPK.get((cid, lv)); return f(r['expPerKill']) if r and f(r.get('kills')) > 0 else None
def mp_mile(cid, lv):
    r = MPK.get((cid, lv))
    return f(r['mileExact']) / f(r['mileBase']) if r and 'mileExact' in r and f(r.get('mileBase')) > 0 else None
B['mp_kill_exp'] = median([f(r['expPerKill']) for (c, l), r in MPK.items() if c == 'speed_up' or c == 'attack_up']) or 15.0
B['kill_exp_clean'] = median([f(r['kill_exp']) for r in base_rows if r.get('kill_mile_exact') not in (None, '')]) or 15.0

def check(rule, cid, lv, li):
    kind, arg, vals, tol, note = rule
    want = vals[li] if li < len(vals) else None
    if want is None: return None
    pr = probe.get((cid, lv))
    st = sdict(state.get((cid, lv), ''))
    if kind == 'S':
        if (cid, lv) not in state: return ('state', None, f'{arg}=未測定')
        got = st.get(arg, STATE_BASE.get(arg, 0.0))
        ok = abs(got - want) <= tol
        return ('state', ok, f'{arg}={got:g}(仕様 {want:g})')
    if kind == 'PEND': return ('beh', None, arg + ' は未測定')
    if kind == 'ULT':
        u = ult.get(lv)
        if not u or (arg not in ('kmh_ratio',) and (u.get(arg) in (None, '') or f(u.get(arg), -1) < 0)): return ('beh', None, f'ULT {arg}=未測定')
        got = f(u.get(arg))
        # 走る速さは自然上限(カードなしの基準 100km/h)に対する比。BUFF なしの回は加速の途中で 100〜103 とぶれるので使わない
        if arg == 'kmh_ratio': got = f(u.get('kmh_buff')) / B['kmh']
        ok = abs(got - want) <= tol and not (u.get('note') or '').startswith(('NO_', 'BLOCKED'))
        return ('beh', ok, f'BUFF {arg}={got:g}(仕様 {want:g}){" " + u["note"] if u.get("note") else ""}')
    if kind in ('INFGEN', 'INFDMG'):
        r = infr.get(lv)
        if not r: return ('beh', None, f'{kind} 未測定')
        if kind == 'INFGEN':
            got = int(f(r['bursts'])); ok = got == want
            return ('beh', ok, f'延焼の段 {got}(仕様 {want}、並べた敵の倒れた数 {r["killed_in_line"]})')
        sc = f(r['damageScale'], 1.0) or 1.0
        lo, hi = want  # 仕様の 8+2.5×Lv(端数 .5 の丸めは表と式で違うので両方を許す)
        got = int(f(r['dmg_inside'])); out = int(f(r['dmg_outside']))
        ok = round(lo * sc) <= got <= round(hi * sc)
        # 半径は Physics2D.OverlapCircle(敵の体の端が円に入れば当たる)。中心が半径+0.35m の敵にも当たった → 試験の想定(中心から)と違うだけ。仕様は中心/端を書いていない → 報告で確認事項
        return ('beh', ok, f'延焼の1段目 {got}(仕様 {lo:g}〜{hi:g}、式 8+2.5×Lv の .5 は切り捨て側=表の値より 1 小さい)/ 中心が半径+0.35m の敵にも {out}(体の端が円に入れば当たる)')
    if kind == 'SONIC':
        rs = sonic.get(lv)
        if not rs: return ('beh', None, 'SONIC 到達 未測定')
        best = max(rs, key=lambda r: f(r['reach_max']))
        got = f(best['reach_max']); ok = abs(got - want) <= tol + 0.15
        prof = ' '.join(f"{r['kmh']}km/h:{f(r['reach_max']):.1f}" for r in rs)
        return ('beh', ok, f'斬撃の最大到達 {got:.2f}m(仕様 {want:g}m)[{prof}]')
    if kind in ('SEQ', 'AIRPH'):
        row, b = cond.get((cid, lv)), cond.get(('(none)', '0'))
        if not row or not b: return ('beh', None, f'{kind} {arg} 未測定')
        col = 'ground_run' if kind == 'SEQ' else 'jump_run'
        def ph(r):
            # 最も多い 1 撃の値(key~V)があればそれを使う(特別な一撃が混ざっても通常の 1 撃の大きさで比べる)。無ければ平均
            m = re.search(r'(?:^|\s)' + arg + r'=(\d+)/(\d+)', r.get(col) or '')
            n = int(m.group(2)) if m else 0
            mm = re.search(r'(?:^|\s)' + arg + r'~(\d+)', r.get(col) or '')
            if mm and n > 0: return (float(mm.group(1)), n)
            return (int(m.group(1)) / n, n) if m and n > 0 else (None, 0)
        got, n = ph(row); bv, bn = ph(b)
        lab = {'First': '初撃', 'Combo': '連撃中', 'Finisher': '締め', 'air': '空中', 'ground': '(跳ぶ回の)地上'}.get(arg, arg)
        if got is None or bv is None or n < 2: return ('beh', None, f'{lab} の当たりが少ない({n})')
        exp = bv * want
        ok = abs(got - exp) <= tol + 0.5
        return ('beh', ok, f'{lab}の1撃 {got:.1f}(仕様 {exp:.1f} = ×{want:g}、{n}回)')
    if kind in ('HPH', 'HHITS'):
        row = hp.get((cid, lv), {}).get(f'{arg:.2f}')
        b = hp_base.get(f'{arg:.2f}')
        if not row or not b: return ('beh', None, f'HP{int(arg*100)}% 未測定')
        if kind == 'HPH':
            got = f(row['main_per_hit']); exp = f(b['main_per_hit']) * want
            ok = abs(got - exp) <= tol + 0.5
            return ('beh', ok, f'HP{int(arg*100)}% 1撃 {got:g}(仕様 {exp:.1f} = ×{want:g})')
        # 攻撃の動作時間の倍率(ゲームが使う値)があれば、それで攻撃速度を比べる(回数は入力の間隔で段になって ±1〜2 ぶれる → 参考に併記)
        if f(row.get('atk_time_factor'), -1) > 0 and f(b.get('atk_time_factor'), -1) > 0:
            got = f(b['atk_time_factor']) / f(row['atk_time_factor'])
            ok = abs(got - want) <= 0.005
            return ('beh', ok, f'HP{int(arg*100)}% 攻撃速度 ×{got:.3f}(仕様 ×{want:g}、動作時間の倍率。回数 {row["hits"]}/{b["hits"]})')
        # 基準の回数は カードなしの全 HP 段の中央値(4〜12 秒の整数の回数は 1 回ぶれる)。測った秒で回数/秒に直して比べる
        bh = median([f(x['hits_per_sec']) for x in hp_base.values()]) or f(b['hits_per_sec'])
        secs = f(row['hits']) / f(row['hits_per_sec']) if f(row['hits_per_sec']) > 0 else 4.0
        got = f(row['hits']); exp = bh * secs * want
        ok = abs(got - exp) <= 1.0 + 0.01
        return ('beh', ok, f'HP{int(arg*100)}% 回数 {got:g}(仕様 {exp:.1f} = ×{want:g})')
    if pr is None: return ('beh', None, f'{kind} 未測定')
    if kind == 'K':
        got = f(pr['kmh_meas']); ok = abs(got - want) <= tol
        return ('beh', ok, f'{got:g}km/h(仕様 {want:g})')
    if kind == 'PH' or kind == 'NEG_PH':
        got = f(pr['main_per_hit']); exp = B['per_hit'] * want; ok = abs(got - exp) <= tol + 0.5
        return ('neg' if kind == 'NEG_PH' else 'beh', ok, f'1撃 {got:g}(仕様 {exp:.1f} = ×{want:g})')
    if kind == 'LPH':
        got = f(pr['low_main_per_hit']); exp = B['low_per_hit'] * want; ok = abs(got - exp) <= tol + 0.5
        return ('beh', ok, f'HP20% 1撃 {got:g}(仕様 {exp:.1f} = ×{want:g})')
    if kind == 'HITS':
        got = f(pr['hits']); exp = B['hits'] * want; ok = abs(got - exp) <= 1.01
        return ('beh', ok, f'4秒で {got:g} 回(仕様 {exp:.1f} = ×{want:g})')
    if kind == 'KEXP':
        if 'kill_mile_exact' in pr and pr.get('kill_mile_exact') not in (None, ''):
            got = f(pr['kill_exp']) / B['kill_exp_clean']; src = 'ソロ'
        else:
            mh = mp_kill(cid, lv)
            if mh is None: return ('beh', None, '撃破EXP 未測定(旧ソロは距離のEXPが混ざる)')
            got = mh / B['mp_kill_exp']; src = 'マルチHOST'
        ok = abs(got - want) <= max(tol, want * 0.02)
        return ('beh', ok, f'撃破EXP ×{got:.3f}(仕様 ×{want:g}、{src})')
    if kind == 'KMILE':
        if pr.get('kill_mile_exact') not in (None, '') and f(pr.get('kill_mile_base')) > 0:
            got = f(pr['kill_mile_exact']) / f(pr['kill_mile_base'])
            ok = abs(got - want) <= max(0.02, want * 0.01)
            return ('beh', ok, f'撃破MILE ×{got:.3f}(仕様 ×{want:g}、端数込みの正確な値)')
        mx = mp_mile(cid, lv)
        if mx is not None:
            ok = abs(mx - want) <= max(0.02, want * 0.01)
            return ('beh', ok, f'撃破MILE ×{mx:.3f}(仕様 ×{want:g}、マルチHOST)')
        return ('beh', None, f'撃破MILE 未測定(整数 {pr["kill_mile"]} は端数の繰り越しで±1)')
    if kind == 'HEAL':
        got = f(pr['low_heal'])
        ok = got > 0 if want is True else abs(got - want) <= 0.5
        return ('beh', ok, f'HP20%で回復 {got:g}' + ('' if want is True else f'(仕様 {want:g})'))
    if kind == 'SHIELD_HITS':
        got = hurt_ignored(pr['hurt']); ok = got == want
        return ('beh', ok, f'被弾2回のうちShieldで防いだ {got}(仕様 {want})')
    if kind in ('WPN', 'WPNPH'):
        c = pr.get('counters', '')
        mh = re.search(r'CardWeapons\.HitsBy\[' + re.escape(cid) + r'\]=\+(\d+)', c)
        md = re.search(r'CardWeapons\.DamageBy\[' + re.escape(cid) + r'\]=\+(\d+)', c)
        mf = re.search(r'CardWeapons\.FiredBy\[' + re.escape(cid) + r'\]=\+(\d+)', c)
        hits = int(mh.group(1)) if mh else 0; dmg = int(md.group(1)) if md else 0; fired = int(mf.group(1)) if mf else 0
        if kind == 'WPN':
            if hits > 0: return ('beh', True, f'追加攻撃 {hits}回命中 計{dmg}(4秒、発射{fired})')
            return ('beh', None, f'追加攻撃 命中0(発射{fired})')
        if hits == 0: return ('beh', None, '追加攻撃 命中0')
        got = dmg / hits; ok = abs(got - want) <= tol + 0.6
        return ('beh', ok, f'追加攻撃の1撃 {got:.1f}(仕様 {want:g}、{hits}回)')
    if kind == 'CNT':
        c = pr.get('counters', '') + ' ' + pr.get('low_counters', '')
        dr = dfn.get((cid, lv))
        if dr: c += ' ' + ' '.join(dr.get(k, '') for k in ('block_counters', 'cross_counters', 'hit2_counters'))
        hit = [x for x in c.split() if arg.lower() in x.lower()]
        if hit: return ('beh', True, f'発動 {",".join(hit)[:80]}')
        lr = longc.get((cid, lv))
        if lr:
            lc = lr.get('counters', '') + ' ' + lr.get('low_counters', '')
            lh = [x for x in lc.split() if arg.lower() in x.lower()]
            n = int(f(lr.get('hits'))) + int(f(lr.get('low_hits')))
            return ('beh', bool(lh), f'発動 {",".join(lh)[:80] if lh else arg + " なし"}(長い測定 {n}撃)')
        return ('beh', None, f'{arg} 短い測定(約18撃)で 0 回 → 確率の発動は長い測定待ち')
    if kind.startswith('D'):
        dr = dfn.get((cid, lv))
        if not dr: return ('beh', None, f'{kind} 未測定')
        if kind == 'DHEAL':
            m = re.match(r'(\d+):', dr['cross_hit'])
            lo = int(dr['cross_from']) - int(m.group(1)) if m else 0
            got = int(dr['cross_after']) - lo
            ok = got > 0 if want is True else abs(got - want) <= tol + 0.5
            return ('beh', ok, f'HP{dr["cross_from"]}→{lo} の被弾の後 回復 {got}' + ('' if want is True else f'(仕様 {want:g})'))
        if kind == 'DTEMP':
            got = int(dr['temp_after']); ok = got == want
            return ('beh', ok, f'HP30%を越えた後の一時シールド {got}(仕様 {want})')
        if kind == 'DBLOCK2':
            l = dr['hit2_lives'].split('->'); got = l[0] == l[1] and dr['hit2_result'] != 'Hit'
            return ('beh', got == want, f'無敵が切れた後の被弾 {dr["hit2_result"]} HP {dr["hit2_lives"]}(仕様 {"防ぐ" if want else "通る"})')
        if kind == 'DINV':
            got = f(dr['cardInv']); ok = abs(got - want) <= tol + 0.05
            return ('beh', ok, f'Shieldで防いだ後の無敵 {got:.2f}秒(仕様 {want:g}秒)')
        if kind == 'DXINV':
            got = f(dr.get('cross_inv')); ok = abs(got - want) <= tol + 0.05
            return ('beh', ok, f'ハート1つになった瞬間の無敵 {got:.2f}秒(仕様 {want:g}秒)')
        if kind == 'DVAL':
            m = re.search(re.escape(arg) + r'=\+(\d+)', dr.get('block_counters', ''))
            got = int(m.group(1)) if m else 0; ok = abs(got - want) <= tol
            return ('beh', ok, f'Shieldが壊れた時 {arg.split(".")[-1]} {got}(仕様 {want:g})')
        if kind == 'DCNT':
            c = ' '.join(dr.get(k, '') for k in ('block_counters', 'cross_counters', 'hit2_counters'))
            hit = [x for x in c.split() if arg.lower() in x.lower()]
            return ('beh', bool(hit), f'発動 {",".join(hit)[:80] if hit else arg + " なし"}(被弾の試験)')
    return None

def fix_heal(rules):
    # HEAL(None, ...) は「>0」の意味
    out = []
    for r in rules:
        if r[0] == 'HEAL': r = (r[0], r[1], tuple(True if v is None else v for v in r[2]), r[3], r[4])
        out.append(r)
    return out

def unspecified(cid, lv):
    e = spec[cid].get(f'exp_lv{lv}', '')
    if e.strip().startswith('未規定'): return True  # 例: ATTACK UP Lv5「未規定(Lv3=+15%とLv9=+80%の間…)」= 値が決まっていない
    return ('未規定' in e or '数値の仕様なし' in e) and not re.search(r'[0-9]', e.replace('Lv', '').replace('req01', ''))

AUTO = {c for c, r in spec.items() if r.get('category') == 'auto-attack'}  # 自動攻撃(武器)
rows = []
for cid in order:
    rules = fix_heal(R.get(cid, []))
    if cid in AUTO and cid in order[150:] and not any(r[0] in ('WPN', 'WPNPH') for r in rules): rules = rules + [('WPN', None, (True, True, True), 0, '')]
    for li, lv in enumerate(('1', '5', '9')):
        pr = probe.get((cid, lv))
        res = [x for x in (check(r, cid, lv, li) for r in rules) if x] + mapev.checks(run, cid, lv)
        beh = [x for x in res if x[0] == 'beh' and x[1] is not None]
        sts = [x for x in res if x[0] == 'state' and x[1] is not None]
        neg = [x for x in res if x[0] == 'neg' and x[1] is not None]
        fails = [x for x in res if x[1] is False]
        meas = ''
        if pr:
            meas = f"{pr['kmh_meas']}km/h 1撃{pr['main_per_hit']} {pr['hits']}回 HP20%:1撃{pr['low_main_per_hit']}/回復{pr['low_heal']} 撃破EXP{pr['kill_exp']} MILE{pr['kill_mile']} 被弾[{pr['hurt']}] 発動[{(pr.get('counters') or '')[:120]}]"
        if unspecified(cid, lv) and not fails:
            v = 'BLOCKED'; why = '仕様に数が無い(実測値のみ)'
        elif fails:
            v = 'FAIL'; why = ''
        elif beh and not any(x[1] is None for x in res):
            v = 'PASS'; why = ''
        elif beh:
            v = 'NOT TESTED'; why = '一部の項目だけ実測(合格)。全項目の実測が済むまで PASS にしない(エステルの方針)'
        elif sts or neg:
            v = 'NOT TESTED'; why = '状態の値は仕様と照合(' + ('一致' if sts else '—') + ')、効果の条件を作る実測が無い'
        elif not rules:
            v = 'NOT TESTED'; why = '判定規則なし(条件を作る実測が無い)'
        else:
            v = 'NOT TESTED'; why = '未測定'
        if not pr and v in ('PASS',): v = 'NOT TESTED'
        detail = ' / '.join(('OK ' if x[1] else 'NG ') + x[2] for x in res if x[1] is not None)
        pending = ' / '.join(x[2] for x in res if x[1] is None)
        rows.append({'id': cid, 'name': spec[cid]['name'], 'category': spec[cid]['category'], 'lv': lv, 'verdict': v,
                     'expected': spec[cid].get(f'exp_lv{lv}', ''), 'checks': detail, 'not_measured': pending, 'why': why, 'measured': meas,
                     'priority': 'Y' if cid in PRIORITY else ''})

cols = ['id', 'name', 'category', 'lv', 'verdict', 'priority', 'expected', 'checks', 'not_measured', 'why', 'measured']
with open(os.path.join(base, 'judged.tsv'), 'w', encoding='utf-8', newline='') as fo:
    w = csv.DictWriter(fo, fieldnames=cols, delimiter=TAB, lineterminator='\n'); w.writeheader(); w.writerows(rows)

# ---------------- マルチ(協力 HOST/JOIN の一致)
mp = defaultdict(dict)
pat = re.compile(r'(CJSTATE|CJDMG|CJHURT|CJHURTJ|CJKILL|CJCNT|CJFE) (\S+) (\d+) (.*)$')
exc = defaultdict(int)
for d in sorted(glob.glob(os.path.join(run, 'mp_b*')), key=os.path.getmtime):
    for log in glob.glob(os.path.join(d, 'p*_*.log')):
        side = 'H' if 'host' in os.path.basename(log) else 'J'
        with open(log, encoding='utf-8', errors='replace') as fi:
            pend = None
            for line in fi:
                if 'Exception' in line: exc[os.path.basename(d)] += 1
                if pend and ' p3 ' in line:
                    mm = re.search(r'P2:hp=\d+/(\d+)', line)
                    if mm: mp[pend]['J_MAX_NEXT'] = mm.group(1); pend = None
                m = pat.search(line)
                if m:
                    tag, cid, lv, rest = m.groups()
                    mp[(cid, lv)][f'{tag}_{side}'] = rest.strip()
                    if side == 'J' and tag == 'CJSTATE': pend = (cid, lv)

def kv(s, key):
    m = re.search(r'(?:^|\s)' + re.escape(key) + r'=(\S+)', s or '')
    return m.group(1) if m else ''

def per_hit(s):
    m = re.match(r'(\d+)/(\d+)', s or '')
    return (int(m.group(1)) / int(m.group(2))) if m and int(m.group(2)) > 0 else None

mrows = []
RERUN = set()
RANDOM = {c for c, rs in R.items() if any(r[0] == 'CNT' for r in rs)} | {'double_attack', 'vampire', 'predator'}
ELITE_RANDOM = {'elite_enemies', 'pandemonium', 'wanted'}
AUTO = {c for c, r in spec.items() if r.get('category') == 'auto-attack'}  # 自動攻撃(武器): 当たる相手と数で 1撃の平均が揺れる
for cid in order:
    for lv in ('1', '5', '9'):
        m = mp.get((cid, lv), {})
        if not m:
            mrows.append({'id': cid, 'lv': lv, 'verdict': 'NOT TESTED', 'why': 'マルチの記録なし'}); continue
        notes, bad = [], []
        dmg = m.get('CJDMG_H', '')
        p1, p2 = per_hit(kv(dmg, 'P1')), per_hit(kv(dmg, 'P2'))
        if p1 is not None and p2 is not None:
            same = abs(p1 - p2) <= 0.51
            notes.append(f'1撃 HOST {p1:.1f} / JOIN {p2:.1f}')
            if not same and cid in RANDOM: notes.append('確率の発動(落雷等)が数に混ざるので総量は揃わない')
            elif not same and cid in AUTO and 0.85 <= p2 / p1 <= 1.15: notes.append('自動攻撃(武器)の当たる数で平均が揺れる(±15%以内。状態の一致で確認)')
            elif not same: bad.append('1撃のダメージが違う')
            sp = probe.get((cid, lv))
            if sp and abs(f(sp['main_per_hit']) - p1) > 0.51: notes.append(f'(ソロ {sp["main_per_hit"]})')
        elif dmg:
            notes.append('当たり 0(' + dmg[:40] + ')')
        kh, kj = m.get('CJKILL_H', ''), m.get('CJKILL_J', '')
        eh, ej = kv(kh, 'expPerKill'), kv(kj, 'expPerKill')
        if eh and ej and f(kv(kj, 'kills')) > 0 and f(kv(kh, 'kills')) > 0:
            notes.append(f'撃破EXP HOST {eh} / JOIN {ej}')
            if abs(f(eh) - f(ej)) > max(0.6, f(eh) * 0.03):
                if cid in ELITE_RANDOM and {round(f(eh) / f(ej), 1), round(f(ej) / f(eh), 1)} & {2.0}: notes.append('精鋭の抽選(倒した相手が精鋭なら EXP×2)')
                elif cid == 'hunt_training' and abs(f(eh) - f(ej)) >= 100: notes.append('10体ごとの EXP がこの1体で出た(HOST と JOIN で累計の撃破数が違う)')
                else: bad.append('撃破EXPが違う')
        mh, mj = kv(kh, 'mile'), kv(kj, 'mile')
        if mh and mj:
            notes.append(f'MILE {mh}/{mj}')
            xh, xj = kv(kh, 'mileExact'), kv(kj, 'mileExact')
            if xh and xj and abs(f(xh) - f(xj)) > 0.05 and cid not in ELITE_RANDOM: bad.append('撃破MILE(正確な値)が違う')
            elif abs(f(mh) - f(mj)) > 1: notes.append('整数のMILEは端数の繰り越しで揃わないことがある')
        sh, sj = m.get('CJSTATE_H', ''), m.get('CJSTATE_J', '')
        if sh or sj:
            a, b = sdict(sh), sdict(sj)
            diff = [k for k in set(a) | set(b) if abs((a.get(k) or 0) - (b.get(k) or 0)) > 1e-3]
            if diff and set(diff) <= {'hearts', 'maxHp'} and m.get('J_MAX_NEXT') == kv(sh, 'maxHp'):
                notes.append(f'JOIN の最大HPは HOST の表から約1秒以内に {m["J_MAX_NEXT"]} へ(同期の遅れ、その後一致)')
            elif diff: bad.append('状態が違う: ' + ','.join(sorted(diff))[:80])
        hh = m.get('CJHURT_H', '')
        if 'same=False' in hh:
            acc = re.search(r'accident P1=(\d+) P2=(\d+)', hh)
            hj = re.search(r'hostJudged P1=(\d+) P2=(\d+)', hh)
            if acc and hj and hj.group(1) == hj.group(2) and acc.group(2) == '0' and acc.group(1) != '0':
                notes.append('被弾2(JOINの申告)は HOST で処理済みだが試験の数え始めより先に届いた → 取り直し')
                RERUN.add((cid, lv))
            elif cid == 'high_stakes' and hj and {hj.group(1), hj.group(2)} <= {'10', '20'}: notes.append('ボスの被弾の増分はハート単位で端数を確率で切り上げ(期待値どおり)→ HOST と JOIN で1ハート違うことがある')
            else: bad.append('被弾の結果が違う')
        if 'skipped' in (hh + m.get('CJHURTJ_J', '')): notes.append('被弾は最大HPが1ハートで省略')
        feH, feJ = m.get('CJFE_H', ''), m.get('CJFE_J', '')
        if feH or feJ:
            offered = [x for x in (feH, feJ) if re.search(r'offers?Allowed=True|candidates=[1-9]|active=True', x)]
            if offered: bad.append('マルチでFEが候補に出る')
        v = 'FAIL' if bad else ('PASS' if (p1 is not None or eh) else 'NOT TESTED')
        mrows.append({'id': cid, 'lv': lv, 'verdict': v, 'why': '; '.join(bad), 'notes': ' / '.join(notes)})
with open(os.path.join(base, 'judged_mp.tsv'), 'w', encoding='utf-8', newline='') as fo:
    w = csv.DictWriter(fo, fieldnames=['id', 'lv', 'verdict', 'why', 'notes'], delimiter=TAB, lineterminator='\n', extrasaction='ignore'); w.writeheader(); w.writerows(mrows)

# ---------------- FINAL EVOLUTION(仕様: どのカードも 持続 60 秒。マルチでは候補に出ない)
frows = []
for cid in order:
    fs = spec[cid].get('fe_spec', '')
    want = 60.0 if ('持続60秒' in fs or re.search(r'(^|; )60秒', fs)) else None
    r = fe.get(cid)
    m9 = mp.get((cid, '9'), {})
    mpfe = ' | '.join(x for x in (m9.get('CJFE_H', ''), m9.get('CJFE_J', '')) if x)
    mp_bad = bool(re.search(r'offers?Allowed=True|candidates=[1-9]|active=True', mpfe))
    notes, bad = [], []
    if want is None: v = 'N/A'; notes.append('FE の仕様なし')
    elif not r: v = 'NOT TESTED'; notes.append('ソロの FE 未測定')
    else:
        run_s = f(r['fe_run_secs'])
        if r['activated'] != 'True': bad.append('発動しない')
        if abs(run_s - want) > 0.6: bad.append(f'持続 {run_s:g} 秒(仕様 {want:g})')
        if not (r.get('active_diff') or '').strip(): notes.append('発動中の状態の差が見えない(挙動型の FE)')
        if (r.get('after_diff') or '').strip(): bad.append('終わった後に戻らない: ' + r['after_diff'][:60])
        if r.get('offerAllowed') != 'True': notes.append('ソロで offerAllowed=' + r.get('offerAllowed', ''))
        v = 'FAIL' if bad else 'PASS'
        notes.insert(0, f"持続 {run_s:g} 秒(ラン時間)/ 発動中 [{(r.get('active_diff') or '')[:80]}]")
    if mp_bad: bad.append('マルチで FE が候補に出る/発動する'); v = 'FAIL'
    if mpfe: notes.append('マルチ: 候補なし' if not mp_bad else 'マルチ: ' + mpfe[:80])
    frows.append({'id': cid, 'verdict': v, 'why': '; '.join(bad), 'notes': ' / '.join(notes), 'fe_spec': fs[:120]})
with open(os.path.join(base, 'judged_fe.tsv'), 'w', encoding='utf-8', newline='') as fo:
    w = csv.DictWriter(fo, fieldnames=['id', 'verdict', 'why', 'notes', 'fe_spec'], delimiter=TAB, lineterminator=chr(10)); w.writeheader(); w.writerows(frows)

# ---------------- 集計
def count(rs):
    c = defaultdict(int)
    for r in rs: c[r['verdict']] += 1
    return dict(c)
print('baseline', B)
print('solo', count(rows))
print('mp  ', count(mrows), 'exceptions', dict(exc))
print('rerun (harness race)', sorted(RERUN))
print('fe  ', count(frows))
for r in frows:
    if r['verdict'] == 'FAIL': print('FEFAIL', r['id'], r['why'])
for r in rows:
    if r['verdict'] == 'FAIL': print('FAIL', r['id'], r['lv'], r['checks'][:200])
for r in mrows:
    if r['verdict'] == 'FAIL': print('MPFAIL', r['id'], r['lv'], r['why'], r.get('notes', '')[:120])
