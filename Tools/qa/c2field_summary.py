# 2026-12-02 カード200枚化: -qaC2Verify F の c2field.tsv を、同じマップ・同じ距離の「カードなし」と比べてまとめる。
#  使い方: python -I c2field_summary.py <c2field.tsv> <出力.tsv>
import csv, sys

sys.stdout.reconfigure(encoding="utf-8")
src, dst = sys.argv[1], sys.argv[2]
rows = list(csv.DictReader(open(src, encoding="utf-8"), delimiter="\t"))
base = {(r["stage"], r["dist"]): r for r in rows if r["card"] == "(none)"}


def f(v):
    try:
        return float(v)
    except ValueError:
        return None


out = ["card\tstage\tdist\tkmh\tseen\tkillRatio\tbaseKillRatio\tdeltaKill\tmedianTtk\tbaseTtk\tttkChange\tfired\thitsPerFire\tmissRate\tcardShare\tkillsByCard\tkillsShared\tcardDmgPerSec\tenemiesTouched"]
for r in rows:
    if r["card"] == "(none)":
        continue
    b = base.get((r["stage"], r["dist"]))
    kr, bkr = f(r["killRatio"]), f(b["killRatio"]) if b else None
    t, bt = f(r["medianTtk"]), f(b["medianTtk"]) if b else None
    secs = f(r["secs"]) or 1
    seen = int(r["seen"]) or 1
    out.append("\t".join([
        r["card"], r["stage"], r["dist"], r["kmh"], r["seen"],
        f"{kr:.2f}" if kr is not None else "-", f"{bkr:.2f}" if bkr is not None else "-",
        f"{kr - bkr:+.2f}" if kr is not None and bkr is not None else "-",
        r["medianTtk"], b["medianTtk"] if b else "-",
        f"{(t / bt - 1) * 100:+.0f}%" if t and bt else "-",
        r["fired"], r["hitsPerFire"], r["missRate"], r["cardShare"],
        r["killsCard"], r["killsBoth"], f"{int(r['cardDmg']) / secs:.0f}", f"{int(r['enemiesTouchedByCard']) / seen:.2f}",
    ]))
open(dst, "w", encoding="utf-8").write("\n".join(out) + "\n")
print("\n".join(out))
