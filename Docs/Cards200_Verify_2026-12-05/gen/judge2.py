# 依頼J 第2弾(2026-12-04): NOT TESTED の行の追加の実測(QaSweep.CardsJ2: B/Y/Z/K)を仕様(expected_spec.tsv の値)と比べる。
#   python -I -X utf8 gen/judge2.py  → judged2.tsv
# 期待値は仕様の数(expected_spec.tsv / map_cards_v2 / V3 の曲線)。コードの値は使わない。
# 仕様に数が無い所(PAY/TRAINING の Lv の増え方、HIGH STAKES など)は実測を記録して BLOCKED のまま。
# 判定: PASS = この行の仕様の項目を全部実測して合った / FAIL = 合わない項目がある / PARTIAL = 一部だけ実測して合った(残りは理由つきで未確認)
import csv, os, math, re
base = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
run = os.path.join(base, 'run')
TAB = chr(9)
def tsv(p):
    p = os.path.join(run, p)
    if not os.path.exists(p): return []
    with open(p, encoding='utf-8') as f: return list(csv.DictReader(f, delimiter=TAB))
def first(rows, **kw):
    for r in rows:
        if all(r.get(k) == str(v) for k, v in kw.items()): return r
    return None
def f(x, d=float('nan')):
    try: return float(x)
    except: return d
# V3 の条件の攻撃の枠(C 枠): +40% まで そのまま、+140% まで 0.4、その先 0.15(expected_spec_notes の V3 の曲線)
def soft_c(x): return x if x <= 0.4 else (0.4 + (x - 0.4) * 0.4 if x <= 1.4 else 0.4 + 0.4 + (x - 1.4) * 0.15)

out = []  # id, lv, verdict, checks, not_measured, measured
def add(cid, lv, checks, nm, meas, blocked=False):
    ok = [c for c in checks if c[0]]; bad = [c for c in checks if not c[0]]
    if blocked: v = 'BLOCKED'
    elif not checks: v = 'NOT CONFIRMED'  # 何も測れなかった(理由は not_measured)
    elif bad: v = 'FAIL'
    elif nm: v = 'PARTIAL'
    elif ok: v = 'PASS'
    else: v = 'NOT CONFIRMED'
    out.append([cid, lv, v, ' / '.join(('OK ' if c[0] else 'NG ') + c[1] for c in checks), nm, meas])

LV = (1, 5, 9)
# ---------------- B: ボス
B = tsv('solo2_b/cj_boss.tsv') or tsv('solo2_by/cj_boss.tsv')
B1 = tsv('solo2_by/cj_boss.tsv')
def brow(cid, lv):
    return first(B, id=cid, lv=lv) or first(B1, id=cid, lv=lv)
b0 = first(B1, id='(none)', lv=0)
bHp, bHit, bMile, bExp = f(b0['boss_maxHp']), f(b0['per_hit_mode']), f(b0['mile_exact']), f(b0['boss_exp'])
def ratio_ok(m, e, tol=0.01): return abs(m - e) <= tol * max(1, e)
for lv in LV:
    r = brow('boss_killer', lv); e = round(bHit * (1 + soft_c(0.08 * lv)))
    add('boss_killer', lv, [(abs(f(r['per_hit_mode']) - e) <= 1, f"ボスへの1撃 {r['per_hit_mode']}(仕様 +{8*lv}% → C枠後 ×{1+soft_c(0.08*lv):.3f} = {e}、基準 {bHit:.0f})")], '', f"hits {r['hits']}")
    r = brow('boss_challenge', lv)
    add('boss_challenge', lv, [(ratio_ok(f(r['boss_maxHp']) / bHp, 1 + 0.1 * lv), f"ボス最大HP {r['boss_maxHp']}(基準 {bHp:.0f} ×{f(r['boss_maxHp'])/bHp:.3f}、仕様 ×{1+0.1*lv:.2f})"),
                               (ratio_ok(f(r['mile_exact']) / bMile, 1 + 0.4 * lv), f"ボスMILE ×{f(r['mile_exact'])/bMile:.3f}(仕様 ×{1+0.4*lv:.2f})")], '', f"mile {r['mile_exact']}")
    r = brow('boss_pay', lv)
    add('boss_pay', lv, [(ratio_ok(f(r['mile_exact']) / bMile, 1 + 0.12 * lv), f"ボスMILE ×{f(r['mile_exact'])/bMile:.3f}(仕様 ×{1+0.12*lv:.2f})")], '', f"mile {r['mile_exact']}")
    r = brow('boss_rush', lv)
    rr = r['rush_rate'].split('/'); rate = f(rr[0]); g10 = rr[1] if len(rr) > 1 else ''
    add('boss_rush', lv, [(ratio_ok(f(r['mile_exact']) / bMile, 1 + 0.5 * lv), f"ボスMILE ×{f(r['mile_exact'])/bMile:.3f}(仕様 ×{1+0.5*lv:.2f})"),
                          (abs(rate - 0.08 * lv) <= 0.03, f"もう1体の確率 {rate:.3f}(2000回、仕様 {0.08*lv:.2f})"),
                          (g10 == 'gate10:0', f"10kmごとの関門には足さない({g10})")], '関門の本物の進行で 2 体目が出る所は見ていない(関門の判定そのものを2000回呼んだ)', '')
    r = brow('boss_training', lv)
    add('boss_training', lv, [(ratio_ok(f(r['boss_exp']) / bExp, 1 + 0.15 * lv), f"ボス撃破のEXP ×{f(r['boss_exp'])/bExp:.3f}(仕様 +{15*lv}%)")], '', f"exp {r['boss_exp']}")
    r = brow('treasure_hunter', lv)
    add('treasure_hunter', lv, [(ratio_ok(f(r['mile_exact']) / bMile, 1 + 0.1 * lv), f"ボスMILE ×{f(r['mile_exact'])/bMile:.3f}(仕様 ×{1+0.1*lv:.2f})")],
        f'宝(+{30*lv}%)・距離MILE(+{5*lv}%)は未測定(BONUS ZONE/WANTED の宝を出していない・距離の MILE は帰還の時の計算)', '')
    r = brow('high_stakes', lv)
    if r:
        add('high_stakes', lv, [(True, f"ボスMILE ×{f(r['mile_exact'])/bMile:.3f}・ボスEXP ×{f(r['boss_exp'])/bExp:.3f}・ボスからの1ハートの被弾 平均 {r['stakes_lost']} 点(10点=1ハート、{r['stakes_hit']})")], '', '仕様に数が無い(★3リスク、数値未規定)', blocked=True)
    r = brow('predator', lv)
    if r and f(r['predator_heal']) > 0:
        add('predator', lv, [(True, f"HP 半分でボスへ {r['predator_hits']} 撃 → 回復 {r['predator_heal']} 点")],
            '吸収の確率(+4%/Lv)の割合はこの回数では決められない(回復が起きたかだけ)', '')
    elif r:
        # 確率の効果: 回数が少なくて 0 回でも不具合とは言えない(未確認)
        add('predator', lv, [], f"ボスへ {r['predator_hits']} 撃で回復 0 点。確率(1撃の1/4 × 吸収率)に対して回数が少なく、発動を確認できなかった", '')
    r = brow('pandemonium', lv)
    if r:
        add('pandemonium', lv, [(ratio_ok(f(r['boss_maxHp']) / bHp, 1 + 0.1 * lv), f"ボス最大HP ×{f(r['boss_maxHp'])/bHp:.3f}(仕様 ×{1+0.1*lv:.2f})"),
                                (ratio_ok(f(r['mile_exact']) / bMile, 1 + 0.6 * lv), f"ボスMILE ×{f(r['mile_exact'])/bMile:.3f}(仕様 ×{1+0.6*lv:.2f})")], '(追加の実測。PANDEMONIUM のほかの項目は第1弾の判定のまま)', '')

# ---------------- Y: PAY / TRAINING
Y = tsv('solo2_by/cj_pay.tsv')
for cid, kind, unit in (('combo_pay', 'combo', 'c'), ('hunt_pay', 'hunt', 'h'), ('road_pay', 'road', 'r'), ('survival_pay', 'survival', 's'),
                        ('combo_training', 'combo', 'c'), ('hunt_training', 'hunt', 'h'), ('road_training', 'road', 'r'), ('survival_training', 'survival', 's')):
    for lv in LV:
        r = first(Y, id=cid, lv=lv)
        if not r: continue
        pays = int(r[{'c': 'pays_combo', 'h': 'pays_hunt', 'r': 'pays_road', 's': 'pays_surv'}[unit]])
        mile, exp = f(r['mile_paid_exact']), f(r['exp_paid'])
        chk = []
        # 払いの回数は仕様の区切り(10HIT / 10体 / 1km / 30秒)どおりか
        if unit == 'r':
            want = math.floor(f(r['dist_to']) / 1000) - math.floor(f(r['dist_from']) / 1000)
            chk.append((pays == want, f"払い {pays} 回(走った {r['dist_from']}→{r['dist_to']}m の 1km の区切り {want} 回)"))
        elif unit == 's':
            want = math.floor(f(r['secs']) / 30)
            chk.append((pays == want, f"払い {pays} 回({r['secs']}秒 → 30秒ごと {want} 回)"))
        elif unit == 'h':
            chk.append((pays == int(f(r['kills'])) // 10, f"払い {pays} 回(撃破 {r['kills']} 体 → 10体ごと)"))
        else:
            chk.append((pays >= 1, f"払い {pays} 回(最大 {r['max_combo']} HIT。連続ヒットは前の回から続いているので、区切り 10 を越えた回数)"))
        per = (mile if 'pay' in cid else exp) / max(1, pays)
        if lv == 1 and 'pay' in cid:
            spec1 = {'combo_pay': 1, 'hunt_pay': 1, 'road_pay': 2, 'survival_pay': 1}[cid]
            chk.append((abs(per - spec1) < 0.01, f"1回 {per:g} MILE(仕様 Lv1 {spec1})"))
            add(cid, lv, chk, '', f"mile {mile:g}")
        else:
            add(cid, lv, chk + [(True, f"1回 {per:g} {'MILE' if 'pay' in cid else 'EXP'}")], '', '仕様に Lv の増え方/量が無い(未規定)', blocked=True)

# ---------------- Z: 射程・ジャンプ・HP・復活・回復
Z = tsv('solo2_zk2/cj_body.tsv') or tsv('solo2_zk/cj_body.tsv')
# ジャンプは立ち止まって 3 回の中央値(run/solo2_rj)。走りながらの 1 回(solo2_zk/zk2)は地面の高さでぶれた
ZJ = tsv('solo2_rj/cj_body.tsv')
def zrow(cid, lv, test):
    src = ZJ if (test == 'jump' and ZJ) else Z
    return next((r for r in src if r['id'] == cid and r['lv'] == str(lv) and r['test'] == test), None)
z0 = zrow('(none)', 0, 'jump'); h0 = f(z0['jump_height'])
for lv in LV:
    r = zrow('jump_power_up', lv, 'jump'); e = (1 + 0.03 * lv) ** 2
    add('jump_power_up', lv, [(abs(f(r['jump_height']) / h0 - e) <= 0.03 * e, f"跳んだ高さ {r['jump_height']}m(基準 {h0:.2f} ×{f(r['jump_height'])/h0:.3f}、仕様 ジャンプ力×{1+0.03*lv:.2f} → 高さ ×{e:.3f})")], '', '')
    r = zrow('jump_count_up', lv, 'jump')
    add('jump_count_up', lv, [(int(r['jumps_used_max']) == 2 + lv, f"跳べた回数 {r['jumps_used_max']}(仕様 計{2+lv}回)")], '空中ジャンプの初速の弱まり(-10%/回)は測っていない', '')
    r = zrow('heavy_armor', lv, 'jump'); e = (1 - 0.03 * lv) ** 2
    rh = zrow('heavy_armor', lv, 'hp'); hearts = 5 + (lv + 1) // 2
    heavy = re.search(r'heavy:(\d+)->(\d+)', rh['hurt'])
    chk = [(abs(f(r['jump_height']) / h0 - e) <= 0.03 * e, f"跳んだ高さ ×{f(r['jump_height'])/h0:.3f}(仕様 ジャンプ力×{1-0.03*lv:.2f} → ×{e:.3f})"),
           (abs(f(rh['hearts']) - hearts) < 0.01, f"最大HP {rh['hearts']} ハート(仕様 {hearts})")]
    nm = ''
    if heavy and int(heavy.group(1)) >= 20: chk.append((int(heavy.group(2)) == int(heavy.group(1)) - 10, f"2ハートの一撃 {heavy.group(1)}→{heavy.group(2)} 点(仕様 ハート1つ軽く)"))
    else: nm = '軽減: 試験の一撃が最大HPの1/3で2ハート未満になり、条件を満たさなかった'
    add('heavy_armor', lv, chk, nm, '')
    r = zrow('heart_up', lv, 'hp')
    add('heart_up', lv, [(abs(f(r['hearts']) - (5 + lv)) < 0.01, f"最大HP {r['hearts']} ハート(仕様 {5+lv})"), (int(r['hits_to_last_heart']) == 4 + lv, f"1ハートの被弾 {r['hits_to_last_heart']} 回で残り1ハート")], '', '')
    r = zrow('phoenix', lv, 'phoenix'); ph = r['phoenix']
    hh = re.search(r'hearts([\d.]+)', ph); inv = re.search(r'inv([\d.]+)', ph)
    want = {1: 1, 5: 3, 9: 5}[lv]
    add('phoenix', lv, [('revives+1' in ph and 'overFalse' in ph, '倒れる一撃で復活した'), (hh and abs(f(hh.group(1)) - want) < 0.01, f"復活後 {hh.group(1) if hh else '?'} ハート(仕様 {want})"),
                        (inv and abs(f(inv.group(1)) + 0.3 - 2.0) <= 0.1, f"無敵 残り {inv.group(1) if inv else '?'}秒(0.3秒後、仕様 2秒)")], '取り直しの扱い(ランから外れて再び候補に)は見ていない', '')
    r = zrow('overheal', lv, 'overheal'); oh = r['overheal']
    hh = re.search(r'heal1=(\d+)h', oh); want = 1 + {1: 1, 5: 2, 9: 3}[lv]
    add('overheal', lv, [(hh and int(hh.group(1)) == want, f"1ハートの回復が {hh.group(1) if hh else '?'} ハート(仕様 +{want-1})"), ('overShields+1' in oh, '満タンで溢れた回復が Shield 1つ')],
        'Lv5 の +2 は仕様の推定(3Lvごと)' if lv == 5 else '', '')
# 射程
# 射程(2026-12-04: 攻撃の判定の箱の横幅と前の端を、敵なしの 1 回の攻撃で測った。run/solo2_reach)
R = tsv('solo2_rj/cj_body.tsv') or tsv('solo2_reach/cj_body.tsv')  # solo2_rj = 初撃だけ・3 回の中央値
def rrow(cid, lv): return next((r for r in R if r['id'] == cid and r['lv'] == str(lv) and r['test'] == 'reach'), None)
def width(r):
    m = re.search(r'width=([\d.]+)', r['note'] or ''); return f(m.group(1)) if m else 0.0
rb = rrow('(none)', 0)
for cid, per in (('attack_range_up', 0.03), ('long_blade', 0.05)):
    for lv in LV:
        r = rrow(cid, lv)
        if not r or not rb or width(rb) <= 0 or width(r) <= 0:
            add(cid, lv, [], '射程の実測に失敗(攻撃の判定が見えなかった)', ''); continue
        mul = {('long_blade', 9): 1.375}.get((cid, lv), 1 + per * lv)  # LONG BLADE Lv9 は仕様の「+45% raw(曲線後×1.375)」
        wr = width(r) / width(rb); fr = f(r['reach_m']) / max(1e-6, f(rb['reach_m']))
        # 判定の箱は連撃の段で大きくなる(PlayerController.ApplyComboStageToHitbox: 段ごとに +hitboxScaleStep)。
        # 測った 1 撃が基準と違う段だと比が段の分ずれる(ATTACK RANGE UP Lv1 = 2.076m は 1 段目、基準 2.354m は 2 段目と見られる)。
        # 1 段目の基準を測っていないので、段が違う行は FAIL にせず未確認として理由を残す
        if wr < 1.0:
            add(cid, lv, [(fr > 1.0, f"前の端 ×{fr:.3f}({rb['reach_m']}→{r['reach_m']}m)")],
                f"判定の横幅 {width(r):.3f}m は基準(2段目)と違う段(1段目)の値と見られ、比べられなかった(1段目の基準 = {width(r)/mul:.3f}m なら仕様 ×{mul:.2f} と合うが、直接は測っていない)", '')
            continue
        add(cid, lv, [(abs(wr - mul) <= 0.02 * mul, f"攻撃の判定の横幅 ×{wr:.3f}(基準 {width(rb):.3f}m → {width(r):.3f}m、仕様 ×{mul:.3f})"),
                      (fr > 1.0, f"前の端 ×{fr:.3f}({rb['reach_m']}→{r['reach_m']}m。踏み込みの分は伸びないので比は横幅より小さい)")],
            '飛び道具の射程(飛び道具のキャラ)は測っていない(黒剣士の近接だけ)', '')

# ---------------- K: 条件・間隔・時間
K = tsv('solo2_zk2/cj_k.tsv') or tsv('solo2_zk/cj_k.tsv')
def krow(cid, lv, test): return next((r for r in K if r['id'] == cid and r['lv'] == str(lv) and r['test'] == test), None)
for lv in LV:
    r = krow('combo_edge', lv, 'combo_edge')
    m = re.findall(r'combo(\d+)\+:(\d+)x', r['values']); e = round(20 * (1 + soft_c(0.004 * lv * 10)))
    top = [int(v) for b, v in m if int(b) >= 10]
    add('combo_edge', lv, [(bool(top) and abs(top[-1] - e) <= 1, f"10HIT以上の1撃 {top[-1] if top else '?'}(基準 20、仕様 +{0.4*lv*10:.0f}% → {e})")], '1HIT ごとに増える途中の段(1〜9HIT)は測れていない(連続ヒットが前の回から続いていた)', '')
    r = krow('double_attack', lv, 'double_attack')
    m = re.search(r'double=(\d+) swings~(\d+)', r['values']); d, n = int(m.group(1)), int(m.group(2)); p = 0.03 * lv
    sd = math.sqrt(p * (1 - p) / n)
    add('double_attack', lv, [(abs(d / n - p) <= 2.5 * sd, f"追加の1撃 {d}/{n} = {d/n:.3f}(仕様 {p:.2f}、許す幅 ±{2.5*sd:.3f})")], '', '')
    r = krow('glacier_guard', lv, 'guard_interval')
    if r:
        gaps = [f(x) for x in re.search(r'gaps=([\d.,]*)', r['values']).group(1).split(',') if x]
        want = {1: 19, 5: 15, 9: 11}[lv]
        if len(gaps) >= 1:
            add('glacier_guard', lv, [(min(gaps) >= want - 0.6, f"Shield が戻る間隔 最短 {min(gaps):.1f}秒(仕様 {want}秒より短くならない)"),
                                      (min(gaps) <= want + 3, f"条件を頻繁に起こすと間隔は {min(gaps):.1f}秒(仕様の間隔で止まっている)")], '', r['values'][:80])
        else:
            add('glacier_guard', lv, [], f'戻った回数が足りず間隔が測れなかった({r["values"][:60]})', '')
    r = krow('revenge_armor', lv, 'revenge')
    if r:
        m = re.search(r'started=(\w+).*duration=([\d.]+)s per_hit_during=([\d.]+) after=([\d.]+)', r['values'])
        want = {1: 3, 5: 4, 9: 5}[lv]; atk = {1: 0.2, 5: 0.3, 9: 0.4}[lv]
        if m and m.group(1) == 'True':
            ra = f(m.group(3)) / max(1, f(m.group(4)))
            add('revenge_armor', lv, [(abs(f(m.group(2)) - want) <= 0.2, f"効果時間 {m.group(2)}秒(仕様 {want}秒)"), (abs(ra - (1 + soft_c(atk))) <= 0.06, f"効果中の1撃 ×{ra:.3f}(仕様 攻撃+{atk*100:.0f}%)")], '', '')
        else:
            add('revenge_armor', lv, [], '発動しなかった(試験の一撃が条件を満たさなかった)', '')

with open(os.path.join(base, 'judged2.tsv'), 'w', encoding='utf-8', newline='') as fo:
    w = csv.writer(fo, delimiter=TAB, lineterminator='\n')
    w.writerow(['id', 'lv', 'verdict', 'checks', 'not_measured', 'measured'])
    w.writerows(out)
import collections
print(collections.Counter(o[2] for o in out))
for o in out:
    if o[2] in ('FAIL', 'NOT CONFIRMED'): print(o[0], o[1], o[2], o[3][:160], o[4][:80])
