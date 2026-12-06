# 2026-12-06 X 宣伝動画「4つの戦術、勝つのは誰だ!?」: 撮影の 4 人のログから編集の設定(EDL)を作る。
#   python make_edl.py <撮影のフォルダ> <edl.json> [--calib 秒] [--target 秒]
# ・時刻の基準はログの utc(4 プロセスとも同じ PC の時計)。映像の 0 秒 = rec_start_utc.txt の 1 行目 + calib(画面で確かめた ffmpeg の立ち上がりの遅れ)
# ・区切り: 開始(Countdown の少し前)〜開始+30 秒 = 等速 / 中盤 = 自動の倍率 / 終了-30 秒〜全員の RESULT が出て hold 秒 = 等速
# ・倍率 = 中盤の実時間 ÷ (目標の長さ - タイトル - 等速の部分)。0.5 刻みで切り上げ(短くなる側)、4 人とも同じ倍率
# ・2026-12-06 新しい決まりの撮り直し: 死神の乱入(--focus-reaper)と死神に捕まった瞬間も等速の区切りにする(見せ場)。
#   死神の画面の位置(REAPERPOS、-capReaperPos で撮った時だけ)も EDL に入れる → edit.py が「㊙」の判子を重ねる
# ・表示の値(距離・順位・脱落・経過時間)はすべてログの実測(各自の端末の hud= と rank=、脱落は HOST の表の状態)
import json, re, sys, os

UTC = re.compile(r"utc=(\d\d):(\d\d):(\d\d\.\d+)")


def sec(h, m, s):
    return int(h) * 3600 + int(m) * 60 + float(s)


def utc_of(line):
    m = UTC.search(line)
    return sec(*m.groups()) if m else None


def utc_near(lines, i):
    """utc の無い行(ゲームのログ)の時刻 = その前の最も近い utc の行"""
    for j in range(i, -1, -1):
        u = utc_of(lines[j])
        if u is not None:
            return u
    return None


def read(path):
    with open(path, encoding="utf-8", errors="replace") as f:
        return f.read().splitlines()


def main():
    run = sys.argv[1]; out = sys.argv[2]
    calib = float(sys.argv[sys.argv.index("--calib") + 1]) if "--calib" in sys.argv else 0.0
    target = float(sys.argv[sys.argv.index("--target") + 1]) if "--target" in sys.argv else 132.0
    title_sec = 4.5
    hold = 8.0          # RESULT を見せる長さ(全員の RESULT が出てから)
    pre = 0.5           # カウントダウンの前の余白
    logs = {1: "p1_host.log", 2: "p2_join.log", 3: "p3_join.log", 4: "p4_join.log"}
    L = {n: read(os.path.join(run, f)) for n, f in logs.items()}
    r0 = open(os.path.join(run, "rec_start_utc.txt")).read().split()[0].split(":")
    rec0 = sec(*r0) + calib

    host = L[1]
    t_count = next(utc_of(l) for l in host if "runstate -> Countdown" in l)
    t_run = next(utc_of(l) for l in host if "runstate -> Running" in l)
    # 終了 = 各端末の VDIST ev=result(TIME UP / 全員脱落の確定)。RESULT の画面 = NATRESULT
    t_end = {n: next((utc_of(l) for l in L[n] if "VDIST ev=result" in l), None) for n in L}
    t_res = {n: next((utc_of(l) for l in L[n] if "NATRESULT" in l), None) for n in L}
    end = min(v for v in t_end.values() if v)
    res_all = max(v for v in t_res.values() if v)
    reason = next((l.split("Reason=")[1].strip() for l in host if "[GameOver] Reason=" in l), "?")
    limit = next((int(m.group(1)) for l in host for m in [re.search(r"TIME UP \(this device\) elapsed=[\d.]+s limit=(\d+)s", l)] if m), None)

    # 表示の値: 各自の端末の NAT 行(hud=距離、rank= の先頭「n位」、st=)
    series = {}
    for n in L:
        s = []
        for l in L[n]:
            if " NAT utc=" not in l:
                continue
            u = utc_of(l.split(" NAT ", 1)[1])
            hud = re.search(r" hud=([\d.]+)", l); rk = re.search(r"rank='(\d+)位", l); st = re.search(r" st=(\w+) char=", l)
            hp = re.search(r" hp=(\d+)/(\d+) lv=(\d+)", l)
            s.append([round(u, 3), float(hud.group(1)) if hud else None, int(rk.group(1)) if rk else None,
                      st.group(1) if st else "", int(hp.group(1)) if hp else None, int(hp.group(2)) if hp else None, int(hp.group(3)) if hp else None])
        series[n] = s
    # キャラ: 各自の NAT 行の char=(実際に走っているキャラ)
    # 2026-12-06 v3: 番号ごとのデッキ(撮影の道具が rects.txt に「P1 vs_attack rect=...」と書く)→ 編集で戦術の名前・色を引く
    builds = {}
    rp = os.path.join(run, "rects.txt")
    if os.path.exists(rp):
        for l in open(rp, encoding="utf-8", errors="replace"):
            m = re.match(r"P(\d) (\w+) rect=", l)
            if m: builds[int(m.group(1))] = m.group(2)
    chars = {}
    for n in L:
        c = next((m.group(1) for l in L[n] if " NAT utc=" in l for m in [re.search(r" char=([a-z_]+)", l)] if m), "")
        chars[n] = c
    # 脱落: HOST の VDIST の表(P#:距離/距離/状態)で Eliminated になった最初の時刻
    elim = {}
    for l in host:
        if "VDIST ev=" not in l or " tbl=" not in l:
            continue
        u = utc_of(l)
        for m in re.finditer(r"P(\d):([\d.]+)/([\d.]+)/(\w+)", l.split(" tbl=")[1]):
            n = int(m.group(1))
            if m.group(4) == "Eliminated" and n not in elim:
                elim[n] = [round(u, 3), float(m.group(2))]
    # 公式の RESULT(NATRESULT の rows=、4 人で同じかも確かめる)
    rows = {}
    for n in L:
        l = next((l for l in L[n] if "NATRESULT" in l), "")
        m = re.search(r"rows=\[([^\]]*)\]", l); rows[n] = m.group(1) if m else ""
    same = len(set(rows.values())) == 1
    result = []
    for i, m in enumerate(re.finditer(r"P(\d):(\w+):([\d.]+)/([\d.]+):k(\d+):b(\d+)", rows[1])):
        result.append({"player": int(m.group(1)), "state": m.group(2), "dist": max(float(m.group(3)), float(m.group(4))), "kills": int(m.group(5))})  # 生き残りは FinalDistance が 0 のことがある → 大きい方
    vs_rank = {}
    for n in L:
        l = next((l for l in L[n] if "NATRESULT" in l), "")
        m = re.search(r" vs=#(\d+)/(\d+)", l); d = re.search(r" dist=([\d.]+)", l); me = re.search(r" me=P(\d)", l)
        if me and int(me.group(1)) != n:
            print(f"WARN log {n} is me=P{me.group(1)} (番号の割り当てが違う)")
        vs_rank[int(me.group(1)) if me else n] = {"rank": int(m.group(1)) if m else None, "dist": float(d.group(1)) if d else None}

    # 2026-12-06: RESULT の画面の MILE の内訳・一覧(「REAPER」を ？？？ に描き直すため): HOST の VERSUS PAY の割合 + 各自の NATRESULT の額
    pay = {}
    for l in host:
        m = re.search(r"VERSUS PAY P(\d) rank (\d+)/(\d+) state=(\w+) eligible=\w+ rankBonus=\+([\d.]+)% reaperBonus=\+([\d.]+)%", l)
        if m:
            pay[int(m.group(1))] = {"rank": int(m.group(2)), "players": int(m.group(3)), "state": m.group(4), "rb": float(m.group(5)), "pb": float(m.group(6))}
    nat = {}
    for n in L:
        l = next((l for l in L[n] if "NATRESULT" in l), "")
        g = lambda k: (lambda m: int(m.group(1)) if m else 0)(re.search(r" " + k + r"=(\d+)", l))
        nat[n] = {"rank_mile": g("rank"), "reaper_mile": g("reaper"), "saved": g("savedMile"), "base": g("base")}
    # 2026-12-06: 残り 1 人で決着した時、勝者の表の距離は FinalDistance が 0 で、もう一方は生の位置(画面の距離と違う)。
    #  ゲームの RESULT の画面は「残り 1 人になった時点の距離」(HOST の LAST PLAYER STANDING の行)を出すので、それにそろえる
    for l in host:
        m = re.search(r"VERSUS LAST PLAYER STANDING: P(\d) at ([\d.]+)m", l)
        if m:
            for r in result:
                if r["player"] == int(m.group(1)) and r["state"] != "Eliminated":
                    r["dist"] = float(m.group(2))
                    if r["player"] in vs_rank:  # 勝者の画面の札も RESULT の画面と同じ距離に(NATRESULT の dist は決着後も走った分を含む)
                        vs_rank[r["player"]]["dist"] = float(m.group(2))
    # 公式の順位 = 各自の RESULT の vs=#順位(rows= は表の並びで順位順ではない)
    for r in result:
        r["rank"] = vs_rank[r["player"]]["rank"]
    result.sort(key=lambda r: r["rank"] or 99)
    v = lambda u: round(u - rec0, 3)  # utc → 映像の秒
    # 死神: 乱入(HOST の REAPER ARRIVED)・捕まった人(HOST の CAPTURED)・各画面の位置(REAPERPOS)
    t_reaper = next((utc_near(host, i) for i, l in enumerate(host) if "REAPER ARRIVED banner" in l), None)
    captures = []
    for i, l in enumerate(host):
        m = re.search(r"P(\d) CAPTURED by the reaper", l)
        if m:
            captures.append([int(m.group(1)), round(utc_near(host, i), 3)])
    reaper_pos = {}
    for n in L:
        tr = []
        for l in L[n]:
            if " REAPERPOS sw=" not in l:
                continue
            m = re.search(r"sw=(\d+) sh=(\d+) n=(\d+) r=(.*)$", l)
            sx, sy = 960.0 / int(m.group(1)), 540.0 / int(m.group(2))
            rects = []
            for part in filter(None, m.group(4).strip().split(";")):
                x0, y0, x1, y1 = map(float, part.split(","))
                rects.append([round(x0 * sx), round(y0 * sy), round(x1 * sx), round(y1 * sy)])
            tr.append([round(utc_of(l), 3), rects])
        reaper_pos[n] = tr
    # 各端末の画面に「死神」が出る知らせの時刻(予告 60/30/10 秒・乱入・実績 REAPER SIGHTED)→ edit.py が「？？？」に差し替える
    reaper_ui = {}
    for n in L:
        ev = {"warn": [], "arrive": None, "sighted": None, "out_toast": []}
        for i, l in enumerate(L[n]):
            mo = re.search(r"REAPER OUT P(\d) \(no revive\) shown on this device", l)
            if mo:  # 「(P#が)死神に倒されました(復活できません)」の通知(2.5 秒)
                ev["out_toast"].append([int(mo.group(1)), round(utc_near(L[n], i), 3)])
                continue
            if "REAPER APPROACHING warning" in l:
                ev["warn"].append(round(utc_near(L[n], i), 3))
            elif "REAPER ARRIVED banner" in l and ev["arrive"] is None:
                ev["arrive"] = round(utc_near(L[n], i), 3)
            elif "COMPLETE reaper_meet" in l and ev["sighted"] is None:
                ev["sighted"] = round(utc_near(L[n], i), 3)
        reaper_ui[n] = ev
    a0, a1 = v(t_count - pre), v(t_run + 30.0)
    c0 = v(end - 30.0)
    c1 = v(res_all + hold)
    # 等速の見せ場: 乱入の 6 秒前〜12 秒後、捕まった瞬間の 4 秒前〜3 秒後(重なりはまとめる。開始/終わりの等速の部分とも)
    focus = []
    if t_reaper and "--focus-reaper" in sys.argv:
        focus.append([v(t_reaper - 6.0), v(t_reaper + 12.0)])
        for _, u in captures:
            focus.append([v(u - 4.0), v(u + 3.0)])
    windows = sorted([[a0, a1]] + focus + [[c0, c1]])
    merged = []
    for w in windows:
        if merged and w[0] <= merged[-1][1] + 2.0:
            merged[-1][1] = max(merged[-1][1], w[1])
        else:
            merged.append(list(w))
    merged[0][0] = a0; merged[-1][1] = c1
    normal = sum(b - a for a, b in merged)
    gaps = [[merged[i][1], merged[i + 1][0]] for i in range(len(merged) - 1)]
    mid = sum(b - a for a, b in gaps)
    budget = target - title_sec - normal
    rate = mid / budget if budget > 0 else 1.0
    rate = max(1.0, -(-rate * 2 // 1) / 2)  # 0.5 刻みで切り上げ
    total = title_sec + normal + mid / rate
    segments = []
    for i, w in enumerate(merged):
        name = "start" if i == 0 else ("finale" if i == len(merged) - 1 else "focus")
        segments.append({"name": name, "src": w, "rate": 1.0})
        if i < len(gaps):
            segments.append({"name": "middle", "src": gaps[i], "rate": rate})
    edl = {
        "run": os.path.abspath(run).replace("\\", "/"), "video": "quad_raw.mkv",
        "rec0_utc": rec0, "calib": calib, "title_sec": title_sec, "fps": 60,
        "t_countdown_utc": t_count, "t_running_utc": t_run, "t_end_utc": end, "t_result_all_utc": res_all,
        "end_by_device_utc": t_end, "result_by_device_utc": t_res, "end_reason": reason, "time_limit_sec": limit,
        "segments": segments,
        "t_reaper_utc": t_reaper, "captures": captures, "reaper_pos": reaper_pos, "reaper_ui": reaper_ui, "pay": pay, "nat": nat,
        "match_sec": round(end - t_run, 2), "mid_real_sec": round(mid, 2), "out_total_sec": round(total, 2),
        "builds": builds, "series": series, "chars": chars, "elim": elim, "result_rows": result, "result_rows_same_on_4": same, "vs_rank": vs_rank,
    }
    with open(out, "w", encoding="utf-8") as f:
        json.dump(edl, f, ensure_ascii=False, indent=1)
    print(f"match {end - t_run:.1f}s reason={reason} | fast x{rate} over {mid:.1f}s | total {total:.1f}s")
    print("segments:", " ".join(f"{g['name']}[{g['src'][0]:.1f}-{g['src'][1]:.1f}]x{g['rate']}" for g in segments))
    print("reaper:", (round(t_reaper - t_run, 1) if t_reaper else None), "s after start | captures:", [[n, round(u - t_run, 1)] for n, u in captures],
          "| reaperpos samples:", {n: len(t) for n, t in reaper_pos.items()})
    print("result same on 4:", same, "| ", " / ".join(f"#{r['rank']} P{r['player']} {r['dist']}m {r['state']}" for r in result))
    print("vs_rank:", vs_rank, "| elim:", elim, "| chars:", chars)


if __name__ == "__main__":
    main()
