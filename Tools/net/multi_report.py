# 2026-12-02 マルチ総合試験: 試験のフォルダ(natn.sh の出力)ごとの結果を1行にまとめた表(Markdown)を作る。
#  使い方: python -I multi_report.py <出力.md> <まとめのフォルダ>...(その下の各試験のフォルダを読む)
import re, sys, os, glob

sys.stdout.reconfigure(encoding="utf-8")
OUT = sys.argv[1]; ROOTS = sys.argv[2:]


def rres_early(results):
    # 先に脱出/脱落した人の RESULT は、その時点の表(まだ走っている人は Alive 0.0)
    return any(r and ":Alive:" in r for r in results)


def last(pattern, text):
    m = re.findall(pattern, text)
    return m[-1] if m else None


rows = ["| 試験 | 人数 | 終わり方 | 同期(出現/ダメージ/撃破 HOST と全員) | 二重 | 例外 | RESULT の行(全員一致) | MILE の照合 | FPS 平均/最低 | 最大メモリ MB |", "|---|---|---|---|---|---|---|---|---|---|"]
for root in ROOTS:
    for d in sorted(glob.glob(os.path.join(root, "*"))):
        if not os.path.isdir(d): continue
        logs = sorted(glob.glob(os.path.join(d, "p*_*.log")), key=lambda x: int(re.match(r"p(\d+)", os.path.basename(x)).group(1)))
        if not logs: continue
        name = os.path.basename(root) + "/" + os.path.basename(d)
        ends, nets, results, exc, fps, fmin = [], [], [], 0, [], []
        for f in logs:
            t = open(f, encoding="utf-8", errors="replace").read()
            s = last(r"SUMMARY reason=([^\n]*?) role=", t)
            ends.append(("上限" if s and "time limit" in s else "自然" if s and "natural end" in s else "退出" if s and "left" in s else "なし(強制終了)" if not s else s[:12]))
            exc += sum(1 for l in t.splitlines() if "Exception: " in l and "LastException" not in l)
            n = last(r"net\[spawns=(\d+) dmgEvents=(\d+) deaths=(\d+) reqSent=\d+ reqApplied=\d+ reqIgnored=\d+ dup=(\d+)", t)
            nets.append(n)
            r = last(r"NATRESULT [^\n]*?rows=\[([^\]]*)\]", t)
            results.append(r)
            for m in re.finditer(r"\[C2MP\][^\n]*?fps=([0-9.]+)", t): fps.append(float(m.group(1)))
        host = nets[0]
        if host:
            same = all(n is not None and n[:3] == host[:3] for n in nets[1:] if n is not None)
            early = len(set(ends)) > 1 or any(e in ("退出", "なし(強制終了)") for e in ends)
            sync = f"{'/'.join(host[:3])} {'一致' if same else '終了の時刻が違う' if early or rres_early(results) else '差あり'}"
            dup = str(sum(int(n[3]) for n in nets if n))
        else:
            sync, dup = "-", "-"
        rs = [r for r in results if r]
        rres = "-" if not rs else ("一致" if len(set(rs)) == 1 else ("先に終わった人の時点の表" if rres_early(results) else f"不一致({len(set(rs))}種)"))
        n4 = os.path.join(d, "nat4.txt")
        mile = "-"
        if os.path.exists(n4):
            t4 = open(n4, encoding="utf-8", errors="replace").read()
            sec = t4.split("## MILE の流れの照合")[1].split("##")[0] if "## MILE の流れの照合" in t4 else ""
            if sec: mile = "問題なし" if all("問題なし" in l for l in sec.strip().splitlines() if l.strip().startswith("P")) else "要確認"
        mem = "-"
        mc = os.path.join(d, "mem.csv")
        if os.path.exists(mc):
            vals = []
            for l in open(mc).read().splitlines()[1:]:
                vals += [int(x) for x in l.split(",")[1:] if x.isdigit()]
            mem = str(max(vals)) if vals else "-"
        f2 = [x for x in fps[1:]] if len(fps) > 1 else fps
        fp = f"{sum(f2) / len(f2):.1f}/{min(f2):.1f}" if f2 else "-"
        rows.append(f"| {name} | {len(logs)} | {' '.join(sorted(set(ends)))} | {sync} | {dup} | {exc} | {rres} | {mile} | {fp} | {mem} |")
open(OUT, "w", encoding="utf-8").write("\n".join(rows) + "\n")
print("\n".join(rows))
