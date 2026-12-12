# 2026-12-13 30 秒の公式宣伝動画の編集(横 1920x1080 / 縦 1080x1920、60fps)。
#   python edit.py <編集表.json> <出力.mp4> <作業フォルダ>
# 編集表(make_edl.py が作る): 区切りごとに 元の撮影(劣化なしの mkv)・使う秒・寄せる倍率・キャラを追うか、字幕、締めのロゴ、音。
#  ・映像: 元の撮影(横は 3840x2160、縦は 1216x2160)から切り出して出力の大きさへ(元の解像度が高いので寄せても粗くならない)
#    キャラを追う区切りは、撮影の時に残したコマごとのキャラの位置(raw/<場面>_pos.tsv)をならして、決めた位置に来るように切り出す
#  ・速さは変えない(等速)。演出・攻撃は足さない(字幕とロゴを重ねるだけ)
#  ・音: ゲームの BGM(自作)+ 各区切りの元の効果音 + 締めのジングル(自作)。-14 LUFS 付近、AAC の後の真のピーク -1.2 dBTP 以下
import json, os, subprocess, sys, math
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

FF = os.environ.get("FFMPEG", "ffmpeg")
FONT = os.environ.get("CAPTION_FONT", r"C:\Windows\Fonts\NotoSansJP-VF.ttf")
FPS = 60


def font(size, weight="Black"):
    f = ImageFont.truetype(FONT, size)
    try:
        f.set_variation_by_name(weight)
    except Exception:
        pass
    return f


def probe_size(path):
    r = subprocess.run(["ffprobe", "-v", "error", "-select_streams", "v:0", "-show_entries", "stream=width,height", "-of", "csv=p=0", path],
                       capture_output=True, text=True)
    w, h = r.stdout.strip().split(",")[:2]
    return int(w), int(h)


def load_pos(path):
    pos = {}
    if path and os.path.exists(path):
        for ln in open(path, encoding="utf-8").read().splitlines()[1:]:
            p = ln.split("\t")
            if len(p) >= 3:
                pos[int(p[0])] = (float(p[1]), float(p[2]))
    return pos


def smooth_track(pos, f0, n, win):
    """f0..f0+n-1 のキャラの位置(左上 0 の割合)。無いコマは前後で埋め、win コマでならす"""
    xs, ys, last = [], [], None
    for k in range(-win, n + win):
        p = pos.get(f0 + k)
        if p is None:
            p = last if last is not None else next((pos[j] for j in sorted(pos) if j >= f0), (0.33, 0.5))
        last = p
        xs.append(p[0]); ys.append(1.0 - p[1])
    xs, ys = np.array(xs), np.array(ys)
    ker = np.ones(2 * win + 1) / (2 * win + 1)
    return np.convolve(xs, ker, "valid"), np.convolve(ys, ker, "valid")


# ---------------------------------------------------------------- 字幕
def render_caption(text, size, color, W, stroke=None, max_w=None):
    f = font(size)
    st = stroke if stroke is not None else max(4, size // 9)
    lines = text.split("\n")
    d0 = ImageDraw.Draw(Image.new("RGBA", (8, 8)))
    boxes = [d0.textbbox((0, 0), ln, font=f, stroke_width=st) for ln in lines]
    lw = max(b[2] - b[0] for b in boxes)
    lh = int(size * 1.28)
    pad = st * 3
    im = Image.new("RGBA", (lw + pad * 2, lh * len(lines) + pad * 2), (0, 0, 0, 0))
    # 影(下へ少しずらしてぼかす)→ 縁取り → 本体
    sh = Image.new("RGBA", im.size, (0, 0, 0, 0))
    ds = ImageDraw.Draw(sh)
    for i, ln in enumerate(lines):
        b = boxes[i]
        x = pad + (lw - (b[2] - b[0])) / 2 - b[0]
        y = pad + i * lh - b[1] + (lh - (b[3] - b[1])) / 2
        ds.text((x, y + size * 0.06), ln, font=f, fill=(0, 0, 0, 190), stroke_width=st + 2, stroke_fill=(0, 0, 0, 190))
    sh = sh.filter(ImageFilter.GaussianBlur(size * 0.07))
    im.alpha_composite(sh)
    d = ImageDraw.Draw(im)
    for i, ln in enumerate(lines):
        b = boxes[i]
        x = pad + (lw - (b[2] - b[0])) / 2 - b[0]
        y = pad + i * lh - b[1] + (lh - (b[3] - b[1])) / 2
        d.text((x, y), ln, font=f, fill=tuple(color) + (255,), stroke_width=st, stroke_fill=(12, 16, 34, 255))
    if max_w and im.width > max_w:
        r = max_w / im.width
        im = im.resize((int(im.width * r), int(im.height * r)), Image.LANCZOS)
    return im


def caption_frame(cap, t, cache):
    """t 秒の字幕の絵(拡大・透明度)。出だしは 0.14 秒で少し大きい所から収まる(hero は強め)、終わりは 0.12 秒で消える"""
    key = id(cap)
    if key not in cache:
        cache[key] = render_caption(cap["text"], cap["size"], cap.get("color", (255, 255, 255)), cap["_W"], max_w=cap.get("max_w"))
    base = cache[key]
    t0, t1 = cap["t0"], cap["t1"]
    a = 1.0
    sc = 1.0
    pin = 0.16 if cap.get("style") == "hero" else 0.14
    if t < t0 + pin:
        u = (t - t0) / pin
        a = min(1.0, u * 1.6)
        sc = (1.35 if cap.get("style") == "hero" else 1.12) - (0.35 if cap.get("style") == "hero" else 0.12) * (1 - (1 - u) ** 3)
    if cap.get("fade_out", True) and t > t1 - 0.12:
        a = min(a, max(0.0, (t1 - t) / 0.12))
    if sc != 1.0:
        im = base.resize((max(1, int(base.width * sc)), max(1, int(base.height * sc))), Image.BILINEAR)
    else:
        im = base
    if a < 1.0:
        im = im.copy()
        im.putalpha(Image.eval(im.getchannel("A"), lambda v: int(v * a)))
    return im


# ---------------------------------------------------------------- 映像
def read_frames(src, t_in, n, sw, sh):
    cmd = [FF, "-v", "error", "-ss", f"{t_in:.4f}", "-i", src, "-frames:v", str(n), "-f", "rawvideo", "-pix_fmt", "rgb24", "-"]
    p = subprocess.Popen(cmd, stdout=subprocess.PIPE, bufsize=sw * sh * 3 * 2)
    size = sw * sh * 3
    got = 0
    last = None
    while got < n:
        buf = p.stdout.read(size)
        if len(buf) < size:
            break
        last = buf
        got += 1
        yield Image.frombuffer("RGB", (sw, sh), buf, "raw", "RGB", 0, 1)
    p.stdout.close(); p.wait()
    while got < n and last is not None:  # 元が短い時は最後のコマを繰り返す(起きないはず。ログで分かる)
        print(f"  WARN {os.path.basename(src)}: short by {n - got} frames", flush=True)
        got += 1
        yield Image.frombuffer("RGB", (sw, sh), last, "raw", "RGB", 0, 1)


def cut_frames(c, W, H):
    fw, fh = probe_size(c["src"])
    ox, oy, sw, sh = c.get("crop_src", [0, 0, fw, fh])  # 元の絵の一部だけを使う(マルチの縦: 外部モニターの中央の窓)
    n = int(round(c["dur"] * FPS))
    z = c.get("zoom", 1.0)
    cw, ch = sw / z, sw / z * H / W
    if ch > sh:
        ch = sh; cw = sh * W / H
    f0 = int(round(c["in"] * FPS))
    if c.get("track"):
        xs, ys = smooth_track(load_pos(c.get("pos")), f0, n, int(c.get("smooth", 24)))
        ax, ay = c.get("ax", 0.4), c.get("ay", 0.58)
        cxs = xs * sw - (ax - 0.5) * cw
        cys = ys * sh - (ay - 0.5) * ch
        if c.get("lock_y") is not None:
            cys = np.full(n, c["lock_y"] * sh)
    else:
        cxs = np.full(n, c.get("cx", 0.5) * sw)
        cys = np.full(n, c.get("cy", 0.5) * sh)
    eq = c.get("eq")
    for k, im in enumerate(read_frames(c["src"], c["in"], n, fw, fh)):
        cx = min(max(cxs[k], cw / 2), sw - cw / 2)
        cy = min(max(cys[k], ch / 2), sh - ch / 2)
        if c.get("clamp_y"):  # 画面の上下の表示(HUD・一時停止の印)を半端に切らないように、切り出しをこの帯の中に収める
            lo, hi = c["clamp_y"][0] * sh + ch / 2, c["clamp_y"][1] * sh - ch / 2
            cy = min(max(cy, lo), hi) if lo <= hi else (lo + hi) / 2
        box = (ox + cx - cw / 2, oy + cy - ch / 2, ox + cx + cw / 2, oy + cy + ch / 2)
        out = im.resize((W, H), Image.LANCZOS, box=box)
        if eq:
            out = Image.eval(out, lambda v, g=eq: int(255 * (v / 255) ** (1 / g)))
        yield out


def title_overlay(edl, W, H, t, cache):
    tt = edl["title"]
    u = t - tt["t0"]
    lay = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    # 幕(上と下を暗く、中央はうっすら)。0.5 秒で
    a = min(1.0, max(0.0, u / 0.5))
    if "veil" not in cache:
        v = np.zeros((H, W, 4), np.uint8)
        yy = np.linspace(0, 1, H)[:, None]
        dark = 0.28 + 0.42 * np.clip((0.55 - yy) / 0.55, 0, 1) ** 1.4 + 0.45 * np.clip((yy - 0.7) / 0.3, 0, 1)
        v[..., 0] = 8; v[..., 1] = 12; v[..., 2] = 30
        v[..., 3] = np.clip(dark * 255, 0, 255).astype(np.uint8)
        cache["veil"] = Image.fromarray(v, "RGBA")
    veil = cache["veil"]
    if a < 1:
        veil = veil.copy(); veil.putalpha(Image.eval(veil.getchannel("A"), lambda x: int(x * a)))
    lay.alpha_composite(veil)
    # ロゴ(正式な素材そのまま): 0.15 秒遅れて 0.7 秒で現れる(少し大きい所から)
    if "logo" not in cache:
        lg = Image.open(tt["logo"]).convert("RGBA")
        lw = int(W * tt.get("logo_w", 0.62))
        cache["logo"] = lg.resize((lw, int(lg.height * lw / lg.width)), Image.LANCZOS)
        # 後ろに淡い光(ロゴを読みやすく)
        glow = Image.new("RGBA", (cache["logo"].width + 200, cache["logo"].height + 200), (0, 0, 0, 0))
        glow.paste(Image.new("RGBA", cache["logo"].size, (255, 214, 150, 0)), (100, 100))
        al = Image.new("L", glow.size, 0); al.paste(cache["logo"].getchannel("A"), (100, 100))
        glow.putalpha(al.filter(ImageFilter.GaussianBlur(40)).point(lambda x: int(x * 0.55)))
        cache["glow"] = glow
    lu = (u - 0.15) / 0.7
    if lu > 0:
        e = 1 - (1 - min(1.0, lu)) ** 3
        sc = 1.06 - 0.06 * e
        lg = cache["logo"]
        if sc != 1:
            lg = lg.resize((int(lg.width * sc), int(lg.height * sc)), Image.LANCZOS)
        if e < 1:
            lg = lg.copy(); lg.putalpha(Image.eval(lg.getchannel("A"), lambda x: int(x * e)))
        cy = tt.get("logo_y", 0.42) * H
        gl = cache["glow"]
        if e < 1:
            gl = gl.copy(); gl.putalpha(Image.eval(gl.getchannel("A"), lambda x: int(x * e)))
        lay.alpha_composite(gl, (int(W / 2 - gl.width / 2), int(cy - gl.height / 2)))
        lay.alpha_composite(lg, (int(W / 2 - lg.width / 2), int(cy - lg.height / 2)))
    # 最後の 0.35 秒は黒へ(余韻)
    end = edl["dur"]
    if t > end - 0.35:
        k = (t - (end - 0.35)) / 0.35
        lay.alpha_composite(Image.new("RGBA", (W, H), (0, 0, 0, int(255 * min(1, k) * 0.85))))
    return lay


def render_video(edl, out_path):
    W, H, dur = edl["W"], edl["H"], edl["dur"]
    total = int(round(dur * FPS))
    enc = subprocess.Popen([FF, "-y", "-v", "error", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{W}x{H}", "-r", str(FPS), "-i", "-",
                            "-c:v", "libx264", "-preset", "slow", "-crf", "15", "-profile:v", "high", "-pix_fmt", "yuv420p",
                            "-g", "60", "-color_primaries", "bt709", "-color_trc", "bt709", "-colorspace", "bt709", out_path],
                           stdin=subprocess.PIPE)
    caps = edl["captions"]
    for c in caps:
        c["_W"] = W
    cache, tcache = {}, {}
    frame_no = 0
    t_cut = 0.0
    for ci, c in enumerate(edl["cuts"]):
        n = int(round((t_cut + c["dur"]) * FPS)) - int(round(t_cut * FPS))
        c2 = dict(c); c2["dur"] = n / FPS
        print(f"cut {ci:02d} {t_cut:6.3f}s +{c2['dur']:.3f}s {os.path.basename(c['src'])} @{c['in']:.2f} zoom {c.get('zoom', 1)}", flush=True)
        for im in cut_frames(c2, W, H):
            t = frame_no / FPS
            if edl.get("title") and t >= edl["title"]["t0"]:
                im = im.convert("RGBA"); im.alpha_composite(title_overlay(edl, W, H, t, tcache)); im = im.convert("RGB")
            act = [cp for cp in caps if cp["t0"] <= t < cp["t1"]]
            if act:
                im = im.convert("RGBA")
                for cp in act:
                    ci_ = caption_frame(cp, t, cache)
                    x = int(cp.get("x", 0.5) * W - ci_.width / 2)
                    yv = cp["y"]
                    for (tk, yk) in cp.get("y_keys", []):  # 切り替えの所で字幕の高さを 0.12 秒で移す(場面の大事な表示を隠さない)
                        u = min(1.0, max(0.0, (t - tk) / 0.12))
                        if u > 0:
                            yv = yv + (yk - yv) * (1 - (1 - u) ** 2)
                    y = int(yv * H - ci_.height / 2)
                    im.alpha_composite(ci_, (x, y))
                im = im.convert("RGB")
            enc.stdin.write(im.tobytes())
            frame_no += 1
        t_cut += c["dur"]
    while frame_no < total:
        print("  WARN padding frame", frame_no, flush=True)
        enc.stdin.write(im.tobytes()); frame_no += 1
    enc.stdin.close(); enc.wait()
    print(f"video frames {frame_no} ({frame_no / FPS:.3f}s)")


# ---------------------------------------------------------------- 音
def render_audio(edl, wav_out):
    dur = edl["dur"]
    au = edl["audio"]
    ins, parts, k = [], [], 0
    for b in au["bgm"]:
        ins += ["-stream_loop", "-1", "-i", b["file"]] if b.get("loop") else ["-i", b["file"]]
        f = f"[{k}:a]aresample=48000,aformat=channel_layouts=stereo,atrim={b.get('from', 0)}:{b.get('from', 0) + b['dur']},asetpts=PTS-STARTPTS,volume={b['gain']}"
        if b.get("fade_in"):
            f += f",afade=t=in:d={b['fade_in']}"
        if b.get("fade_out"):
            f += f",afade=t=out:st={b['dur'] - b['fade_out']}:d={b['fade_out']}"
        f += f",adelay={int(b['at'] * 1000)}|{int(b['at'] * 1000)}[a{k}]"
        parts.append(f); k += 1
    t = 0.0
    for c in edl["cuts"]:
        wav = c["src"][:-4] + ".wav"
        g = c.get("se_gain", au.get("se_gain", 1.0))
        if g > 0 and os.path.exists(wav):
            ins += ["-i", wav]
            f = (f"[{k}:a]aresample=48000,aformat=channel_layouts=stereo,atrim={c['in']}:{c['in'] + c['dur'] + 0.04},asetpts=PTS-STARTPTS,"
                 f"volume={g},afade=t=in:d=0.02,afade=t=out:st={max(0, c['dur'] - 0.02)}:d=0.06,adelay={int(t * 1000)}|{int(t * 1000)}[a{k}]")
            parts.append(f); k += 1
        t += c["dur"]
    mix = "".join(f"[a{i}]" for i in range(k)) + f"amix=inputs={k}:normalize=0:dropout_transition=0,atrim=0:{dur},asetpts=PTS-STARTPTS[m]"
    raw = wav_out + ".raw.wav"
    subprocess.run([FF, "-y", "-v", "error"] + ins + ["-filter_complex", ";".join(parts + [mix]), "-map", "[m]", "-c:a", "pcm_s24le", "-ar", "48000", raw], check=True)
    i, tp = measure(raw)
    gain = au.get("lufs", -14.0) - i
    subprocess.run([FF, "-y", "-v", "error", "-i", raw, "-af", f"volume={gain:.2f}dB", "-c:a", "pcm_s24le", wav_out], check=True)
    os.remove(raw)
    i2, tp2 = measure(wav_out)
    print(f"audio mix: {i:.2f} LUFS -> {i2:.2f} LUFS (true peak before the limiter {tp2:.2f})")


def measure(path):
    r = subprocess.run([FF, "-hide_banner", "-i", path, "-af", "ebur128=framelog=quiet:peak=true", "-f", "null", "-"],
                       capture_output=True, text=True, encoding="utf-8", errors="replace")
    s = r.stderr[r.stderr.rindex("Summary:"):]
    return float(s.split("I:")[1].split("LUFS")[0]), float(s.split("Peak:")[1].split("dBFS")[0])


def mux(video, wav, out, target=-1.2):
    tmp = out + ".audio.m4a"
    for ceil in [-2.0, -2.5, -3.0, -3.5, -4.0, -5.0, -6.0]:
        lim = 10 ** (ceil / 20.0)
        af = f"aresample=192000,alimiter=limit={lim:.4f}:attack=0.5:release=40:level=false,aresample=48000"
        subprocess.run([FF, "-y", "-v", "error", "-i", wav, "-af", af, "-c:a", "aac", "-b:a", "256k", "-ar", "48000", "-ac", "2", tmp], check=True)
        i, tp = measure(tmp)
        print(f"limiter {ceil:.1f} dB -> {i:.2f} LUFS, true peak {tp:.2f} dBTP")
        if tp <= target:
            break
    subprocess.run([FF, "-y", "-v", "error", "-i", video, "-i", tmp, "-map", "0:v", "-map", "1:a", "-c:v", "copy", "-c:a", "copy",
                    "-movflags", "+faststart", "-t", str(30.0), out], check=True)
    os.remove(tmp)
    i, tp = measure(out)
    print(f"final {out}: {i:.2f} LUFS, true peak {tp:.2f} dBTP")


def main():
    edl = json.load(open(sys.argv[1], encoding="utf-8"))
    out, work = sys.argv[2], sys.argv[3]
    os.makedirs(work, exist_ok=True)
    v = os.path.join(work, "video.mp4")
    a = os.path.join(work, "mix.wav")
    if os.environ.get("ONLY") != "audio":
        render_video(edl, v)
    if os.environ.get("ONLY") != "video":
        render_audio(edl, a)
        mux(v, a, out)


if __name__ == "__main__":
    main()
