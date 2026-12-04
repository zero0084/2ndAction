# 依頼L: 修正前(run/solo_a, 25 秒)と修正後(run/solo_fixA, 40 秒)の間合い/速さのグラフ(PIL で描く。matplotlib は無い)
#  python -I -X utf8 gen/graph.py → graph/gap_before_after.png, graph/speed_after.png
import csv, os
from PIL import Image, ImageDraw, ImageFont
base = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
F = ImageFont.truetype('C:/Windows/Fonts/meiryo.ttc', 16); FS = ImageFont.truetype('C:/Windows/Fonts/meiryo.ttc', 13)
def load(run):
    d = {}
    with open(os.path.join(base, 'run', run, 'reaper_series.tsv'), encoding='utf-8') as f:
        for r in csv.DictReader(f, delimiter='\t'):
            d.setdefault((r['char'], r['cond'], r['kmh']), []).append(r)
    return d
before, after = load('solo_a'), load('solo_fixA')
NAMES = {'ninja': '忍者', 'vampire': '吸血鬼', 'fighter': '格闘家', 'luka': 'ルカ', 'swordsman': '剣士'}
CONDS = {'A': '通常走行', 'B': '前攻撃 0.6秒ごと', 'C': '前攻撃 連打', 'D': '前/上/下 連打', 'F': 'SPEED UP Lv9+連打'}
panels = [('ninja', 'C', '100'), ('ninja', 'B', '300'), ('vampire', 'C', '100'), ('fighter', 'D', '300'), ('luka', 'C', '900'), ('swordsman', 'F', '100')]
PW, PH, M = 520, 300, 48
def panel(dr, ox, oy, key, series, ymax, title, keyname):
    dr.rectangle([ox, oy, ox + PW, oy + PH], fill=(250, 250, 252), outline=(180, 180, 190))
    x0, y0, x1, y1 = ox + M, oy + 34, ox + PW - 12, oy + PH - 30
    dr.text((ox + 8, oy + 6), title, fill=(20, 20, 30), font=F)
    for v in range(0, int(ymax) + 1, max(5, int(ymax // 4 // 5 * 5) or 5)):
        y = y1 - (y1 - y0) * v / ymax; dr.line([x0, y, x1, y], fill=(225, 225, 232)); dr.text((ox + 6, y - 8), f'{v}', fill=(90, 90, 100), font=FS)
    for t in range(0, 41, 10):
        x = x0 + (x1 - x0) * t / 40; dr.line([x, y0, x, y1], fill=(235, 235, 240)); dr.text((x - 6, y1 + 6), f'{t}', fill=(90, 90, 100), font=FS)
    dr.text((x1 - 40, y1 + 6), '秒', fill=(90, 90, 100), font=FS)
    for item in series:
        rows, col, lab, idx = item[:4]; kn = item[4] if len(item) > 4 else keyname
        if not rows: continue
        pts = [(x0 + (x1 - x0) * float(r['t']) / 40, y1 - (y1 - y0) * min(ymax, float(r[kn])) / ymax) for r in rows if float(r['t']) <= 40]
        if len(pts) > 1: dr.line(pts, fill=col, width=2)
        dr.rectangle([x0 + 8 + idx * 150, y0 + 4, x0 + 22 + idx * 150, y0 + 12], fill=col); dr.text((x0 + 26 + idx * 150, y0 - 2), lab, fill=col, font=FS)
    if keyname == 'gap':
        # 2026-12-05 エステルの確認: 画面の左端は一定ではない(前攻撃中はカメラが先読みして広がる)→ 修正後の行の各時点の左端を線で描く
        #  (以前は最初の 1 点の値で横一直線に引いていて、修正後の間合いが線を超えて見えた。画面外の判定は各フレームの左端+0.6m)
        ref = series[1][0] if len(series) > 1 and series[1][0] else series[0][0]
        for f, c, lab in ((1.0, (150, 150, 160), '画面の左端(各時点)'), (0.9, (200, 150, 60), '引き離された線')):
            pts = [(x0 + (x1 - x0) * float(r['t']) / 40, y1 - (y1 - y0) * min(ymax, f * float(r['leftEdge'])) / ymax) for r in ref if float(r['t']) <= 40]
            if len(pts) > 1: dr.line(pts, fill=c, width=1); dr.text((x1 - 150, pts[-1][1] + (-17 if f == 1.0 else 1)), lab, fill=c, font=FS)
img = Image.new('RGB', (PW * 3 + 40, (PH + 20) * 2 + 60), 'white'); dr = ImageDraw.Draw(img)
dr.text((20, 14), '死神との間合い(m): 修正前(赤、25 秒の試験)と修正後(青、40 秒)。0 に近いほど死神がすぐ後ろ。最初の捕捉で 1.3m', fill=(0, 0, 0), font=F)
for i, (c, cd, km) in enumerate(panels):
    ox, oy = 10 + (i % 3) * (PW + 10), 50 + (i // 3) * (PH + 20)
    panel(dr, ox, oy, (c, cd, km), [(before.get((c, cd, km), []), (210, 50, 50), '修正前', 0), (after.get((c, cd, km), []), (40, 90, 210), '修正後', 1)], 40, f'{NAMES[c]} {CONDS[cd]} {km}km/h', 'gap')
os.makedirs(os.path.join(base, 'graph'), exist_ok=True)
img.save(os.path.join(base, 'graph', 'gap_before_after.png'))
img = Image.new('RGB', (PW * 3 + 40, (PH + 20) * 2 + 60), 'white'); dr = ImageDraw.Draw(img)
dr.text((20, 14), '速さ(m/秒): 修正前の死神(赤)と修正後の死神(青)、プレイヤーの実際の速さ(灰)', fill=(0, 0, 0), font=F)
for i, (c, cd, km) in enumerate(panels):
    ox, oy = 10 + (i % 3) * (PW + 10), 50 + (i // 3) * (PH + 20)
    a = after.get((c, cd, km), []); b = before.get((c, cd, km), [])
    ym = max([float(r['playerMps']) for r in a + b] + [10]) * 1.5
    ym = float(int(ym / 10 + 1) * 10)
    panel(dr, ox, oy, (c, cd, km), [(a, (150, 150, 150), 'プレイヤー', 0, 'playerMps'), (b, (210, 50, 50), '修正前 死神', 1, 'reaperMps'), (a, (40, 90, 210), '修正後 死神', 2, 'reaperMps')], ym, f'{NAMES[c]} {CONDS[cd]} {km}km/h', 'playerMps')
img.save(os.path.join(base, 'graph', 'speed_before_after.png'))
