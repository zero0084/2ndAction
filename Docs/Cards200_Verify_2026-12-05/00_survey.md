# 依頼J 下調べ(読み取りのみ・2026-12-05)
- 正本: Resources/Cards/*.asset 200枚(id=ファイル名、重複なし)。★1 37 / ★2 31 / ★3 60 / ★4 61 / ★5 11。CardDatabase.AllCards / FindBaseById
- 段階: CardRules.Scale+Soft*(旧カード)、NewCards.At(lv,a,b,c)(新50枚、FE中 Lv13 相当)、MapCardRules.At3(マップカード)
- FE: FinalEvolutionTuning.DefaultEntries()(手書き111+新50+FeExtraTable 39)/ FinalEvolution.cs(UnifiedSeconds=60, Activate/Amplify/AddBonuses)、マルチは OffersAllowed=false
- 書き出し: Editor/CardCatalogExport.Run(-ccOut)→ cards.tsv(ゲームの式から = 独立の期待値ではない)
- 既存資料: Docs/Cards200_2026-12-01/card_list_200.md(id 列なし・200行)、catalog/cards.tsv(200 id が資産と一致、12-02 時点 → 書き出し直しが必要)
- 経路: 能力値 RecomputeCardStats→ApplyCardTotals / 発動 CardProcs(JOIN は NetCardProxy)/ マップ GameManager.MapCards(JOIN は MapCardsJoinAuthHp)/ 武器 CardWeapons(JOIN は JoinSide→NetCardProxy)/ 守り CardDefense(JOIN は ClaimMul→HOST ApplyHostClaim、HOST 判定は DefenseVar)/ 属性 ElementSystem / 報酬 CardRewards(マルチ分岐なし)/ ComboSystem はマルチ無効
- 既存試験: -qaCardV3(古い: 99枚前提)、-qaCardSurvey、-qaFe2(直近 206 FAIL: act=False = 60秒FE化の後で試験が古い)、-qaCards200(F は 36 件のみ、B は実HP)、-qaC2Verify、-qaMapCards(A が古い)、-qaNewCards、-qaCardFix(3 FAIL)、-qaBalHits 等。マルチ: -c2Cards / -netAutoCards / -netAutoMapCards / cards_cover.py
- 独立の期待値: map_cards_v2.md(マップカード)、CardBalanceV3_2026-10-04.md(v3)、rarity_table.csv、全200枚分の独立表は無い → 作る必要あり
