# 2026-12-06 X 宣伝動画「4つの戦術、勝つのは誰だ!?」: 撮影の 4 人のログから編集の設定(EDL)を作る。
#   python make_edl.py <撮影のフォルダ> <edl.json> [--calib 秒] [--target 秒]
# ・時刻の基準はログの utc(4 プロセスとも同じ PC の時計)。映像の 0 秒 = rec_start_utc.txt の 1 行目 + calib(画面で確かめた ffmpeg の立ち上がりの遅れ)
# ・区切り: 開始(Countdown の少し前)〜開始+30 秒 = 等速 / 中盤 = 自動の倍率 / 終了-30 秒〜全員の RESULT が出て hold 秒 = 等速
# ・倍率 = 中盤の実時間 ÷ (目標の長さ - タイトル - 等速の部分)。0.5 刻みで切り上げ(短くなる側)、4 人とも同じ倍率
# ・表示の値(距離・順位・脱落・経過時間)はすべてログの実測(各自の端末の hud= と rank=、脱落は HOST の表の状態)
import json, re, sys, os

UTC = re.compile(r"utc=(\d\d):(\d\d):(\d\d\.\d+)")


def sec(h, m, s):
    return int(h) * 3600 + int(m) * 60 + float(s)


def utc_of(line):
    m = UTC.search(line)
    return sec(*m.groups()) if m else None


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
        result.append({"player": int(m.group(1)), "state": m.group(2), "dist": float(m.group(3)), "kills": int(m.group(5))})
    vs_rank = {}
    for n in L:
        l = next((l for l in L[n] if "NATRESULT" in l), "")
        m = re.search(r" vs=#(\d+)/(\d+)", l); d = re.search(r" dist=([\d.]+)", l); me = re.search(r" me=P(\d)", l)
        if me and int(me.group(1)) != n:
            print(f"WARN log {n} is me=P{me.group(1)} (番号の割り当てが違う)")
        vs_rank[int(me.group(1)) if me else n] = {"rank": int(m.group(1)) if m else None, "dist": float(d.group(1)) if d else None}

    # 公式の順位 = 各自の RESULT の vs=#順位(rows= は表の並びで順位順ではない)
    for r in result:
        r["rank"] = vs_rank[r["player"]]["rank"]
    result.sort(key=lambda r: r["rank"] or 99)
    v = lambda u: round(u - rec0, 3)  # utc → 映像の秒
    a0, a1 = v(t_count - pre), v(t_run + 30.0)
    c0 = v(end - 30.0)
    c1 = v(res_all + hold)
    normal = (a1 - a0) + (c1 - c0)
    mid = c0 - a1
    budget = target - title_sec - normal
    rate = mid / budget if budget > 0 else 1.0
    rate = max(1.0, -(-rate * 2 // 1) / 2)  # 0.5 刻みで切り上げ
    total = title_sec + normal + mid / rate
    edl = {
        "run": os.path.abspath(run).replace("\\", "/"), "video": "quad_raw.mkv",
        "rec0_utc": rec0, "calib": calib, "title_sec": title_sec, "fps": 60,
        "t_countdown_utc": t_count, "t_running_utc": t_run, "t_end_utc": end, "t_result_all_utc": res_all,
        "end_by_device_utc": t_end, "result_by_device_utc": t_res, "end_reason": reason, "time_limit_sec": limit,
        "segments": [
            {"name": "start", "src": [a0, a1], "rate": 1.0},
            {"name": "middle", "src": [a1, c0], "rate": rate},
            {"name": "finale", "src": [c0, c1], "rate": 1.0},
        ],
        "match_sec": round(end - t_run, 2), "mid_real_sec": round(mid, 2), "out_total_sec": round(total, 2),
        "series": series, "chars": chars, "elim": elim, "result_rows": result, "result_rows_same_on_4": same, "vs_rank": vs_rank,
    }
    with open(out, "w", encoding="utf-8") as f:
        json.dump(edl, f, ensure_ascii=False, indent=1)
    print(f"match {end - t_run:.1f}s reason={reason} | start {a0:.2f}-{a1:.2f} mid {a1:.2f}-{c0:.2f} ({mid:.1f}s) x{rate} finale {c0:.2f}-{c1:.2f} | total {total:.1f}s")
    print("result same on 4:", same, "| ", " / ".join(f"#{r['rank']} P{r['player']} {r['dist']}m {r['state']}" for r in result))
    print("vs_rank:", vs_rank, "| elim:", elim, "| chars:", chars)


if __name__ == "__main__":
    main()
