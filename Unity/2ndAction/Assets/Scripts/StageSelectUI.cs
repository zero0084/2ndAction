using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// ステージ選択導線追加(2026-09-12) - CharacterSelectUIと同じ「Button.
// onClick/EventSystemに頼らず自前でタップ位置を各Rectと照合する」方式。
// マスター指示「ヴァンサバ系のように、サムネ・名前・特徴だけの簡易表示」
// に合わせ、CharacterSelectUIと違い中央の大きなメインビジュアル/右側の
// 詳細情報パネルは持たない - 各カード自体に名前・特徴テキストを直接
// SceneBuilder.BuildStageSelectCanvasが焼き込む(選択によって変化するのは
// 発光の有無だけ)、より単純な構成。
//
// カード一覧(cardSlotRects/cardGlowImages/lockIcons)はStageDatabase.
// AllStagesの件数ぶんSceneBuilder.BuildStageSelectCanvasが動的に生成する。
//
// 今回のスコープ: 「選ぶ→保存→Homeへ戻る」までの導線の完成が目的で、
// 実際のTerrain/Enemy生成を複数ステージへ分岐させる仕組みはまだ実装
// しない(StageDefinition.csのコメント参照) - 出発ボタンが保存するのは
// GameManager.SelectedStageId(次回NEW RUNの既定値としての文字列)のみ。
public class StageSelectUI : MonoBehaviour
{
    public RectTransform root;
    public CanvasGroup rootGroup;
    public RectTransform backButtonRect;
    public RectTransform departButtonRect;

    // SceneBuilderがStageDatabase.AllStagesの件数ぶん動的に生成。
    public RectTransform[] cardSlotRects = new RectTransform[0];
    public Image[] cardGlowImages = new Image[0];
    public bool[] cardUnlocked = new bool[0];

    public float rootFadeDuration = 0.15f;

    int selectedIndex;
    // 疾走出発(2026-10-05): 今選んでいるステージ(行き先パネルが読む)
    public string SelectedStageIdInUi { get { var all = StageDatabase.AllStages; return selectedIndex >= 0 && selectedIndex < all.Count ? all[selectedIndex].stageId : null; } }

    Coroutine fadeCoroutine;

    public void Open()
    {
        gameObject.SetActive(true);

        var all = StageDatabase.AllStages;
        string current = GameManager.Instance != null ? GameManager.Instance.SelectedStageId : null;
        selectedIndex = 0;
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].stageId == current) { selectedIndex = i; break; }
        }
        markSeenOnRefresh = true;
        RefreshLocks(all);
        markSeenOnRefresh = false;
        if (selectedIndex < all.Count && !StageDatabase.IsAvailable(all[selectedIndex]))
            for (int i = 0; i < all.Count; i++) if (StageDatabase.IsAvailable(all[i])) { selectedIndex = i; break; }
        RefreshGlow();

        if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
        if (rootGroup != null)
        {
            rootGroup.alpha = 0f;
            fadeCoroutine = StartCoroutine(FadeCanvasGroup(rootGroup, 1f, rootFadeDuration));
        }
    }

    // BACKでは何も確定しない(選択状態はGameManager.SelectedStageIdへまだ
    // 書き込まれていない、Confirm()が呼ばれるまでは画面内のプレビューに
    // 過ぎない) - CharacterSelectUI.Closeと同じ設計。
    public void Close()
    {
        if (ScreenTransitionManager.Instance != null)
        {
            if (ScreenTransitionManager.Instance.IsTransitioning) return;
            if (!suppressCloseSe) if (AudioManager.Instance != null) AudioManager.Instance.PlaySe(SeId.Cancel);
            suppressCloseSe = false;
            ScreenTransitionManager.Instance.PlayTransition(() =>
            {
                gameObject.SetActive(false);
                if (GameManager.Instance != null) GameManager.Instance.CloseStageSelect();
            }, ScreenTransitionManager.Style.Fade);
            return;
        }

        if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
        fadeCoroutine = StartCoroutine(CloseFadeRoutine());
    }

    IEnumerator CloseFadeRoutine()
    {
        if (rootGroup != null) yield return FadeCanvasGroup(rootGroup, 0f, rootFadeDuration);
        gameObject.SetActive(false);
        if (GameManager.Instance != null) GameManager.Instance.CloseStageSelect();
    }

    IEnumerator FadeCanvasGroup(CanvasGroup group, float target, float duration)
    {
        float start = group.alpha;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.001f, duration);
            group.alpha = Mathf.Lerp(start, target, Mathf.Clamp01(t));
            yield return null;
        }
    }

    // Home画面 / Stage Select改善依頼(2026-09-16), item5/6/9/10 - Stage
    // Selectは「出発時だけの専用画面」という方針になったため、出発ボタンは
    // 選択を確定してHomeへ戻るだけでなく、そのままRunを開始する
    // (GameManager.DepartFromStageSelectが、ステージ確定→この画面を閉じる
    // →Run開始を1回の画面遷移でまとめて行う - Close()は使わない、二重に
    // PlayTransitionを呼ぶとデッドロックするため)。
    bool suppressCloseSe; // 決定で閉じる時はキャンセル音を鳴らさない
    void Confirm()
    {
        var all = StageDatabase.AllStages;
        if (selectedIndex < 0 || selectedIndex >= all.Count) return;
        StageDefinition def = all[selectedIndex];
        if (!StageDatabase.IsAvailable(def)) return; // 未開放ステージでは確定できない(安全側の二重ガード)
        if (AudioManager.Instance != null) AudioManager.Instance.PlaySe(SeId.Decide);
        suppressCloseSe = true;
        if (GameManager.Instance != null) GameManager.Instance.DepartFromStageSelect(def.stageId);
    }

    void SelectIndex(int index)
    {
        var all = StageDatabase.AllStages;
        if (index < 0 || index >= all.Count) return;
        if (!StageDatabase.IsAvailable(all[index])) return; // ロックされたカードは選択自体できない(Acceptance Test 6)
        if (index == selectedIndex) return;
        selectedIndex = index;
        if (AudioManager.Instance != null) AudioManager.Instance.PlaySe(SeId.StageSelect);
        RefreshGlow();
    }

    // 解放状態は実行中に変わる(ラスダンの解放、2026-10-01)ので、開くたびに合わせる。
    // 2026-10-08(仕様変更): 未解放のマップは枠ごと出さない(鍵/条件/総数も出さない)。見えている枠は中央へ並べ直す。
    // 解放したばかりのマップには NEW を付け、この画面を開いた時点で「見た」にする(次からは付かない)
    Vector2[] slotHome;
    bool markSeenOnRefresh;
    bool layoutPortrait;
    public bool LastDungeonVisible { get; private set; }
    // ステージの絵は開くたびにデータ(StageDefinition.thumbnail)から当てる(2026-10-22)。シーンに焼き込んだ絵を作り直さなくても、
    // 絵を差し替えれば反映される(天空回廊は専用の絵 SkyCorridorThumbnail へ。以前は共通の背景の流用)
    readonly System.Collections.Generic.Dictionary<Texture2D, Sprite> thumbSprites = new System.Collections.Generic.Dictionary<Texture2D, Sprite>();
    void ApplyThumbnail(RectTransform slot, StageDefinition def)
    {
        if (slot == null || def == null || def.thumbnail == null) return;
        var t = slot.Find("Thumbnail"); var img = t != null ? t.GetComponent<Image>() : null;
        if (img == null || (img.sprite != null && img.sprite.texture == def.thumbnail)) return;
        if (!thumbSprites.TryGetValue(def.thumbnail, out var sp))
        {
            sp = Sprite.Create(def.thumbnail, new Rect(0f, 0f, def.thumbnail.width, def.thumbnail.height), new Vector2(0.5f, 0.5f));
            thumbSprites[def.thumbnail] = sp;
        }
        img.sprite = sp; img.type = Image.Type.Simple; img.preserveAspect = true; img.color = Color.white;
    }

    void RefreshLocks(System.Collections.Generic.IReadOnlyList<StageDefinition> all)
    {
        if (slotHome == null || slotHome.Length != cardSlotRects.Length)
        {
            slotHome = new Vector2[cardSlotRects.Length];
            for (int i = 0; i < cardSlotRects.Length; i++) if (cardSlotRects[i] != null) slotHome[i] = cardSlotRects[i].anchoredPosition;
        }
        var visible = new System.Collections.Generic.List<int>();
        bool nameFixed = false;
        for (int i = 0; i < all.Count && i < cardSlotRects.Length; i++)
        {
            bool open = StageDatabase.IsAvailable(all[i]);
            if (i < cardUnlocked.Length) cardUnlocked[i] = open;
            var slot = cardSlotRects[i];
            if (slot == null) continue;
            bool hidden = !open;
            if (all[i].stageId == BossManager.LastStageId) LastDungeonVisible = !hidden;
            slot.gameObject.SetActive(!hidden);
            if (hidden) continue;
            visible.Add(i);
            var lockLabel = slot.Find("LockLabel");
            if (lockLabel != null) lockLabel.gameObject.SetActive(false);
            // 2026-12-01: マップの名前はシーンを作った時の文字ではなく、今のマップのデータ(displayName)から(正式名称「終焉ノ路」への変更が
            //  シーンを作り直さなくても出るように)。元の文(日本語)を入れ直して、訳は LocTextBinder に任せる(言語を切り替えても正しく訳す)
            var nameT = slot.Find("Name") != null ? slot.Find("Name").GetComponent<Text>() : null;
            if (nameT != null && !string.IsNullOrEmpty(all[i].displayName) && nameT.text != Loc.Auto(all[i].displayName)) { nameT.text = all[i].displayName; nameFixed = true; }
            var feat = slot.Find("FeatureText"); // 2026-10-08: 特徴の文は枠の中でスクロール(縮めない)
            if (feat != null)
            {
                var ft = feat.GetComponent<Text>();
                // 2026-10-22(画面側の完成度向上): 説明の文が小さく詰まっていた → 本文の大きさ・行間へ(下の空きを使う)
                if (ft != null && ft.fontSize < 20) { LocTextBinder.Resize(ft, 20); ft.lineSpacing = 1.1f; }
                UguiScrollText.Wrap(ft);
            }
            ApplyThumbnail(slot, all[i]);
            var cg = slot.GetComponent<CanvasGroup>();
            if (cg != null) cg.alpha = 1f;
            bool isNew = UnlockRules.IsNewStage(all[i].stageId);
            NewBadge.Set(slot, isNew, new Vector2(0.5f, 1f), new Vector2(0f, -10f));
            if (isNew && markSeenOnRefresh) UnlockRules.MarkStageSeen(all[i].stageId);
        }
        if (nameFixed) LocTextBinder.ApplyAll();
        layoutPortrait = PortraitRunView.IsPortraitScreen;
        ApplyButtonLayout();
        for (int i = 0; i < cardSlotRects.Length; i++) if (cardSlotRects[i] != null) cardSlotRects[i].localScale = Vector3.one;
        // 縦画面(2026-10-08、依頼E-1): 2列に積む(多ければ少し縮める)。横は今までどおり1行
        if (layoutPortrait && visible.Count > 0 && cardSlotRects.Length >= 2)
        {
            var any = cardSlotRects[visible[0]];
            float cw = any.rect.width, ch = any.rect.height, gap = 40f;
            int cols = visible.Count == 1 ? 1 : 2, rows = (visible.Count + cols - 1) / cols;
            var parent = any.parent as RectTransform;
            float availH = parent != null ? parent.rect.height - 560f : 1300f, availW = parent != null ? parent.rect.width - 60f : 1000f;
            float sc = Mathf.Min(1f, availH / Mathf.Max(1f, rows * (ch + gap) - gap), availW / Mathf.Max(1f, cols * (cw + gap) - gap));
            float sx = (cw + gap) * sc, sy = (ch + gap) * sc, cy = slotHome[visible[0]].y;
            for (int k = 0; k < visible.Count; k++)
            {
                int row = k / cols, col = k % cols;
                int inRow = Mathf.Min(cols, visible.Count - row * cols);
                var rt = cardSlotRects[visible[k]];
                rt.localScale = new Vector3(sc, sc, 1f);
                rt.anchoredPosition = new Vector2((col - (inRow - 1) * 0.5f) * sx, cy + ((rows - 1) * 0.5f - row) * sy);
            }
        }
        // 見えている枠を中央へ(元の間隔のまま)
        else if (visible.Count > 0 && visible.Count < cardSlotRects.Length && cardSlotRects.Length >= 2)
        {
            float stride = slotHome[1].x - slotHome[0].x;
            float start = -stride * (visible.Count - 1) * 0.5f;
            for (int k = 0; k < visible.Count; k++) cardSlotRects[visible[k]].anchoredPosition = new Vector2(start + k * stride, slotHome[visible[k]].y);
        }
        else for (int i = 0; i < cardSlotRects.Length; i++) if (cardSlotRects[i] != null) cardSlotRects[i].anchoredPosition = slotHome[i];
    }

    // 2026-10-09(依頼G-2): 「« 戻る」は左上(どの画面も同じ)。下は「出発」と「疾走出発…」(SprintDeparturePanel が出発の右隣に描く)を
    // 2つで1組として中央に置く
    public const float DepartW = 280f, DepartH = 76f, SprintW = 300f, PairGap = 24f;
    void ApplyButtonLayout()
    {
        UiConventions.PlaceBack(backButtonRect);
        if (departButtonRect != null)
        {
            departButtonRect.anchorMin = departButtonRect.anchorMax = departButtonRect.pivot = new Vector2(0.5f, 0f);
            departButtonRect.sizeDelta = new Vector2(DepartW, DepartH);
            float total = DepartW + PairGap + SprintW;
            departButtonRect.anchoredPosition = new Vector2(-total * 0.5f + DepartW * 0.5f, 40f);
        }
    }

    // 出発ボタンの画面上の四角(GUI 座標: 左上が原点)。疾走出発のボタンをこの右隣に置く
    public Rect DepartGuiRect
    {
        get
        {
            if (departButtonRect == null) return Rect.zero;
            var c = new Vector3[4]; departButtonRect.GetWorldCorners(c);
            var cv = departButtonRect.GetComponentInParent<Canvas>();
            Camera cam = cv != null && cv.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? cv.rootCanvas.worldCamera : null;
            Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, c[0]), b = RectTransformUtility.WorldToScreenPoint(cam, c[2]);
            return new Rect(a.x, Screen.height - b.y, b.x - a.x, b.y - a.y);
        }
    }

    void RefreshGlow()
    {
        for (int i = 0; i < cardGlowImages.Length; i++)
        {
            if (cardGlowImages[i] != null) cardGlowImages[i].gameObject.SetActive(i == selectedIndex && (i >= cardSlotRects.Length || cardSlotRects[i] == null || cardSlotRects[i].gameObject.activeSelf));
        }
    }

    void HandleTap(Vector2 screenPos)
    {
        if (backButtonRect != null && UiHit.Hit(backButtonRect, screenPos))
        {
            Close();
            return;
        }
        if (departButtonRect != null && UiHit.Hit(departButtonRect, screenPos))
        {
            Confirm();
            return;
        }
        for (int i = 0; i < cardSlotRects.Length; i++)
        {
            if (cardSlotRects[i] != null && UiHit.Hit(cardSlotRects[i], screenPos))
            {
                SelectIndex(i);
                return;
            }
        }
    }

    void Update()
    {
        if (!gameObject.activeInHierarchy) return;
        // Input Lock(ブラッシュアップ点検2026-09-18で追加、CharacterSelectUI
        // /DeckEditUIと同じガード) - DepartFromStageSelect自体は多重発火
        // から守られているが、画面遷移が始まった後もこのガードが無いと
        // 覆い隠されていく最中に選択カードが裏で切り替わってしまう
        // (見た目上は問題にならないが、他画面との一貫性のため統一)。
        if (ScreenTransitionManager.Instance != null && ScreenTransitionManager.Instance.IsTransitioning) return;
        if (UiInputGate.Blocked) return; // 設定/DEBUGパネルが手前に開いている(閉じた時の指が離れるまでも)
        if (layoutPortrait != PortraitRunView.IsPortraitScreen) { RefreshLocks(StageDatabase.AllStages); RefreshGlow(); UiInputGate.LatchUntilRelease(); return; } // 画面の向きが変わった: 並べ直し、押しかけの指は捨てる
        UiHit.Probe(HandleTap); // パッド操作中: 押せる枠を集める(2026-10-06)
        if (!TouchInputUtil.TryGetTapPosition(out Vector2 screenPos)) return;
        HandleTap(screenPos);
    }

    // 言語を切り替えた時(2026-10-07)
    void OnEnable() { Loc.Changed += OnLocChanged; }
    void OnDisable() { Loc.Changed -= OnLocChanged; }
    void OnLocChanged() { if (gameObject.activeInHierarchy) RefreshLocks(StageDatabase.AllStages); }
}
