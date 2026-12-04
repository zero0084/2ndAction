# 依頼L: 修正前(-rpLegacy 1 または修正前のビルド)と修正後の reaper_chase.tsv を並べる
#  python -I -X utf8 gen/compare.py <before_dir> <after_dir> [out.md]
#  1 行 = キャラ × 条件 × 速さ。gapMean / gapLast5 / offSec / longestOff / strikes / reached / firstCaptureSec
import csv, os, sys

def load(ds):
    # 2026-12-05: カンマ区切りで複数の実行をまとめられる(後の物が優先)
    out = {}
    for d in ds.split(','):
        with open(os.path.join(d, 'reaper_chase.tsv'), encoding='utf-8') as f:
            out.update({(r['char'], r['cond'], r['kmh']): r for r in csv.DictReader(f, delimiter='	')})
    return out

b, a = load(sys.argv[1]), load(sys.argv[2])
out = sys.argv[3] if len(sys.argv) > 3 else None
keys = [k for k in a if k in b] + [k for k in a if k not in b]
lines = ['| キャラ | 条件 | km/h | 実速度 km/h | 上乗せ m/s | 平均距離 前→後 | 最後5秒 前→後 | 画面外秒 前→後 | 最長画面外 前→後 | 届いた回数 前→後 | 最初の捕捉秒 前→後 |',
         '|---|---|---|---|---|---|---|---|---|---|---|']
bad = []
for k in keys:
    ra, rb = a[k], b.get(k, {})
    g = lambda r, c: r.get(c, '-') if r else '-'
    lines.append(f"| {k[0]} | {k[1]} | {k[2]} | {ra['actualKmh']} | {ra['extraMps']} | {g(rb,'gapMean')}→{ra['gapMean']} | {g(rb,'gapLast5')}→{ra['gapLast5']} | {g(rb,'offSec')}→{ra['offSec']} | {g(rb,'longestOff')}→{ra['longestOff']} | {g(rb,'reached')}→{ra['reached']} | {g(rb,'firstCaptureSec')}→{ra['firstCaptureSec']} |")
    if int(ra['reached']) == 0: bad.append(k)
txt = '\n'.join(lines) + f"\n\n修正後に一度も届かなかったケース: {len(bad)} / {len(keys)}\n" + ''.join(f"- {x}\n" for x in bad)
if out:
    open(out, 'w', encoding='utf-8').write(txt)
print(txt[-2000:])
