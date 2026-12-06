# 2026-12-06 X 宣伝動画「4つの戦術、勝つのは誰だ!?」の編集(4 人 VERSUS の実際の 1 試合、2x2 の同時録画)
#   python edit.py <edl.json> <出力.mp4> [--preview 秒] [--from 秒]
# ・映像: 撮影の 1 本の録画(quad_raw.mkv: 4 人の画面が同じ時計で 2x2)を EDL の区切りで切り出し、区切りごとに同じ倍率(4 人とも同じ)
#   試合の途中は切らない(区切りは連続: start → middle → finale)
# ・重ねる表示はこのスクリプトが描く(ラベル/色/順位/距離/脱落/経過時間/倍率)。値はすべて EDL の実測(各自のログ)から
# ・音: ゲームの自作 BGM(4 人の音は重ねない)。仕上げのピーク調整は Tools/steam/finalize_audio.py
import json, os, subprocess, sys, bisect
from PIL import Image, ImageDraw, ImageFont, ImageFilter

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
FONT = r"C:\Windows\Fonts\NotoSansJP-VF.ttf"
EMOJI = r"C:\Windows\Fonts\seguiemj.ttf"
LOGO = os.path.join(ROOT, "Unity", "2ndAction", "Assets", "Art", "UI", "TitleLogoV2.png")
BGMDIR = os.path.join(ROOT, "Unity", "2ndAction", "Assets", "Audio", "Placeholder", "Bgm")
W, H, OFPS = 1920, 1080, 30   # 重ねる表示は 30fps(映像は 60fps、表示は次のコマまで保持)
TITLE = "4つの戦術、勝つのは誰だ！？"
P = {  # 番号 → 戦術・色・絵文字・合言葉(依頼の指定どおり)
    1: ("スピード特化", (64, 200, 255), "\u26a1", "「速さで勝つ！」"),
    2: ("攻撃特化", (255, 72, 72), "\u2694\ufe0f", "「倒して進む！」"),
    3: ("防御特化", (72, 220, 110), "\U0001f6e1\ufe0f", "「耐えて生き残る！」"),
    4: ("世界干渉特化", (176, 108, 255), "\U0001f310", "「世界ごと変える！」"),
}
# 2026-12-06 v3: 戦術はデッキ(build)の名前から引く(番号とデッキの組み合わせを撮影ごとに変えられる)。EDL に builds が無い時(v1/v2)は上の P のまま
TACTIC = {
    "vs_speed": ("スピード特化", (64, 200, 255), "⚡", "「速さで勝つ！」"),
    "vs_attack": ("攻撃特化", (255, 72, 72), "⚔️", "「倒して進む！」"),
    "vs_defense": ("防御特化", (72, 220, 110), "🛡️", "「耐えて生き残る！」"),
    "vs_world": ("世界干渉特化", (176, 108, 255), "🌐", "「世界ごと変える！」"),
    "vs_jama": ("邪魔特化", (176, 108, 255), "😈", "「みんなの道を敵だらけに！」"),  # マスターの依頼: 世界干渉特化 → 邪魔特化
}
CARDDIR = os.path.join(ROOT, "Unity", "2ndAction", "Assets", "Art", "UI", "Characters")
FACE = {"swordsman": (0.56, 0.21), "dual_blade": (0.49, 0.27), "dragon_lancer": (0.62, 0.2), "archer": (0.56, 0.22)}  # キャラのカードの絵の顔の位置(幅・高さの割合)
CHID = {}       # 番号 → キャラの id(v3: 表示はキャラが主)
CHAR_FIRST = False
_art = {}


def card_art(cid, h):
    """キャラのカード(ゲームの絵)の上の部分(名前の札より上)を高さ h に"""
    k = ("art", cid, h)
    if k not in _art:
        im = Image.open(os.path.join(CARDDIR, f"{cid}_card.png")).convert("RGBA")
        im = im.crop((0, 0, im.width, int(im.height * 0.76)))
        r = h / im.height
        _art[k] = im.resize((int(im.width * r), h), Image.LANCZOS)
    return _art[k]


def face(cid, size, col):
    """キャラのカードの絵から顔の正方形(色の縁つき)"""
    k = ("face", cid, size, col)
    if k not in _art:
        im = Image.open(os.path.join(CARDDIR, f"{cid}_card.png")).convert("RGBA")
        fx, fy = FACE.get(cid, (0.5, 0.2)); sz = int(im.width * 0.38)
        cx, cy = int(im.width * fx), int(im.height * fy)
        fc = im.crop((cx - sz // 2, cy - sz // 2, cx + sz // 2, cy + sz // 2)).resize((size, size), Image.LANCZOS)
        mask = Image.new("L", (size, size), 0); ImageDraw.Draw(mask).rounded_rectangle((0, 0, size - 1, size - 1), radius=size // 8, fill=255)
        out = Image.new("RGBA", (size, size), (0, 0, 0, 0)); out.paste(fc, (0, 0), mask)
        ImageDraw.Draw(out).rounded_rectangle((0, 0, size - 1, size - 1), radius=size // 8, outline=col + (255,), width=max(3, size // 28))
        _art[k] = out
    return _art[k]


def fit_size(d, s, size, maxw, weight="Black"):
    while size > 14 and d.textlength(s, font=font(size, weight)) > maxw:
        size -= 1
    return size


# キャラの表示名(ゲームの表示と同じ英語名)。EDL の chars(各自のログの char=)から引く。v1(全員 swordsman)は出さない
CHAR_NAME = {"swordsman": "SWORDSMAN", "ninja": "SHINOBI", "dragon_lancer": "DRAGON LANCER", "dragonkin": "DRAGONKIN", "mage": "SORCERESS",
             "dual_blade": "DUAL BLADE", "gunslinger": "GUNSLINGER", "archer": "RANGER", "fighter": "BRAWLER", "miko": "SHRINE MAIDEN",
             "noble_lady": "NOBLE LADY", "vampire": "VAMPIRE", "luka": "LUKA"}
CH = {}  # 番号 → 表示名(main で EDL から入れる)
QO = {1: (0, 0), 2: (960, 0), 3: (0, 540), 4: (960, 540)}
_fc = {}


def font(size, weight="Bold"):
    k = (size, weight)
    if k not in _fc:
        f = ImageFont.truetype(FONT, size)
        try: f.set_variation_by_name(weight)
        except Exception: pass
        _fc[k] = f
    return _fc[k]


_ec = {}


def emoji(ch, size):
    k = (ch, size)
    if k not in _ec:
        f = ImageFont.truetype(EMOJI, 109)
        im = Image.new("RGBA", (160, 160), (0, 0, 0, 0))
        ImageDraw.Draw(im).text((10, 10), ch, font=f, embedded_color=True)
        im = im.crop(im.getbbox()); r = size / max(im.size)
        _ec[k] = im.resize((max(1, int(im.width * r)), max(1, int(im.height * r))), Image.LANCZOS)
    return _ec[k]


def text(d, xy, s, size, fill=(255, 255, 255, 255), weight="Bold", anchor="la", stroke=0, sfill=(0, 0, 0, 255)):
    d.text(xy, s, font=font(size, weight), fill=fill, anchor=anchor, stroke_width=stroke, stroke_fill=sfill)


class Data:
    def __init__(self, e):
        self.e = e
        self.s = {int(n): v for n, v in e["series"].items()}
        self.u = {n: [r[0] for r in v] for n, v in self.s.items()}
        self.elim = {int(n): v for n, v in e["elim"].items()}
        self.vs = {int(n): v for n, v in e["vs_rank"].items()}

    def at(self, n, u):
        """utc u の時の P n の値(距離は前後の記録で補間、順位は直前の記録)"""
        s, us = self.s[n], self.u[n]
        i = bisect.bisect_right(us, u)
        if i <= 0: r = s[0]; return r[1] or 0.0, r[2], r[3]
        if i >= len(s): r = s[-1]; return r[1] or 0.0, r[2], r[3]
        a, b = s[i - 1], s[i]
        da, db = a[1] or 0.0, b[1] or da
        k = (u - a[0]) / max(1e-6, b[0] - a[0])
        return da + (db - da) * k, a[2], a[3]


def mmss(t):
    t = max(0, int(t)); return f"{t // 60}:{t % 60:02d}"


def panel(ov, box, fill=(8, 10, 20, 178), radius=14, outline=None, width=3):
    d = ImageDraw.Draw(ov)
    d.rounded_rectangle(box, radius=radius, fill=fill, outline=outline, width=width)


def draw_quad_label(ov, n, dist, rank, out, final_rank=None, shade=True, caught=False):
    """各自の画面の左下: 番号・戦術・合言葉 + 大きく順位と距離(実測)。脱落は画面を暗くして「脱落」"""
    name, col, em, tag = P[n]
    qx, qy = QO[n]
    d = ImageDraw.Draw(ov)
    # 番号の色の枠(誰の画面か一目で)
    d.rectangle((qx + 2, qy + 2, qx + 957, qy + 537), outline=col + (255,), width=5)
    if out and shade:  # RESULT の画面が出たら幕は外す(ゲームの RESULT を見せる)
        # 2026-12-06: 幕は別の層で重ねる(ImageDraw の塗りは下に描いた「？？？」の差し替えを置き換えて消してしまう)
        sh = Image.new("RGBA", (946, 526), (10, 10, 14, 70 if NEWRULE else 150))  # 新しい決まり: ゲームの順位の板を隠さないよう薄く
        ov.alpha_composite(sh, (qx + 7, qy + 7))
    if out and shade and not NEWRULE:
        text(d, (qx + 480, qy + 230), "脱落", 104, fill=(255, 255, 255, 240), weight="Black", anchor="mm", stroke=6, sfill=(150, 20, 30, 255))
        text(d, (qx + 480, qy + 312), "ELIMINATED", 34, fill=(255, 220, 220, 235), weight="Bold", anchor="mm", stroke=3, sfill=(40, 0, 0, 255))
        if caught:  # 2026-12-06: 死神に捕まった(㊙ なので名前は出さない)
            text(d, (qx + 480, qy + 362), f"{SECRET_NAME if SECRET else '死神'}に捕まった！", 34, fill=(255, 150, 150, 245), weight="Black", anchor="mm", stroke=3, sfill=(40, 0, 0, 255))
    # ラベル(左下)
    bx = qx + (16 if n in (1, 3) else 190)
    by = qy + 412
    panel(ov, (bx, by, bx + 668, by + 114))
    d.rounded_rectangle((bx, by, bx + 12, by + 114), radius=6, fill=col + (255,))
    if CHAR_FIRST and CHID.get(n):  # v3: キャラが主(顔・番号・名前)、2 行目に戦術と合言葉
        ov.alpha_composite(face(CHID[n], 98, col), (bx + 20, by + 8))
        text(d, (bx + 130, by + 6), f"{n}P", 40, fill=col + (255,), weight="Black")
        nx = bx + 130 + d.textlength(f"{n}P", font=font(40, "Black")) + 12
        text(d, (nx, by + 10), CH[n], fit_size(d, CH[n], 36, bx + 468 - nx), weight="Black")
        ei = emoji(em, 26); ov.alpha_composite(ei, (bx + 132, by + 66 + (26 - ei.height) // 2))
        text(d, (bx + 166, by + 62), name, 26, fill=col + (255,), weight="Black")
        tx = bx + 166 + d.textlength(name, font=font(26, "Black")) + 10
        text(d, (tx, by + 66), tag, fit_size(d, tag, 21, bx + 470 - tx, "Bold"), fill=(235, 238, 245, 255), weight="Bold")
        rx = bx + 420
        if final_rank is not None:
            text(d, (rx + 116, by + 40), f"{final_rank}位", 58, fill=col + (255,), weight="Black", anchor="mm", stroke=3, sfill=(0, 0, 0, 255))
        elif out:
            text(d, (rx + 116, by + 40), "脱落", 52, fill=(200, 200, 210, 255), weight="Black", anchor="mm", stroke=3, sfill=(0, 0, 0, 255))
        elif rank:
            text(d, (rx + 116, by + 40), f"{rank}位", 58, fill=col + (255,), weight="Black", anchor="mm", stroke=3, sfill=(0, 0, 0, 255))
        text(d, (rx + 116, by + 92), f"{dist:,.0f} m", 36, weight="Black", anchor="mm", stroke=2, sfill=(0, 0, 0, 255))
        return
    text(d, (bx + 26, by + 8), f"{n}P", 44, fill=col + (255,), weight="Black")
    ei = emoji(em, 40); ov.alpha_composite(ei, (bx + 98, by + 12 + (40 - ei.height) // 2))
    text(d, (bx + 146, by + 10), name, 38, weight="Black")
    if CH.get(n):
        text(d, (bx + 28, by + 66), CH[n], 26, fill=col + (255,), weight="Black")
        text(d, (bx + 28 + d.textlength(CH[n], font=font(26, "Black")) + 14, by + 68), tag, 24, fill=(235, 238, 245, 255), weight="Bold")
    else:
        text(d, (bx + 28, by + 66), tag, 28, fill=(235, 238, 245, 255), weight="Bold")
    # 順位と距離(大きく)
    rx = bx + 420
    if final_rank is not None:
        text(d, (rx + 116, by + 40), f"{final_rank}位", 58, fill=col + (255,), weight="Black", anchor="mm", stroke=3, sfill=(0, 0, 0, 255))
    elif out:
        text(d, (rx + 116, by + 40), "脱落", 52, fill=(200, 200, 210, 255), weight="Black", anchor="mm", stroke=3, sfill=(0, 0, 0, 255))
    elif rank:
        text(d, (rx + 116, by + 40), f"{rank}位", 58, fill=col + (255,), weight="Black", anchor="mm", stroke=3, sfill=(0, 0, 0, 255))
    text(d, (rx + 116, by + 92), f"{dist:,.0f} m", 36, weight="Black", anchor="mm", stroke=2, sfill=(0, 0, 0, 255))


def draw_center(ov, elapsed, rate, limit_note=""):
    """中央: 試合の経過時間と再生の倍率(早送り中は ×N.N)"""
    d = ImageDraw.Draw(ov)
    box = (786, 506, 1134, 574)
    fast = rate > 1.001
    panel(ov, box, fill=(8, 10, 20, 205), radius=16, outline=(255, 214, 64, 255) if fast else (255, 255, 255, 120), width=3)
    text(d, (800, 540), "試合", 22, fill=(200, 205, 220, 255), anchor="lm")
    text(d, (850, 540), mmss(elapsed), 40, weight="Black", anchor="lm")
    if fast:
        text(d, (1122, 540), f"▶▶ ×{rate:.1f}", 34, fill=(255, 214, 64, 255), weight="Black", anchor="rm")
    else:
        text(d, (1122, 540), "▶ 等速", 30, fill=(235, 238, 245, 255), weight="Black", anchor="rm")


SECRET = False  # 2026-12-06 マスターの希望: 宣伝動画では死神は㊙(遊ぶ人へのサプライズ)。--secret-reaper で有効
SECRET_NAME = "？？？"
PLAIN = False  # 2026-12-06 マスター「あくまでテスト中の動画。派手な表示や演出はしない。死神だけ㊙」→ --plain: 乱入の幕・締めの一言を出さない(㊙ の判子と「？？？」の描き直しは残す)
NEWRULE = False  # EDL に死神の記録がある(新しい決まりで撮った)時 True


class Reaper:
    """EDL の死神の位置(各画面の REAPERPOS)と乱入・捕まった時刻"""
    def __init__(self, e):
        self.t_arrive = e.get("t_reaper_utc")
        self.caps = {int(n): u for n, u in (e.get("captures") or [])}
        self.tr = {int(n): v for n, v in (e.get("reaper_pos") or {}).items()}
        self.tu = {n: [r[0] for r in v] for n, v in self.tr.items()}

    def rects(self, n, u, hold=0.25):
        """utc u の時に P n の画面に映っている死神の範囲(画面の左上が原点、960×540)。近い記録が無ければ []"""
        tr, us = self.tr.get(n) or [], self.tu.get(n) or []
        i = bisect.bisect_right(us, u)
        best = None
        for j in (i - 1, i):
            if 0 <= j < len(tr) and abs(tr[j][0] - u) <= hold and (best is None or abs(tr[j][0] - u) < abs(best[0] - u)):
                best = tr[j]
        return best[1] if best else []


def draw_stamp(ov, cx, cy, r, k=1.0):
    """赤い「㊙」の判子(下の死神は塗りで隠す)"""
    lay = Image.new("RGBA", (int(r * 2.4), int(r * 2.4)), (0, 0, 0, 0)); d = ImageDraw.Draw(lay)
    c = lay.width / 2
    d.ellipse((c - r, c - r, c + r, c + r), fill=(28, 8, 14, 238), outline=(225, 32, 44, 255), width=max(4, int(r * 0.12)))
    d.ellipse((c - r * 0.78, c - r * 0.78, c + r * 0.78, c + r * 0.78), outline=(225, 32, 44, 150), width=max(2, int(r * 0.04)))
    text(d, (c, c + r * 0.04), "秘", int(r * 1.15), fill=(235, 40, 52, 255), weight="Black", anchor="mm")
    lay = lay.rotate(-12, resample=Image.BICUBIC)
    if k < 1:
        lay.putalpha(lay.getchannel("A").point(lambda v: v * k))
    ov.alpha_composite(lay, (int(cx - lay.width / 2), int(cy - lay.height / 2)))


def draw_secret_panel(ov, n, u, RP, result_shown=False, elim_panel=False, hud_shown=True):
    """各画面: 死神の絵に㊙、左上の VERSUS の欄の「REAPER m:ss / REAPER!」を「？？？」に"""
    qx, qy = QO[n]
    d = ImageDraw.Draw(ov)
    for x0, y0, x1, y1 in RP.rects(n, u):
        x0, x1 = max(0, x0), min(960, x1); y0, y1 = max(0, y0), min(540, y1)
        if x1 - x0 < 4 or y1 - y0 < 4:
            continue
        if result_shown and 160 < (x0 + x1) / 2 < 800:  # RESULT の窓の後ろ(窓に隠れている)は押さない
            continue
        if elim_panel and 270 < (x0 + x1) / 2 < 690 and 155 < (y0 + y1) / 2 < 385:  # 脱落の板の後ろ(板に隠れている)
            continue
        r = max(36, min(130, max(x1 - x0, y1 - y0) * 0.74))
        draw_stamp(ov, qx + (x0 + x1) / 2, qy + (y0 + y1) / 2, r)
    if RP.t_arrive and not result_shown and hud_shown:
        left = RP.t_arrive - u
        lab = f"{SECRET_NAME} {mmss(left + 0.999)}" if left > 0 else f"{SECRET_NAME}!"
        d.rectangle((qx + 93, qy + 144, qx + 166, qy + 162), fill=(32, 38, 56, 255))  # 「REAPER m:ss」の末尾まで(real8 で 1 文字はみ出した)
        text(d, (qx + 95, qy + 153), lab, 12, fill=(255, 120, 120, 255) if left <= 0 else (205, 210, 225, 255), weight="Bold", anchor="lm")


HUD_OFF_AFTER_END = 1.8               # 試合の終わり(RUN OVER)から左上の欄が消えるまで(real7 の映像で測った)
BANNER = (250, 116, 750, 204)          # 各画面の上の知らせ(REAPER APPROACHING / REAPER! / 実績の通知)の範囲(960×540 の中、qa2 の映像で測った)
TAG_ROWS = {1: 195, 2: 214, 3: 237, 4: 261}  # 左上の参加者の欄の各行の縦の中心(状態の札「OUT/REAPER」は x 198〜252)


def plate(ov, box, head, sub=None, head_col=(255, 110, 110, 255)):
    d = ImageDraw.Draw(ov)
    d.rounded_rectangle(box, radius=6, fill=(28, 32, 48, 250), outline=(120, 120, 140, 200), width=2)
    x0, y0, x1, y1 = box
    if sub:
        text(d, ((x0 + x1) / 2, y0 + (y1 - y0) * 0.33), head, 24, fill=head_col, weight="Black", anchor="mm")
        text(d, ((x0 + x1) / 2, y0 + (y1 - y0) * 0.74), sub, 16, fill=(255, 255, 255, 255), weight="Bold", anchor="mm")
    else:
        text(d, ((x0 + x1) / 2, (y0 + y1) / 2), head, 14, fill=head_col, weight="Black", anchor="mm")


def draw_secret_ui(ov, n, u, e, RP, res_u, hud_u=None):
    """ゲームの文字で「死神 / REAPER」が出る所を「？？？」に(各端末のログの時刻で)。res_u = その端末で RESULT の窓が出た時刻、
    hud_u = 試合の終わりの後で左上の欄(HUD)が消える時刻(real7 の映像で測った: 試合の終わり + 約 1.65 秒)"""
    hud_u = res_u if hud_u is None else min(hud_u, res_u)
    qx, qy = QO[n]
    ev = (e.get("reaper_ui") or {}).get(str(n)) or {}
    if u >= res_u:
        # RESULT の窓の上: 実績の通知は窓の一番上に出る(文字「REAPER SIGHTED」だけ描き直す。real7 で測った位置)
        sig = ev.get("sighted")
        if sig is not None and sig - 0.5 <= u <= sig + 6.0:
            d = ImageDraw.Draw(ov)
            d.rectangle((qx + 318, qy + 30, qx + 560, qy + 58), fill=(14, 19, 42, 255))
            text(d, (qx + 322, qy + 43), f"{SECRET_NAME} SIGHTED", 19, fill=(255, 255, 255, 255), weight="Bold", anchor="lm")
        return
    bx = (qx + BANNER[0], qy + BANNER[1], qx + BANNER[2], qy + BANNER[3])
    # 参加者の欄: 捕まった人の行の札「REAPER」→「OUT」と同じ見た目の「？？？」
    if u < hud_u:
        for pn, cu in RP.caps.items():
            if u >= cu:
                y = TAG_ROWS.get(pn)
                if y:
                    ImageDraw.Draw(ov).rectangle((qx + 198, qy + y - 9, qx + 252, qy + y + 9), fill=(28, 32, 48, 255))
                    text(ImageDraw.Draw(ov), (qx + 225, qy + y), SECRET_NAME, 11, fill=(255, 150, 150, 255), weight="Bold", anchor="mm")
    # 脱落の板(ゲーム): 捕まった本人の理由の行「死神に捕まり脱落   N m」(板は画面の中央、qa2 で測った位置)
    cu = RP.caps.get(n)
    if cu is not None and cu <= u < min(hud_u, (e.get("end_by_device_utc") or {}).get(str(n), 1e18)):  # 脱落の板は試合が続いている間だけ(試合が終わると消える)
        el = (e.get("elim") or {}).get(str(n))
        dist = f"   {int(el[1]):,} m" if el else ""
        d = ImageDraw.Draw(ov)
        d.rectangle((qx + 282, qy + 234, qx + 678, qy + 261), fill=(16, 20, 34, 255))
        text(d, (qx + 480, qy + 247), f"{SECRET_NAME}に捕まり脱落{dist}", 18, fill=(255, 140, 140, 255), weight="Black", anchor="mm")
    # 通知「(P#が)死神に倒されました(復活できません)」(画面の上の中央、2.5 秒)
    for pn, tu in ev.get("out_toast") or []:
        if tu - 0.4 <= u <= tu + 3.4:
            d = ImageDraw.Draw(ov)
            d.rounded_rectangle((qx + 280, qy + 94, qx + 690, qy + 142), radius=6, fill=(28, 32, 48, 252))
            who = "" if pn == n else f"P{pn}が"
            text(d, (qx + 485, qy + 118), f"{who}{SECRET_NAME}に倒されました(復活できません)", 17, fill=(255, 140, 140, 255), weight="Bold", anchor="mm")
    arr, sig = ev.get("arrive"), ev.get("sighted")
    if arr is not None and arr - 0.5 <= u <= arr + 5.5:
        plate(ov, bx, f"{SECRET_NAME}!", "何かが乱入！ 捕まったら即脱落"); return
    if sig is not None and sig - 0.5 <= u <= sig + 6.0:
        plate(ov, bx, "CHALLENGE COMPLETE", f"{SECRET_NAME} SIGHTED", head_col=(255, 214, 64, 255)); return
    for i, w in enumerate(ev.get("warn") or []):
        if w - 0.5 <= u <= w + 4.5:
            left = (60, 30, 10)[i] if i < 3 else 10
            plate(ov, bx, f"{SECRET_NAME} APPROACHING", f"{SECRET_NAME}の乱入まで {left}秒"); return


def pct(v):
    return f"{v:.1f}".rstrip("0").rstrip(".")


def draw_secret_result(ov, n, e):
    """各自の RESULT の画面(ゲーム): MILE の内訳の「REAPER BONUS」と VERSUS RESULT の一覧の「REAPER」を ？？？ に(行ごと描き直す)。
    位置は real5 の RESULT の画面で測った(960×540 の中、窓は中央で固定)"""
    qx, qy = QO[n]
    pay = {int(k): v for k, v in (e.get("pay") or {}).items()}
    nat = (e.get("nat") or {}).get(str(n)) or {}
    me = pay.get(n)
    if not pay or not me:
        return
    d = ImageDraw.Draw(ov)
    if me["pb"] > 0:  # 内訳の行(REAPER BONUS が無い人は元のまま)
        d.rectangle((qx + 206, qy + 243, qx + 754, qy + 262), fill=(14, 20, 44, 255))
        line = (f"順位ボーナス +{pct(me['rb'])}% (+{nat.get('rank_mile', 0):,})   {SECRET_NAME} BONUS +{pct(me['pb'])}% (+{nat.get('reaper_mile', 0):,})"
                f"   所持MILE {nat.get('saved', 0):,}")
        text(d, (qx + 480, qy + 252), line, 11, fill=(236, 196, 92, 255), weight="Medium", anchor="mm")
    rows = sorted(e["result_rows"], key=lambda r: r["rank"] or 99)
    if not any(pay.get(r["player"], {}).get("pb", 0) > 0 for r in rows):
        return
    d.rectangle((qx + 208, qy + 297, qx + 748, qy + 375), fill=(14, 20, 44, 255))
    for i, r in enumerate(rows):
        pn = r["player"]; pv = pay.get(pn, {})
        st = "WIN" if r["rank"] == 1 and r.get("state") != "Eliminated" else "OUT"
        s_ = f"#{r['rank']}  P{pn}   {int(r['dist']):,} m   {st}   MILE +{pct(pv.get('rb', 0) + pv.get('pb', 0))}%"
        if pv.get("pb", 0) > 0:
            s_ += f"  {SECRET_NAME}"
        mine = pn == n
        text(d, (qx + 218, qy + 307 + i * 19), s_, 12, fill=(255, 226, 120, 255) if mine else (226, 230, 240, 255), weight="Black" if mine else "Medium", anchor="lm")


def draw_arrival(ov, k, at="5:00"):
    """乱入の瞬間: 画面全体に幕「何かが来る…」(k = 0〜1 の濃さ)"""
    lay = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(lay)
    d.rectangle((0, 0, W, H), fill=(4, 0, 6, 232))
    d.rectangle((0, 430, W, 650), fill=(30, 0, 8, 240))
    d.line((0, 430, W, 430), fill=(225, 32, 44, 255), width=4); d.line((0, 650, W, 650), fill=(225, 32, 44, 255), width=4)
    text(d, (W / 2, 500), f"{at} ── 何かが来る…", 84, weight="Black", anchor="mm", stroke=6, sfill=(60, 0, 10, 255))
    text(d, (W / 2, 596), "捕まったら、即脱落", 44, fill=(255, 190, 190, 255), weight="Black", anchor="mm", stroke=4, sfill=(0, 0, 0, 255))
    draw_stamp(lay, W / 2 + 470, 420, 70)
    if k < 1:
        lay.putalpha(lay.getchannel("A").point(lambda v: v * k))
    ov.alpha_composite(lay)


def draw_outro_line(ov, k):
    """最後の表の下: 正体はゲームで"""
    lay = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(lay)
    text(d, (W / 2, 1000), f"試合の途中に来た「{SECRET_NAME}」の正体は、ゲームで確かめて！", 40, fill=(255, 214, 64, 255), weight="Black", anchor="mm", stroke=4, sfill=(0, 0, 0, 255))
    if k < 1:
        lay.putalpha(lay.getchannel("A").point(lambda v: v * k))
    ov.alpha_composite(lay)


def draw_note(ov):
    d = ImageDraw.Draw(ov)
    s = "※ 開発用の自動操作によるテストプレイ(実際の1試合・4人同時録画)"
    f = font(17, "Medium"); tw = d.textlength(s, font=f)
    x0 = (W - tw) / 2 - 10
    panel(ov, (x0, 1050, x0 + tw + 20, 1076), fill=(0, 0, 0, 150), radius=8)
    d.text((W / 2, 1063), s, font=f, fill=(225, 228, 236, 255), anchor="mm")


def draw_title(ov, t, dur, logo):
    """タイトル(試合前の画面を暗くした上に): 題名と 4 人の戦術の紹介。勝者は出さない"""
    d = ImageDraw.Draw(ov)
    a = min(1.0, t / 0.35)
    d.rectangle((0, 0, W, H), fill=(6, 8, 16, int(200 * a)))
    for n in (1, 2, 3, 4):
        k = max(0.0, min(1.0, (t - 0.25 - 0.22 * (n - 1)) / 0.3))
        if k <= 0: continue
        name, col, em, tag = P[n]
        qx, qy = QO[n]
        cx, cy = qx + 480, qy + (200 if n <= 2 else 360)
        al = int(255 * k)
        lay = Image.new("RGBA", (W, H), (0, 0, 0, 0)); ld = ImageDraw.Draw(lay)
        ld.rectangle((qx + 2, qy + 2, qx + 957, qy + 537), outline=col + (255,), width=6)
        if CHAR_FIRST and CHID.get(n):  # v3: キャラのカードの絵+番号・名前、下に戦術と合言葉
            top = qy + (30 if n <= 2 else 124)  # 下の段は中央の題名の帯と説明の行(y 470〜656)を避ける
            art = card_art(CHID[n], 390); ax = qx + 60 + (293 - art.width) // 2  # カードの幅の差は中央寄せ、文字の位置は 4 人そろえる
            ld.rounded_rectangle((ax - 6, top - 6, ax + art.width + 6, top + 396), radius=12, fill=col + (255,))
            lay.alpha_composite(art, (ax, top))
            top -= 15
            tx = qx + 400
            ld.rounded_rectangle((tx - 20, top + 60, qx + 930, top + 360), radius=20, fill=(10, 12, 24, 220), outline=col + (255,), width=4)
            text(ld, (tx, top + 76), f"{n}P", 64, fill=col + (255,), weight="Black")
            nm = CH[n]
            text(ld, (tx, top + 160), nm, fit_size(ld, nm, 58, qx + 910 - tx), weight="Black")
            ei = emoji(em, 48); lay.alpha_composite(ei, (tx, top + 248))
            text(ld, (tx + 62, top + 244), name, 46, fill=col + (255,), weight="Black")
            text(ld, (tx, top + 306), tag, fit_size(ld, tag, 34, qx + 910 - tx, "Bold"), fill=(240, 242, 248, 255), weight="Bold")
            if k < 1:
                lay.putalpha(lay.getchannel("A").point(lambda v: v * k))
            ov.alpha_composite(lay)
            continue
        ld.rounded_rectangle((cx - 330, cy - 92, cx + 330, cy + 92), radius=20, fill=(10, 12, 24, 215), outline=col + (255,), width=4)
        ei = emoji(em, 74); lay.alpha_composite(ei, (cx - 300, cy - 70))
        text(ld, (cx - 200, cy - 78), f"{n}P", 52, fill=col + (255,), weight="Black")
        text(ld, (cx - 112, cy - 74), name, 52, weight="Black")
        if CH.get(n):
            text(ld, (cx - 200, cy - 6), CH[n], 34, fill=col + (255,), weight="Black")
            text(ld, (cx - 200, cy + 38), tag, 36, fill=(240, 242, 248, 255), weight="Bold")
        else:
            text(ld, (cx - 200, cy + 14), tag, 40, fill=(240, 242, 248, 255), weight="Bold")
        if k < 1:
            lay.putalpha(lay.getchannel("A").point(lambda v: v * k))
        ov.alpha_composite(lay)
    k = max(0.0, min(1.0, (t - 1.25) / 0.35))
    if k > 0:
        lay = Image.new("RGBA", (W, H), (0, 0, 0, 0)); ld = ImageDraw.Draw(lay)
        ld.rectangle((0, 470, W, 610), fill=(0, 0, 0, 215))
        ld.line((0, 470, W, 470), fill=(255, 214, 64, 255), width=4); ld.line((0, 610, W, 610), fill=(255, 214, 64, 255), width=4)
        s = 0.85 + 0.15 * k
        text(ld, (W / 2, 540), TITLE, int(86 * s), weight="Black", anchor="mm", stroke=6, sfill=(10, 10, 30, 255))
        if k < 1:
            lay.putalpha(lay.getchannel("A").point(lambda v: v * k))
        ov.alpha_composite(lay)
    # 4 人対戦の説明(小さく)
    if t > 1.6:
        sub = ("One More Mile  VERSUS 4人対戦  ── キャラも戦術も4人それぞれ(カードは全員 Lv9・12枚)" if CH else
               "One More Mile  VERSUS 4人対戦  ── 同じキャラ・同じ条件、デッキ12枚の戦術だけが違う")
        text(d, (W / 2, 640), sub, 28, fill=(230, 232, 240, 255), anchor="mm", stroke=3, sfill=(0, 0, 0, 255))


def draw_result_table(ov, e, k):
    """最後: 公式の RESULT の順位と距離(ゲームの RESULT の値そのもの)"""
    lay = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(lay)
    d.rectangle((0, 0, W, H), fill=(4, 6, 14, 190))
    text(d, (W / 2, 190), "公式 RESULT", 46, fill=(255, 214, 64, 255), weight="Black", anchor="mm", stroke=4, sfill=(0, 0, 0, 255))
    y = 270
    for r in e["result_rows"]:
        n = r["player"]; name, col, em, tag = P[n]
        big = r["rank"] == 1
        h = 150 if big else 118
        d.rounded_rectangle((340, y, 1580, y + h - 14), radius=18, fill=(14, 16, 30, 235), outline=col + (255,), width=5 if big else 3)
        text(d, (380, y + (h - 14) / 2), f"{r['rank']}位", 76 if big else 56, fill=(255, 214, 64, 255) if big else (235, 238, 245, 255), weight="Black", anchor="lm")
        text(d, (590, y + (h - 14) / 2), f"{n}P", 56 if big else 44, fill=col + (255,), weight="Black", anchor="lm")
        ei = emoji(P[n][2], 60 if big else 46); lay.alpha_composite(ei, (700, int(y + (h - 14) / 2 - ei.height / 2)))
        if CHAR_FIRST and CHID.get(n):  # v3: キャラ名が主、下に戦術
            fs = 50 if big else 40
            text(d, (780, y + (h - 14) / 2 - (14 if big else 10)), CH[n], fit_size(d, CH[n], fs, 300), weight="Black", anchor="lm")
            text(d, (782, y + (h - 14) / 2 + (34 if big else 26)), name, 26 if big else 22, fill=col + (255,), weight="Black", anchor="lm")
        elif CH.get(n):
            text(d, (780, y + (h - 14) / 2 - (14 if big else 10)), name, 50 if big else 40, weight="Black", anchor="lm")
            text(d, (782, y + (h - 14) / 2 + (34 if big else 26)), CH[n], 26 if big else 22, fill=col + (255,), weight="Black", anchor="lm")
        else:
            text(d, (780, y + (h - 14) / 2), name, 56 if big else 44, weight="Black", anchor="lm")
        if r.get("state") == "Eliminated":
            caught = any(int(c[0]) == n for c in (e.get("captures") or []))
            lab = (f"{SECRET_NAME if SECRET else '死神'}に捕まり脱落" if caught else "脱落")
            text(d, (1100, y + (h - 14) / 2), lab, 24 if caught else 30, fill=(255, 160, 160, 255) if caught else (205, 205, 215, 255), weight="Bold", anchor="lm")
        elif r["rank"] == 1 and "LAST PLAYER" in e.get("end_reason", ""):
            text(d, (1110, y + (h - 14) / 2), "WIN!", 44, fill=(255, 214, 64, 255), weight="Black", anchor="lm")
        text(d, (1550, y + (h - 14) / 2), f"{r['dist']:,.1f} m", 56 if big else 44, weight="Black", anchor="rm")
        y += h
    er = e.get("end_reason", "")
    reason = "時間切れ(TIME UP)" if "TIME UP" in er else ("最後の1人が勝利" if "LAST PLAYER" in er else "全員の脱落で決着")
    text(d, (W / 2, y + 40), f"試合時間 {mmss(e['match_sec'])} ・ {reason} ・ 距離はゲームの RESULT の値", 30, fill=(220, 224, 234, 255), anchor="mm")
    if k < 1:
        lay.putalpha(lay.getchannel("A").point(lambda v: v * k))
    ov.alpha_composite(lay)


def timeline(e):
    """出力の秒 → (区切り, 映像の秒, 倍率)。タイトルの間は None"""
    segs, t = [], e["title_sec"]
    for s in e["segments"]:
        dur = (s["src"][1] - s["src"][0]) / s["rate"]
        segs.append((t, t + dur, s)); t += dur
    return segs, t


def main():
    edl_path, out = sys.argv[1], sys.argv[2]
    preview = float(sys.argv[sys.argv.index("--preview") + 1]) if "--preview" in sys.argv else None
    t_from = float(sys.argv[sys.argv.index("--from") + 1]) if "--from" in sys.argv else 0.0
    e = json.load(open(edl_path, encoding="utf-8"))
    D = Data(e)
    global SECRET, NEWRULE
    SECRET = "--secret-reaper" in sys.argv
    global PLAIN
    PLAIN = "--plain" in sys.argv
    NEWRULE = "reaper_ui" in e
    RP = Reaper(e)
    caught_u = {n: u for n, u in RP.caps.items()}
    chars = {int(k): v for k, v in (e.get("chars") or {}).items()}
    if len(set(chars.values())) > 1:  # 4 人のキャラが違う時だけ名前を出す
        CH.update({k: CHAR_NAME.get(v, v.upper()) for k, v in chars.items()})
    global CHAR_FIRST
    builds = {int(k): v for k, v in (e.get("builds") or {}).items()}
    if builds and all(b in TACTIC for b in builds.values()) and "--v2-labels" not in sys.argv:  # v3: 戦術はデッキから、表示はキャラが主
        P.update({k: TACTIC[b] for k, b in builds.items()})
        CHID.update(chars); CHAR_FIRST = bool(CH) and all(os.path.exists(os.path.join(CARDDIR, f"{c}_card.png")) for c in chars.values())
    segs, total = timeline(e)
    rec0, t_run, t_end, t_res = e["rec0_utc"], e["t_running_utc"], e["t_end_utc"], e["t_result_all_utc"]
    elim_u = {n: v[0] for n, v in D.elim.items()}
    res_dev = {int(n): v for n, v in e["result_by_device_utc"].items()}  # 各端末で RESULT の画面が出た時刻
    end_dev = {int(n): v for n, v in (e.get("end_by_device_utc") or {}).items() if v}  # 各端末の試合の終わり(RESULT の窓が出る)
    logo = None
    video = os.path.join(e["run"], e["video"])
    fin = segs[-1]
    table_from = fin[1] - 4.0  # 最後の 4 秒に公式 RESULT の表
    # 映像: 区切りごとに切り出して倍率をかけ、60fps にそろえてつなぐ → 先頭にタイトルの分(最初のコマを止めて)を足す
    fc = []
    n = len(e["segments"])
    fc.append(f"[0:v]split={n}" + "".join(f"[v{i}]" for i in range(n)))
    for i, s in enumerate(e["segments"]):
        a, b = s["src"]; r = s["rate"]
        fc.append(f"[v{i}]trim=start={a:.3f}:end={b:.3f},setpts=(PTS-STARTPTS)/{r},fps=60[s{i}]")
    fc.append("".join(f"[s{i}]" for i in range(n)) + f"concat=n={n}:v=1:a=0,tpad=start_duration={e['title_sec']}:start_mode=clone[base]")
    fc.append(f"[base][1:v]overlay=0:0:eof_action=pass:format=auto,format=yuv420p[vout]")
    def make_overlay(t):
        """出力の t 秒の重ねる絵(RGBA)と、その時の映像の秒"""
        v = None
        ov = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        if t < e["title_sec"]:
            draw_title(ov, t, e["title_sec"], logo)
        else:
            seg = next(sg for sg in segs if sg[0] <= t < sg[1]) if t < total else fin
            v = seg[2]["src"][0] + (t - seg[0]) * seg[2]["rate"]
            u = rec0 + v
            elapsed = min(max(0.0, u - t_run), e["match_sec"])
            ended = u >= t_end
            for n in (1, 2, 3, 4):
                if SECRET:
                    win_u = res_dev[n]  # RESULT の窓が出た時刻(real7 の映像で確かめた: 各自の NATRESULT と同じ)
                    hud_u = (end_dev.get(n) or win_u) + HUD_OFF_AFTER_END
                    out_now = n in elim_u and u >= elim_u[n]
                    draw_secret_panel(ov, n, u, RP, result_shown=u >= win_u, elim_panel=out_now and u < min(win_u, end_dev.get(n) or win_u), hud_shown=u < hud_u)
                    draw_secret_ui(ov, n, u, e, RP, win_u, hud_u)
                    if u >= win_u:
                        draw_secret_result(ov, n, e)
                dist, rank, st = D.at(n, u)
                if u < t_run: dist, rank = 0.0, None  # 開始前は順位なし
                out_ = n in elim_u and u >= elim_u[n]
                if out_: dist = D.elim[n][1]
                fr = D.vs[n]["rank"] if u >= t_res else None
                if ended: dist = D.vs[n]["dist"] if u >= t_res else dist
                draw_quad_label(ov, n, dist, rank, out_, fr, shade=u < res_dev[n], caught=n in caught_u and u >= caught_u[n])
            draw_center(ov, elapsed, seg[2]["rate"])
            if SECRET and not PLAIN and RP.t_arrive and RP.t_arrive - 0.3 <= u <= RP.t_arrive + 3.4:  # 乱入の瞬間は幕(ゲームの「REAPER!」の知らせも隠れる)
                draw_arrival(ov, min(1.0, (u - RP.t_arrive + 0.3) / 0.25, (RP.t_arrive + 3.4 - u) / 0.4), mmss(RP.t_arrive - t_run + 0.5))
            if t >= table_from:
                draw_result_table(ov, e, min(1.0, (t - table_from) / 0.4))
                if SECRET and not PLAIN:
                    draw_outro_line(ov, min(1.0, (t - table_from - 0.6) / 0.4)) if t >= table_from + 0.6 else None
        draw_note(ov)
        return ov, v

    if "--still" in sys.argv:  # 確認用: 出力の t 秒の 1 コマを、元の映像のコマに重ねて PNG に
        k = sys.argv.index("--still"); ts, png = float(sys.argv[k + 1]), sys.argv[k + 2]
        ov, v = make_overlay(ts)
        fr = subprocess.run(["ffmpeg", "-v", "error", "-ss", f"{(v if v is not None else 0):.3f}", "-i", video, "-frames:v", "1", "-f", "rawvideo", "-pix_fmt", "rgba", "-"], capture_output=True).stdout
        im = Image.frombytes("RGBA", (W, H), fr); im.alpha_composite(ov); im.convert("RGB").save(png); print("still", ts, "src", v, "->", png); return

    t_last = total if preview is None else min(total, t_from + preview)
    cmd = ["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-i", video,
           "-f", "rawvideo", "-pix_fmt", "rgba", "-s", f"{W}x{H}", "-framerate", str(OFPS), "-i", "-",
           "-filter_complex", ";".join(fc), "-map", "[vout]", "-ss", f"{t_from:.3f}", "-t", f"{t_last - t_from:.3f}",
           # X の上限(512MB・2:20)に収まるよう平均 24Mbps(2:12 で約 400MB)
           "-c:v", "libx264", "-preset", "medium", "-b:v", "24M", "-maxrate", "30M", "-bufsize", "48M", "-r", "60", "-pix_fmt", "yuv420p", out]
    ff = subprocess.Popen(cmd, stdin=subprocess.PIPE)
    nfr = int(round(t_last * OFPS))
    last_key, last_bytes = None, None
    for i in range(nfr):
        t = i / OFPS
        if t + 1.0 / OFPS < t_from:
            ff.stdin.write(b"\0" * (W * H * 4)) if last_bytes is None else ff.stdin.write(last_bytes); continue
        ov, _ = make_overlay(t)
        b = ov.tobytes(); last_bytes = b
        ff.stdin.write(b)
        if i % 300 == 0:
            print(f"  overlay {t:.1f}/{t_last:.1f}s", flush=True)
    ff.stdin.close(); ff.wait()
    print("video done:", out, "total", round(total, 2), "s")


if __name__ == "__main__":
    main()
