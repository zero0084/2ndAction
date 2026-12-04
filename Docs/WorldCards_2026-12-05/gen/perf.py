# 8人の負荷の比べ方: WCSTATE の fps / netOut / netIn / ping / monoMB(HOST)と mem.csv / cpu.csv(全プロセス)
#   python perf.py run/wc_p8 run/wc_p8base ...
import sys, os, re, csv, statistics as st
def kv(line):
    return dict(re.findall(r'(\w+)=([-\d.]+)', line))
for d in sys.argv[1:]:
    rows = []
    for l in open(os.path.join(d, "p1_host.log"), encoding="utf-8", errors="ignore"):
        if "WCSTATE" in l: rows.append(kv(l))
    rows = rows[len(rows) // 5:]  # 始まりの読み込みを除く
    def m(k):
        v = [float(r[k]) for r in rows if k in r]
        return f"{st.median(v):.1f}" if v else "-"
    mem = cpu = "-"
    p = os.path.join(d, "mem.csv")
    if os.path.exists(p):
        r = list(csv.reader(open(p)))[1:]
        r = r[len(r) // 3:]
        vals = [float(x) for row in r for x in row[1:] if x not in ("", "0")]
        if vals: mem = f"{st.median(vals):.0f}MB(中央値)/{max(vals):.0f}MB(最大)"
        c = list(csv.reader(open(os.path.join(d, "cpu.csv"))))[1:]
        if len(c) > 2:
            a, b = c[len(c) // 3], c[-1]; dt = float(b[0]) - float(a[0])
            if dt > 0: cpu = " ".join(f"{(float(y) - float(x)) / dt * 100:.0f}%" for x, y in zip(a[1:], b[1:]))
    print(f"{os.path.basename(d)}: 記録 {len(rows)} fps {m('fps')} HOST送信 {m('netOut')}KB/s 受信 {m('netIn')}KB/s ping {m('ping')}ms mono {m('monoMB')}MB 敵 {m('living')} | 作業セット {mem} | CPU(1コア=100%) {cpu}")
