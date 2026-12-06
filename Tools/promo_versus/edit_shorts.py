# 2026-12-06 YouTube Shorts 版(縦 1080×1920・60fps)「4人VERSUS！ 勝つのは誰だ！？」
#   python edit_shorts.py <edl.json> <出力.mp4> [--preview 秒] [--from 秒] [--still 秒 png] [--hold 秒] [--reveal-name] [--cause N=理由]
# ・横画面版(edit.py)と同じ試合・同じ区切り(start ×1 → middle ×5 → finale ×1)。ダイジェストにせず時間は飛ばさない
# ・映像: 撮影の 1 本の録画(quad_raw.mkv、4 人の画面が同じ時計で 2x2)から、各画面のキャラと敵が映る高さ(元の y 88〜355)だけを切り出し、
#   上から 1P〜4P の帯(1080×300)に並べる → 4 人は同じ録画のコマなので完全に同期
# ・各帯の左上: ゲームの左上の欄(VERSUS の表・距離)の上に、番号・キャラ・戦術・順位・距離の札をかぶせる(ゲームの「REAPER」の文字もここで隠れる)
# ・死神は横画面版と同じく㊙(判子「秘」・「？？？」)。狙われている帯には「？？？が追跡中」(HOST のログの実際の狙い先 [NET][TARGET] から)
# ・最後: 2P の画面(ゲームの公式 RESULT)を大きく + 公式の順位表 + 「最後まで生き残ったプレイヤーが勝利！」
# ・Shorts の画面の操作ボタン(右下)・タイトル(下)と重ならないよう、文字はすべて x 36〜930・y 110〜1500 に置く
import json, os, re, subprocess, sys
from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import edit as E  # 横画面版の部品(フォント・顔・判子・「？？？」の描き直し・EDL の読み方)を使う

W, H, OFPS = 1080, 1920, 30
CY0, CH = 88, 267                      # 元の各画面(960×540)から切り出す高さ(キャラ・敵・地面が入る範囲。real9 の 4 人×24 場面で確かめた)
BW, BH = 1080, 300                     # 帯の大きさ(×1.125)
SC = BW / 960
BAND_Y = {1: 270, 2: 580, 3: 890, 4: 1200}  # 帯の上端(下端 1500 = Shorts のタイトルの重なる範囲より上)
QSRC = {1: (0, 0), 2: (960, 0), 3: (0, 540), 4: (960, 540)}
BOX_W, BOX_H = 320, 156                # 左上の札(3 行)
VEIL_B = 232                           # 札の下の幕の下端(ゲームの左上の欄 x 18〜252・y 〜290 を隠す。死神の判子はこの幕の上に出す)
CHIP_Y = 238                           # 「追跡中」「脱落」などの札の高さ(帯の中)
RES_Y = 262                            # 最後: 2P の画面(1080×608)を置く高さ
TITLE = "4人VERSUS！ 勝つのは誰だ！？"
NOTE = "開発中のテストプレイ(自動操作・実際の1試合を4画面同時録画)"
TEXT_R = 930                           # 文字の右端(右下の操作ボタンを避ける)
HOLD = 2.5                             # 最後の画面を止めて見せる秒数


def reaper_targets(run):
    """HOST のログから死神の狙い先の切り替え [(utc, 番号 or None)](各行の直前の utc= の時刻)"""
    out, last = [], None
    for line in open(os.path.join(run, "p1_host.log"), encoding="utf-8", errors="replace"):
        m = re.search(r"utc=(\d\d):(\d\d):(\d\d\.\d+)", line)
        if m:
            last = int(m.group(1)) * 3600 + int(m.group(2)) * 60 + float(m.group(3))
        m2 = re.search(r"\[NET\]\[TARGET\] BOSS id=\d+ type=Reaper\w* Target \S+ -> (P(\d)|none)", line)
        if m2 and last is not None:
            out.append((last, int(m2.group(2)) if m2.group(2) else None))
    return out


def chip(ov, xy, s, size, fg, bg, pad=10, anchor_left=True, outline=None):
    d = ImageDraw.Draw(ov)
    f = E.font(size, "Black"); tw = d.textlength(s, font=f)
    x, y = xy
    if not anchor_left:
        x -= tw + pad * 2
    d.rounded_rectangle((x, y, x + tw + pad * 2, y + size + pad), radius=(size + pad) // 3, fill=bg, outline=outline, width=3 if outline else 0)
    d.text((x + pad, y + pad / 2 - size * 0.06), s, font=f, fill=fg)
    return x + tw + pad * 2


def label_box(ov, n, y0, dist, rank, out, final_rank, status, started):
    """帯の左上の札(3 行): 顔・順位・距離 / 番号・キャラ名 / 戦術。下はゲームの欄を隠す幕(死神の判子が出る所)"""
    name, col, em, tag = E.P[n]
    veil = Image.new("RGBA", (BOX_W, VEIL_B), (0, 0, 0, 0))
    ImageDraw.Draw(veil).rounded_rectangle((0, 0, BOX_W - 1, VEIL_B - 1), radius=14, fill=(10, 12, 24, 234))
    ov.alpha_composite(veil, (0, y0))
    lay = Image.new("RGBA", (BOX_W, BOX_H), (0, 0, 0, 0)); d = ImageDraw.Draw(lay)
    d.rounded_rectangle((0, 0, BOX_W - 1, BOX_H - 1), radius=14, fill=(10, 12, 24, 252), outline=col + (255,), width=3)
    d.rectangle((0, 0, 8, BOX_H - 1), fill=col + (255,))
    lay.alpha_composite(E.face(E.CHID[n], 56, col), (16, 6))
    if started:
        if out:
            E.text(d, (82, 34), f"{final_rank}位" if final_rank else "脱落", 46, fill=(170, 172, 182, 255), weight="Black", anchor="lm")
        elif rank:
            E.text(d, (82, 34), f"{rank}位", 50, fill=(255, 214, 64, 255) if rank == 1 else (255, 255, 255, 255), weight="Black", anchor="lm", stroke=2, sfill=(0, 0, 0, 255))
    E.text(d, (BOX_W - 12, 36), f"{int(dist):,} m", 30, fill=(200, 200, 210, 255) if out else (255, 255, 255, 255), weight="Black", anchor="rm")
    E.text(d, (16, 66), f"{n}P", 34, fill=col + (255,), weight="Black")
    nx = 16 + d.textlength(f"{n}P", font=E.font(34, "Black")) + 10
    nm = E.CH[n]
    E.text(d, (nx, 68), nm, E.fit_size(d, nm, 32, BOX_W - 12 - nx), weight="Black")
    ei = E.emoji(em, 28); lay.alpha_composite(ei, (16, 114 + (28 - ei.height) // 2))
    E.text(d, (52, 108), name, 30, fill=col + (255,), weight="Black")
    ov.alpha_composite(lay, (0, y0))


def intro_card(ov, n, y0, k):
    """試合開始前(カウントダウンの間)だけ: 帯の中にキャラのカードの絵と名前・戦術を大きく"""
    name, col, em, tag = E.P[n]
    lay = Image.new("RGBA", (BW, BH), (0, 0, 0, 0)); d = ImageDraw.Draw(lay)
    d.rounded_rectangle((316, 8, 926, BH - 8), radius=18, fill=(10, 12, 24, 238), outline=col + (255,), width=4)
    art = E.card_art(E.CHID[n], 268)
    lay.alpha_composite(art, (330, 16))
    tx = 330 + art.width + 22
    E.text(d, (tx, 18), f"{n}P", 52, fill=col + (255,), weight="Black")
    E.text(d, (tx, 82), E.CH[n], E.fit_size(d, E.CH[n], 50, 910 - tx), weight="Black")
    ei = E.emoji(em, 44); lay.alpha_composite(ei, (tx, 156 + (44 - ei.height) // 2))
    E.text(d, (tx + 54, 150), name, 44, fill=col + (255,), weight="Black")
    E.text(d, (tx, 216), tag, E.fit_size(d, tag, 30, 910 - tx, "Bold"), fill=(240, 242, 248, 255), weight="Bold")
    if k < 1:
        lay.putalpha(lay.getchannel("A").point(lambda v: v * k))
    ov.alpha_composite(lay, (0, y0))


def header(ov, elapsed, rate, started, left_reaper, ended):
    d = ImageDraw.Draw(ov)
    E.text(d, (W / 2, 140), TITLE, E.fit_size(d, TITLE, 62, 1000), weight="Black", anchor="mm", stroke=5, sfill=(10, 10, 30, 255))
    E.text(d, (W / 2, 188), NOTE, 22, fill=(205, 210, 222, 255), weight="Medium", anchor="mm", stroke=2, sfill=(0, 0, 0, 255))
    fast = rate > 1.001
    E.panel(ov, (150, 208, TEXT_R - 10, 260), fill=(8, 10, 20, 220), radius=14, outline=(255, 214, 64, 255) if fast else (255, 255, 255, 110), width=3)
    E.text(d, (170, 234), "試合", 24, fill=(200, 205, 220, 255), anchor="lm")
    E.text(d, (228, 234), E.mmss(elapsed) if started else "0:00", 38, weight="Black", anchor="lm")
    if ended:
        E.text(d, (380, 234), "決着", 30, fill=(255, 214, 64, 255), weight="Black", anchor="lm")
    elif not started:  # 2026-12-06 エステルの案: 冒頭に勝利条件(カウントダウンの間)
        E.text(d, (365, 234), "4人で走り、最後に生き残るのは1人。", E.fit_size(d, "4人で走り、最後に生き残るのは1人。", 30, TEXT_R - 30 - 365), fill=(255, 226, 120, 255), weight="Black", anchor="lm")
    elif fast:
        E.text(d, (380, 234), f"▶▶ 早送り ×{rate:.0f}", 30, fill=(255, 214, 64, 255), weight="Black", anchor="lm")
    else:
        E.text(d, (380, 234), "▶ 等速", 30, fill=(235, 238, 245, 255), weight="Black", anchor="lm")
    if left_reaper is not None and not ended:
        if left_reaper > 0:
            E.text(d, (TEXT_R - 26, 234), f"{E.SECRET_NAME} 乱入まで {E.mmss(left_reaper + 0.999)}", 28, fill=(255, 150, 150, 255), weight="Black", anchor="rm")
        else:
            E.text(d, (TEXT_R - 26, 234), f"{E.SECRET_NAME} 乱入中", 28, fill=(255, 110, 110, 255), weight="Black", anchor="rm")


def arrival_banner(ov, k, who):
    """死神の乱入: 上の見出しの上に「最後尾に？？？が迫る！」(約 4 秒)"""
    lay = Image.new("RGBA", (W, 270), (0, 0, 0, 0)); d = ImageDraw.Draw(lay)
    d.rectangle((0, 100, W, 266), fill=(24, 0, 8, 245))
    d.line((0, 100, W, 100), fill=(225, 32, 44, 255), width=4); d.line((0, 266, W, 266), fill=(225, 32, 44, 255), width=4)
    s = f"最後尾に{who}が迫る！"
    E.text(d, (W / 2 - 40, 150), s, E.fit_size(d, s, 66, 760), weight="Black", anchor="mm", stroke=5, sfill=(60, 0, 10, 255))
    # 2026-12-06 エステルの案: 補足を短く + カード選択中の保護(追跡が一時的に最後尾以外へ移る理由)
    E.text(d, (W / 2 - 40, 211), "最後尾から狙われる ── 捕まると即脱落！", 30, fill=(255, 200, 200, 255), weight="Black", anchor="mm", stroke=3, sfill=(0, 0, 0, 255))
    E.text(d, (W / 2 - 40, 247), "※カード選択中は保護されます", 22, fill=(225, 225, 235, 255), weight="Bold", anchor="mm", stroke=2, sfill=(0, 0, 0, 255))
    E.draw_stamp(lay, 930, 182, 52)
    if k < 1:
        lay.putalpha(lay.getchannel("A").point(lambda v: v * k))
    ov.alpha_composite(lay)


def result_screen(ov, e, k_win, k_tab, k_note, cause):
    d = ImageDraw.Draw(ov)
    E.text(d, (W / 2, 140), "結果発表 ── 公式 RESULT", 58, fill=(255, 214, 64, 255), weight="Black", anchor="mm", stroke=5, sfill=(10, 10, 30, 255))
    E.text(d, (W / 2, 196), "勝者のゲーム画面(2P)と全員の順位", 24, fill=(215, 220, 232, 255), weight="Bold", anchor="mm", stroke=2, sfill=(0, 0, 0, 255))
    rows = sorted(e["result_rows"], key=lambda r: r["rank"])
    win = next((r for r in rows if r["rank"] == 1 and r.get("state") != "Eliminated"), None)
    if win:
        wn = win["player"]; name, col, em, tag = E.P[wn]
        d.rectangle((0, RES_Y - 6, W - 1, RES_Y + 608 + 5), outline=(255, 214, 64, 255), width=6)
        if k_win > 0:
            lay = Image.new("RGBA", (W, 110), (0, 0, 0, 0)); ld = ImageDraw.Draw(lay)
            ld.rounded_rectangle((36, 8, TEXT_R, 100), radius=20, fill=(40, 30, 6, 245), outline=(255, 214, 64, 255), width=5)
            ei = E.emoji("🏆", 62); lay.alpha_composite(ei, (60, 54 - ei.height // 2))
            s = f"WIN!  {wn}P {E.CH[wn]}"
            E.text(ld, (140, 54), s, E.fit_size(ld, s, 56, TEXT_R - 160), fill=(255, 226, 120, 255), weight="Black", anchor="lm", stroke=3, sfill=(0, 0, 0, 255))
            if k_win < 1:
                lay.putalpha(lay.getchannel("A").point(lambda v: v * k_win))
            ov.alpha_composite(lay, (0, RES_Y + 608 + 4))
    if k_tab > 0:
        lay = Image.new("RGBA", (W, 430), (0, 0, 0, 0)); ld = ImageDraw.Draw(lay)
        for i, r in enumerate(rows):
            n = r["player"]; name, col, em, tag = E.P[n]
            y = 6 + i * 104; big = r["rank"] == 1
            ld.rounded_rectangle((36, y, TEXT_R, y + 96), radius=16, fill=(30, 26, 10, 240) if big else (14, 16, 30, 235),
                                 outline=(255, 214, 64, 255) if big else col + (255,), width=5 if big else 3)
            E.text(ld, (56, y + 48), f"{r['rank']}位", 50, fill=(255, 214, 64, 255) if big else (235, 238, 245, 255), weight="Black", anchor="lm")
            lay.alpha_composite(E.face(E.CHID[n], 74, col), (172, y + 11))
            E.text(ld, (262, y + 8), f"{n}P", 34, fill=col + (255,), weight="Black")
            nx = 262 + ld.textlength(f"{n}P", font=E.font(34, "Black")) + 10
            E.text(ld, (nx, y + 8), E.CH[n], E.fit_size(ld, E.CH[n], 34, 640 - nx), weight="Black")
            ei = E.emoji(em, 26); lay.alpha_composite(ei, (264, y + 58 + (26 - ei.height) // 2))
            E.text(ld, (298, y + 54), name, 26, fill=col + (255,), weight="Black")
            E.text(ld, (TEXT_R - 18, y + 8), f"{r['dist']:,.1f} m", 36, weight="Black", anchor="ra")
            if r.get("state") == "Eliminated":
                caught = any(int(c[0]) == n for c in (e.get("captures") or []))
                lab = f"{E.SECRET_NAME}に捕まり脱落" if caught else (f"{cause[n]}で脱落" if n in cause else "脱落")
                E.text(ld, (TEXT_R - 18, y + 56), lab, 24, fill=(255, 160, 160, 255) if caught else (210, 210, 220, 255), weight="Black", anchor="ra")
            else:
                E.text(ld, (TEXT_R - 18, y + 52), "最後まで生存", 26, fill=(255, 214, 64, 255), weight="Black", anchor="ra")
        if k_tab < 1:
            lay.putalpha(lay.getchannel("A").point(lambda v: v * k_tab))
        ov.alpha_composite(lay, (0, 988))
    if k_note > 0:
        lay = Image.new("RGBA", (W, 92), (0, 0, 0, 0)); ld = ImageDraw.Draw(lay)
        E.text(ld, ((36 + TEXT_R) / 2, 20), "距離だけでは勝てない。", 32, fill=(230, 232, 240, 255), weight="Black", anchor="mm", stroke=3, sfill=(0, 0, 0, 255))  # エステルの案
        s = "最後まで生き残ったプレイヤーが勝利！"
        E.text(ld, ((36 + TEXT_R) / 2, 64), s, E.fit_size(ld, s, 44, TEXT_R - 60), fill=(255, 255, 255, 255), weight="Black", anchor="mm", stroke=4, sfill=(120, 80, 0, 255))
        if k_note < 1:
            lay.putalpha(lay.getchannel("A").point(lambda v: v * k_note))
        ov.alpha_composite(lay, (0, 1410))


def main():
    edl_path, out = sys.argv[1], sys.argv[2]
    arg = lambda k, d=None: sys.argv[sys.argv.index(k) + 1] if k in sys.argv else d
    preview = float(arg("--preview")) if "--preview" in sys.argv else None
    t_from = float(arg("--from", 0.0))
    hold = float(arg("--hold", HOLD))
    e = json.load(open(edl_path, encoding="utf-8"))
    e["title_sec"] = 0.0  # Shorts: 止めたタイトルは無し(最初のコマから 4 人の画面)
    cause = {}
    for a in [sys.argv[i + 1] for i, x in enumerate(sys.argv) if x == "--cause"]:
        k, v = a.split("=", 1); cause[int(k)] = v
    D = E.Data(e)
    E.SECRET, E.PLAIN, E.NEWRULE = True, True, "reaper_ui" in e
    E.QO = {n: (0, 0) for n in (1, 2, 3, 4)}  # 「？？？」の描き直しは各画面(960×540)の層に描いてから帯へ縮める
    RP = E.Reaper(e)
    chars = {int(k): v for k, v in (e.get("chars") or {}).items()}
    builds = {int(k): v for k, v in (e.get("builds") or {}).items()}
    E.CH.update({k: E.CHAR_NAME.get(v, v.upper()) for k, v in chars.items()})
    E.P.update({k: E.TACTIC[b] for k, b in builds.items()})
    E.CHID.update(chars)
    who = "死神" if "--reveal-name" in sys.argv else E.SECRET_NAME
    targets = reaper_targets(e["run"])
    segs, total = E.timeline(e)
    rec0, t_run, t_end = e["rec0_utc"], e["t_running_utc"], e["t_end_utc"]
    res_dev = {int(n): v for n, v in e["result_by_device_utc"].items()}
    end_dev = {int(n): v for n, v in (e.get("end_by_device_utc") or {}).items() if v}
    elim_u = {n: v[0] for n, v in D.elim.items()}
    out_u = dict(elim_u); out_u.update({n: min(u, out_u.get(n, 1e18)) for n, u in RP.caps.items()})  # 捕まった瞬間から脱落の扱い
    fin = segs[-1]

    def src_to_out(v):
        for a, b, s in segs:
            if s["src"][0] <= v <= s["src"][1]:
                return a + (v - s["src"][0]) / s["rate"]
        return None

    wn = next(r["player"] for r in e["result_rows"] if r["rank"] == 1)
    T_R = src_to_out(res_dev[wn] - rec0 + 0.12)  # 勝者の端末に RESULT の窓が出た直後に切り替える
    T_END = total + hold
    print(f"total {total:.2f}s + hold {hold} = {T_END:.2f}s, result at {T_R:.2f}s, targets {[(round(u - rec0, 1), p) for u, p in targets]}")

    def target_at(u):
        p = None
        for tu, tp in targets:
            if tu <= u: p = tp
        return p

    def src_at(t):
        if t >= total:
            return fin[2]["src"][1], fin[2]["rate"]
        seg = next(sg for sg in segs if sg[0] <= t < sg[1])
        return seg[2]["src"][0] + (t - seg[0]) * seg[2]["rate"], seg[2]["rate"]

    def band_layers(n, u):
        """各画面の座標で描く 2 枚: 札の下(ゲームの知らせ・脱落の板の「？？？」)と札の上(死神の判子)"""
        win_u = res_dev[n]; hud_u = (end_dev.get(n) or win_u) + E.HUD_OFF_AFTER_END
        lo = Image.new("RGBA", (960, 540), (0, 0, 0, 0)); hi = Image.new("RGBA", (960, 540), (0, 0, 0, 0))
        E.draw_secret_ui(lo, n, u, e, RP, win_u, hud_u)
        out_now = n in elim_u and u >= elim_u[n]
        E.draw_secret_panel(hi, n, u, RP, result_shown=u >= win_u, elim_panel=out_now and u < min(win_u, end_dev.get(n) or win_u), hud_shown=False)
        return lo, hi

    def to_band(lay):
        if lay.getbbox() is None: return None
        return lay.crop((0, CY0, 960, CY0 + CH)).resize((BW, BH), Image.LANCZOS)

    def band_stamps(ov, n, u, y0):
        """帯の死神に判子(帯の座標で直接)。左上の札に重なる時は、札からはみ出て見えている所へずらす(札の順位・距離を隠さない)"""
        win_u = res_dev[n]
        out_now = n in elim_u and u >= elim_u[n]
        elim_panel = out_now and u < min(win_u, end_dev.get(n) or win_u)
        for x0, y0s, x1, y1 in RP.rects(n, u):
            x0, x1 = max(0, x0), min(960, x1); y0s, y1 = max(CY0, y0s), min(CY0 + CH, y1)
            if x1 - x0 < 4 or y1 - y0s < 4:
                continue
            if u >= win_u and 160 < (x0 + x1) / 2 < 800:
                continue
            if elim_panel and 270 < (x0 + x1) / 2 < 690 and 155 < (y0s + y1) / 2 < 385:
                continue
            bx0, bx1 = x0 * SC, x1 * SC; by0, by1 = (y0s - CY0) * SC, (y1 - CY0) * SC
            r = max(36, min(130, max(x1 - x0, y1 - y0s) * 0.74)) * SC
            cx, cy = (bx0 + bx1) / 2, (by0 + by1) / 2
            if cy - r * 0.5 < BOX_H and cx - r * 0.5 < BOX_W:  # 札と重なる → 札の下の幕の所へ下げる(順位・距離を隠さない)
                cy = min(max(cy, BOX_H + r * 0.55), BH - r * 0.45)
            E.draw_stamp(ov, cx, y0 + cy, r)

    def make_overlay(t):
        ov = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        v, rate = src_at(t)
        u = rec0 + v
        d = ImageDraw.Draw(ov)
        if t >= T_R:  # 最後: 勝者の画面(ゲームの RESULT)+ 順位表
            ov.alpha_composite(Image.new("RGBA", (W, H), (6, 8, 16, 255)))
            ov.paste(Image.new("RGBA", (W, 608), (0, 0, 0, 0)), (0, RES_Y))  # 勝者の画面の所だけ穴を空ける(下の映像を見せる)
            lo, hi = band_layers(wn, u)
            E.draw_secret_result(lo, wn, e)
            for lay in (lo, hi):
                if lay.getbbox(): ov.alpha_composite(lay.resize((W, 608), Image.LANCZOS), (0, RES_Y))
            k = lambda a: max(0.0, min(1.0, (t - T_R - a) / 0.4))
            result_screen(ov, e, k(0.8), k(1.6), k(2.4), cause)
            if t < T_R + 0.35:  # 暗転から開く
                ov.alpha_composite(Image.new("RGBA", (W, H), (0, 0, 0, int(255 * (1 - (t - T_R) / 0.35)))))
            return ov, v
        # 帯の外の背景(映像の無い所)は ffmpeg の背景色のまま
        started = u >= t_run
        ended = u >= t_end
        for n in (1, 2, 3, 4):
            y0 = BAND_Y[n]
            lo, hi = band_layers(n, u)
            b = to_band(lo)
            if b: ov.alpha_composite(b, (0, y0))
            out_ = n in out_u and u >= out_u[n]
            if out_:
                ov.alpha_composite(Image.new("RGBA", (BW, BH), (8, 8, 14, 120)), (0, y0))
            dist, rank, st = D.at(n, u)
            if not started: dist, rank = 0.0, None
            if out_: dist = D.elim[n][1] if n in D.elim else dist
            fr = D.vs[n]["rank"] if out_ else None
            label_box(ov, n, y0, dist, rank, out_, fr, st if (RP.t_arrive and u >= RP.t_arrive) else None, started)
            band_stamps(ov, n, u, y0)
            # 死神に狙われている帯 / 脱落した帯の札(左上の札のすぐ下。帯の上の中央はゲームの通知が出るので避ける)
            tg = target_at(u)
            if out_:
                caught = n in RP.caps
                s = f"脱落 ── {E.SECRET_NAME}に捕まった" if caught else (f"脱落 ── {cause[n]}" if n in cause else "脱落")
                chip(ov, (6, y0 + CHIP_Y), s, 30, (255, 255, 255, 255), (150, 20, 34, 240), pad=10)
            elif RP.t_arrive and tg == n and not ended:
                pulse = 0.5 + 0.5 * abs(((t * 1.6) % 2) - 1)
                d.rectangle((2, y0 + 2, BW - 3, y0 + BH - 3), outline=(235, 40, 52, int(150 + 105 * pulse)), width=5)
                chip(ov, (6, y0 + CHIP_Y), f"{E.SECRET_NAME}が追跡中", 30, (255, 255, 255, 255), (200, 24, 40, 245), pad=10)
            elif RP.t_arrive and u >= RP.t_arrive and st == "choosing" and not ended:
                # 最後尾でもカード選択中は狙われない(ゲームの決まり)。real9 では 1P が選択中の約 3.5 秒、死神は 3P を追った
                chip(ov, (6, y0 + CHIP_Y), "カード選択中は狙われない", 28, (20, 20, 30, 255), (120, 210, 255, 245), pad=10)
        if t < 3.6:  # カウントダウンの間: 4 人の紹介
            k = max(0.0, min(1.0, (t - 0.1) / 0.3, (3.6 - t) / 0.4))
            for n in (1, 2, 3, 4):
                intro_card(ov, n, BAND_Y[n], k)
        elapsed = min(max(0.0, u - t_run), e["match_sec"])
        left = (RP.t_arrive - u) if (RP.t_arrive and u >= RP.t_arrive - 60) else None
        header(ov, elapsed, rate, started, left, ended)
        if RP.t_arrive and RP.t_arrive - 0.2 <= u <= RP.t_arrive + 4.2:
            arrival_banner(ov, min(1.0, (u - RP.t_arrive + 0.2) / 0.25, (RP.t_arrive + 4.2 - u) / 0.4), who)
        if t > T_R - 0.35:  # 結果へ: 暗転
            ov.alpha_composite(Image.new("RGBA", (W, H), (0, 0, 0, int(255 * min(1.0, (t - T_R + 0.35) / 0.35)))))
        return ov, v

    # 映像: 区切りごとに切り出して倍率をかけ 60fps にそろえてつなぎ、最後を止めて延ばす → 4 つの帯と勝者の画面を縦に並べる
    n = len(e["segments"])
    fc = [f"[0:v]split={n}" + "".join(f"[v{i}]" for i in range(n))]
    for i, s in enumerate(e["segments"]):
        a, b = s["src"]; r = s["rate"]
        fc.append(f"[v{i}]trim=start={a:.3f}:end={b:.3f},setpts=(PTS-STARTPTS)/{r},fps=60[s{i}]")
    fc.append("".join(f"[s{i}]" for i in range(n)) + f"concat=n={n}:v=1:a=0,tpad=stop_mode=clone:stop_duration={hold}[base]")
    fc.append("[base]split=5[b1][b2][b3][b4][b5]")
    for q in (1, 2, 3, 4):
        qx, qy = QSRC[q]
        fc.append(f"[b{q}]crop=960:{CH}:{qx}:{qy + CY0},scale={BW}:{BH}:flags=lanczos[q{q}]")
    qx, qy = QSRC[wn]
    fc.append(f"[b5]crop=960:540:{qx}:{qy},scale={W}:608:flags=lanczos[qr]")
    fc.append(f"color=c=0x080a14:s={W}x{H}:r=60:d={T_END:.3f}[bg]")
    prev = "bg"
    for q in (1, 2, 3, 4):
        fc.append(f"[{prev}][q{q}]overlay=0:{BAND_Y[q]}:eof_action=pass[c{q}]"); prev = f"c{q}"
    fc.append(f"[{prev}][qr]overlay=0:{RES_Y}:enable='gte(t,{T_R:.3f})'[c5]")
    fc.append("[c5][1:v]overlay=0:0:eof_action=pass:format=auto,format=yuv420p[vout]")
    video = os.path.join(e["run"], e["video"])

    if "--still" in sys.argv:  # 確認用: 出力の t 秒の 1 コマ(映像は同じ組み方で 1 コマだけ作る)
        k = sys.argv.index("--still"); ts, png = float(sys.argv[k + 1]), sys.argv[k + 2]
        ov, v = make_overlay(ts)
        fr = subprocess.run(["ffmpeg", "-v", "error", "-ss", f"{v:.3f}", "-i", video, "-frames:v", "1", "-f", "rawvideo", "-pix_fmt", "rgba", "-"], capture_output=True).stdout
        src = Image.frombytes("RGBA", (1920, 1080), fr)
        im = Image.new("RGBA", (W, H), (8, 10, 20, 255))
        if ts >= T_R:
            qx, qy = QSRC[wn]; im.paste(src.crop((qx, qy, qx + 960, qy + 540)).resize((W, 608), Image.LANCZOS), (0, RES_Y))
        else:
            for q in (1, 2, 3, 4):
                qx, qy = QSRC[q]; im.paste(src.crop((qx, qy + CY0, qx + 960, qy + CY0 + CH)).resize((BW, BH), Image.LANCZOS), (0, BAND_Y[q]))
        im.alpha_composite(ov); im.convert("RGB").save(png); print("still", ts, "src", round(v, 2), "->", png); return

    t_last = T_END if preview is None else min(T_END, t_from + preview)
    cmd = ["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-i", video,
           "-f", "rawvideo", "-pix_fmt", "rgba", "-s", f"{W}x{H}", "-framerate", str(OFPS), "-i", "-",
           "-filter_complex", ";".join(fc), "-map", "[vout]", "-ss", f"{t_from:.3f}", "-t", f"{t_last - t_from:.3f}",
           "-c:v", "libx264", "-preset", "medium", "-profile:v", "high", "-crf", "16", "-maxrate", "30M", "-bufsize", "60M",
           "-r", "60", "-pix_fmt", "yuv420p", "-movflags", "+faststart", out]
    ff = subprocess.Popen(cmd, stdin=subprocess.PIPE)
    nfr = int(round(t_last * OFPS))
    blank = b"\0" * (W * H * 4)
    for i in range(nfr):
        t = i / OFPS
        if t + 1.0 / OFPS < t_from:
            ff.stdin.write(blank); continue
        ov, _ = make_overlay(t)
        ff.stdin.write(ov.tobytes())
        if i % 300 == 0:
            print(f"  overlay {t:.1f}/{t_last:.1f}s", flush=True)
    ff.stdin.close(); ff.wait()
    print("video done:", out, "total", round(T_END, 2), "s")


if __name__ == "__main__":
    main()
