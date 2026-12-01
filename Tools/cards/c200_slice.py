"""2026-12-01 カード200枚化: エステルが10枚ずつ描いたシート(横5×縦2、真っ黒の背景)を切り分けて、ゲームのカードの絵へ。
usage: python -I c200_slice.py <sheet.png> <sheet番号 1〜5> [--cy 0.47]
  ・マスは画像を等分(5列×2段)。マスの境目に発光がはみ出していないか(境目の明るさ)を確かめて表示する
  ・マスごとに ArtSource_cards/c200/<id>_v1.png を書き、Tools/art/iconprep.py で CardIcons/<id>.png と確認の絵(prev_<id>.png)を作る
  ・ID の順は NewCards.cs の表(1〜50)= Docs/Cards200_2026-12-01/estelle/names01.tsv
"""
import io, os, re, subprocess, sys
from PIL import Image
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, '..', '..'))
SRC = os.path.join(ROOT, 'Unity', '2ndAction', 'Assets', 'Scripts', 'Cards', 'Weapons', 'NewCards.cs')
OUT = os.path.join(ROOT, 'Unity', '2ndAction', 'Assets', 'Art', 'Icons', 'CardIcons')
ART = r'C:\GameProject\ArtSource_cards\c200'
PREP = os.path.join(ROOT, 'Tools', 'art', 'iconprep.py')

ids = re.findall(r'^\s*C\((\d+), "([a-z_]+)"', io.open(SRC, encoding='utf-8').read(), re.M)
ids = [i for _, i in sorted(ids, key=lambda t: int(t[0]))]
sheet, n = sys.argv[1], int(sys.argv[2])
cy = sys.argv[sys.argv.index('--cy') + 1] if '--cy' in sys.argv else '0.47'
im = Image.open(sheet).convert('RGB')
a = np.asarray(im).astype(np.float32).max(axis=2)
W, H = im.size
cw, ch = W / 5.0, H / 2.0
# 境目の明るさ(縦の境目 4 本・横の境目 1 本)
seams = [a[:, int(round(cw * k)) - 2:int(round(cw * k)) + 2].max() for k in range(1, 5)] + [a[int(round(ch)) - 2:int(round(ch)) + 2, :].max()]
print('seam max brightness', [int(s) for s in seams], '(<40 = clean)')
for k in range(10):
    idx = (n - 1) * 10 + k
    if idx >= len(ids): break
    cid = ids[idx]
    r, c = divmod(k, 5)
    box = (int(round(c * cw)), int(round(r * ch)), int(round((c + 1) * cw)), int(round((r + 1) * ch)))
    cell = im.crop(box)
    # マスの外周 3px は真っ黒に(となりの発光の端を切る)
    cell_a = np.asarray(cell).copy(); cell_a[:3, :] = 0; cell_a[-3:, :] = 0; cell_a[:, :3] = 0; cell_a[:, -3:] = 0
    cell = Image.fromarray(cell_a)
    p = os.path.join(ART, f'{cid}_v1.png')
    cell.save(p)
    out = os.path.join(OUT, f'{cid}.png')
    prev = os.path.join(ART, f'prev_{cid}.png')
    r2 = subprocess.run([sys.executable, '-I', PREP, p, out, '--cy', cy, '--preview', prev], capture_output=True, text=True)
    print(f'{idx + 1:02d} {cid}: {"ok" if r2.returncode == 0 else "FAIL " + r2.stderr[-200:]}')
