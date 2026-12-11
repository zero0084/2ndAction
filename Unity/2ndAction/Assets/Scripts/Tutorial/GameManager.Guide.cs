using UnityEngine;

// 各画面の初回ガイド(ScreenGuide)が光らせる場所(2026-12-11 初回アップデート 469)。どれも GUI の座標(左上が原点・画面の画素)。
//  出ていない物は Rect.zero(ガイドは光らせずに待つ / 吹き出しだけ中央)
public partial class GameManager
{
    public bool GuideDeckOpen => deckEditOpen;
    public bool GuideFusionOpen => cardFusionOpen;
    public bool GuideCharacterOpen => characterSelectOpen;
    // ガチャのガイド: 1回ぶんの MILE を持っていて、引ける分類で、結果の確認中でない時(ガイドのために引かせない)
    public bool GuideGachaReady => !HasStarted && TotalOwnedMile >= GachaCostMile && !GachaCategoryEmpty && !gachaResultOpen && !NetSession.IsActive;
    // 画面の中の小窓(大きな詳細・絞り込み・確認・合成の演出)が開いている間は出さない
    public bool GuideDeckCalm => deckEditUI != null && !deckEditUI.OverlayOpen;
    public bool GuideFusionCalm => cardFusionUI != null && cardFusionUI.GuideCalm;
    public bool GuideCharacterCalm => characterSelectUI != null;

    // ホーム: gacha / deck / depart / odds
    public Rect GuideHomeRect(string key)
    {
        if (HasStarted) return Rect.zero;
        bool portrait = HomePortrait;
        switch (key)
        {
            case "gacha": return portrait ? PortraitFacilityRect(3) : LastHomeSignRects[3];
            case "deck": return portrait ? PortraitFacilityRect(1) : LastHomeSignRects[1];
            case "depart": return LastHomeSignRects[4];
            case "odds": return LastGachaOddsButtonRect;
        }
        return Rect.zero;
    }
    Rect PortraitFacilityRect(int i)
    {
        var pl = PortraitHome();
        float gap = 8f, w = (pl.facility.width - gap * 3f) / 4f;
        return new Rect(pl.facility.x + i * (w + gap), pl.facility.y, w, pl.facility.height);
    }

    // uGUI の画面
    public Rect GuideUiRect(ScreenGuide.Id id, int k)
    {
        switch (id)
        {
            case ScreenGuide.Id.Deck: return deckEditUI != null ? deckEditUI.GuideRect(k) : Rect.zero;
            case ScreenGuide.Id.Fusion: return cardFusionUI != null ? cardFusionUI.GuideRect(k) : Rect.zero;
            case ScreenGuide.Id.Character: return characterSelectUI != null ? characterSelectUI.GuideRect(k) : Rect.zero;
            case ScreenGuide.Id.Stage:
                if (stageSelectUI == null) return Rect.zero;
                if (k == 1) return ScreenGuide.GuiRectOf(stageSelectUI.departButtonRect);
                Rect u = Rect.zero;
                foreach (var r in stageSelectUI.cardSlotRects) if (r != null && r.gameObject.activeInHierarchy) u = ScreenGuide.Union(u, ScreenGuide.GuiRectOf(r));
                return u;
        }
        return Rect.zero;
    }
}

public partial class DeckEditUI
{
    // 0 = 所持カードの一覧 / 1 = デッキの枠 / 2 = プリセットの帯(見出しの位置)
    public Rect GuideRect(int k)
    {
        switch (k)
        {
            case 0: return ScreenGuide.GuiRectOf(ownedScrollRect != null ? ownedScrollRect.viewport : null);
            case 1: return ScreenGuide.GuiRectOf(panelDeck);
            case 2: return ScreenGuide.GuiRectOf(DeckHeaderRect);
        }
        return Rect.zero;
    }
}

public partial class CharacterSelectUI
{
    // 0 = キャラの並び / 1 = 性能の板 / 2 = 決定
    public Rect GuideRect(int k)
    {
        switch (k)
        {
            case 0: return ScreenGuide.GuiRectOf(carouselScroll != null ? (RectTransform)carouselScroll.transform : null);
            case 1: return GuideStatsRect();
            case 2: return ScreenGuide.GuiRectOf(selectButtonRect);
        }
        return Rect.zero;
    }

    // 性能(ライフ・パワー・速度・COMBO)の 4 行。星の列を、情報の板の左右の幅まで広げる(見出しの文字も入れる)
    Rect GuideStatsRect()
    {
        Rect r = Rect.zero;
        foreach (var t in new[] { lifeStarsText, powerStarsText, speedStarsText, comboStarsText })
            if (t != null) r = ScreenGuide.Union(r, ScreenGuide.GuiRectOf(t.rectTransform));
        if (r.width <= 0f) return r;
        RectTransform info = null;
        if (flavorText != null)
        {
            var sc = flavorText.GetComponentInParent<UguiScrollText>(true);
            info = (sc != null ? sc.transform.parent : flavorText.rectTransform.parent) as RectTransform;
        }
        Rect ir = ScreenGuide.GuiRectOf(info);
        if (ir.width > 0f)
        {
            float pad = Mathf.Max(8f, ir.width * 0.03f);
            r = Rect.MinMaxRect(Mathf.Min(r.xMin, ir.xMin + pad), r.yMin, Mathf.Max(r.xMax, ir.xMax - pad), r.yMax);
        }
        return r;
    }
}
