# 撮影の素材の一覧(1 回の読み込みで全体を一定の間隔で並べ、秒を書き込む)
#   python sheet_all.py <元.mkv> <出力.png> [1秒あたりのコマ=3] [列=8] [幅=320]
import subprocess, sys, io
from PIL import Image, ImageDraw, ImageFont
src, out = sys.argv[1], sys.argv[2]
fps = float(sys.argv[3]) if len(sys.argv) > 3 else 3
cols = int(sys.argv[4]) if len(sys.argv) > 4 else 8
tw = int(sys.argv[5]) if len(sys.argv) > 5 else 320
r = subprocess.run(["ffprobe", "-v", "error", "-select_streams", "v:0", "-show_entries", "stream=width,height", "-of", "csv=p=0", src], capture_output=True, text=True)
w0, h0 = map(int, r.stdout.strip().split(",")[:2])
th = int(round(tw * h0 / w0 / 2) * 2)
p = subprocess.run(["ffmpeg", "-v", "error", "-i", src, "-vf", f"fps={fps},scale={tw}:{th}", "-f", "rawvideo", "-pix_fmt", "rgb24", "-"], capture_output=True)
n = len(p.stdout) // (tw * th * 3)
rows = (n + cols - 1) // cols
sheet = Image.new("RGB", (cols * tw, rows * th))
d = ImageDraw.Draw(sheet)
f = ImageFont.truetype(r"C:\Windows\Fonts\NotoSansJP-VF.ttf", max(14, tw // 14))
for i in range(n):
    im = Image.frombuffer("RGB", (tw, th), p.stdout[i * tw * th * 3:(i + 1) * tw * th * 3], "raw", "RGB", 0, 1)
    x, y = (i % cols) * tw, (i // cols) * th
    sheet.paste(im, (x, y))
    d.text((x + 4, y + 2), f"{i / fps:.2f}", font=f, fill=(255, 255, 0), stroke_width=3, stroke_fill=(0, 0, 0))
sheet.save(out)
print(out, n)
