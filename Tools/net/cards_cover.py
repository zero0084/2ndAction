# 2026-12-02 マルチ総合試験: 新カード50枚が HOST / JOIN のそれぞれで動いたかを、全部の試験の記録から集める。
#  使い方: python -I cards_cover.py <出力.tsv> <試験のフォルダ>...(フォルダの下の */p*_*.log を読む)
import re, sys, os, glob
from collections import defaultdict

sys.stdout.reconfigure(encoding="utf-8")
OUT = sys.argv[1]; ROOTS = sys.argv[2:]
NEW = ("follow_blade break_seal cruise_shot crossfire finish_mark intercept_seal crescent_gun siege_pact vanguard_charm herd_splitter combo_echo pierce_tuning "
       "guard_ring shot_ward steel_cage ward_orbit echo_crystal bloodfrost ground_anchor impact_charm sealed_armor mirror_shield crystal_moon orbit_pact "
       "guiding_light wind_reader familiar_pact seeker_wings range_mark return_blade star_rain dive_ward aegis_wings tailwind landing_wings leap_pact cruise_cast "
       "arcane_lantern focus_mark split_pact sword_array shadow_spike convergence synergy_blade deflect_pact arcane_armor retarget_seal casting_pact element_weave recast").split()
# 自分で撃たないカード → その働きを示す数(C2MP の欄)。None は「効果の数を出していない」= 一緒に持った攻撃カードの数で見る
SIGNAL = {"focus_mark": "marks", "split_pact": "copies", "convergence": "converge", "synergy_blade": "synergy", "arcane_armor": "armorUses", "mirror_shield": "reflects",
          "ward_orbit": "erased", "element_weave": "weave", "herd_splitter": "pushes", "shadow_spike": "spikes", "recast": "recast", "crystal_moon": "moon",
          "shot_ward": "def", "impact_charm": "def", "vanguard_charm": "def", "dive_ward": "def", "deflect_pact": "def", "sealed_armor": "def", "aegis_wings": "def",
          "bloodfrost": "chill"}
KV = re.compile(r"(\w+)=(-?[0-9.]+)")
agg = {c: {"HOST": defaultdict(int), "JOIN": defaultdict(int)} for c in NEW}
for root in ROOTS:
    for f in glob.glob(os.path.join(root, "*", "p*_*.log")):
        cards, last = [], None
        for line in open(f, encoding="utf-8", errors="replace"):
            m = re.search(r"\[C2NET\] cards applied (\S+)", line)
            if m: cards = [x.split(":")[0] for x in m.group(1).split(",")]
            if "[C2MP]" in line: last = line
        if not cards or last is None: continue
        role = "JOIN" if "join=True" in last else "HOST"
        body = last.split("[C2MP]", 1)[1]
        by = {}
        mb = re.search(r"by=\[(.*?)\]", body)
        if mb and mb.group(1).strip():
            for e in mb.group(1).split():
                k, v = e.split(":", 1); fi, h = v.split("/"); by[k] = (int(fi), int(h))
        ob = {}
        mo = re.search(r"orbitBy=\[(.*?)\]", body)
        if mo and mo.group(1).strip():
            for e in mo.group(1).split():
                k, v = e.split(":", 1); ob[k] = int(v)
        rest = dict((k, float(v)) for k, v in KV.findall(re.sub(r"(by|orbitBy)=\[.*?\]|net\[.*?\]", "", body)))
        for c in cards:
            if c not in agg: continue
            a = agg[c][role]; a["runs"] += 1
            if c in by: a["fired"] += by[c][0]; a["hits"] += by[c][1]
            if c in ob: a["hits"] += ob[c]
            sig = SIGNAL.get(c)
            if sig: a["signal"] += int(rest.get(sig, 0))
rows = ["card\tHOST runs\tHOST fired\tHOST hits\tHOST signal\tJOIN runs\tJOIN fired\tJOIN hits\tJOIN signal\tsignal"]
for c in NEW:
    h, j = agg[c]["HOST"], agg[c]["JOIN"]
    rows.append(f"{c}\t{h['runs']}\t{h['fired']}\t{h['hits']}\t{h['signal']}\t{j['runs']}\t{j['fired']}\t{j['hits']}\t{j['signal']}\t{SIGNAL.get(c, '-')}")
open(OUT, "w", encoding="utf-8").write("\n".join(rows) + "\n")
for r in rows: print(r)
