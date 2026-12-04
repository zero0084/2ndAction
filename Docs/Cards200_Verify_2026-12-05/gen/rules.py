# 依頼J: カード 1 枚ずつの判定規則。期待値は expected_spec.tsv(仕様書・承認済みの資料)から書き写したもの。コードからは取らない。
# 規則の種類
#   S(key, v1, v5, v9)   … 状態(QaCardProbe.Snap の値)が仕様の数と同じか。実動作ではない(PASS の根拠にはしない)
#   K(v1, v5, v9)        … 実際に走った速さ km/h(1 秒の実測)
#   PH(r1, r5, r9)       … 満タンの HP で硬い的を殴った 1 撃あたり(主攻撃)÷ カードなし
#   LPH(r1, r5, r9)      … HP 20% に保って殴った 1 撃あたり ÷ カードなし
#   HITS(r1, r5, r9)     … 4 秒で当たった回数 ÷ カードなし(±1 回の量子化を許す)
#   HPH(frac, r1, r5, r9)  … HP の割合 frac(1.0/0.6/0.4/0.2)での 1 撃あたり ÷ 同じ割合のカードなし(cj_hp.tsv)
#   HHITS(frac, r1, r5, r9)… 同じく当たった回数の比
#   KEXP(r1, r5, r9)     … 1 体を倒した時の撃破 EXP ÷ カードなし(距離の EXP は止めて測る)
#   KMILE(r1, r5, r9)    … 1 体を倒した時の MILE ÷ カードなし(整数の丸めを許す)
#   HEAL(n1, n5, n9)     … HP 20% に保って殴っている間の回復(HP 単位、None は「>0」だけ)
#   SHIELD_HITS(n1, n5, n9) … 試験の被弾 2 回のうち Shield で防いだ回数
#   CNT(substr)          … 発動の数(QaCardProbe.Counters の差)に substr を含むものが > 0
#   NEG_PH(r)            … 条件の外(地上・雑魚・100km/h・満タン等)で 1 撃あたりが r 倍のまま(条件の外で効いていないこと)
#   ULT(...)             … ULTIMATE の BUFF の実測(cj_ult.tsv)
#   None の Lv は仕様に数が無い → その Lv の項目は判定しない
# BLOCKED: 仕様に数が無いカード(confidence LOW で exp が「未規定」)は数の判定をせず実測値だけを書く

def S(key, *v, tol=0.011, note=''): return ('S', key, v, tol, note)
def K(*v, tol=1.6): return ('K', None, v, tol, '')
def PH(*v, tol=1.0): return ('PH', None, v, tol, '')
def LPH(*v, tol=1.0): return ('LPH', None, v, tol, '')
def HITS(*v): return ('HITS', None, v, 1, '')
def HPH(frac, *v, tol=1.0): return ('HPH', frac, v, tol, '')
def HHITS(frac, *v): return ('HHITS', frac, v, 1, '')
def KEXP(*v, tol=0.03): return ('KEXP', None, v, tol, '')
def KMILE(*v): return ('KMILE', None, v, 1, '')
def HEAL(*v): return ('HEAL', None, v, 0, '')
def SHIELD_HITS(*v): return ('SHIELD_HITS', None, v, 0, '')
def CNT(sub): return ('CNT', sub, (True, True, True), 0, '')
def PEND(label): return ('PEND', label, (True, True, True), 0, '')  # 仕様にあるが今回の試験では作れない条件(NOT TESTED の理由として残す)
def INFGEN(*v): return ('INFGEN', None, v, 0, '')  # cj_inferno.tsv: 延焼の段の数
def INFDMG(*v): return ('INFDMG', None, v, 0, '')  # cj_inferno.tsv: 1段目の威力 (下限, 上限)
def SONIC(*v, tol=0.0): return ('SONIC', None, v, tol, '')  # cj_sonic.tsv: 速さを変えた中での斬撃の最大到達(m)
def WPNPH(*v, tol=0.0): return ('WPNPH', None, v, tol, '')  # 追加攻撃の1撃(DamageBy/HitsBy)
# D(cj_def.tsv): 本物の被弾で HP の線を越えた時 / Shield が壊れた時
def DHEAL(*v, tol=0.0): return ('DHEAL', None, v, tol, '')
def DTEMP(*v): return ('DTEMP', None, v, 0, '')
def DBLOCK2(*v): return ('DBLOCK2', None, v, 0, '')
def DINV(*v, tol=0.0): return ('DINV', None, v, tol, '')
def DXINV(*v, tol=0.0): return ('DXINV', None, v, tol, '')
def DCNT(sub): return ('DCNT', sub, (True, True, True), 0, '')
def DVAL(sub, *v, tol=0.0): return ('DVAL', sub, v, tol, '')  # Shield で防いだ時の数(例: 衝撃のダメージ)
def NEG_PH(r=1.0): return ('NEG_PH', None, (r, r, r), 1.0, '')
def ULT(key, *v, tol=0.03): return ('ULT', key, v, tol, '')
# C(cj_cond.tsv): 地上で殴り続けた回の連撃の段ごと / 跳んで殴った回の空中・地上ごとの 1 撃あたり ÷ カードなしの同じ分類
def SEQ(tag, *v, tol=1.0): return ('SEQ', tag, v, tol, '')
def AIRPH(*v, tol=1.0): return ('AIRPH', 'air', v, tol, '')
def JGPH(*v, tol=1.0): return ('AIRPH', 'ground', v, tol, '')

# 枠の曲線(CardBalanceV3 §1): A +80%まで1:1・+280%まで半分・その先15% / C +40%まで1:1・+140%まで40%・その先15%(マイナスは×0.4まで) /
#   攻撃速度・範囲 +30%まで・+90%まで半分・その先25% / 移動速度 +30%まで・+60%まで半分・その先15% / EXP +180%まで1:1・+450%まで0.5・その先0.2
# 1 撃あたりの比は「20 × 比」を整数へ丸めた値と ±1 で比べる(tol は HP の単位)
R = {
 'glacier_guard':   [S('shield', 1, 1, 1), S('fx.ChillChance', 0.08, 0.16, 0.24), SHIELD_HITS(1, 1, 1), PEND('凍結で Shield が回復する間隔 19/15/11 秒')],
 'steel_cage':      [WPNPH(5, 9, 14)],
 'counter':         [S('shield', 1, 1, 1), DCNT('CardProcs.Counters=')],
 # ---------------- 1〜50
 'speed_up':        [K(103, 115, 127), S('kmhCap', 103, 115, 127, tol=0.6)],
 'speed_down':      [K(96, 80, 64), S('kmhCap', 96, 80, 64, tol=0.6)],
 'attack_up':       [PH(1.05, None, 1.80), S('atkA', 0.05, None, 0.80)],
 'jump_power_up':   [S('jump', 1.03, 1.15, 1.27), NEG_PH()],
 'jump_count_up':   [S('jumps', 3, 7, 11), NEG_PH()],
 'heart_up':        [S('hearts', 6, 10, 14), NEG_PH()],
 'attack_range_up': [S('range', 1.03, 1.15, 1.27), S('projRange', 1.03, 1.15, 1.27), NEG_PH()],
 'attack_speed_up': [HITS(1.03, 1.15, 1.27), S('tempo', 1.03, 1.15, 1.27)],
 'air_attack_up':   [AIRPH(1.07, 1.35, 1.492), JGPH(1.0, 1.0, 1.0), S('air', 0.07, 0.35, 0.63), NEG_PH()],
 'shield':          [SHIELD_HITS(1, 2, 2), S('shield', 1, 2, 3), S('shieldRe', 22.5, 16.5, 10.5, tol=0.06)],
 'exp_up':          [KEXP(1.20, 2.00, 2.80), S('exp', 1.20, 2.00, 2.80)],
 'vampire':         [HEAL(None, None, None), S('fx.HitLifestealPct', 0.01, 0.03, 0.05, tol=0.002), S('steal', 0.08, 0.24, 0.40)],
 'berserker':       [PH(1.06, 1.30, 1.54), S('atkA', 0.06, 0.30, 0.54), S('tempo', 1.01, 1.05, 1.09), S('sealed', 1, 2, 3)],
 'heavy_armor':     [S('hearts', 6, 8, 10), S('jump', 0.97, 0.85, 0.73)],
 'greed':           [K(104, 120, 133), S('spawn', 1.08, 1.40, 1.72)],
 'pathfinder':      [S('expDist', 0.20, 1.00, 1.80), KEXP(1.0, 1.0, 1.0)],
 'more_enemies':    [KMILE(1.03, 1.15, 1.27), S('spawn', 1.10, 1.50, 1.90)],
 'brake_attack':    [PH(1.07, 1.35, 1.63), S('atkA', 0.07, 0.35, 0.63)],
 'first_strike':    [SEQ('First', 1.10, 1.44, 1.60), SEQ('Finisher', 1.0, 1.0, 1.0), S('first', 0.10, 0.50, 0.90)],
 'executioner':     [KMILE(1.15, 1.75, 2.35)],
 'treasure_hunter': [S('treasure', 0.30, 1.50, 2.70), S('bossMile', 1.10, 1.50, 1.90), S('distMile', 0.05, 0.25, 0.45)],
 'combo_plus':      [SEQ('Finisher', 1.07, 1.35, 1.492), SEQ('First', 1.0, 1.0, 1.0), S('fin', 0.07, 0.35, 0.63)],
 'mob_killer':      [PH(1.05, 1.25, 1.42), KMILE(1.10, 1.50, 1.90), S('mob', 0.05, 0.25, 0.45)],
 'ground_fighter':  [AIRPH(1.0, 1.0, 1.0), PH(1.07, 1.35, 1.492), S('ground', 0.07, 0.35, 0.63)],
 'tough_enemies':   [KMILE(1.15, 1.75, 2.35), KEXP(1.05, 1.25, 1.45), S('enemyHp', 1.15, 1.75, 2.35)],
 'fast_enemies':    [KMILE(1.15, 1.75, 2.35), KEXP(1.05, 1.25, 1.45), S('action', 1.04, 1.20, 1.36)],
 'combo_edge':      [S('edge', 0.004, 0.02, 0.036, tol=0.0005)],
 'last_stand':      [LPH(1.08, 1.40, 1.528), HPH(0.4, 1.04, 1.20, 1.36), HPH(0.6, 1.0, 1.0, 1.0), S('low50', 0.04, 0.20, 0.36), S('low25', 0.04, 0.20, 0.36)],
 'overheal':        [S('heal', 2, None, 4, note='回復 1 ハートの時の回復量(ハート)')],
 'blood_rush':      [LPH(1.08, 1.40, 1.528), HPH(0.4, 1.08, 1.40, 1.528), HPH(0.6, 1.0, 1.0, 1.0), S('steal25', 0.05, 0.25, 0.45)],
 'predator':        [S('steal', 0.04, 0.20, 0.36)],
 # 封印を払えた Lv まで効く(仕様)。黒剣士は 5 ハート → 最大 HP 1 ハートを残して封印は 4 まで → Lv9 は Lv8 の効果
 'glass_cannon':    [PH(1.09, 1.45, 1.72), S('sealed', 1, 3, 4)],
 'iron_will':       [PH(1.05, 1.25, 1.42), LPH(1.0, 1.0, 1.0), S('hearts', 6, 7, 8), S('fullhp', 0.05, 0.25, 0.45)],
 'long_haul':       [KEXP(1.15, 1.75, 2.35), S('hearts', 6, 7, 8)],
 'boss_killer':     [S('boss', 0.08, 0.40, 0.72), NEG_PH()],
 'adrenaline':      [HHITS(0.4, 1.03, 1.15, 1.27), HHITS(0.2, 1.06, 1.30, 1.42), HHITS(1.0, 1.0, 1.0, 1.0), HPH(0.2, 1.0, 1.0, 1.0)],
 'sky_runner':      [AIRPH(1.03, 1.15, 1.27), S('jump', 1.02, 1.10, 1.18), S('air', 0.03, 0.15, 0.27), NEG_PH()],
 'monster_rush':    [KEXP(1.15, 1.75, 2.35), S('spawn', 1.10, 1.50, 1.90)],
 'elite_enemies':   [KMILE(1.30, 2.50, 3.70), S('elite', 0.04, 0.20, 0.36)],
 'horde':           [KMILE(1.05, 1.25, 1.45), KEXP(1.05, 1.25, 1.45), S('spawn', 1.15, 1.75, 2.35, note='生の値。Encounter の頻度で ×2.0 に止める(EncounterDirector.SpawnFrequency)')],
 'boss_challenge':  [S('bossHp', 1.10, 1.50, 1.90), S('bossMile', 1.40, 3.00, 4.60)],
 'momentum':        [S('momentum', 0.04, 0.20, 0.36), NEG_PH()],
 'second_wind':     [DHEAL(10, 20, 30)],
 'thunder_strike':  [CNT('Lightning')],
 'level_break':     [KEXP(1.30, 2.50, 3.25)],
 # ---------------- 51〜100
 'double_attack':   [S('dbl', 0.03, 0.15, 0.27)],
 'sonic_blade':     [CNT('Sonic'), SONIC(8.2, 9.0, 9.8)],
 'giant_slayer':    [PH(1.09, 1.45, 1.805), S('tempo', 0.97, 0.85, 0.73)],
 'rapid_edge':      [HITS(1.05, 1.25, 1.375), S('mainTempo', 1.05, 1.25, 1.375)],
 'long_blade':      [S('range', 1.05, 1.25, 1.375), NEG_PH()],
 'sky_master':      [AIRPH(1.04, 1.20, 1.36), S('air', 0.04, 0.20, 0.36), NEG_PH()],
 'fortress':        [K(97, 85, 73), S('hearts', 6, 10, 14), S('kbReduce', 0.05, 0.25, 0.45)],
 'perfect_guard':   [S('shield', 1, 1, 1), DINV(0.5, 0.9, 1.3)],
 'experience_burst':[KEXP(1.80, 3.90, 4.69), S('expKill', 0.80, 4.00, 7.20)],
 'blood_blade':     [CNT('Bleed')],
 'berserk_drive':   [HPH(0.4, 1.05, 1.25, 1.42), HPH(0.2, 1.10, 1.44, 1.60), HPH(1.0, 1.0, 1.0, 1.0), HHITS(0.4, 1.02, 1.10, 1.18), HHITS(0.2, 1.04, 1.20, 1.33)],
 'heavy_impact':    [SEQ('Finisher', 1.03, 1.15, 1.27), S('down', 0.10, 0.50, 0.90), S('fin', 0.03, 0.15, 0.27)],
 'air_dominion':    [S('air', 0.03, 0.15, 0.27), S('airDom', 0.01, 0.05, 0.09), NEG_PH()],
 'high_voltage':    [CNT('Lightning')],
 'overdrive':       [K(102, 110, 118), S('overdrive', 0.03, 0.15, 0.27), S('odAS', 0.02, 0.10, 0.18)],
 'reverse_gear':    [PH(1.08, 1.40, 1.72), K(97, 85, 73)],
 'heart_breaker':   [PH(1.046, 1.272, 1.580), S('sealed', 1, 2, 3), S('sealedPct', 0.006, 0.03, 0.054, tol=0.0005)],
 'exp_converter':   [KEXP(0.90, 0.50, 0.25), KMILE(1.30, 2.50, 3.70)],
 'ground_zero':     [AIRPH(0.95, 0.75, 0.55), PH(1.11, 1.46, 1.636), S('ground', 0.11, 0.55, 0.99)],
 'skybound':        [AIRPH(1.11, 1.46, 1.636), PH(0.95, 0.75, 0.55), S('air', 0.11, 0.55, 0.99)],
 'flame_blade':     [CNT('Burn')],
 'frost_edge':      [CNT('Chill')],
 'wind_cutter':     [CNT('Wind')],
 'hell_mode':       [KMILE(1.50, 3.50, 5.50), S('enemyHp', 1.12, 1.60, 2.08), S('action', 1.04, 1.20, 1.36), S('spawn', 1.08, 1.40, 1.72), S('bossMile', 1.30, 2.50, 3.70)],
 'boss_rush':       [S('bossMile', 1.50, 3.50, 5.50)],
 'wanted':          [KMILE(1.35, 2.75, 4.15)],
 'phoenix':         [S('phoenix', 1, 1, 1)],
 'ultimate':        [PH(1.03, 1.15, 1.27), K(102, 110, 118), S('hearts', 6, 8, 10)],
 'one_more_mile':   [KMILE(1.50, 3.50, 5.50), KEXP(1.20, 2.00, 2.80), S('bossMile', 1.50, 3.50, 5.50)],
 'deaths_contract': [PH(1.12, 1.60, 1.88), S('sealed', 1, 3, 4)],  # Lv9 は封印 5 を払えない → Lv8 の +96%(A枠後 +88%)
 'no_turning_back': [K(105, 125, 137.5), S('spawn', 1.10, 1.50, 1.90)],
 'the_long_road':   [KEXP(1.40, 2.90, 3.70), S('hearts', 6, 8, 10)],
 'pandemonium':     [KMILE(1.60, 4.00, 6.40), S('bossMile', 1.60, 4.00, 6.40), S('spawn', 1.12, 1.60, 2.08)],
 'ground_breaker':  [PH(1.02, 1.10, 1.18), S('ground', 0.02, 0.10, 0.18)],
 'flame_counter':   [SHIELD_HITS(1, 1, 1), DCNT('FlameCounters')],
 'combo_rush':      [SEQ('Combo', 1.06, 1.30, 1.456), S('combo', 0.06, 0.30, 0.54), S('mainTempo', 1.02, 1.10, 1.18)],
 'air_strike':      [S('antiair', 0.08, 0.40, 0.72), NEG_PH()],
 'last_chance':     [DXINV(1.15, 1.75, 2.35)],
 'close_call':      [K(102, 110, 118), S('hurtInv', 0.05, 0.25, 0.45)],
 'hunter':          [],
 'burning_soul':    [CNT('Burn')],
 'inferno':         [CNT('Burn'), INFGEN(2, 3, 4), INFDMG((10, 11), (20, 21), (30, 31))],
 'ice_prison':      [CNT('Chill')],
 'absolute_zero':   [CNT('Chill')],
 'chain_lightning': [CNT('Lightning')],
 'thunder_lord':    [CNT('Lightning')],
 'gale':            [CNT('Wind')],
 'tornado':         [CNT('Wind')],
 'character_ultimate': [ULT('buffTotal', 5, 8, 12, tol=0.15), ULT('atk_ratio', 1.10, 1.15, 1.20, tol=0.06), ULT('kmh_ratio', 1.06, 1.09, 1.12, tol=0.02), ULT('gauge_mul', 1.00, 1.16, 1.32, tol=0.01), ULT('atkspd_mul', 1.08, 1.12, 1.15, tol=0.01)],
 # ---------------- 101〜150(数のあるもの)
 'scorch':          [CNT('Burn')],
 'fire_whirl':      [CNT('Burn')],
 'combustion':      [CNT('Burn')],
 'permafrost':      [CNT('Chill')],
 'shatter_strike':  [CNT('Chill')],
 'conductor':       [CNT('Lightning')],
 'volt_surge':      [CNT('Lightning')],
 'judgment_bolt':   [CNT('Lightning')],
 'slipstream':      [CNT('Wind')],
 'updraft':         [CNT('Wind')],
 'tempest':         [CNT('Wind')],
 'boss_pay':        [S('bossMile', 1.12, 1.60, 2.08)],
 'boss_training':   [],
 'last_bastion':    [DTEMP(1, 2, 3), DBLOCK2(True, True, True)],
 'overflow_ward':   [],
 'revenge_armor':   [],
 'break_feast':     [],
 'iron_heart':      [],
 'air_combo':       [NEG_PH()],
 'sky_breaker':     [NEG_PH()],
 'dive_boost':      [NEG_PH()],
 'launch_master':   [NEG_PH()],
 'sonic_edge':      [],
 'second_rise':     [DHEAL(15, 22.5, 30, tol=1.0)],
 'shield_burst':    [DVAL('ElementSystem.ElementDamage', 60, 100, 140, tol=1.0)],  # 攻撃力20の300/500/700%
 'blood_armor':     [],
 'elemental_chaos': [],
 'elemental_focus': [],
 'break_dominion':  [NEG_PH()],
 'endless_growth':  [],
 'final_drive':     [],
 'last_gamble':     [],
 'one_more_chance': [],
}

# 重点カード(エステルの順番)
PRIORITY = ['exp_converter', 'character_ultimate', 'berserk_drive', 'adrenaline', 'inferno', 'sonic_blade']
