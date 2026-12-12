# 30 秒の宣伝動画の編集表を作る(横 ja / 横 en / 縦 ja)。切り替えは BGM(bgm_boss_strong、162BPM、64 拍で一周)の拍の整数倍
#   python make_edl.py <版: land_ja|land_en|port_ja> <撮影の親フォルダ> <出力.json>
# 区切りの元の秒(in)は、撮影の素材を見て版ごとに決めた値(下の PLAN)。撮影は版ごとに別の回なので、同じ場面でも秒が少し違う
import json, os, sys

B = 60.0 / 162.0  # 1 拍
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
ASSETS = os.path.join(ROOT, "Unity", "2ndAction", "Assets")
BGM = os.path.join(ASSETS, "Audio", "Placeholder", "Bgm", "bgm_boss_strong_n.wav")
JINGLE = os.path.join(ASSETS, "Audio", "Placeholder", "Jingle", "jingle_result.wav")
LOGO = os.path.join(ASSETS, "Art", "UI", "TitleLogoV2.png")
CAPS = os.path.join(ROOT, "Docs", "PromoTrailer30_2026-12-13", "captions.tsv")

# 区切り: (区間, 撮影の組, 場面, 元の秒, 拍, 寄せ, キャラを追う, その他)
#  区間 = 字幕の番号(c1〜c8、title)。拍の合計 = 81(30.0 秒)
#  組: play / cards / mp_coop / mp_versus / fold
PLAN = {
    "land_ja": [],
    "land_en": [],
    "port_ja": [],
}


PORT_BREAK = {
    "指先ひとつで、駆け抜けろ。": "指先ひとつで、\n駆け抜けろ。",
    "共に走るか。競い合うか。": "共に走るか。\n競い合うか。",
    "決めるのはプレイヤー！": "決めるのは\nプレイヤー！",
}


def load_caps(lang):
    rows = {}
    for ln in open(CAPS, encoding="utf-8").read().splitlines()[1:]:
        p = ln.split("\t")
        rows[p[0]] = p[1 if lang == "ja" else 2].replace("\\n", "\n")
    return rows


def build(ver, capdir, plan):
    land = ver.startswith("land")
    lang = ver.split("_")[1]
    W, H = (1920, 1080) if land else (1080, 1920)
    sets = {
        "play": f"{'land' if land else 'port'}_{lang}_play",
        "cards": f"{'land' if land else 'port'}_{lang}_cards",
        "fold": f"port_{lang}_fold",
        "mp_coop": f"mp_coop_{'land' if land else 'port'}_{lang}",
        "mp_versus": f"mp_versus_{'land' if land else 'port'}_{lang}",
    }
    cuts, t, sect = [], 0.0, {}
    for row in plan:
        sec, st, shot, tin, beats, zoom, track = row[:7]
        kw = row[7] if len(row) > 7 else {}
        d = os.path.join(capdir, sets[st])
        if st.startswith("mp_"):
            src, pos = os.path.join(d, "p2_screen.mkv"), None
        else:
            src, pos = os.path.join(d, "raw", shot + ".mkv"), os.path.join(d, "raw", shot + "_pos.tsv")
        c = {"sect": sec, "src": src, "pos": pos, "in": tin, "dur": round(beats * B, 5), "zoom": zoom, "track": track}
        c.update(kw)
        if st.startswith("mp_"):
            c["se_gain"] = 0.0  # 画面の録画には音が無い(BGM と前後の効果音だけ)
            if not land:
                c.setdefault("crop_src", [658, 2, 604, 1074])  # 外部モニターの中央の縦の窓
        cuts.append(c)
        sect.setdefault(sec, [t, t]); sect[sec][1] = t + c["dur"]
        t += c["dur"]
    total = t
    caps = load_caps(lang)
    big = 1.0 if land else 1.0
    capl = []
    for k in ["c1", "c2", "c3", "c4", "c5", "c6", "c7", "c8"]:
        if k not in sect:
            continue
        a, b = sect[k]
        hero = k == "c8"
        if land:
            size = 150 if hero else (104 if lang == "ja" else 108)
            y = 0.80 if hero else 0.84
            mw = 1700
        else:
            size = 150 if hero else (104 if lang == "ja" else 96)
            y = 0.36 if hero else 0.38  # 縦は空の所(操作キャラ・敵は下 0.6〜0.8、Shorts の右の列 y 0.5〜0.885 より上)
            mw = 880  # 中央で x 100〜980 → Shorts の右の列(x 940〜)に掛からない幅にしてある(y 0.5 より下へ動かす時も)
        if k == "c3" and lang == "ja":
            y -= 0.04 if land else 0.03
        keys, tt = [], 0.0
        for c in cuts:  # 切り替えごとの字幕の高さ(cap_y)
            if c["sect"] == k and "cap_y" in c and tt > a + 0.01:
                keys.append([round(tt - 0.06, 3), c["cap_y"]])
            tt += c["dur"]
        first = next((c for c in cuts if c["sect"] == k), {})
        if "cap_y" in first:
            y = first["cap_y"]
        text = caps[k]
        if not land and lang == "ja":  # 縦は幅が狭いので、文言は変えずに 2 行に分けて大きく見せる
            text = PORT_BREAK.get(text, text)
        capl.append({"y_keys": keys, "t0": round(a + 0.06, 3), "t1": round(b - 0.02, 3), "text": text, "size": int(size * big), "y": y,
                     "color": [232, 196, 102] if hero else [255, 255, 255], "style": "hero" if hero else "normal", "max_w": mw})
    title_t0 = sect.get("title", [total, total])[0]
    edl = {
        "W": W, "H": H, "dur": round(total, 4), "version": ver,
        "cuts": cuts, "captions": capl,
        "title": {"t0": round(title_t0, 4), "logo": LOGO, "logo_w": 0.60 if land else 0.86, "logo_y": 0.40 if land else 0.36},
        "audio": {
            "lufs": -14.0, "se_gain": 0.55,
            "bgm": [
                {"file": BGM, "loop": True, "at": 0.0, "from": 0.0, "dur": round(title_t0 + 0.25, 4), "gain": 0.9, "fade_out": 0.35},
                {"file": JINGLE, "at": round(title_t0 - 0.02, 4), "from": 0.0, "dur": round(total - title_t0 + 0.02, 4), "gain": 1.0, "fade_out": 0.5},
            ],
        },
    }
    return edl


def main():
    ver, capdir, out = sys.argv[1], sys.argv[2], sys.argv[3]
    plan = json.load(open(sys.argv[4], encoding="utf-8"))[ver] if len(sys.argv) > 4 else PLAN[ver]
    edl = build(ver, capdir, plan)
    beats = round(sum(c["dur"] for c in edl["cuts"]) / B, 2)
    print(f"{ver}: {len(edl['cuts'])} cuts, {edl['dur']:.3f}s ({beats} beats)")
    json.dump(edl, open(out, "w", encoding="utf-8"), ensure_ascii=False, indent=1)


if __name__ == "__main__":
    main()
