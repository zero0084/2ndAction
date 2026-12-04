# 依頼J: 期待値(expected_spec.tsv)と実測(ソロ run/solo_*/cj_*.tsv、マルチ run/mp_*/p*.log)を 1 枚の表へ
#  python -I -X utf8 gen/merge.py  → merged.tsv(id × Lv)/ merged_fe.tsv(id)
#  判定はまだしない(列を並べるだけ)。判定は judge.py で
import csv, glob, os, re, sys
from collections import defaultdict

base = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
run = os.path.join(base, 'run')

def tsv(path):
    with open(path, encoding='utf-8') as f:
        return list(csv.DictReader(f, delimiter='\t'))

spec = {r['id']: r for r in tsv(os.path.join(base, 'expected_spec.tsv'))}

# ---- ソロ(後の実行が前を上書き = 取り直しを優先)
state, probe, fe = {}, defaultdict(list), {}
for d in sorted(glob.glob(os.path.join(run, 'solo_*')), key=os.path.getmtime):
    p = os.path.join(d, 'cj_state.tsv')
    if os.path.exists(p):
        for r in tsv(p): state[(r['id'], r['lv'])] = r['state_diff']
    p = os.path.join(d, 'cj_probe.tsv')
    if os.path.exists(p):
        rows = tsv(p)
        seen = set()
        for r in rows:
            k = (r['id'], r['lv'])
            if k not in seen: probe[k] = []; seen.add(k)
            probe[k].append(r)
    p = os.path.join(d, 'cj_fe.tsv')
    if os.path.exists(p):
        for r in tsv(p): fe[r['id']] = r

# ---- マルチ(HOST のログに CJDMG/CJHURT、両方に CJSTATE/CJCNT/CJKILL/CJFE/CJHURTJ)
mp = defaultdict(dict)
pat = re.compile(r'(CJSTATE|CJDMG|CJHURT|CJHURTJ|CJKILL|CJCNT|CJFE) (\S+) (\d+) (.*)$')
for d in sorted(glob.glob(os.path.join(run, 'mp_*')), key=os.path.getmtime):
    for log in glob.glob(os.path.join(d, 'p*_*.log')):
        side = 'H' if 'host' in os.path.basename(log) else 'J'
        with open(log, encoding='utf-8', errors='replace') as f:
            for line in f:
                m = pat.search(line)
                if not m: continue
                tag, cid, lv, rest = m.groups()
                mp[(cid, lv)][f'{tag}_{side}'] = rest.strip()

def kv(s, key):
    m = re.search(r'(?:^|\s)' + re.escape(key) + r'=(\S+)', s or '')
    return m.group(1) if m else ''

out = os.path.join(base, 'merged.tsv')
cols = ['id', 'name', 'rarity', 'map', 'category', 'lv', 'expected', 'spec_conf', 'solo_state', 'solo_kmh', 'solo_dealt', 'solo_hits', 'solo_per_hit', 'solo_weapon', 'solo_element', 'solo_counters',
        'solo_low_dealt', 'solo_low_heal', 'solo_hurt', 'solo_kill_exp', 'solo_kill_mile', 'solo_helpers',
        'mp_dmg', 'mp_dmg_same', 'mp_ratio', 'mp_hurt', 'mp_hurt_same', 'mp_hurtJ', 'mp_kill_H', 'mp_kill_J', 'mp_state_H', 'mp_state_J', 'mp_cnt_H', 'mp_cnt_J', 'mp_fe_H', 'mp_fe_J']
n_solo = n_mp = 0
with open(out, 'w', encoding='utf-8', newline='') as f:
    w = csv.writer(f, delimiter='\t', lineterminator='\n')
    w.writerow(cols)
    for cid, s in spec.items():
        for lv in ('1', '5', '9'):
            k = (cid, lv)
            pr = probe.get(k, [])
            main = next((r for r in pr if not r.get('helpers')), pr[0] if pr else {})
            hl = ' | '.join(f"{r['helpers']}:{r['dealt']}/{r['hits']}" for r in pr if r.get('helpers'))
            m = mp.get(k, {})
            if pr: n_solo += 1
            if m: n_mp += 1
            dmg = m.get('CJDMG_H', '')
            w.writerow([cid, s['name'], s['rarity'], s['map'], s['category'], lv, s.get(f'exp_lv{lv}', ''), s.get('confidence', ''), state.get(k, ''),
                        main.get('kmh_meas', ''), main.get('dealt', ''), main.get('hits', ''), main.get('main_per_hit', ''), main.get('weapon', ''), main.get('element', ''), main.get('counters', ''),
                        main.get('low_dealt', ''), main.get('low_heal', ''), main.get('hurt', ''), main.get('kill_exp', ''), main.get('kill_mile', ''), hl,
                        dmg, kv(dmg, 'same'), kv(dmg, 'ratio'), m.get('CJHURT_H', ''), kv(m.get('CJHURT_H', ''), 'same'), m.get('CJHURTJ_J', ''),
                        m.get('CJKILL_H', ''), m.get('CJKILL_J', ''), m.get('CJSTATE_H', ''), m.get('CJSTATE_J', ''), m.get('CJCNT_H', ''), m.get('CJCNT_J', ''), m.get('CJFE_H', ''), m.get('CJFE_J', '')])
with open(os.path.join(base, 'merged_fe.tsv'), 'w', encoding='utf-8', newline='') as f:
    w = csv.writer(f, delimiter='\t', lineterminator='\n')
    w.writerow(['id', 'name', 'fe_spec', 'solo_fe_run_secs', 'solo_fe_real_secs', 'activated', 'offerAllowed_solo', 'mp_fe_H', 'mp_fe_J'])
    for cid, s in spec.items():
        r = fe.get(cid, {})
        m = mp.get((cid, '9'), {})
        w.writerow([cid, s['name'], s.get('fe_spec', ''), r.get('fe_run_secs', ''), r.get('fe_real_secs', ''), r.get('activated', ''), r.get('offerAllowed', ''), m.get('CJFE_H', ''), m.get('CJFE_J', '')])
print(f'merged: {len(spec)} cards x 3 Lv, solo rows {n_solo}, mp rows {n_mp}, fe {len(fe)} -> {out}')
