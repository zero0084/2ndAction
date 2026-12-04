# 依頼J: 既存の -qaMapCards(run/v3_mapcards/qa_mapcards.txt、今回の開発版で取り直し)の実測を、expected_spec.tsv の数と照らす。
# 期待値は expected_spec.tsv(コードの外)から書き写したもの。qa_mapcards の中の want は使わない。
# (id, lv): [(正規表現(1つ目の数を取る), 仕様の値, 許容差, 表示名)], 測れていない項目は PENDING へ
import os, re

M = {
    ('iron_heart', '9'):      [(r'IRON HEART Lv9 at 14 hearts: bonus \+(\d+)%', 36, 0.5, '14ハート(5を超える9つ)の回復 +%(仕様 +4%×9)'),
                               (r'IRON HEART cap \+(\d+)%', 50, 0.5, '上限 +%(仕様 +50%)')],
    ('overflow_ward', '9'):   [(r'OVERFLOW WARD Lv9: 3 hearts overflow -> (\d+) temp', 2, 0, '3ハート超過→一時シールド(仕様 70%=2.1→2枚)'),
                               (r'OVERFLOW WARD caps at 3 \((\d+)', 3, 0, '最大枚数(仕様 3)')],
    ('revenge_armor', '9'):   [(r'REVENGE ARMOR Lv9: after a 2-heart hit attack \+([\d.]+)', 0.40, 0.005, '攻撃 +(仕様 +40%)')],
    ('endless_growth', '9'):  [(r'ENDLESS GROWTH Lv9: 50 kills \+([\d.]+)', 0.20, 0.005, '50体で攻撃 +(仕様 0.4%×50)'),
                               (r'250 kills \+[\d.]+ \(cap ([\d.]+)\)', 0.40, 0.005, '上限(仕様 +40%)')],
    ('last_gamble', '1'):     [(r'LAST GAMBLE Lv1: MILE \+(\d+)%', 100, 0.5, 'MILE +%(仕様 +100%)'),
                               (r'LAST GAMBLE Lv1: MILE \+\d+%, EXP \+(\d+)%', 60, 0.5, 'EXP +%(仕様 +60%)')],
    ('last_gamble', '9'):     [(r'LAST GAMBLE Lv9: MILE \+(\d+)%', 300, 0.5, 'MILE +%(仕様 +300%)'),
                               (r'LAST GAMBLE Lv9: MILE \+\d+%, EXP \+(\d+)%', 180, 0.5, 'EXP +%(仕様 +180%)')],
    ('elemental_focus', '9'): [(r'ELEMENTAL FOCUS Lv9 \(1 element\): burn chance 20% -> (\d+)%', 50, 0.5, '炎上確率 20%→(仕様 +30)'),
                               (r'ELEMENTAL FOCUS Lv9 \(1 element\).*burn x([\d.]+)', 1.70, 0.005, '炎上の威力 ×(仕様 +70%)')],
    ('elemental_chaos', '9'): [(r'ELEMENTAL CHAOS Lv9 \(5 elements\): chance x([\d.]+)', 1.50, 0.005, '5種で確率 ×(仕様 +50%)'),
                               (r'ELEMENTAL CHAOS Lv9 \(5 elements\).*power x([\d.]+)', 1.50, 0.005, '5種で威力 ×(仕様 +50%)')],
    ('sonic_edge', '9'):      [(r'SONIC EDGE Lv9 at \d+ km/h: attack \+([\d.]+)', 0.47, 0.005, '130km/h以上で攻撃 +(仕様 +47%)'),
                               (r'SONIC EDGE Lv9 .*BREAK \+([\d.]+)', 0.42, 0.005, 'BREAK +(仕様 +42%)'),
                               (r'SONIC EDGE: nothing below 130 km/h \((\d+) km/h\)', 18, 999, '130km/h未満では無し(確認)')],
    ('air_combo', '9'):       [(r'AIR COMBO Lv9: 3 air hits -> attack \+([\d.]+)', 0.26, 0.005, '空中3回で攻撃 +(仕様 +26%)')],
    ('sky_breaker', '9'):     [(r'SKY BREAKER Lv9: BREAK \+([\d.]+) in the air', 0.55, 0.005, '空中で BREAK +(仕様 +55%)')],
    ('launch_master', '9'):   [(r'LAUNCH MASTER Lv9: launched enemies fall with gravity x([\d.]+)', 0.70, 0.005, '打ち上げた敵の重力 ×(仕様 30%遅く)')],
    ('dive_boost', '9'):      [(r'DIVE BOOST Lv9: after a dive landing attack \+([\d.]+)', 0.39, 0.005, '急降下の着地後 攻撃 +(仕様 +39%)'),
                               (r'DIVE BOOST Lv9: .*speed x([\d.]+)', 1.26, 0.005, '速度 ×(仕様 +26%)')],
    ('break_feast', '9'):     [(r'BREAK FEAST Lv9: boss BREAK heals (\d+) hearts', 3, 0, 'BREAK で回復ハート(仕様 3)')],
    ('break_dominion', '9'):  [(r'BREAK DOMINION Lv9: attack vs a BREAK boss \+([\d.]+)', 0.47, 0.005, 'BREAK中のボスへ攻撃 +(仕様 +47%)'),
                               (r'BREAK DOMINION: element damage x([\d.]+)', 1.42, 0.005, '属性 ×(仕様 +42%)'),
                               (r'BREAK DOMINION: boss killed during BREAK -> MILE/EXP x([\d.]+)', 1.42, 0.005, 'MILE/EXP ×(仕様 +42%)')],
    ('final_drive', '9'):     [(r'FINAL DRIVE Lv9 at \d+m: speed x([\d.]+)', 1.20, 0.005, '80km以降 速度 ×(仕様 +20%)'),
                               (r'FINAL DRIVE Lv9 .*attack \+([\d.]+)', 0.70, 0.005, '攻撃 +(仕様 +70%)'),
                               (r'FINAL DRIVE Lv9 .*BREAK \+([\d.]+)', 0.60, 0.005, 'BREAK +(仕様 +60%)')],
    ('one_more_chance', '9'): [(r'ONE MORE CHANCE: [\d.]+ s invincible, attack \+([\d.]+)', 1.00, 0.005, '発動後 攻撃 +(仕様 +100%)'),
                               (r'ONE MORE CHANCE: .*speed x([\d.]+)', 1.30, 0.005, '速度 ×(仕様 +30%)')],
    ('blood_armor', '9'):     [(r'BLOOD ARMOR Lv9: drain overflow -> blood shield (\d+)', 3, 0, '血の盾の最大(仕様 3)'),
                               (r'BLOOD ARMOR: bleed chance \+(\d+)% while shielded', 30, 0.5, '盾がある間 出血 +%(仕様 +30%)')],
}
PENDING = {
    ('revenge_armor', '9'): ['効果時間 5秒'],
    ('elemental_chaos', '9'): ['2/3/4種の時の値 +10/20/32%'],
    ('launch_master', '9'): ['攻撃 +44%'],
    ('one_more_chance', '9'): ['BREAK +80%'],
    ('blood_armor', '9'): ['超過の変換率 100%'],
}
# 数ではなく「起きる/起きない」だけ確かめた項目(合格なら OK、PASS には PENDING 側が無い時だけ)
FLAGS = {
    ('air_combo', '1'): [(r'\[ok\] \[F\] AIR COMBO Lv1: 4 hits not enough \(needs 5\)', '4回では発動しない(仕様 5回で発動)')],
    ('one_more_chance', '9'): [(r'\[ok\] \[F\] second lethal hit: PHOENIX revives \(ONE MORE CHANCE only once\)', '1ランに1回だけ(2回目は PHOENIX)')],
    ('last_gamble', '9'): [(r'\[ok\] \[F\] LAST GAMBLE: enemy hits \+1 heart 30% of the time', '代償: 敵の被弾 +1ハートが 30%(仕様の代償の説明どおり)')],
}
PENDING[('air_combo', '1')] = ['発動後の攻撃 +10%']

_lines = None
def lines(run):
    global _lines
    if _lines is None:
        p = os.path.join(run, 'v3_mapcards', 'qa_mapcards.txt')
        _lines = open(p, encoding='utf-8').read().splitlines() if os.path.exists(p) else []
    return _lines

def checks(run, cid, lv):
    out = []
    L = lines(run)
    for pat, want, tol, label in M.get((cid, lv), []):
        rx = re.compile(pat)
        hit = [(l, rx.search(l)) for l in L if rx.search(l)]
        if not hit:
            out.append(('beh', None, f'qaMapCards {label} 行が無い')); continue
        line, m = hit[0]
        got = float(m.group(1)); ok = line.startswith('[ok]') and abs(got - want) <= tol
        out.append(('beh', ok, f'qaMapCards {label} {got:g}'))
    for pat, label in FLAGS.get((cid, lv), []):
        ok = any(re.search(pat, l) for l in L)
        out.append(('beh', ok, f'qaMapCards {label}'))
    for p in PENDING.get((cid, lv), []):
        out.append(('beh', None, f'{p} は未測定'))
    return out
