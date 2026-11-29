# -*- coding: utf-8 -*-
# 宣伝動画「スマホでの遊び方」最終の作り直し(2026-11-29 マスター: 敵は通常のマップのように画面の端から出てくる / ボスも一体)の区切り。
#  第2版(make_edl.py)と同じ構成・字幕・ロゴ。変えた所:
#   ・撮影の台本(QaSweep.PromoFlick.cs)で敵を画面の外から出すので、区切りは同じ考え方(フリックの時刻が基準)のまま
#   ・後ろフリックの相手は、打ち上げの間に追い越した敵
#   ・締めは雑魚の打ち上げの代わりに、2km の関門のボス(pf_boss): 入ってくる → 前フリックで崩す → 打ち上げ〜急降下(拡大)→ 撃破 → ロゴ
#   python make_edl3.py <撮影のフォルダ(side/fold/oblique/land がある)> <edl.json>
import io, json, os, subprocess, sys

FPS = 60
cap = sys.argv[1]; out = sys.argv[2]
ZOOM_SIDE = [0.5, 0.12, 0.42]   # 雑魚のコンボの拡大(2倍)
ZOOM_BOSS = [0.66, 0.06, 0.30]  # ボスは体が大きいので広め(1.5倍)
INSET_LAND = [0.42, 0.12, 0.18]


def flicks(view, shot):
    p = os.path.join(cap, view, "raw", shot + "_flicks.tsv")
    rows = []
    for ln in io.open(p, encoding="utf-8").read().splitlines()[1:]:
        f = ln.split("\t")
        rows.append((int(f[0]) / FPS, f[1], f[2]))
    return rows


def length(view, shot):
    r = subprocess.run([os.environ.get("FFPROBE", "ffprobe"), "-v", "error", "-show_entries", "format=duration", "-of", "default=nw=1:nk=1",
                        os.path.join(cap, view, "raw", shot + ".mkv")], capture_output=True, text=True)
    return float(r.stdout.strip())


def seg(view, shot, a, b, **kw):
    d = {"shot": shot, "view": view, "layout": kw.pop("layout", "portrait"), "start": round(a, 3), "end": round(b, 3)}
    d.update(kw); return d


combo = flicks("side", "pf_combo")
ups = [t for t, d, r in combo if d == "Up"]
backs = [t for t, d, r in combo if d == "Backward"]
downs = [t for t, d, r in combo if d == "Down"]
fwd_after = [t for t, d, r in combo if d == "Forward" and t > downs[-1]]
LC = length("side", "pf_combo")
C1 = "フリックで、コンボをつなげ。"; C2 = "横でも、縦でも。"; C3 = "縦画面は、3つの見え方から。"; C4 = "走りは自動。攻撃はフリック。"
segs = []
# 冒頭(拡大): 上フリックの 0.5 秒前から → 空中で前フリック → 急降下 → 着地(後ろフリックの手前まで)
segs.append(seg("side", "pf_combo", ups[0] - 0.5, backs[0] - 0.25, caption=C1, zoom=ZOOM_SIDE))
# 横画面: 全体(下)+ 同じ場面の戦闘部分の拡大(上)
land = flicks("land", "pf_land")
b0 = max(0.0, land[0][0] - 0.9)
segs.append(seg("land", "pf_land", b0, b0 + 5.5, layout="land2", inset=INSET_LAND, caption=C2))
# 縦の3つの見え方(4.2 秒ずつ)
for v, name in (("side", "① 横から見る"), ("fold", "② 上下2段で見る"), ("oblique", "③ 斜め上から見る")):
    fl = flicks(v, "pf_launch")
    u = [t for t, d, r in fl if d == "Up"][0]
    s0 = max(0.0, u - 0.6)
    sg = seg(v, "pf_launch", s0, s0 + 4.2, caption=C3, label=name)
    if v == "fold": sg.update(caption_y=600, caption_size=64, note="下：今の走り ／ 上：その先（右端で折り返し）", note_y=1700)
    if v == "oblique": sg.update(caption_y=600, caption_size=60)
    segs.append(sg)
# コンボ紹介: 後ろフリック(全体)→ 2回目の打ち上げから急降下(拡大)→ 地上の敵へ前フリック(全体)
d0 = segs[0]["end"]
z0 = ups[1] - 0.4; z1 = downs[1] + 0.6
c_end = (fwd_after[-1] + 0.55) if fwd_after else z1 + 1.5
segs.append(seg("side", "pf_combo", d0, z0, caption=C4))
segs.append(seg("side", "pf_combo", z0, z1, caption=C4, zoom=ZOOM_SIDE))
segs.append(seg("side", "pf_combo", z1, min(LC - 0.05, c_end), caption=C4))
# 締め: ボス(入ってくる → 前フリックで崩す → 打ち上げ〜急降下(拡大)→ 撃破 → ロゴ)
boss = flicks("side", "pf_boss")
LB = length("side", "pf_boss")
bf = [t for t, d, r in boss if d == "Forward"]
bu = [t for t, d, r in boss if d == "Up"]
bd = [t for t, d, r in boss if d == "Down"]
first = bf[0] if bf else 1.0
s_in = max(0.0, first - 1.3)                       # 入ってきて構える所から
if bu:
    # 撮影はボスが倒れるまで「前×3 → 上 → 空中で前×2 → 下」をくり返す(約 2.2 秒ごと)。動画は
    #  入ってくる〜最初の前×3(全体)→ 最初の 上〜下(拡大)→ 最後の一連〜撃破(全体、ロゴが重なる)。間の くり返しは詰める
    pre_end = bu[0] - 0.4
    segs.append(seg("side", "pf_boss", s_in, pre_end, caption=""))
    zb1 = (bd[0] + 0.6) if bd else bu[0] + 2.0
    segs.append(seg("side", "pf_boss", pre_end, zb1, caption="", zoom=ZOOM_BOSS))
    # 最後の一連(急降下で倒す)〜倒れて崩れる〜「2,000m CLEAR」まで。急降下から 3.0 秒後に「BOSS REWARD」(報酬の3択)が出るので、その手前で終える。
    #  ロゴ(end_card_seconds = 2.0)は急降下の 1 秒後から重なる(倒れる所を見せてから)
    last = boss[-1][0]
    fin0 = max(zb1, last - 1.0)
    segs.append(seg("side", "pf_boss", fin0, min(LB - 0.05, last + 3.0), caption=""))
else:
    segs.append(seg("side", "pf_boss", s_in, min(LB - 0.05, (boss[-1][0] if boss else s_in) + 3.4), caption=""))
edl = {"capture_dir": cap, "segments": segs, "end_card_seconds": 2.0, "bgm_volume": 0.28, "se_volume": 1.0,
       "note": "start/end = 撮影の映像の秒(等速)。shot = raw の名前、view = 撮影のフォルダ(side/fold/oblique/land)。zoom/inset = [幅の割合, 左, 上]"}
io.open(out, "w", encoding="utf-8").write(json.dumps(edl, ensure_ascii=False, indent=1))
print(f"[edl] total {sum(s['end'] - s['start'] for s in segs):.2f}s -> {out}")
t = 0.0
for s in segs:
    d = s['end'] - s['start']
    print(f"  {t:6.2f}-{t + d:6.2f} {s['view']:8s} {s['shot']:10s} {s['start']:6.2f}-{s['end']:6.2f} {'zoom' if s.get('zoom') else s['layout']:9s} {s.get('caption', '')} {s.get('label', '')}")
    t += d
