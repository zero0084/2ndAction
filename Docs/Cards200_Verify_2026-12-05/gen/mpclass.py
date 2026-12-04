# 依頼J 第2弾(2026-12-04): マルチ 600 行を「HOST/JOIN の数値一致」と「カードの固有効果そのものが発動した証拠」に分けて数え直す。
#   python -I -X utf8 gen/mpclass.py  → mp_effect_class.tsv / mp_effect_class.md
# 証拠(カードなしの基準と比べて変わったもの):
#   dmg : 1 撃の与ダメージ(CJDMG の P1=HOST / P2=JOIN)が基準と違う
#   cnt : カードの発動の数(CJCNT。属性/追加の一撃/反撃など)が 0 でない(HOST・JOIN それぞれ)
#   hurt: 被弾の量(CJHURT、HOST が判定)が基準と違う
#   kill: 撃破の EXP/MILE(CJKILL、各端末)が基準と違う
#   state: 能力値の差(CJSTATE diff)— これは「値が入った」だけで、発動の証拠ではない
# 分類: A=両端末で固有効果を確認 / B=片方の端末だけ確認 / C=数値一致のみ(状態の値は入ったが、発動・結果の差は見えない) / D=証拠なし
import os, re, glob, csv, collections
base = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
run = os.path.join(base, 'run')
TAB = chr(9)
rows = {}
def get(k):
    return rows.setdefault(k, {'dmgH': None, 'dmgJ': None, 'cntH': '', 'cntJ': '', 'hurt': None, 'killH': None, 'killJ': None, 'stH': '', 'stJ': ''})
for d in sorted(glob.glob(os.path.join(run, 'mp_b[0-9]'))):
    for fn, role in (('p1_host.log', 'H'), ('p2_join.log', 'J')):
        p = os.path.join(d, fn)
        if not os.path.exists(p): continue
        for line in open(p, encoding='utf-8', errors='replace'):
            m = re.search(r'(CJDMG|CJCNT|CJHURT|CJKILL|CJSTATE) (\S+) (\d+) (.*)$', line)
            if not m: continue
            tag, cid, lv, rest = m.group(1), m.group(2), int(m.group(3)), m.group(4)
            r = get((cid, lv))
            if tag == 'CJDMG' and role == 'H':
                a = re.search(r'P1=(\d+)/(\d+) P2=(\d+)/(\d+)', rest)
                if a: r['dmgH'] = (int(a.group(1)), int(a.group(2))); r['dmgJ'] = (int(a.group(3)), int(a.group(4)))
            elif tag == 'CJCNT':
                c = re.search(r'counters=\[(.*)\]', rest)
                r['cnt' + role] = c.group(1) if c else ''
            elif tag == 'CJHURT' and role == 'H':
                r['hurt'] = re.sub(r'\s*same=\S+', '', rest).strip()
            elif tag == 'CJKILL':
                # 1 体あたりの EXP と MILE(MILE は端数の繰り越しで ±1 ぶれる・協力の分け前が混ざるので、差が 2 以上の時だけ証拠にする)
                e = re.search(r'mile=(\d+) .*kills=(\d+) expPerKill=([\d.]+)', rest)
                if e: r['kill' + role] = (float(e.group(3)), int(e.group(1)) / max(1, int(e.group(2))))
            elif tag == 'CJSTATE':
                s = re.search(r'diff=\[(.*)\]', rest)
                r['st' + role] = s.group(1) if s else ''

def mode(vals):
    vals = [v for v in vals if v is not None]
    return collections.Counter(vals).most_common(1)[0][0] if vals else None
bDmg = mode([r['dmgH'] for r in rows.values()])
bHurt = mode([r['hurt'] for r in rows.values()])
bKill = mode([r['killH'] for r in rows.values()])

# 世界の値のカード(出現率・敵HP・ボスHP・敵の動き・精鋭)。マルチの試験は EncounterDirector を止めて固定 HP のダミーを使うので、この効果は 600 行では起きない
cards = {r['id']: r for r in csv.DictReader(open(os.path.join(base, 'catalog', 'cards.tsv'), encoding='utf-8'), delimiter=TAB)}
WORLD = re.compile(r'(EnemySpawnRate|EnemyHpMultiplier|BossHpMultiplier|EnemyActionPct|EliteChance):')

out = []
cnt = collections.Counter()
for (cid, lv), r in sorted(rows.items(), key=lambda kv: (list(cards).index(kv[0][0]) if kv[0][0] in cards else 999, kv[0][1])):
    if cid not in cards: continue
    ev = {'H': [], 'J': []}
    if r['dmgH'] and bDmg and r['dmgH'][0] / max(1, r['dmgH'][1]) != bDmg[0] / max(1, bDmg[1]): ev['H'].append('dmg')
    if r['dmgJ'] and bDmg and r['dmgJ'][0] / max(1, r['dmgJ'][1]) != bDmg[0] / max(1, bDmg[1]): ev['J'].append('dmg')
    if r['cntH']: ev['H'].append('cnt')
    if r['cntJ']: ev['J'].append('cnt')
    if r['hurt'] and bHurt and r['hurt'] != bHurt:
        h = re.findall(r'P(\d)=(\d+)', r['hurt']); hb = re.findall(r'P(\d)=(\d+)', bHurt)
        if [x for x in h if x[0] == '1'] != [x for x in hb if x[0] == '1']: ev['H'].append('hurt')
        if [x for x in h if x[0] == '2'] != [x for x in hb if x[0] == '2']: ev['J'].append('hurt')
    # 報酬に関わる効果を持たないカードの撃破の差は、協力の分け前/端数のぶれ(例: SPEED DOWN Lv9 の JOIN の MILE)→ 証拠にしない
    rewardCard = re.search(r'(Mile|Exp|Pay|Training|Bounty|Treasure|Trophy|Horizon|Marathon)', cards[cid]['effects'])
    def kdiff(k): return rewardCard and k and bKill and (abs(k[0] - bKill[0]) > 0.01 or abs(k[1] - bKill[1]) >= 2)
    if kdiff(r['killH']): ev['H'].append('kill')
    if kdiff(r['killJ']): ev['J'].append('kill')
    state = bool(r['stH'] or r['stJ'])
    stSame = r['stH'] == r['stJ']
    if ev['H'] and ev['J']: k = 'A'
    elif ev['H'] or ev['J']: k = 'B'
    elif state: k = 'C'
    else: k = 'D'
    cnt[k] += 1
    note = []
    if WORLD.search(cards[cid]['effects']): note.append('世界の値(出現率/敵HP等)は試験で起きない→CJWORLD で別に確認')
    if not stSame: note.append('状態の差が HOST/JOIN で違う')
    out.append([cid, cards[cid]['name'], cards[cid]['category'], lv, k, ','.join(ev['H']), ','.join(ev['J']), 'yes' if state else 'no', 'yes' if stSame else 'no', r['cntH'][:120], r['cntJ'][:120], ' / '.join(note)])

with open(os.path.join(base, 'mp_effect_class.tsv'), 'w', encoding='utf-8', newline='') as f:
    w = csv.writer(f, delimiter=TAB, lineterminator='\n')
    w.writerow(['id', 'name', 'category', 'lv', 'class', 'evidence_host', 'evidence_join', 'state_applied', 'state_same', 'counters_host', 'counters_join', 'note'])
    w.writerows(out)
byCat = collections.defaultdict(collections.Counter)
for o in out: byCat[o[2]][o[4]] += 1
print('baseline dmg', bDmg, 'hurt', bHurt, 'kill', bKill)
print('rows', len(out), dict(cnt))
for c, v in sorted(byCat.items()): print(c, dict(v))
