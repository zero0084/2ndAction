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


def draw_quad_label(ov, n, dist, rank, out, final_rank=None, shade=True):
    """各自の画面の左下: 番号・戦術・合言葉 + 大きく順位と距離(実測)。脱落は画面を暗くして「脱落」"""
    name, col, em, tag = P[n]
    qx, qy = QO[n]
    d = ImageDraw.Draw(ov)
    # 番号の色の枠(誰の画面か一目で)
    d.rectangle((qx + 2, qy + 2, qx + 957, qy + 537), outline=col + (255,), width=5)
    if out and shade:  # RESULT の画面が出たら幕は外す(ゲームの RESULT を見せる)
        d.rectangle((qx + 7, qy + 7, qx + 952, qy + 532), fill=(10, 10, 14, 150))
        text(d, (qx + 480, qy + 230), "脱落", 104, fill=(255, 255, 255, 240), weight="Black", anchor="mm", stroke=6, sfill=(150, 20, 30, 255))
        text(d, (qx + 480, qy + 312), "ELIMINATED", 34, fill=(255, 220, 220, 235), weight="Bold", anchor="mm", stroke=3, sfill=(40, 0, 0, 255))
    # ラベル(左下)
    bx = qx + (16 if n in (1, 3) else 190)
    by = qy + 412
    panel(ov, (bx, by, bx + 668, by + 114))
    d.rounded_rectangle((bx, by, bx + 12, by + 114), radius=6, fill=col + (255,))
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
        if CH.get(n):
            text(d, (780, y + (h - 14) / 2 - (14 if big else 10)), name, 50 if big else 40, weight="Black", anchor="lm")
            text(d, (782, y + (h - 14) / 2 + (34 if big else 26)), CH[n], 26 if big else 22, fill=col + (255,), weight="Black", anchor="lm")
        else:
            text(d, (780, y + (h - 14) / 2), name, 56 if big else 44, weight="Black", anchor="lm")
        if r.get("state") == "Eliminated":
            text(d, (1150, y + (h - 14) / 2), "脱落", 34, fill=(205, 205, 215, 255), weight="Bold", anchor="lm")
        text(d, (1550, y + (h - 14) / 2), f"{r['dist']:,.1f} m", 56 if big else 44, weight="Black", anchor="rm")
        y += h
    reason = "時間切れ(TIME UP)" if "TIME UP" in e.get("end_reason", "") else "全員の脱落で決着"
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
    chars = {int(k): v for k, v in (e.get("chars") or {}).items()}
    if len(set(chars.values())) > 1:  # 4 人のキャラが違う時だけ名前を出す
        CH.update({k: CHAR_NAME.get(v, v.upper()) for k, v in chars.items()})
    segs, total = timeline(e)
    rec0, t_run, t_end, t_res = e["rec0_utc"], e["t_running_utc"], e["t_end_utc"], e["t_result_all_utc"]
    elim_u = {n: v[0] for n, v in D.elim.items()}
    res_dev = {int(n): v for n, v in e["result_by_device_utc"].items()}  # 各端末で RESULT の画面が出た時刻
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
                dist, rank, st = D.at(n, u)
                if u < t_run: dist, rank = 0.0, None  # 開始前は順位なし
                out_ = n in elim_u and u >= elim_u[n]
                if out_: dist = D.elim[n][1]
                fr = D.vs[n]["rank"] if u >= t_res else None
                if ended: dist = D.vs[n]["dist"] if u >= t_res else dist
                draw_quad_label(ov, n, dist, rank, out_, fr, shade=u < res_dev[n])
            draw_center(ov, elapsed, seg[2]["rate"])
            if t >= table_from:
                draw_result_table(ov, e, min(1.0, (t - table_from) / 0.4))
        draw_note(ov)
        b = ov.tobytes(); last_bytes = b
        ff.stdin.write(b)
        if i % 300 == 0:
            print(f"  overlay {t:.1f}/{t_last:.1f}s", flush=True)
    ff.stdin.close(); ff.wait()
    print("video done:", out, "total", round(total, 2), "s")


if __name__ == "__main__":
    main()
