# -*- coding: utf-8 -*-
# 公開予定日の告知動画(2026-11-29 マスター依頼): 縦 1080x1920・60fps・約15秒・日本語。「One More Mile 2026年12月12日 公開予定」
#  素材: 宣伝動画 v3b の撮影の元映像(字幕・指の表示の焼き込み無し: Docs/PromoFlick_2026-11-28/capture3/<view>/raw/<shot>.mkv/.wav)。
#  正式なロゴ: Assets/Art/UI/TitleLogoV2.png / BGM: bgm_wasteland_middle_n.wav(宣伝動画と同じ)/ 字: Noto Sans JP
#  編集データ: release_ja.json(区切り・拡大・文字の位置・色・時刻を全部ここで決める。手で直してよい)
#   python release_teaser.py <release_ja.json> <出力.mp4> <作業フォルダ>
import io, json, os, subprocess, sys
from PIL import Image, ImageDraw, ImageFont, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
FF = os.environ.get("FFMPEG", "ffmpeg")
FONT = os.environ.get("CAPTION_FONT", r"C:\Windows\Fonts\NotoSansJP-VF.ttf")
LOGO = os.path.join(ROOT, "Unity", "2ndAction", "Assets", "Art", "UI", "TitleLogoV2.png")
BGM = os.path.join(ROOT, "Unity", "2ndAction", "Assets", "Audio", "Placeholder", "Bgm", "bgm_wasteland_middle_n.wav")
OW, OH, FPS = 1080, 1920, 60


def font(size, weight="Bold"):
    f = ImageFont.truetype(FONT, size)
    try: f.set_variation_by_name(weight)
    except Exception: pass
    return f


def rgba(hexs, a=255):
    hexs = hexs.lstrip("#")
    return (int(hexs[0:2], 16), int(hexs[2:4], 16), int(hexs[4:6], 16), a)


_logo_cache = {}
def logo_img(width):
    if width not in _logo_cache:
        lg = Image.open(LOGO).convert("RGBA")
        h = int(lg.height * width / lg.width)
        _logo_cache[width] = lg.resize((width, h), Image.LANCZOS)
    return _logo_cache[width]


def with_alpha(img, a):
    if a >= 0.999: return img
    im = img.copy()
    im.putalpha(im.getchannel("A").point(lambda v: int(v * a)))
    return im


def text_w(d, s, f):
    return d.textlength(s, font=f)


def draw_date(img, cfg, y, scale, a, year):
    """「(2026年)12月12日」(金)+「公開予定」(白)を1つのまとまりとして、濃紺の帯の上に。year=True で年を前に小さく"""
    C = cfg["colors"]
    d = ImageDraw.Draw(img)
    fd = font(int(cfg["date_size"] * scale), "Black")
    fr = font(int(cfg["release_size"] * scale), "Black")
    date = cfg["date_text"]; rel = cfg["release_text"]
    gap = int(28 * scale)
    if year:
        fy = font(int(cfg["year_size"] * scale), "Black")
        yt = cfg["year_text"]
        yw = text_w(d, yt, fy)
    dw = text_w(d, date, fd); rw = text_w(d, rel, fr)
    total = dw + gap + rw
    x0 = (OW - total) / 2
    pad_x, pad_y = int(40 * scale), int(22 * scale)
    top = y - (int(cfg["year_size"] * scale) + int(10 * scale) if year else 0)
    bh = fd.size + pad_y * 2
    box = [x0 - pad_x, top - pad_y, x0 + total + pad_x, y + bh - pad_y]
    d.rounded_rectangle(box, radius=int(22 * scale), fill=rgba(C["navy"], int(225 * a)), outline=rgba(C["gold"], int(230 * a)), width=max(2, int(4 * scale)))
    if year:
        d.text(((OW - yw) / 2, top), yt, font=fy, fill=rgba(C["gold"], int(255 * a)))
    d.text((x0, y), date, font=fd, fill=rgba(C["gold"], int(255 * a)))
    # 「公開予定」は日付の文字の下端にそろえる(1行のまとまりに見えるように)
    d.text((x0 + dw + gap, y + (fd.size - fr.size) * 0.78), rel, font=fr, fill=rgba(C["white"], int(255 * a)))


def draw_copy(img, cfg, y, a):
    C = cfg["colors"]
    d = ImageDraw.Draw(img); f = font(cfg["copy_size"], "Black")
    t = cfg["copy_text"]; tw = text_w(d, t, f)
    d.rounded_rectangle([(OW - tw) / 2 - 30, y - 16, (OW + tw) / 2 + 30, y + f.size + 26], radius=18, fill=rgba(C["navy"], int(200 * a)))
    d.text(((OW - tw) / 2, y), t, font=f, fill=rgba(C["white"], int(255 * a)))


def fade(t, t0, t1, fin=0.35, fout=0.35):
    if t < t0 or t > t1: return 0.0
    a = 1.0
    if fin > 0: a = min(a, (t - t0) / fin)
    if fout > 0: a = min(a, (t1 - t) / fout)
    return max(0.0, min(1.0, a))


def overlay_frame(t, cfg, total):
    L = cfg["layout"]
    img = Image.new("RGBA", (OW, OH), (0, 0, 0, 0))
    end0 = total - cfg["end_card_seconds"]
    # 冒頭(0〜open_until): ロゴ(大きめ)+ 日付
    a = fade(t, 0.0, cfg["open_until"], fin=0.0, fout=0.3)
    if a > 0:
        lg = with_alpha(logo_img(L["open_logo_w"]), a)
        img.alpha_composite(lg, ((OW - lg.width) // 2, L["open_logo_y"]))
        draw_date(img, cfg, L["open_logo_y"] + lg.height + L["open_date_gap"], 1.0, a, False)
    # 見どころ(open_until〜締め): 上に小さいロゴ + 日付を残す。下に短いコピー
    a = fade(t, cfg["open_until"] - 0.15, end0 + 0.2, fin=0.3, fout=0.3)
    if a > 0:
        lg = with_alpha(logo_img(L["mid_logo_w"]), a)
        img.alpha_composite(lg, ((OW - lg.width) // 2, L["mid_logo_y"]))
        draw_date(img, cfg, L["mid_logo_y"] + lg.height + L["mid_date_gap"], L["mid_date_scale"], a, False)
    c0, c1 = cfg["copy_from"], cfg["copy_until"]
    a = fade(t, c0, c1, fin=0.3, fout=0.3)
    if a > 0: draw_copy(img, cfg, L["copy_y"], a)
    # 締め: 濃紺の幕 + 大きいロゴ + 「2026年12月12日 公開予定」
    if t >= end0:
        k = min(1.0, (t - end0) / cfg["end_fade"])
        veil = Image.new("RGBA", (OW, OH), rgba(cfg["colors"]["veil"], int(cfg["end_veil_alpha"] * k)))
        img = Image.alpha_composite(img, veil)
        lg = with_alpha(logo_img(L["end_logo_w"]), k)
        img.alpha_composite(lg, ((OW - lg.width) // 2, L["end_logo_y"]))
        k2 = min(1.0, max(0.0, (t - end0 - cfg["end_date_delay"]) / cfg["end_fade"]))
        if k2 > 0: draw_date(img, cfg, L["end_date_y"], L["end_date_scale"], k2, True)
    return img


def main():
    cfg_path, out, work = sys.argv[1], sys.argv[2], sys.argv[3]
    os.makedirs(work, exist_ok=True)
    cfg = json.load(io.open(cfg_path, encoding="utf-8"))
    cap = cfg["capture_dir"]
    segs = cfg["segments"]
    total = sum(s["end"] - s["start"] for s in segs)
    print(f"[release] {len(segs)} segments, total {total:.2f}s")
    # 1) 映像: 区間ごとに等速で切り出し、拡大(crop = [幅の割合, 左, 上])して 1080x1920 へ
    vf, inputs = [], []
    for i, s in enumerate(segs):
        inputs += ["-i", os.path.join(cap, s["view"], "raw", s["shot"] + ".mkv")]
        z, zl, zt = s["crop"]
        # 縦の元映像はそのまま縦横比を保つ。横の元映像(land)は高さいっぱいの 9:16 を切り出す
        if s.get("landscape"):
            cw = f"ih*{z}*9/16"; ch = f"ih*{z}"
        else:
            cw = f"iw*{z}"; ch = f"ih*{z}"
        vf.append(f"[{i}:v]trim=start={s['start']:.4f}:end={s['end']:.4f},setpts=PTS-STARTPTS,fps={FPS},crop={cw}:{ch}:iw*{zl}:ih*{zt},scale={OW}:{OH}:flags=lanczos,setsar=1,format=yuv420p[v{i}]")
    vf.append("".join(f"[v{i}]" for i in range(len(segs))) + f"concat=n={len(segs)}:v=1:a=0[vout]")
    base = os.path.join(work, "base.mp4")
    subprocess.run([FF, "-y", "-loglevel", "error"] + inputs + ["-filter_complex", ";".join(vf), "-map", "[vout]", "-c:v", "libx264", "-crf", "12", "-preset", "medium", base], check=True)
    # 2) 重ねる絵(ロゴ・日付・コピー・締め)
    n = int(round(total * FPS))
    ov = os.path.join(work, "overlay.mov")
    p = subprocess.Popen([FF, "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "rgba", "-s", f"{OW}x{OH}", "-r", str(FPS), "-i", "-", "-c:v", "qtrle", ov], stdin=subprocess.PIPE)
    for i in range(n):
        p.stdin.write(overlay_frame(i / FPS, cfg, total).tobytes())
    p.stdin.close(); p.wait()
    # 3) 音: 各区間のゲームの音(等速)を短く重ねてつなぐ(切り替わりで途切れない)+ BGM。最後は自然に小さくなって終わる
    af, ain = [], []
    xf = cfg.get("audio_crossfade", 0.06)
    for i, s in enumerate(segs):
        ain += ["-i", os.path.join(cap, s["view"], "raw", s["shot"] + ".wav")]
        # 次の区間と重ねる分だけ後ろへ延ばす(映像の長さは変えない)
        ext = xf if i < len(segs) - 1 else 0.0
        af.append(f"[{i}:a]atrim=start={s['start']:.4f}:end={s['end'] + ext:.4f},asetpts=PTS-STARTPTS,aformat=sample_rates=48000:channel_layouts=stereo[a{i}]")
    chain = "[a0]"
    for i in range(1, len(segs)):
        af.append(f"{chain}[a{i}]acrossfade=d={xf}:c1=tri:c2=tri[c{i}]")
        chain = f"[c{i}]"
    k = len(segs)
    fo = cfg.get("audio_fade_out", 2.0)
    af.append(f"{chain}atrim=duration={total:.3f},afade=t=out:st={total - fo:.3f}:d={fo}[se]")
    af.append(f"[{k}:a]atrim=duration={total:.3f},volume={cfg.get('bgm_volume', 0.3)},afade=t=in:d=0.2,afade=t=out:st={total - fo:.3f}:d={fo},aformat=sample_rates=48000:channel_layouts=stereo[bgm]")
    mix = os.path.join(work, "mix.wav")
    def render(gain_db):
        ch2 = af + [f"[se]volume={cfg.get('se_volume', 1.0)}[se2]", f"[se2][bgm]amix=inputs=2:normalize=0,volume={gain_db:.2f}dB,aresample=192000,alimiter=limit=0.79:attack=1:release=60:level=false,aresample=48000[aout]"]
        subprocess.run([FF, "-y", "-loglevel", "error"] + ain + ["-stream_loop", "-1", "-i", BGM, "-filter_complex", ";".join(ch2), "-map", "[aout]", "-ar", "48000", mix], check=True)
        r = subprocess.run([FF, "-hide_banner", "-i", mix, "-af", "ebur128=framelog=quiet", "-f", "null", "-"], capture_output=True, text=True, encoding="utf-8", errors="replace")
        return float(r.stderr[r.stderr.rindex("Summary:"):].split("I:")[1].split("LUFS")[0])
    g = 0.0
    for _ in range(3): g += cfg.get("lufs", -14.0) - render(g)
    print(f"[release] mix gain {g:.2f} dB -> {render(g):.2f} LUFS")
    # 4) 合わせる → 音の仕上げ(AAC の後の真のピーク)
    tmp = os.path.join(work, "release_tmp.mp4")
    subprocess.run([FF, "-y", "-loglevel", "error", "-i", base, "-i", ov, "-i", mix, "-filter_complex", "[0:v][1:v]overlay=0:0:format=auto,format=yuv420p[v]",
                    "-map", "[v]", "-map", "2:a", "-r", str(FPS), "-c:v", "libx264", "-crf", "16", "-preset", "slow", "-profile:v", "high", "-c:a", "aac", "-b:a", "256k", "-movflags", "+faststart", tmp], check=True)
    subprocess.run([sys.executable, "-I", os.path.join(ROOT, "Tools", "steam", "finalize_audio.py"), tmp, mix, out], check=True)
    print("[release] wrote", out)


if __name__ == "__main__":
    main()
