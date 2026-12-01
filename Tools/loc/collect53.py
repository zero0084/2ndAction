# 2026-12-01 カード200枚化: エステルの訳(ページから集めた JSON {"ID|言語": 訳})を out/<code>.53.tsv へ分け、確かめる。
#   python -I collect53.py <est53_all.json>   → その後 python merge_add.py 53 keys_extra53.tsv
# 確かめること: 全 ID × 29 言語がそろう / {0}{1}{2} の数が原文と同じ / 日本語の文字が残っていない(カード名・用語は英字)/ HTML の文字参照が無い
import io, json, os, re, sys, collections

HERE = os.path.dirname(os.path.abspath(__file__))
LANGS = "ar bn cs de en es fa fil fr hi id it km ko lo ms my pl pt-BR ro ru sw ta th tr uk vi zh-Hans zh-Hant".split()
keys = {l.split("\t")[0]: l.rstrip("\n").split("\t")[3] for l in io.open(os.path.join(HERE, "keys_extra53.tsv"), encoding="utf-8") if l.strip()}
data = json.load(io.open(sys.argv[1], encoding="utf-8-sig"))
got = collections.defaultdict(dict)
bad = []
JA = re.compile(r'[぀-ヿ一-鿿]')
for k, v in data.items():
    i, c = k.split("|")
    if c not in LANGS or i not in keys: bad.append(("unknown", k)); continue
    v = v.strip().strip('`')
    src = keys[i]
    if sorted(re.findall(r'\{\d\}', v)) != sorted(re.findall(r'\{\d\}', src)): bad.append(("placeholder", k, v[:80])); continue
    if c not in ("zh-Hans", "zh-Hant") and JA.search(v.replace("【", "").replace("】", "")): bad.append(("japanese", k, v[:80])); continue
    if '&amp;' in v or '&lt;' in v or '&#' in v: bad.append(("html", k, v[:80])); continue
    got[c][i] = v
missing = [(c, i) for c in LANGS for i in keys if i not in got[c]]
os.makedirs(os.path.join(HERE, "out"), exist_ok=True)
for c in LANGS:
    if not got[c]: continue
    with io.open(os.path.join(HERE, "out", c + ".53.tsv"), "w", encoding="utf-8", newline="\n") as f:
        for i in keys:
            if i in got[c]: f.write(f"{i}\t{got[c][i]}\n")
print(f"languages {sum(1 for c in LANGS if got[c])}/29, rows {sum(len(v) for v in got.values())}/{len(keys) * 29}, bad {len(bad)}, missing {len(missing)}")
for b in bad[:30]: print("bad", b)
by = collections.Counter(c for c, i in missing)
print("missing by language", dict(by))
json.dump(missing, io.open(os.path.join(HERE, "est53", "missing.json"), "w", encoding="utf-8"))
