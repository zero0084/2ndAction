# 30 秒の宣伝動画の仕上げ: 場面ごとの静止画・静止画の一覧(表と一覧の絵)・確認用の 720p
#   python finish.py <編集表.json> <完成.mp4> <出力フォルダ> <名前>
#   → <出力>/stills/<名前>/NN_秒.png、<出力>/stills/<名前>_sheet.jpg、<出力>/stills/<名前>.md、<出力>/share/<名前>_720p.mp4
import json, os, subprocess, sys
from PIL import Image, ImageDraw, ImageFont

FONT = r"C:\Windows\Fonts\NotoSansJP-VF.ttf"


def frame(mp4, t, W, H):
    r = subprocess.run(["ffmpeg", "-v", "error", "-ss", f"{t:.3f}", "-i", mp4, "-frames:v", "1", "-f", "rawvideo", "-pix_fmt", "rgb24", "-"], capture_output=True)
    return Image.frombytes("RGB", (W, H), r.stdout)


def main():
    edl_p, mp4, out, name = sys.argv[1:5]
    edl = json.load(open(edl_p, encoding="utf-8"))
    W, H = edl["W"], edl["H"]
    sd = os.path.join(out, "stills", name)
    os.makedirs(sd, exist_ok=True)
    os.makedirs(os.path.join(out, "share"), exist_ok=True)
    caps = edl["captions"]
    rows, ims, t = [], [], 0.0
    for i, c in enumerate(edl["cuts"]):
        mid = t + c["dur"] * 0.55
        im = frame(mp4, mid, W, H)
        fn = f"{i + 1:02d}_{mid:05.2f}s.png"
        im.save(os.path.join(sd, fn))
        ims.append((im, mid, i + 1))
        src = os.path.basename(c["src"])
        setname = os.path.basename(os.path.dirname(os.path.dirname(c["src"]))) if c["src"].endswith(".mkv") and "raw" in c["src"] else os.path.basename(os.path.dirname(c["src"]))
        cap = next((cp["text"].replace("\n", " ") for cp in caps if cp["t0"] - 0.1 <= mid < cp["t1"]), "(タイトル)" if c["sect"] == "title" else "")
        rows.append(f"| {i + 1} | {t:.2f}〜{t + c['dur']:.2f} | {c['sect']} | {setname}/{src} @ {c['in']:.2f}s | {cap} | `stills/{name}/{fn}` |")
        t += c["dur"]
    # 一覧の絵
    cols = 5 if W > H else 7
    tw = 384 if W > H else 216
    th = int(tw * H / W)
    n = len(ims)
    sheet = Image.new("RGB", (cols * tw, ((n + cols - 1) // cols) * th), (10, 12, 20))
    d = ImageDraw.Draw(sheet)
    f = ImageFont.truetype(FONT, 18)
    for k, (im, mid, no) in enumerate(ims):
        x, y = (k % cols) * tw, (k // cols) * th
        sheet.paste(im.resize((tw, th), Image.LANCZOS), (x, y))
        d.text((x + 6, y + 4), f"{no:02d}  {mid:.2f}s", font=f, fill=(255, 230, 120), stroke_width=3, stroke_fill=(0, 0, 0))
    sheet.save(os.path.join(out, "stills", f"{name}_sheet.jpg"), quality=90)
    md = [f"# {name} の場面ごとの静止画(各カットの 55% の位置)", "", "| # | 秒 | 区間 | 元の素材 @ 元の秒 | 字幕 | 静止画 |", "|---|---|---|---|---|---|"] + rows
    open(os.path.join(out, "stills", f"{name}.md"), "w", encoding="utf-8").write("\n".join(md) + "\n")
    # 確認用の 720p(エステルへの共有用)
    sw, sh = (1280, 720) if W > H else (720, 1280)
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", mp4, "-vf", f"scale={sw}:{sh}:flags=lanczos", "-c:v", "libx264", "-preset", "slow", "-crf", "20",
                    "-pix_fmt", "yuv420p", "-r", "60", "-c:a", "aac", "-b:a", "160k", "-movflags", "+faststart", os.path.join(out, "share", f"{name}_720p.mp4")], check=True)
    print(name, n, "stills, sheet, 720p")


if __name__ == "__main__":
    main()
