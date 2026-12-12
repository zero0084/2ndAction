# 撮影の素材を見る道具: 元の mkv から、決めた秒の間を一定の間隔で並べた一覧の絵を作る(秒を書き込む)
#   python sheet.py <元.mkv> <出力.png> <始め秒> <終わり秒> [間隔=0.5] [列=6] [1コマの幅=400]
import subprocess, sys
from PIL import Image, ImageDraw, ImageFont

src, out = sys.argv[1], sys.argv[2]
t0, t1 = float(sys.argv[3]), float(sys.argv[4])
step = float(sys.argv[5]) if len(sys.argv) > 5 else 0.5
cols = int(sys.argv[6]) if len(sys.argv) > 6 else 6
tw = int(sys.argv[7]) if len(sys.argv) > 7 else 400
ts = []
t = t0
while t <= t1 + 1e-6:
    ts.append(round(t, 3)); t += step
ims = []
for t in ts:
    r = subprocess.run(["ffmpeg", "-v", "error", "-ss", str(t), "-i", src, "-frames:v", "1", "-vf", f"scale={tw}:-2", "-f", "image2pipe", "-vcodec", "png", "-"], capture_output=True)
    import io
    try:
        ims.append((t, Image.open(io.BytesIO(r.stdout)).convert("RGB")))
    except Exception:
        pass
if not ims:
    sys.exit("no frames")
w, h = ims[0][1].size
rows = (len(ims) + cols - 1) // cols
sheet = Image.new("RGB", (cols * w, rows * h), (0, 0, 0))
f = ImageFont.truetype(r"C:\Windows\Fonts\NotoSansJP-VF.ttf", max(14, tw // 16))
d = ImageDraw.Draw(sheet)
for i, (t, im) in enumerate(ims):
    x, y = (i % cols) * w, (i // cols) * h
    sheet.paste(im, (x, y))
    d.text((x + 6, y + 4), f"{t:.2f}", font=f, fill=(255, 255, 0), stroke_width=3, stroke_fill=(0, 0, 0))
sheet.save(out)
print(out, len(ims))
