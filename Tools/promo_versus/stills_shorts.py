# 2026-12-06 Shorts 版の確認用: 完成した縦動画から代表的な場面を抜き出して 1 枚の一覧にする
#   python stills_shorts.py <動画.mp4> <出力.png> 秒:見出し 秒:見出し ...
import subprocess, sys
from PIL import Image, ImageDraw, ImageFont

FONT = r"C:\Windows\Fonts\NotoSansJP-VF.ttf"
video, out = sys.argv[1], sys.argv[2]
items = [a.split(":", 1) for a in sys.argv[3:]]
TW, TH, COLS = 360, 640, 4
rows = (len(items) + COLS - 1) // COLS
sheet = Image.new("RGB", (TW * COLS, (TH + 56) * rows), (24, 24, 32))
f = ImageFont.truetype(FONT, 22)
for i, (t, cap) in enumerate(items):
    fr = subprocess.run(["ffmpeg", "-v", "error", "-ss", t, "-i", video, "-frames:v", "1", "-f", "rawvideo", "-pix_fmt", "rgb24", "-"], capture_output=True).stdout
    im = Image.frombytes("RGB", (1080, 1920), fr).resize((TW, TH), Image.LANCZOS)
    x, y = (i % COLS) * TW, (i // COLS) * (TH + 56)
    sheet.paste(im, (x, y + 56))
    d = ImageDraw.Draw(sheet)
    d.text((x + 8, y + 6), f"{float(t):.1f}秒", font=f, fill=(255, 214, 64))
    d.text((x + 8, y + 30), cap, font=ImageFont.truetype(FONT, 18), fill=(235, 235, 245))
sheet.save(out)
print("sheet", out, len(items))
