# 2026-12-02 カード200枚化: 200枚の一覧(通常の効果 / Lv1・5・9 / FINAL EVOLUTION / 発動の経路)を md と xlsx へ。
#   python -I cards200_list.py <CardCatalogExport の TSV フォルダ> <出力フォルダ>
import csv, os, sys
from collections import Counter

SRC, OUT = sys.argv[1], sys.argv[2]
os.makedirs(OUT, exist_ok=True)
rows = list(csv.DictReader(open(os.path.join(SRC, "cards.tsv"), encoding="utf-8"), delimiter="\t", quoting=csv.QUOTE_NONE))

# 新しい50枚の発動の経路(CardWeapons / CardDefense の入口)
NEW_PATH = {
    "follow_blade": "主攻撃の1押し → 直進の小剣(0.45秒に1回)", "break_seal": "地上の主攻撃がボスに命中 → BREAK の溜まり", "cruise_shot": "自動(前方に敵)→ 直進弾",
    "crossfire": "自動(前方に敵)→ 直進弾+追尾弾", "finish_mark": "主攻撃の命中(残りHPの少ない敵)→ 条件の攻撃", "intercept_seal": "主攻撃の命中(攻撃の判定が出ている敵)→ 条件の攻撃",
    "crescent_gun": "自動(前方に敵)→ 山なりの砲弾 → 着弾で範囲", "siege_pact": "補助: 直進/砲弾/往復の弾の威力・貫通(間隔の代償)", "vanguard_charm": "主攻撃の命中で印 → 被弾(体当たり/近接)の軽減",
    "herd_splitter": "主攻撃で雑魚を撃破 → 近くの雑魚を押しのけ(HOST/ソロ)", "combo_echo": "連続ヒットの猶予(ComboCounterUI)", "pierce_tuning": "補助: カードの直進弾の貫通",
    "guard_ring": "回る刃(常時)", "shot_ward": "被弾(敵の飛び道具)の軽減", "steel_cage": "回る刃(常時・ハート封印)", "ward_orbit": "回る刃 + 一定間隔で敵の弾を消す(HOST/ソロ)",
    "echo_crystal": "自動(前方に敵)→ 結晶弾 → 命中で跳ねる", "bloodfrost": "自動(前方に敵)→ 槍(貫通1)→ 冷え+出血(HOST/ソロ)", "ground_anchor": "地上の被弾のリアクション(押し戻し/立て直し)",
    "impact_charm": "被弾(壁/障害物/天井の針)の軽減", "sealed_armor": "被弾(敵/環境、落下以外)の軽減・回復 -30%", "mirror_shield": "Shield で敵の弾を防ぐ → 反射弾",
    "crystal_moon": "回る結晶 + Shield で防ぐ → 次の主攻撃の命中を強化+衝撃", "orbit_pact": "補助: 回る刃の威力/間隔(半径の代償)", "guiding_light": "主攻撃の1押し → 追尾弾(0.5秒に1回)",
    "wind_reader": "補助: カードの追尾弾の曲がり", "familiar_pact": "自動(前方に敵)→ 使い魔の追尾魔法", "seeker_wings": "空中で主攻撃の1押し → 追尾魔法 / 空中ジャンプ+1",
    "range_mark": "命中(3.5m以上離れた敵)→ 条件の攻撃(主攻撃/カードの弾)", "return_blade": "自動(前方に敵)→ 往復の刃(行き/帰り)", "star_rain": "自動(前方に敵)→ 降る光の矢",
    "dive_ward": "被弾(下攻撃の降下中)の軽減", "aegis_wings": "被弾(離陸後の最初の空中の被弾)の軽減 / 空中ジャンプ+1", "tailwind": "補助: カードの弾の飛距離",
    "landing_wings": "空中で命中 → 着地 → 次の地上の主攻撃のBREAK / 空中ジャンプ+1", "leap_pact": "空中の攻撃範囲 / 空中ジャンプ(ハート封印)", "cruise_cast": "補助: 自動のカードの間隔/飛距離",
    "arcane_lantern": "自動(前方に敵)→ 追尾の魔法球", "focus_mark": "主攻撃の命中で印 → カードの追尾弾の狙い/威力", "split_pact": "補助: カードの直進/追尾弾に分身(主攻撃 -10% の代償)",
    "sword_array": "回る剣 + 自動で1本撃ち出し", "shadow_spike": "主攻撃の命中で印 → 頭上から影の剣", "convergence": "2種類のカードの弾が同じ敵へ1秒以内 → 追撃",
    "synergy_blade": "主攻撃とカードの弾が同じ敵へ1.5秒以内 → 次の主攻撃の命中を強化", "deflect_pact": "被弾(敵の飛び道具)の軽減(体当たり +20% の代償)",
    "arcane_armor": "カードの弾の命中を数える → 次の被弾の軽減", "retarget_seal": "補助: 追尾弾の狙いが倒れた時の探し直し", "casting_pact": "補助: 自動のカードの威力/間隔(主攻撃の速さの代償)",
    "element_weave": "カードの弾の命中 → 属性(HOST/ソロ)", "recast": "カードの弾が外れて消える → そのカードの次の待ちを短く",
}

def path(r):
    if r["id"] in NEW_PATH: return NEW_PATH[r["id"]]
    if r.get("behaviorLevel") == "1": return "既存の挙動(効果の種類: " + ", ".join(sorted({e.split(":")[0] for e in r["effects"].split(" ; ") if e})) + ")"
    return "常時(能力の値。枠と曲線を通す)"

MAP = {"Common": "共通", "Wilderness": "荒野街道", "Cave": "自然洞窟", "Sky": "天空回廊", "LastDungeon": "終焉ノ路"}
cols = ["no", "id", "name", "rarity", "map", "category", "new", "description", "lv1", "lv5", "lv9", "feTitle", "feDesc", "path"]
data = []
for r in rows:
    data.append({"no": r["no"], "id": r["id"], "name": r["name"], "rarity": "★" + r["rarity"], "map": MAP.get(r["mapCategory"], r["mapCategory"]), "category": r["category"],
                 "new": "新" if r["id"] in NEW_PATH else "", "description": r["description"], "lv1": r["lv1"], "lv5": r.get("lv5", ""), "lv9": r["lv9"],
                 "feTitle": r["feTitle"], "feDesc": r["feDesc"], "path": path(r)})

# md
md = []
A = md.append
A("# カード200枚の一覧(2026-12-02)\n")
A("CardCatalogExport(実装の値)から自動で書き出した一覧です。新しい50枚は「新」。Lv の行はカード詳細と同じ文(威力は攻撃力の強化が無い時の値)。\n")
c_rar = Counter(d["rarity"] for d in data); c_map = Counter(d["map"] for d in data)
A(f"- 合計 {len(data)} 枚 / レア度 " + " ".join(f"{k} {c_rar[k]}" for k in sorted(c_rar)) + " / マップ " + " ".join(f"{k} {v}" for k, v in c_map.items()))
A(f"- FINAL EVOLUTION あり {sum(1 for d in data if d['feTitle'])} 枚\n")
A("| # | 名前 | ★ | マップ | 通常の効果 | Lv1 / Lv5 / Lv9 | FINAL EVOLUTION | 発動の経路 |")
A("|---|---|---|---|---|---|---|---|")
for d in data:
    esc = lambda s: (s or "").replace("|", "/")
    A(f"| {d['no']} | {d['new'] and '**新** '}{esc(d['name'])} | {d['rarity']} | {d['map']} | {esc(d['description'])} | {esc(d['lv1'])} / {esc(d['lv5'])} / {esc(d['lv9'])} | **{esc(d['feTitle'])}** {esc(d['feDesc'])} | {esc(d['path'])} |")
open(os.path.join(OUT, "card_list_200.md"), "w", encoding="utf-8").write("\n".join(md) + "\n")

# xlsx
try:
    from openpyxl import Workbook
    from openpyxl.styles import Alignment, Font, PatternFill
    wb = Workbook(); ws = wb.active; ws.title = "200枚"
    head = ["#", "ID", "名前", "レア度", "マップ", "分類", "新", "通常の効果", "Lv1", "Lv5", "Lv9", "FE の名前", "FE の内容", "発動の経路"]
    ws.append(head)
    for d in data: ws.append([d[c] for c in cols])
    widths = [5, 18, 18, 6, 10, 9, 4, 60, 30, 30, 30, 16, 50, 40]
    for i, w in enumerate(widths): ws.column_dimensions[chr(65 + i)].width = w
    for c in ws[1]: c.font = Font(bold=True, color="FFFFFF"); c.fill = PatternFill("solid", fgColor="2F3B66")
    for row in ws.iter_rows(min_row=2):
        for c in row: c.alignment = Alignment(wrap_text=True, vertical="top")
        if row[6].value == "新":
            for c in row: c.fill = PatternFill("solid", fgColor="FFF4D6")
    ws.freeze_panes = "C2"
    wb.save(os.path.join(OUT, "card_list_200.xlsx"))
except ImportError:
    pass
print("ok", len(data), dict(c_rar), dict(c_map))
