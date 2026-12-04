# 2026-12-04 依頼J 第2弾: エステルの訳(est54/reply1〜3.txt、「ID<TAB>[言語]<TAB>訳」)を out/<code>.54.tsv へ分け、確かめる。
#   python -I -X utf8 collect54.py   → その後 python merge_add.py 54 keys_extra54.tsv
# 確かめること: 全 ID × 29 言語 / {0}{1}{2} が原文と同じ / 日本語の文字が無い(zh は除く)/ HTML の文字参照が無い / Gauge・%・m・km/h が残る
import io, os, re, glob, collections

HERE = os.path.dirname(os.path.abspath(__file__))
LANGS = "ar bn cs de en es fa fil fr hi id it km ko lo ms my pl pt-BR ro ru sw ta th tr uk vi zh-Hans zh-Hant".split()
keys = {l.split("\t")[0]: l.rstrip("\n").split("\t")[3] for l in io.open(os.path.join(HERE, "keys_extra54.tsv"), encoding="utf-8") if l.strip()}
JA = re.compile('[぀-ヺー-ヿ]')  # かな(「・」は既存の訳でも区切りに使うので除く。漢字は zh と共通なので見ない)
got = collections.defaultdict(dict); bad = []
for p in sorted(glob.glob(os.path.join(HERE, "est54", "reply*.txt"))):
    for line in io.open(p, encoding="utf-8-sig"):
        if not line.strip(): continue
        parts = line.rstrip("\n").split("\t")
        if len(parts) != 3: bad.append(("format", line[:60])); continue
        i, c, v = parts[0].strip(), parts[1].strip().strip("[]"), parts[2].strip()
        if c not in LANGS or i not in keys: bad.append(("unknown", i, c)); continue
        src = keys[i]
        if sorted(re.findall(r'\{\d\}', v)) != sorted(re.findall(r'\{\d\}', src)): bad.append(("placeholder", i, c, v)); continue
        if JA.search(v): bad.append(("japanese", i, c, v)); continue
        if '&amp;' in v or '&lt;' in v or '&#' in v: bad.append(("html", i, c, v)); continue
        need = [t for t in ("Gauge", "km/h", "%", "m") if t in src and t not in v]
        if i == "11421" and "Gauge" not in v: bad.append(("term", i, c, v)); continue
        if i == "11423" and v.count("km/h") != 2: bad.append(("kmh", i, c, v)); continue
        if i in ("11420", "11422") and "%" not in v: bad.append(("pct", i, c, v)); continue
        if c in got and i in got[c]: bad.append(("dup", i, c)); continue
        got[c][i] = v
missing = [(c, i) for c in LANGS for i in keys if i not in got[c]]
os.makedirs(os.path.join(HERE, "out"), exist_ok=True)
for c in LANGS:
    if not got[c]: continue
    with io.open(os.path.join(HERE, "out", c + ".54.tsv"), "w", encoding="utf-8", newline="\n") as f:
        for i in keys:
            if i in got[c]: f.write(f"{i}\t{got[c][i]}\n")
print(f"languages {sum(1 for c in LANGS if got[c])}/29, rows {sum(len(v) for v in got.values())}/{len(keys) * 29}, bad {len(bad)}, missing {len(missing)}")
for b in bad[:30]: print("bad", b)
print("missing", missing[:20])
