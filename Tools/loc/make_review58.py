# 2026-12-11 初回アップデートの新しい文 27 件(keys_extra58.tsv)+ストアの文の、エステルへの日本語の確認の依頼文 → est58/review58.json
import io, json, os, re
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, '..', '..'))
keys = [l.rstrip('\n').split('\t') for l in io.open(os.path.join(HERE, 'keys_extra58.tsv'), encoding='utf-8') if l.strip()]
store = io.open(os.path.join(ROOT, 'Docs', 'Update1_2026-12-11', 'STORE_TEXT.md'), encoding='utf-8').read()
blocks = re.findall(r'```\n(.*?)```', store, re.S)
body = '\n'.join(f'{k[0]}\t{k[3]}\t({k[2]})' for k in keys)
text = ('【日本語の確認 58】エステル、マスターからの「初回アップデート(マルチプレイ改善)」の作業で増えた文の日本語を見てほしいの。訳は確認の後で別にお願いします。\n'
        '中身: ①通報・ブロック(ランキングの行やマルチの部屋の参加者の「…」から。ブロックはこの端末で相手の名前と定型メッセージを出さないだけで、部屋から外すことはできない。通報はメールの下書きを開くだけで、送信するまで届かない)'
        '②不適切なコードネームの入力の拒否 ③iOS だけの文(広告なしパス・LOCAL PLAY の部分を抜いた文) ④お知らせ 469(8行。11496 は iOS だけに出す)。\n'
        'お願い: 意味が伝わるか・できないことを約束していないか・短くできるか・既存の用語(死神・脱落・観戦・定型メッセージ・コードネーム)と合っているかを見て、'
        '直した方がいい文だけ「ID<TAB>直した文<TAB>理由」で返してください。直さなくていい文は書かなくて大丈夫。最後に「ほかは OK」かどうかを一言。\n\n'
        + body +
        '\n\n【ストアの文(下書き)】Google Play「このリリースの新機能」(500 文字まで)。App Store の「新機能」は、これの最後に 11496 と同じ意味の1行を足す予定。'
        'ここも直すところがあれば教えて。英語も見てくれると助かる。\n[ja]\n' + blocks[0].strip() + '\n[en]\n' + blocks[1].strip())
json.dump([text], io.open(os.path.join(HERE, 'est58', 'review58.json'), 'w', encoding='utf-8'), ensure_ascii=False)
print(len(text))
