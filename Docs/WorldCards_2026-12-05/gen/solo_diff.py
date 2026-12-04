# ソロ回帰: 世界共有カード実装前(Cards200 solo_all)と後(solo_reg)の cj_probe / cj_state を比べる
#  時間・実測速度の列(kill_secs, kmh_meas)は揺れるので除外。新しい列(kill_mile_exact/base)は前に無いので比べない
import csv, sys, os
# 使い方: solo_diff.py <後> <前1> [<前2> ...]  (後ろの前ほど優先。第2弾の solo_kill は撃破の測り方が今と同じ)
B = sys.argv[1]; AS = sys.argv[2:]
SKIP = {"kill_secs", "kmh_meas"}
def load(p):
    with open(p, encoding="utf-8") as f:
        return list(csv.DictReader(f, delimiter="\t"))
def num(x):
    try: return float(x)
    except: return None
out = []
for name in ("cj_probe.tsv", "cj_state.tsv"):
    b = load(os.path.join(B, name))
    ka = {}; kb = {}
    for A in AS:
        if not os.path.exists(os.path.join(A, name)): continue
        seen = {}
        for r in load(os.path.join(A, name)):
            k = (r["id"], r["lv"])
            if k not in seen: seen[k] = r; ka[k] = [r]
    for r in b: kb.setdefault((r["id"], r["lv"]), []).append(r)
    ids_b = {k[0] for k in kb}
    same = diff = 0
    for k, rows in kb.items():
        if k not in ka: out.append(f"{name} {k}: 前に無い"); continue
        ra, rb = ka[k][0], rows[0]
        bad = []; info = []
        for c in rb:
            if c in SKIP or c not in ra: continue
            # 整数の MILE は端数の繰り越しで ±1 ぶれる。正確な値の列がある時はそちらで比べる
            if c in ("kill_mile", "kill_mile_all") and "kill_mile_exact" in ra and ra["kill_mile_exact"] not in ("", None): continue
            # 撃破 MILE の元の値(base)は距離で 6 / 6.5 と変わる → カードの倍率(exact / base)で比べる
            if c in ("kill_mile_exact", "kill_mile_base"):
                ea, ba, eb, bb = num(ra.get("kill_mile_exact")), num(ra.get("kill_mile_base")), num(rb.get("kill_mile_exact")), num(rb.get("kill_mile_base"))
                if None not in (ea, ba, eb, bb) and ba > 0 and bb > 0 and abs(ea / ba - eb / bb) < 0.01: continue
            va, vb = ra[c], rb[c]
            if va == vb: continue
            na, nb = num(va), num(vb)
            if na is not None and nb is not None and abs(na - nb) <= max(1.0, abs(na) * 0.02) and c == "kill_exp": continue
            # 前の表に正確な値が無い(第1弾の測り方)時の整数 MILE の ±1 は端数の繰り越し → 参考
            if c in ("kill_mile", "kill_mile_all") and na is not None and nb is not None and abs(na - nb) <= 1: info.append(f"{c} {va}->{vb}"); continue
            bad.append(f"{c}: {va} -> {vb}")
        if info: out.append(f"  参考 {name} {k}: 整数 MILE ±1(前の表は端数を測っていない) " + ", ".join(info))
        if bad: diff += 1; out.append(f"{name} {k}: " + "; ".join(bad))
        else: same += 1
    missing = [k for k in ka if k[0] in ids_b and k not in kb]
    out.append(f"== {name}: 一致 {same} / 差 {diff} / 後で欠けた {len(missing)}")
print("\n".join(out))
