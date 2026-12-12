# 2026-12-12 初回アップデート 469 の走行中の操作ヒントの文(ID 11528〜11539、LocControlHint.cs)を C# から読んで keys_extra60.tsv を作る(日本語は C# が元)
#   python -I -X utf8 make_keys60.py
import io, os, re

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.abspath(os.path.join(HERE, '..', '..', 'Unity', '2ndAction', 'Assets', 'Scripts'))
FILES = [os.path.join(SRC, 'Tutorial', 'LocControlHint.cs')]

CTX = {
    11528: ('ui', '設定の行の名前(右に OFF / ON)。走行中の操作ヒントを出すかどうか'),
    11529: ('ui', '設定の行の下の説明'),
    11530: ('hint', 'ヒントの左の列(入力)。左右どちらにフリックしても、その方向へ攻撃する'),
    11531: ('hint', 'ヒントの左の列(入力)。{0}=「上へフリック」(既存の訳)、PC/パッドではキーやボタンの名前([W] [↑] など)。右の列は「二段ジャンプ」。全体は「上へフリック(空中で再度)」'),
    11532: ('hint', 'ヒントの右の列(効果)'),
    11533: ('hint', 'ヒントの左の列(入力)。{0}=「下へフリック」(既存の訳)、PC/パッドではキーやボタンの名前。右の列は「急降下攻撃」または「下攻撃」。全体は「下へフリック(空中)」'),
    11534: ('hint', 'ヒントの右の列(効果)。空中から真下へ降りながら攻撃する技'),
    11535: ('hint', 'ヒントの右の列(効果)。巫女だけ: 下へフリックで前の地面に結界を張る(敵を遅くして削る)'),
    11536: ('hint', 'ヒントの右の列(効果)。魔法使いだけ: ジャンプの代わりに浮いている高さを1段上げる'),
    11537: ('hint', 'ヒントの右の列(効果)。魔法使いだけ: 浮いている高さを1段下げる'),
    11538: ('hint', 'ヒントの右の列(効果)。左の列は既存の「画面を3秒長押し」。ランを終えてホームへ戻り、MILE と記録を確定する'),
    11539: ('notes', 'お知らせ 469 の1行(箇条書き)。「操作ヒントを表示する」は 11528 と同じ訳にする'),
}

pat = re.compile(r'public const string \w+ = "((?:[^"\\]|\\.)*)";\s*// ID (\d+)')
found = {}
for f in FILES:
    for line in io.open(f, encoding='utf-8-sig'):
        m = pat.search(line)
        if m and 11528 <= int(m.group(2)) <= 11539:
            found[int(m.group(2))] = m.group(1).replace('\\"', '"')
missing = [i for i in CTX if i not in found]
if missing: raise SystemExit(f'missing ids: {missing}')
with io.open(os.path.join(HERE, 'keys_extra60.tsv'), 'w', encoding='utf-8', newline='\n') as w:
    for i in sorted(CTX):
        w.write(f'{i}\t{CTX[i][0]}\t{CTX[i][1]}\t{found[i]}\n')
print(f'keys_extra60.tsv: {len(CTX)} rows')
