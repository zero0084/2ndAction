# 仕様書から作った期待値(expected_spec.tsv)と、実装の書き出し(cards.tsv)の Lv1/5/9 の数を突き合わせる(数の集合で比べる粗い照合)
import csv, re, sys
spec = {r["id"]: r for r in csv.DictReader(open(sys.argv[1], encoding="utf-8"), delimiter="\t")}
impl = {r["id"]: r for r in csv.DictReader(open(sys.argv[2], encoding="utf-8"), delimiter="\t")}
num = re.compile(r"[-+]?\d+(?:\.\d+)?")
def nums(s):
    s = re.sub(r"\([^)]*\)", "", s or "")  # 括弧の注記(換算・合計・例)は除く
    out = []
    for m in re.finditer(r"([×x]?)([-+]?\d+(?:\.\d+)?)", s):
        v = float(m.group(2))
        out.append((v, round((v - 1) * 100, 2) if m.group(1) else None))  # ×1.15 は +15% とも読む
    return out
out = csv.writer(open(sys.argv[3], "w", encoding="utf-8", newline=""), delimiter="\t")
out.writerow(["id", "name", "confidence", "lv", "spec", "impl", "spec_nums_missing_in_impl", "verdict"])
cnt = {}
for cid, s in spec.items():
    i = impl.get(cid)
    for lv, sk, ik in (("1", "exp_lv1", "lv1"), ("5", "exp_lv5", "lv5"), ("9", "exp_lv9", "lv9")):
        sv, iv = s.get(sk, ""), (i or {}).get(ik, "")
        if s["confidence"] in ("LOW", "NONE") or not sv.strip() or sv.strip() in ("-", "?"):
            v = "NO_SPEC"; miss = []
        elif i is None: v = "NO_IMPL"; miss = []
        else:
            sn, inn = nums(sv), nums(iv)
            iv_ = [y for y, _ in inn]
            ok = lambda a: a is not None and any(abs(abs(a) - abs(y)) < 0.051 for y in iv_)
            miss = [x for x, alt in sn if not (ok(x) or ok(alt))]
            v = "MATCH" if not miss else "DIFF"
        cnt[v] = cnt.get(v, 0) + 1
        out.writerow([cid, s["name"], s["confidence"], lv, sv, iv, " ".join(str(x) for x in miss), v])
print(cnt)
