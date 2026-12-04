# 依頼J 第2弾: 第1弾の NOT TESTED 111 行が、第2弾の実測(judged2.tsv)でどうなったか。測れなかった行は理由を残す。
#   python -I -X utf8 gen/nt2.py → not_tested_round2.tsv
import csv, os, collections
base = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TAB = chr(9)
def tsv(p):
    with open(os.path.join(base, p), encoding='utf-8') as f: return list(csv.DictReader(f, delimiter=TAB))
j1 = [r for r in tsv('judged.tsv') if r['verdict'] == 'NOT TESTED']
j2 = {(r['id'], r['lv']): r for r in tsv('judged2.tsv')}
# 第2弾で測らなかったカードの理由
WHY = {
    'piercing_blade': '貫通の数(+1/Lv)は飛び道具の 1 発が何体に当たるかを見る試験が要る。今回は作っていない(仕様の判定規則も無い)',
    'momentum': '走行速度ごとの火力(V3 の実測 125km/h +18% / 175km/h +41% はある)。Lv1/5 の速さを変えた測定は今回作っていない',
    'air_dominion': '空中で連続して当てた回数ごとの上乗せ。空中に敵を置いて当て続ける試験は今回作っていない',
    'air_strike': '空中の敵への攻撃。空中の雑魚を出して当てる試験は今回作っていない',
    'hunter': 'ボス戦の前進/後退の伸び・寄る速さ。仕様の判定規則が無く、移動の量の比べ方も決めていない',
    'launch_master': '打ち上げの攻撃 +44% は打ち上げ中の敵へ当てる必要がある。今回は作っていない',
    'blood_armor': '超過の回復の変換率 100% は吸収の回復を満タンで起こす必要がある。今回は作っていない',
    'elemental_chaos': '属性を 2/3/4 種持った時の値。属性カードの組み合わせの試験は今回作っていない',
    'one_more_chance': 'BREAK +80% は本物のボスの BREAK 中の 1 撃が要る。今回は作っていない',
    'sonic_edge': 'マップ専用(Lv9 は第1弾のマップの試験で確認)。Lv1/5 の速さの条件は今回作っていない',
    'sky_breaker': 'マップ専用(Lv9 は第1弾で確認)。Lv1/5 の空中の条件は今回作っていない',
    'overflow_ward': 'マップ専用(Lv9 は第1弾で確認)。Lv1/5 は今回作っていない',
    'iron_heart': 'マップ専用(Lv9 は第1弾で確認)。Lv1/5 は今回作っていない',
    'final_drive': 'マップ専用(Lv9 は第1弾で確認)。Lv1/5 は今回作っていない',
    'endless_growth': 'マップ専用(Lv9 は第1弾で確認)。Lv1/5 は今回作っていない',
    'elemental_focus': 'マップ専用(Lv9 は第1弾で確認)。Lv1/5 は今回作っていない',
    'dive_boost': 'マップ専用(Lv9 は第1弾で確認)。Lv1/5 は今回作っていない',
    'break_feast': 'マップ専用(Lv9 は第1弾で本物のボスの BREAK で確認)。Lv1/5 は今回作っていない',
    'break_dominion': 'マップ専用(Lv9 は第1弾で確認)。Lv1/5 は今回作っていない',
    'air_combo': 'マップ専用(Lv9 は第1弾で確認)。Lv1/5 は今回作っていない',
    'last_gamble': 'ソロ専用・確率の効果。第1弾のマップの試験(Lv9)以外は作っていない',
}
out = []; cnt = collections.Counter()
for r in j1:
    k = (r['id'], r['lv'])
    if k in j2:
        v = j2[k]['verdict']; note = j2[k]['checks'][:200]; nm = j2[k]['not_measured']
    else:
        v = 'NOT TESTED'; note = ''; nm = WHY.get(r['id'], '今回の追加の試験の対象外')
    cnt[v] += 1
    out.append([r['id'], r['name'], r['lv'], v, note, nm])
with open(os.path.join(base, 'not_tested_round2.tsv'), 'w', encoding='utf-8', newline='') as f:
    w = csv.writer(f, delimiter=TAB, lineterminator='\n')
    w.writerow(['id', 'name', 'lv', 'round2_verdict', 'checks', 'not_measured_or_reason'])
    w.writerows(out)
print(len(out), dict(cnt))
