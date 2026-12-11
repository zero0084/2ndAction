# 2026-12-11 初回アップデート(マルチプレイ改善)の新しい文(ID 11470〜11496)を C# から読んで keys_extra58.tsv を作る(日本語は C# が元。手で写さない)
#   python -I -X utf8 make_keys58.py
import io, os, re

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.abspath(os.path.join(HERE, '..', '..', 'Unity', '2ndAction', 'Assets', 'Scripts'))
FILES = [os.path.join(SRC, 'Safety', 'LocSafety.cs'), os.path.join(SRC, 'UI', 'PatchNotesUi.cs')]

CTX = {
    11470: ('button', 'ランキングの行・マルチの部屋の参加者の「…」で開く小窓のボタン: 運営へ通報する(次にメールの下書きを開く)'),
    11471: ('button', '同じ小窓のボタン: 相手をこの端末でブロックする'),
    11472: ('button', 'ブロックの一覧/小窓のボタン: ブロックをやめる'),
    11473: ('ui', '通報の確認(ボタンの前の説明)。メールの下書きを開く・送信するまで届かない'),
    11474: ('button', '通報の確認のボタン: メールの下書きを開く'),
    11475: ('ui', 'ブロックの確認。できることだけを書く(相手を部屋から外すことはできない)'),
    11476: ('ui', '見出し・設定の行の名前: ブロックしたプレイヤーの一覧'),
    11477: ('ui', '一覧が空の時'),
    11478: ('ui', '一覧と小窓の注意書き。ブロックでできないことをはっきり書く(約束しない)'),
    11479: ('ui', 'コードネームの入力で不適切な名前と判定された時(赤字)。理由の語は出さない'),
    11480: ('ui', '名前が無い・表示しない相手の代わりの表示(かっこ付き)'),
    11481: ('button', '設定の「ブロックしたプレイヤー (N)」の行のボタン: 一覧の小窓を開く'),
    11482: ('ui', '通報のメールの下書きを開いた後(下に運営のアドレスとコピーのボタンが出る)'),
    11483: ('ui', 'メールアプリを開けなかった時(赤字。下にアドレス)'),
    11484: ('ui', '「…」の小窓の見出し'),
    11485: ('ui', 'iOS だけ: データ削除の確認の一行(広告なしパスの部分を除いた文)'),
    11486: ('ui', 'iOS だけ: 設定のデータ引き継ぎの注意(広告なしパスの部分を除いた文)'),
    11487: ('ui', 'iOS だけ: 引き継ぎファイルの読み込みの確認の一行(広告なしパスの部分を除いた文)'),
    11488: ('ui', 'iOS だけ: ONLINE に接続できなかった時(LOCAL PLAY の案内を除いた文)'),
    11489: ('notes', 'お知らせ 469 の1行目(箇条書き)'),
    11490: ('notes', 'お知らせ 469'),
    11491: ('notes', 'お知らせ 469'),
    11492: ('notes', 'お知らせ 469'),
    11493: ('notes', 'お知らせ 469'),
    11494: ('notes', 'お知らせ 469(カード名は英字のまま)'),
    11495: ('notes', 'お知らせ 469(以前の版とはマルチで遊べない)'),
    11496: ('notes', 'お知らせ 469(iOS だけに出す)'),
}

pat = re.compile(r'public const string \w+ = "((?:[^"\\]|\\.)*)";\s*// ID (\d+)')
found = {}
for f in FILES:
    for line in io.open(f, encoding='utf-8-sig'):
        m = pat.search(line)
        if m and 11470 <= int(m.group(2)) <= 11496:
            found[int(m.group(2))] = m.group(1).replace('\\"', '"')
missing = [i for i in CTX if i not in found]
if missing: raise SystemExit(f'missing ids: {missing}')
with io.open(os.path.join(HERE, 'keys_extra58.tsv'), 'w', encoding='utf-8', newline='\n') as w:
    for i in sorted(CTX):
        w.write(f'{i}\t{CTX[i][0]}\t{CTX[i][1]}\t{found[i]}\n')
print(f'keys_extra58.tsv: {len(CTX)} rows')
