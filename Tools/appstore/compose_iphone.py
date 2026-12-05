# App Store(iPhone)用の宣伝スクリーンショットを組み立てる(2026-12-05)
#  ・素材は実際のゲーム画面(Google Play / Steam 用に撮った物、デッキ画面、縦画面の撮影)とゲーム内のロゴだけ
#  ・文言と場面は下の SLIDES にまとめてある。差し替えは SRC / crop / 文言を直して実行し直すだけ
#  ・組み立ては 1290x2796 で行い、App Store の必須の欄(iPhone with Dynamic Island (medium display))の 1179x2556 へ縦横同じ倍率で縮める
#    出力: <出力>_1179x2556/(提出用)と <出力>_1290x2796/(大きい欄用・任意)、透明なしの 24bit PNG、文字の位置の検査結果 text_check.tsv
# 使い方: python -X utf8 compose_iphone.py <リポジトリの一番上> <出力フォルダ>
import sys, os, math, random
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageChops

ROOT = sys.argv[1] if len(sys.argv) > 1 else '.'
OUT = sys.argv[2] if len(sys.argv) > 2 else os.path.join(ROOT, 'AppStore', 'iPhone_2026-12-05', 'ja')
W, H = 1290, 2796
M = 60                      # 左右の余白
PW = W - 2 * M              # 画面の枠の幅
GOLD = (232, 196, 110)
GOLD_D = (150, 112, 48)
WHITE = (250, 247, 240)
SUB = (205, 214, 232)
NAVY0 = (8, 13, 26)
NAVY1 = (22, 36, 62)

def P(*a): return os.path.join(ROOT, *a)
GP = lambda n: P('GooglePlay', 'StoreScreenshots_2026-11-01', 'landscape', 'ja', n)
ST = lambda n: P('Docs', 'Steam_2026-10-23', 'screenshots', 'ja', n)
LOGO = P('Unity', '2ndAction', 'Assets', 'Art', 'UI', 'TitleLogoV2.png')
DECK = P('Docs', 'Cards200_2026-12-01', 'apk461', 'shots461', '0005_c2_ja_deck_all_2400x1080.png')
SRC = lambda n: P('AppStore', 'iPhone_2026-12-05', 'src', n)   # 2026-12-05 現行ビルドの撮影用ビルドで撮った画面
PORTRAIT = SRC('portrait_boss.png')   # 縦画面の実際の撮影(970x1726)

# 文字切れの検査: 本番の画面(W x H)に書いた文字の範囲を全部記録する
TEXTS = []
_orig_text = ImageDraw.ImageDraw.text
def _rec_text(self, xy, text, *a, **k):
    if self.im.size == (W, H):
        TEXTS.append((text, self.textbbox(xy, text, font=k.get('font'), stroke_width=k.get('stroke_width', 0))))
    return _orig_text(self, xy, text, *a, **k)
ImageDraw.ImageDraw.text = _rec_text
SAFE_X, SAFE_Y = 30, 80   # 文字は左右 30px・上下 80px より内側に

SERIF = 'C:/Windows/Fonts/NotoSerifJP-VF.ttf'
SANS = 'C:/Windows/Fonts/NotoSansJP-VF.ttf'
def font(path, size, var):
    f = ImageFont.truetype(path, size)
    f.set_variation_by_name(var)
    return f

# ---------- 部品 ----------
def background(seed, tint_src=None):
    """紺のグラデーション+斜めの光の筋(疾走感)+上の方にゲームの景色を淡く"""
    im = Image.new('RGB', (W, H))
    d = ImageDraw.Draw(im)
    for y in range(H):
        t = y / H
        k = 1 - abs(t - 0.45) * 1.4
        k = max(0.0, min(1.0, k))
        c = tuple(int(NAVY0[i] + (NAVY1[i] - NAVY0[i]) * k) for i in range(3))
        d.line([(0, y), (W, y)], fill=c)
    if tint_src:
        src = Image.open(tint_src).convert('RGB')
        s = H * 0.55 / src.height
        bg = src.resize((int(src.width * s), int(src.height * s)), Image.LANCZOS)
        x0 = (bg.width - W) // 2
        bg = bg.crop((x0, 0, x0 + W, bg.height)).filter(ImageFilter.GaussianBlur(18))
        mask = Image.new('L', bg.size)
        md = ImageDraw.Draw(mask)
        for y in range(bg.height):
            md.line([(0, y), (W, y)], fill=int(95 * (1 - y / bg.height) ** 1.3))
        im.paste(Image.blend(bg, Image.new('RGB', bg.size, NAVY0), 0.35), (0, 0), mask)
    # 斜めの光の筋
    rnd = random.Random(seed)
    layer = Image.new('L', (W, H))
    ld = ImageDraw.Draw(layer)
    for _ in range(46):
        x = rnd.uniform(-400, W + 400); y = rnd.uniform(0, H)
        L = rnd.uniform(250, 900); w = rnd.choice([2, 2, 3, 4, 6])
        a = rnd.randint(18, 60)
        ang = math.radians(-18)
        ld.line([(x, y), (x + L * math.cos(ang), y + L * math.sin(ang))], fill=a, width=w)
    layer = layer.filter(ImageFilter.GaussianBlur(1.2))
    im = Image.composite(Image.new('RGB', (W, H), (190, 210, 255)), im, layer)
    # 金の粒
    gl = Image.new('L', (W, H)); gd = ImageDraw.Draw(gl)
    for _ in range(70):
        x = rnd.uniform(0, W); y = rnd.uniform(0, H); r = rnd.uniform(1.5, 4.5)
        gd.ellipse([x - r, y - r, x + r, y + r], fill=rnd.randint(60, 160))
    gl = gl.filter(ImageFilter.GaussianBlur(1.5))
    im = Image.composite(Image.new('RGB', (W, H), GOLD), im, gl)
    # 周辺を暗く
    vig = Image.new('L', (W, H), 0); vd = ImageDraw.Draw(vig)
    vd.rectangle([0, 0, W, H], fill=0)
    vd.ellipse([-W * 0.45, -H * 0.12, W * 1.45, H * 1.12], fill=255)
    vig = vig.filter(ImageFilter.GaussianBlur(160))
    im = Image.composite(im, Image.new('RGB', (W, H), (3, 5, 10)), vig)
    return im

def load_crop(path, box):
    im = Image.open(path).convert('RGB')
    return im.crop(box) if box else im

def panel(canvas, img, x, y, w, h=None, tag=None, radius=22):
    """ゲーム画面を金の枠に入れて置く。h を省くと元の縦横比"""
    if h is None: h = round(img.height * w / img.width)
    sc = max(w / img.width, h / img.height)
    r = img.resize((math.ceil(img.width * sc), math.ceil(img.height * sc)), Image.LANCZOS)
    ox = (r.width - w) // 2; oy = (r.height - h) // 2
    r = r.crop((ox, oy, ox + w, oy + h))
    # 影
    sh = Image.new('L', (W, H)); sd = ImageDraw.Draw(sh)
    sd.rounded_rectangle([x + 6, y + 18, x + w + 6, y + h + 18], radius + 6, fill=200)
    sh = sh.filter(ImageFilter.GaussianBlur(22))
    canvas.paste(Image.new('RGB', (W, H), (0, 0, 0)), (0, 0), sh)
    mask = Image.new('L', (w, h)); ImageDraw.Draw(mask).rounded_rectangle([0, 0, w - 1, h - 1], radius, fill=255)
    canvas.paste(r, (x, y), mask)
    d = ImageDraw.Draw(canvas)
    d.rounded_rectangle([x - 7, y - 7, x + w + 6, y + h + 6], radius + 7, outline=GOLD_D, width=3)
    d.rounded_rectangle([x - 3, y - 3, x + w + 2, y + h + 2], radius + 3, outline=GOLD, width=4)
    if tag: label(canvas, tag, x + 22, y + 22)
    return y + h

def label(canvas, text, x, y, size=44, anchor='lt'):
    f = font(SANS, size, 'Bold')
    d = ImageDraw.Draw(canvas)
    bb = d.textbbox((0, 0), text, font=f)
    tw, th = bb[2] - bb[0], bb[3] - bb[1]
    pad_x, pad_y = 24, 14
    bw, bh = tw + pad_x * 2, th + pad_y * 2
    if anchor == 'rt': x -= bw
    if anchor == 'mt': x -= bw // 2
    box = Image.new('RGBA', (bw, bh), (0, 0, 0, 0))
    ImageDraw.Draw(box).rounded_rectangle([0, 0, bw - 1, bh - 1], bh // 2, fill=(10, 16, 30, 225), outline=GOLD + (255,), width=3)
    canvas.paste(box, (x, y), box)
    d.text((x + pad_x - bb[0], y + pad_y - bb[1]), text, font=f, fill=GOLD)
    return bw, bh

def fit_size(text, path, var, maxw, maxsize):
    s = maxsize
    while s > 40:
        f = font(path, s, var)
        if f.getlength(text) <= maxw: return s
        s -= 2
    return s

def headline(canvas, lines, y, maxsize=150, gap=26):
    """lines: [(文字, 色)]。1行ずつ中央揃え。濃い縁+淡い光で、どの背景でも読めるように"""
    size = min(fit_size(t, SERIF, 'Black', PW, maxsize) for t, _ in lines)
    f = font(SERIF, size, 'Black')
    for text, col in lines:
        tw = f.getlength(text)
        x = (W - tw) / 2
        glow = Image.new('L', (W, size * 2)); gd = ImageDraw.Draw(glow)
        gd.text((x, size * 0.3 - f.getbbox(text)[1]), text, font=f, fill=255, stroke_width=18, stroke_fill=255)
        glow = glow.filter(ImageFilter.GaussianBlur(20))
        canvas.paste(Image.new('RGB', (W, size * 2), (0, 0, 0)), (0, int(y - size * 0.3)), glow.point(lambda v: int(v * 0.85)))
        d = ImageDraw.Draw(canvas)
        bb = f.getbbox(text, stroke_width=5)
        d.text((x, y - bb[1]), text, font=f, fill=col, stroke_width=5, stroke_fill=(12, 10, 8))
        y += (bb[3] - bb[1]) + gap
    return y

def subline(canvas, text, y, size=52, col=SUB):
    f = font(SANS, fit_size(text, SANS, 'Bold', PW, size), 'Bold')
    d = ImageDraw.Draw(canvas)
    tw = f.getlength(text)
    bb = f.getbbox(text, stroke_width=3)
    d.text(((W - tw) / 2, y - bb[1]), text, font=f, fill=col, stroke_width=3, stroke_fill=(6, 8, 14))
    return y + (bb[3] - bb[1])

def ornament(canvas, y, w=520):
    d = ImageDraw.Draw(canvas)
    cx = W // 2
    d.line([(cx - w // 2, y), (cx - 30, y)], fill=GOLD_D, width=3)
    d.line([(cx + 30, y), (cx + w // 2, y)], fill=GOLD_D, width=3)
    d.polygon([(cx, y - 14), (cx + 14, y), (cx, y + 14), (cx - 14, y)], fill=GOLD)
    return y + 30

def footnote(canvas, text, y):
    f = font(SANS, 34, 'Medium')
    d = ImageDraw.Draw(canvas)
    d.text(((W - f.getlength(text)) / 2, y), text, font=f, fill=(160, 172, 196))

def arrow(d, x0, y0, x1, y1, col, width=26, head=58):
    ang = math.atan2(y1 - y0, x1 - x0)
    bx, by = x1 - head * 0.8 * math.cos(ang), y1 - head * 0.8 * math.sin(ang)
    d.line([(x0, y0), (bx, by)], fill=col, width=width)
    l, r = ang + math.radians(150), ang - math.radians(150)
    d.polygon([(x1, y1), (x1 + head * math.cos(l), y1 + head * math.sin(l)), (x1 + head * math.cos(r), y1 + head * math.sin(r))], fill=col)

def flick_diagram(canvas, x, y, w, h):
    """4方向のフリックの図(ゲームの操作の説明と同じ言葉)"""
    box = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    ImageDraw.Draw(box).rounded_rectangle([0, 0, w - 1, h - 1], 26, fill=(10, 16, 30, 235), outline=GOLD + (255,), width=4)
    canvas.paste(box, (x, y), box)
    d = ImageDraw.Draw(canvas)
    cx, cy = x + w // 2, y + h // 2
    R = 66
    L = min(150, h // 2 - R - 190)
    d.ellipse([cx - R, cy - R, cx + R, cy + R], fill=(250, 247, 240), outline=GOLD, width=6)
    d.ellipse([cx - 22, cy - 22, cx + 22, cy + 22], fill=GOLD_D)
    for (dx, dy) in [(1, 0), (-1, 0), (0, -1), (0, 1)]:
        arrow(d, cx + dx * (R + 16), cy + dy * (R + 16), cx + dx * (R + L), cy + dy * (R + L), GOLD)
    fb = font(SANS, 50, 'Black'); fs = font(SANS, 40, 'Bold')
    def tx(t1, t2, px, py, anchor):
        for t, f, c, dy in [(t1, fb, WHITE, 0), (t2, fs, GOLD, 66)]:
            tw = f.getlength(t)
            xx = px - tw / 2 if anchor == 'm' else (px if anchor == 'l' else px - tw)
            d.text((xx, py + dy - f.getbbox(t)[1]), t, font=f, fill=c)
    tip_up, tip_dn = cy - R - L, cy + R + L
    # 文字は矢印の先の外側に置く(重ならないように)
    tx('上フリック', 'ジャンプ攻撃・打ち上げ', cx, tip_up - 150, 'm')
    tx('下フリック', '空中から急降下攻撃', cx, tip_dn + 30, 'm')
    tx('後ろフリック', '後方へ攻撃', cx - R - L - 34, cy - 58, 'r')
    tx('前フリック', '前方へ攻撃', cx + R + L + 34, cy - 58, 'l')

def phone(canvas, img, x, y, w, h, radius=56, bezel=22):
    """縦横どちらでも使える汎用のスマホの枠(特定の機種の形ではない)"""
    sh = Image.new('L', (W, H)); ImageDraw.Draw(sh).rounded_rectangle([x + 8, y + 24, x + w + 8, y + h + 24], radius, fill=210)
    canvas.paste(Image.new('RGB', (W, H), (0, 0, 0)), (0, 0), sh.filter(ImageFilter.GaussianBlur(26)))
    d = ImageDraw.Draw(canvas)
    d.rounded_rectangle([x, y, x + w, y + h], radius, fill=(18, 20, 26), outline=(92, 98, 112), width=4)
    iw, ih = w - bezel * 2, h - bezel * 2
    sc = max(iw / img.width, ih / img.height)
    r = img.resize((math.ceil(img.width * sc), math.ceil(img.height * sc)), Image.LANCZOS)
    ox = (r.width - iw) // 2; oy = (r.height - ih) // 2
    r = r.crop((ox, oy, ox + iw, oy + ih))
    mask = Image.new('L', (iw, ih)); ImageDraw.Draw(mask).rounded_rectangle([0, 0, iw - 1, ih - 1], radius - bezel, fill=255)
    canvas.paste(r, (x + bezel, y + bezel), mask)

# ---------- 6枚 ----------
BOTTOM = 2640   # ここより下は空ける(トリミング・表示の切れに備える)
TOP = 170

def s1():
    c = background(1, SRC('run_cover.png'))
    logo = Image.open(LOGO).convert('RGBA')
    lw = 1060; lh = round(logo.height * lw / logo.width)
    logo = logo.resize((lw, lh), Image.LANCZOS)
    c.paste(logo, ((W - lw) // 2, 130), logo)
    y = headline(c, [('走り続けるか、', WHITE), ('引き返すか。', GOLD)], 130 + lh + 50, maxsize=150)
    y = subline(c, '進むほど強くなる。倒れれば、何も持ち帰れない。', y + 30, 50)
    chip_h = 100
    ph = BOTTOM - chip_h - 60 - (y + 50)
    y = panel(c, load_crop(SRC('run_cover.png'), (300, 0, 1340, 1080)), M, y + 50, PW, ph)
    chips = ['自動で走る', 'フリックで戦う', 'カードで強くなる']
    f = font(SANS, 44, 'Bold')
    widths = [f.getlength(t) + 48 for t in chips]
    gap = (PW - sum(widths)) / 2
    xx = M
    for t, wd in zip(chips, widths):
        label(c, t, int(xx), y + 60, 44)
        xx += wd + gap
    return c

def s2():
    c = background(2, SRC('run_aerial.png'))
    y = headline(c, [('フリックで戦う、', WHITE), ('爽快アクション', GOLD)], TOP, maxsize=140)
    y = subline(c, '上・下・前・後ろ、4方向のフリックで攻撃', y + 30, 52)
    dh = 820
    ph = BOTTOM - 60 - dh - 40 - (y + 50)
    y = panel(c, load_crop(SRC('run_aerial.png'), (385, 0, 1550, 1080)), M, y + 50, PW, ph)
    flick_diagram(c, M, y + 50, PW, dh)
    footnote(c, '※技はキャラクターによって異なります', y + 50 + dh + 24)
    return c

def s3():
    c = background(3, SRC('cards_pick.png'))
    y = headline(c, [('カードを集めて、', WHITE), ('自分だけのデッキを組もう', GOLD)], TOP, maxsize=140)
    y = subline(c, 'デッキを組んで出発。走りながら3枚から1枚を選んで強くなる', y + 30, 46)
    box1 = (240, 180, 1680, 1010)   # 説明の欄が左右とも切れない幅
    h1 = round(PW * (box1[3] - box1[1]) / (box1[2] - box1[0]))
    y = panel(c, load_crop(SRC('cards_pick.png'), box1), M, y + 50, PW, h1, tag='走りながら選ぶ3択')
    panel(c, load_crop(DECK, (560, 15, 1990, 1035)), M, y + 70, PW, BOTTOM - (y + 70), tag='デッキ編成')
    return c

def s4():
    c = background(4, SRC('boss_cyclops.png'))
    y = headline(c, [('1,000mごとに', WHITE), ('待ち受けるボス', GOLD)], TOP, maxsize=150)
    y = subline(c, '大技を見切り、崩して、たたみかけろ', y + 30, 52)
    rest = BOTTOM - (y + 50) - 70
    h1 = int(rest * 0.58); h2 = rest - h1
    y = panel(c, load_crop(SRC('boss_cyclops.png'), (390, 0, 1590, 1080)), M, y + 50, PW, h1)
    panel(c, load_crop(SRC('boss_break.png'), (340, 150, 1760, 1050)), M, y + 70, PW, h2, tag='BREAK で反撃')
    return c

def s5():
    c = background(5, SRC('map_cave.png'))
    y = headline(c, [('荒野、洞窟、天空、', WHITE), ('そして終焉へ', GOLD)], TOP, maxsize=140)
    y += 50
    bh = 250
    hh = (BOTTOM - 60 - bh - y - 3 * 40) // 3
    for src, box, name in [
        (SRC('map_wasteland.png'), (0, 180, 1920, 1040), '荒野街道'),
        (SRC('map_cave.png'), (0, 200, 1920, 1060), '自然洞窟'),
        (SRC('map_sky.png'), (0, 180, 1920, 1040), '天空回廊'),
    ]:
        y = panel(c, load_crop(src, box), M, y, PW, hh, tag=name) + 40
    # 終焉ノ路は画面を見せない(解放前のプレイヤーへの楽しみとして名前だけ)
    band = Image.new('RGBA', (PW, bh), (0, 0, 0, 0))
    bd = ImageDraw.Draw(band)
    for i in range(bh):
        bd.line([(0, i), (PW, i)], fill=(40 + i // 6, 10, 14, 235))
    m2 = Image.new('L', (PW, bh)); ImageDraw.Draw(m2).rounded_rectangle([0, 0, PW - 1, bh - 1], 22, fill=255)
    c.paste(band, (M, y), m2)
    d = ImageDraw.Draw(c)
    d.rounded_rectangle([M - 3, y - 3, M + PW + 2, y + bh + 2], 25, outline=GOLD, width=4)
    f = font(SERIF, 92, 'Black'); t = '終焉ノ路'
    d.text(((W - f.getlength(t)) / 2, y + 42 - f.getbbox(t)[1]), t, font=f, fill=(240, 205, 190), stroke_width=4, stroke_fill=(10, 4, 4))
    f2 = font(SANS, 40, 'Bold'); t2 = '走り抜いた先に、最後の道が開く'
    d.text(((W - f2.getlength(t2)) / 2, y + 168 - f2.getbbox(t2)[1]), t2, font=f2, fill=GOLD)
    footnote(c, '※マップは進み具合に応じて解放されます', y + bh + 24)
    return c

def s6():
    c = background(6, SRC('land_sky.png'))
    y = headline(c, [('縦でも横でも', WHITE), ('遊べる', GOLD)], TOP, maxsize=150)
    y = subline(c, 'スマホの持ち方に合わせて、画面の向きを選べる', y + 30, 50)
    lw = PW; lh = round((lw - 44) * 9 / 16) + 44
    phone(c, load_crop(SRC('land_sky.png'), None), M, y + 60, lw, lh, radius=60, bezel=22)
    label(c, '横画面', M + 40, y + 60 + 40)
    py = y + 60 + lh + 70
    ph = BOTTOM - py
    pim = load_crop(PORTRAIT, None)
    pw = round((ph - 44) * pim.width / pim.height) + 44
    phone(c, pim, (W - pw) // 2, py, pw, ph, radius=64, bezel=22)
    label(c, '縦画面', (W - pw) // 2 + pw + 30, py + 40)
    return c

SLIDES = [('01_RunOrReturn', s1), ('02_Flick', s2), ('03_Cards', s3), ('04_Boss', s4), ('05_Maps', s5), ('06_Orientation', s6)]

if __name__ == '__main__':
    only = sys.argv[3].split(',') if len(sys.argv) > 3 else None
    base = OUT.rstrip('/').rstrip(chr(92))
    out_s = base + '_1179x2556'
    out_l = base + '_1290x2796'
    os.makedirs(out_s, exist_ok=True); os.makedirs(out_l, exist_ok=True)
    TAB, NL = chr(9), chr(10)
    rows = [TAB.join(['slide', 'text', 'left', 'top', 'right', 'bottom', 'ok'])]
    bad = 0
    for name, fn in SLIDES:
        if only and name[:2] not in only: continue
        TEXTS.clear()
        im = fn().convert('RGB')
        assert im.size == (W, H)
        for t, bb in TEXTS:
            ok = bb[0] >= SAFE_X and bb[2] <= W - SAFE_X and bb[1] >= SAFE_Y and bb[3] <= H - SAFE_Y
            bad += 0 if ok else 1
            rows.append(TAB.join([name, t.replace(NL, ' '), str(bb[0]), str(bb[1]), str(bb[2]), str(bb[3]), 'OK' if ok else 'NG']))
        im.save(os.path.join(out_l, name + '.png'), optimize=True)
        # 1179x2556: 縦横同じ倍率(1179/1290 = 0.91395)。縦は 2555.4 → 2556 で 0.02% だけ(目には見えない)
        im.resize((1179, 2556), Image.LANCZOS).save(os.path.join(out_s, name + '.png'), optimize=True)
        print('wrote', name, len(TEXTS), 'texts')
    with open(os.path.join(os.path.dirname(base), 'text_check.tsv'), 'w', encoding='utf-8') as f:
        f.write(NL.join(rows) + NL)
    print('text outside the safe area:', bad)
