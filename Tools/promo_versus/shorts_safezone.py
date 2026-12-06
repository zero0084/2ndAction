# 2026-12-06 Shorts の画面の重なりの確認用: 縦動画のコマに、YouTube Shorts の操作ボタン・タイトル等が重なる範囲の「目安」を描く
#   python shorts_safezone.py <動画.mp4> <出力.png> 秒 [秒 ...]
# 範囲は目安(端末・アプリの版で変わる): 上 0〜110(検索・メニュー)、右 x 940〜1080・y 960〜1700(高評価・コメント・共有・音)、
# 下 y 1560〜1920(チャンネル名・タイトル・音の名前・再生バー)
import subprocess, sys
from PIL import Image, ImageDraw, ImageFont

FONT = r"C:\Windows\Fonts\NotoSansJP-VF.ttf"
ZONES = [((0, 0, 1080, 110), "上: 検索・メニュー"), ((940, 960, 1080, 1700), "右: ボタン"), ((0, 1560, 1080, 1920), "下: チャンネル名・タイトル")]
video, out = sys.argv[1], sys.argv[2]
ts = sys.argv[3:]
f = ImageFont.truetype(FONT, 30)
sheet = Image.new("RGB", (540 * len(ts), 960), (0, 0, 0))
for i, t in enumerate(ts):
    fr = subprocess.run(["ffmpeg", "-v", "error", "-ss", t, "-i", video, "-frames:v", "1", "-f", "rawvideo", "-pix_fmt", "rgba", "-"], capture_output=True).stdout
    im = Image.frombytes("RGBA", (1080, 1920), fr)
    lay = Image.new("RGBA", im.size, (0, 0, 0, 0)); d = ImageDraw.Draw(lay)
    for box, lab in ZONES:
        d.rectangle(box, fill=(255, 0, 160, 70), outline=(255, 0, 160, 255), width=4)
        d.text((box[0] + 8, box[1] + 6), lab, font=f, fill=(255, 255, 255, 255), stroke_width=3, stroke_fill=(0, 0, 0, 255))
    im.alpha_composite(lay)
    sheet.paste(im.convert("RGB").resize((540, 960), Image.LANCZOS), (i * 540, 0))
sheet.save(out)
print("safezone", out)
