# 2026-12-02 マルチ総合試験: natn.sh の記録から、人ごとのカード(発射/命中/回る刃の機会)・防御/反射/属性・敵の同期の数・フレーム時間・メモリをまとめる。
#  使い方: python -I c2mp.py <run フォルダ> [出力.tsv]
import re, sys, os, glob, csv

sys.stdout.reconfigure(encoding="utf-8")
D = sys.argv[1]
OUTF = sys.argv[2] if len(sys.argv) > 2 else os.path.join(D, "c2mp.tsv")
KV = re.compile(r"(\w+)=(-?[0-9.]+)")


def parse(line):
    body = line.split("[C2MP]", 1)[1]
    d = {}
    by = re.search(r"by=\[(.*?)\]", body)
    ob = re.search(r"orbitBy=\[(.*?)\]", body)
    net = re.search(r"net\[(.*?)\]", body)
    rest = re.sub(r"(by|orbitBy)=\[.*?\]|net\[.*?\]", "", body)
    for k, v in KV.findall(rest):
        d[k] = float(v)
    d["join"] = "join=True" in body
    d["by"] = {}
    if by and by.group(1).strip():
        for e in by.group(1).split():
            k, v = e.split(":", 1); f, h = v.split("/"); d["by"][k] = (int(f), int(h))
    d["orbitBy"] = {}
    if ob and ob.group(1).strip():
        for e in ob.group(1).split():
            k, v = e.split(":", 1); d["orbitBy"][k] = int(v)
    d["net"] = {}
    if net:
        for k, v in KV.findall(net.group(1)):
            d["net"][k] = int(float(v))
    lv = re.search(r"lives=(\d+)/(\d+)", body)
    if lv: d["lives"] = (int(lv.group(1)), int(lv.group(2)))
    return d


players = {}
for f in sorted(glob.glob(os.path.join(D, "p*_*.log")), key=lambda x: int(re.match(r"p(\d+)", os.path.basename(x)).group(1))):
    pn = int(re.match(r"p(\d+)", os.path.basename(f)).group(1))
    rows = []
    exc = 0
    for line in open(f, encoding="utf-8", errors="replace"):
        if "[C2MP]" in line: rows.append(parse(line))
        if "Exception: " in line and "LastException" not in line: exc += 1
    players[pn] = (rows, exc, os.path.basename(f))

out = []
hdr = ["player", "role", "samples", "lastDist", "fired", "hits", "orbitHits", "orbitChance", "orbitHitEnemies", "def", "shieldBlocks", "reflects", "erased", "armorUses",
       "copies", "converge", "marks", "weave", "burn", "chill", "bolt", "lifesteal", "spawns", "dmgEvents", "deaths", "reqSent", "reqApplied", "reqIgnored", "dup",
       "fpsAvg", "fpsMin", "worstMs", "slow50", "unityMBfirst", "unityMBmax", "unityMBlast", "exceptions", "cards"]
out.append("\t".join(hdr))
for pn, (rows, exc, name) in sorted(players.items()):
    if not rows:
        out.append(f"p{pn}\t{'JOIN' if 'join' in name else 'HOST'}\t0" + "\t-" * (len(hdr) - 4) + f"\t{exc}"); continue
    last = rows[-1]
    fired = sum(v[0] for v in last["by"].values()); hits = sum(v[1] for v in last["by"].values()); ohits = sum(last["orbitBy"].values())
    fps = [r.get("fps", 0) for r in rows if r.get("fps", 0) > 0]
    um = [r.get("unityMB", 0) for r in rows]
    n = last["net"]
    cards = " ".join(f"{k}:{v[0]}/{v[1]}" for k, v in sorted(last["by"].items())) + " | " + " ".join(f"{k}:{v}" for k, v in sorted(last["orbitBy"].items()))
    out.append("\t".join(str(x) for x in [
        f"p{pn}", "JOIN" if last["join"] else "HOST", len(rows), int(last.get("dist", 0)), fired, hits, ohits, int(last.get("orbitChance", 0)), int(last.get("orbitHitEnemies", 0)),
        int(last.get("def", 0)), int(last.get("shieldBlocks", 0)), int(last.get("reflects", 0)), int(last.get("erased", 0)), int(last.get("armorUses", 0)),
        int(last.get("copies", 0)), int(last.get("converge", 0)), int(last.get("marks", 0)), int(last.get("weave", 0)),
        int(last.get("burn", 0)), int(last.get("chill", 0)), int(last.get("bolt", 0)), int(last.get("lifesteal", 0)),
        n.get("spawns", "-"), n.get("dmgEvents", "-"), n.get("deaths", "-"), n.get("reqSent", "-"), n.get("reqApplied", "-"), n.get("reqIgnored", "-"), n.get("dup", "-"),
        f"{sum(fps) / len(fps):.1f}" if fps else "-", f"{min(fps):.1f}" if fps else "-", int(max(r.get("worstMs", 0) for r in rows)), int(sum(r.get("slow50", 0) for r in rows)),
        int(um[0]) if um else "-", int(max(um)) if um else "-", int(um[-1]) if um else "-", exc, cards]))
open(OUTF, "w", encoding="utf-8").write("\n".join(out) + "\n")
for l in out: print(l)
# 同期: HOST と各 JOIN の最後の数(出現/ダメージ/撃破)の差
host = players.get(1)
if host and host[0]:
    hn = host[0][-1]["net"]
    for pn, (rows, exc, name) in sorted(players.items()):
        if pn == 1 or not rows: continue
        jn = rows[-1]["net"]
        print(f"sync p{pn} vs HOST: spawns {jn.get('spawns')}/{hn.get('spawns')} dmgEvents {jn.get('dmgEvents')}/{hn.get('dmgEvents')} deaths {jn.get('deaths')}/{hn.get('deaths')} dup {jn.get('dup')}")
