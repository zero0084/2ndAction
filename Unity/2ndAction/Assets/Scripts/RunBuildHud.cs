using System.Collections.Generic;
using UnityEngine;

// RUN BUILD HUD(2026-09-29) - ラン中に「今どのカードを何Lvで持っているか」を常時見せる小さなHUD。
//
// ・表示するだけのView: カードの状態はGameManager(Character Card + upgradeHistory)が正で、ここでは
//   GameManager.CollectRunCardIds / GetRunCardLevel を読むだけ(カードのロジック/保存には触らない)。
//   Slotの並び・Lvは毎回そこから作り直せる。ここで持つのは追加/Lv上昇の演出の時刻だけ。
// ・既存HUDと同じIMGUI(Screen Space)。HPパネルの真下(右上の端寄せ)に、端から中央へ向かって並べ、
//   1行maxColumns個で折り返す(カードが増えても中央へ伸び続けない)。一度置いたSlotの位置は変えない。
// ・マルチ: GameManagerのカード状態は端末ごと(同期しない)なので、表示されるのは常にその端末のPlayer自身のカード。
// ・Level Up/Boss Rewardの3択中も、縮小+半透明で表示を続ける(選んだ結果は通常走行へ戻った時に反映+演出)。
//
// 将来(Combo/最終進化): Slot.flags と DrawSlotOverlay() にマーカー/枠の状態を足せるようにしてある(今回は未使用)。
public partial class RunBuildHud : MonoBehaviour
{
    public static RunBuildHud Instance { get; private set; }

    [System.Flags]
    public enum SlotFlags { None = 0 } // 将来: ComboReady / ComboActive / EvolveReady / Evolved など

    public class Slot
    {
        public string cardId;
        public CardDefinition card;
        public int level;
        public float addedAt = -100f;    // 新規追加の演出の開始(unscaled time)
        public float levelUpAt = -100f;  // Lv数字の演出の開始
        public SlotFlags flags;          // 将来のCombo/Evolution状態(今回は常にNone)
        public bool character;           // 2026-10-01: キャラに最初から付いているカード(上の段に金の枠で別に並べる)
        public int picked;               // このランで取った回数(キャラ固有カードを重ねて取った時に「+N」で見せる)
    }

    [Header("Layout")]
    public int maxColumns = 6;                 // 1行の最大個数(これを超えたら次の行へ)。2026-10-08: デッキ12枚 = 6x2
    public float slotHeightFraction = 0.052f;  // Slotの大きさ = 画面の高さ × これ(px)
    public float minSlot = 40f, maxSlot = 62f;
    public float gapFraction = 0.12f;          // Slot間の隙間(Slotの大きさに対する比)
    public float maxBottomFraction = 0.55f;    // これより下へは伸ばさない(行が増えたらSlotを小さくする)
    [Header("2026-10-31 HUD の刷新: 標準は小さく(タップ/一時停止で大きく)")]
    public float smallScale = 0.72f;
    public float expandSeconds = 6f;
    [Header("Level Up / Boss Reward の3択中")]
    public float choiceScale = 0.82f;
    public float choiceAlpha = 0.8f;
    [Header("Feedback")]
    public float addPopSeconds = 0.42f;
    public float addPopScale = 1.35f;
    public float levelPopSeconds = 0.35f;
    public float levelPopScale = 1.7f;

    readonly List<Slot> slots = new List<Slot>();
    readonly List<string> ids = new List<string>();
    bool synced;

    public IReadOnlyList<Slot> Slots => slots;
    // テスト/確認用: 直前に描いた状態
    public bool IsVisible { get; private set; }
    public bool IsCompact { get; private set; }
    public Rect LastGridRect { get; private set; }
    public float LastSlotSize { get; private set; }
    public Rect SlotRect(int index) => index >= 0 && index < slotRects.Count ? slotRects[index] : default;
    readonly List<Rect> slotRects = new List<Rect>();

    void Awake() { Instance = this; if (maxColumns < 6) maxColumns = 6; } // 2026-10-08: デッキ12枚 = 6列x2行(シーンに焼き込まれた旧値 5 を上書き)
    void OnDestroy() { if (Instance == this) Instance = null; }

    static bool ChoiceOpen(GameManager gm) => gm.IsLocalChoiceOpen || gm.IsRewardSequenceRunning;

    void Update()
    {
        var gm = GameManager.Instance;
        if (gm == null) return;
        if (!gm.HasStarted) { if (slots.Count > 0) slots.Clear(); synced = false; ResetSurvivalMarks(); return; }
        // 3択の最中は開いた時の表示のまま(取ったカードは通常走行へ戻った時に追加/Lv更新の演出で見せる)
        if (ChoiceOpen(gm)) return;
        Sync(gm);
    }

    void Sync(GameManager gm)
    {
        gm.CollectRunCardIds(ids);
        float now = Time.unscaledTime;
        // 取得済みのカードが減ることは無い(Continue等で作り直された時だけ)。並びが食い違えば作り直す。
        bool mismatch = ids.Count < slots.Count;
        for (int i = 0; i < slots.Count && !mismatch; i++) if (slots[i].cardId != ids[i]) mismatch = true;
        if (mismatch) { slots.Clear(); synced = false; }
        for (int i = 0; i < ids.Count; i++)
        {
            int lv = Mathf.Max(1, gm.GetRunCardLevel(ids[i]));
            if (i < slots.Count)
            {
                var s = slots[i];
                if (lv != s.level) { if (lv > s.level && synced) s.levelUpAt = now; s.level = lv; }
                s.picked = gm.GetRunPickCount(ids[i]);
                continue;
            }
            var card = CardDatabase.FindById(ids[i]);
            slots.Add(new Slot { cardId = ids[i], card = card, level = lv, addedAt = synced ? now : -100f, character = gm.IsRunCharacterCard(ids[i]), picked = gm.GetRunPickCount(ids[i]) });
        }
        synced = true; // Run開始時点(Character Card)/Continueの復元分は演出なしで並べる
    }

    // ===================================================================== //
    // 描画
    // ===================================================================== //
    static Texture2D roundTex;
    static GUIStyle roundStyle, numStyle;

    static void EnsureStyles()
    {
        if (roundTex == null)
        {
            // 角丸の白い板(9-sliceで伸ばす)。色はGUI.backgroundColorで付ける。
            const int n = 24; const float r = 7f;
            roundTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, r, n - r), cy = Mathf.Clamp(y + 0.5f, r, n - r);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    roundTex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(r - d + 0.5f)));
                }
            roundTex.Apply();
            roundStyle = null;
        }
        if (roundStyle == null)
        {
            roundStyle = new GUIStyle { border = new RectOffset(8, 8, 8, 8) };
            roundStyle.normal.background = roundTex;
        }
        if (numStyle == null)
        {
            numStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.LowerRight, clipping = TextClipping.Overflow, wordWrap = false };
            numStyle.padding = new RectOffset(0, 0, 0, 0);
        }
    }

    static void Round(Rect r, Color c)
    {
        Color prev = GUI.backgroundColor;
        GUI.backgroundColor = c;
        if (Event.current.type == EventType.Repaint) roundStyle.Draw(r, false, false, false, false);
        GUI.backgroundColor = prev;
    }

    static readonly Color SlotFill = new Color(0.04f, 0.06f, 0.14f, 0.72f);   // Dark Navy(半透明)
    static readonly Color SlotShadow = new Color(0f, 0f, 0f, 0.35f);
    static readonly Color SlotEdge = new Color(0.62f, 0.72f, 0.9f, 0.55f);    // 薄い青灰の縁(派手な金枠は使わない)
    static readonly Color GlowColor = new Color(0.55f, 0.85f, 1f);
    // キャラ固有カード(2026-10-01): 金の縁+やや温かい地の色+左上の★。デッキから取ったカードは従来の青灰の縁。
    static readonly Color CharEdge = new Color(1f, 0.8f, 0.3f, 0.95f);
    static readonly Color CharFill = new Color(0.16f, 0.1f, 0.04f, 0.8f);
    static readonly Color CharLabel = new Color(1f, 0.85f, 0.45f);
    static readonly Color DeckLabel = new Color(0.72f, 0.82f, 1f);
    static readonly Color LevelUpColor = new Color(1f, 0.86f, 0.35f);

    // 表示するか / 3択中の縮小表示か(Home・Result・他の画面を開いている間・カード0枚は出さない)
    public bool ShouldShow(out bool compact)
    {
        compact = false;
        var gm = GameManager.Instance;
        if (gm == null || !gm.HasStarted || gm.IsGameOver || gm.IsOverlayOpen || slots.Count == 0) return false;
        compact = ChoiceOpen(gm);
        ShowChar = HudPrefs.Show(HudPrefs.Item.CharCards) || gm.PauseMenuOpen; // 一時停止の間は表示の設定に関係なく全部(全12枚を確かめる手段)
        ShowDeck = HudPrefs.Show(HudPrefs.Item.Deck) || gm.PauseMenuOpen;
        if (!ShowChar && !ShowDeck) return false;
        Expanded = HudPrefs.Legacy || gm.PauseMenuOpen || Time.unscaledTime < expandedUntil;
        return true;
    }
    // 2026-10-31: 表示する段(キャラ/デッキ)と、大きく見せているか(標準は小さく。タップで6秒/一時停止の間は大きく)
    public bool ShowChar { get; private set; } = true;
    public bool ShowDeck { get; private set; } = true;
    public bool Expanded { get; private set; } = true;
    float expandedUntil; bool tapArmed; Vector2 tapDownAt;
    bool smallNow;

    // 配置(画面座標、IMGUIと同じ左上原点)。Slotの位置はindexだけで決まる(Lvが上がっても動かない)。
    // avoid: 3択中に避ける範囲(カード/説明パネル)。横はその右側の空きに収まる列数へ、縦はその上端までに収める。
    // キャラ固有(先頭 nChar 個)とデッキ(残り)を別の段に分ける版。キャラ固有の段→少し空けて→デッキの段。
    public float LastGroupGap { get; private set; }
    const float GroupGapFraction = 0.42f;
    public int LastCharCount { get; private set; }
    public void ComputeLayoutGrouped(int nChar, int nDeck, bool compact, List<Rect> into, out Rect grid, out float size, List<Rect> avoid = null)
    {
        // まず全体を1つの並びとして計算し(大きさ/1行の個数/避ける範囲)、デッキの段を下へずらす
        int n = nChar + nDeck;
        ComputeLayout(n, compact, into, out grid, out size, avoid, nChar);
        LastCharCount = nChar;
        if (nChar == 0 || nDeck == 0) { LastGroupGap = 0f; return; }
        float s = size, gap = s * gapFraction;
        float right = grid.xMax;
        int perRow = Mathf.Max(1, Mathf.RoundToInt((grid.width + gap) / (s + gap)));
        perRow = Mathf.Max(perRow, Mathf.Min(nChar, maxColumns));
        int charRows = Mathf.CeilToInt(nChar / (float)perRow);
        float groupGap = Mathf.Max(8f, s * GroupGapFraction); // 段の間(それぞれの背景の板の間が少し空く)
        LastGroupGap = groupGap;
        into.Clear();
        for (int i = 0; i < nChar; i++)
        {
            int col = i % perRow, row = i / perRow;
            into.Add(new Rect(right - (col + 1) * s - col * gap, grid.y + row * (s + gap), s, s));
        }
        float deckTop = grid.y + charRows * (s + gap) - gap + groupGap;
        for (int i = 0; i < nDeck; i++)
        {
            int col = i % perRow, row = i / perRow;
            into.Add(new Rect(right - (col + 1) * s - col * gap, deckTop + row * (s + gap), s, s));
        }
        float bottom = 0f; foreach (var r in into) bottom = Mathf.Max(bottom, r.yMax);
        float left = right; foreach (var r in into) left = Mathf.Min(left, r.xMin);
        grid = new Rect(left, grid.y, right - left, bottom - grid.y);
    }

    // 今の表示と同じ配置(キャラ固有/デッキの段分け込み)。テスト/確認用
    public void ComputeCurrentLayout(bool compact, List<Rect> into, out Rect grid, out float size, List<Rect> avoid = null)
    {
        int nChar = 0; while (nChar < slots.Count && slots[nChar].character) nChar++;
        ComputeLayoutGrouped(nChar, slots.Count - nChar, compact, into, out grid, out size, avoid);
    }

    public void ComputeLayout(int n, bool compact, List<Rect> into, out Rect grid, out float size, List<Rect> avoid = null, int groupChar = 0)
    {
        into.Clear();
        Rect safe = StableSafeArea.Rect;
        float safeTop = Screen.height - (safe.y + safe.height);
        float safeRight = Screen.width - (safe.x + safe.width);
        float hk = GameManager.HudK; // 2026-10-10: GameManager の HUD と同じ倍率(短辺 720 基準)
        // 2026-10-31: 上端/右端/縦画面で避ける左の列は GameManager の HUD から(HP の板の真下。改修前の HUD では今までの式)
        float right = GameManager.RunCardsRightPx;
        float top = GameManager.RunCardsTopPx;
        float s = Mathf.Clamp(Screen.height * slotHeightFraction, minSlot, maxSlot) * (HudPrefs.Legacy ? 1f : HudPrefs.ScaleFactor);
        if (compact) s *= choiceScale;
        else if (smallNow) s *= smallScale;
        float bottom = Screen.height * maxBottomFraction;
        int perRow = maxColumns;
        if (GameManager.HudStacked)
        {
            // 縦画面: 左の列(BEST/距離/速度、幅168)に重ならない。まず枠を少し小さくして列数を保ち、それでも足りなければ列を減らす
            float leftCol = GameManager.RunCardsLeftLimitPx + (HudPrefs.Legacy || !smallNow ? 54f * hk : 0f); // + 段の見出し(キャラ/デッキ)の幅
            float avail = right - leftCol;
            float fitS = avail / (maxColumns + (maxColumns - 1) * gapFraction);
            if (fitS < s) s = Mathf.Max(minSlot * 0.9f, fitS);
            perRow = Mathf.Clamp(Mathf.FloorToInt((avail + s * gapFraction) / (s * (1f + gapFraction))), 1, maxColumns);
        }
        if (avoid != null && avoid.Count > 0)
        {
            // 3択カードの右端より右の空き(足りなければSlotを小さくして1列)
            float leftLimit = float.NegativeInfinity;
            foreach (var r in avoid) if (r.yMax > top && r.yMin < bottom) leftLimit = Mathf.Max(leftLimit, r.xMax);
            if (!float.IsNegativeInfinity(leftLimit))
            {
                float avail = right - leftLimit - 12f;
                int fit = Mathf.FloorToInt((avail + s * gapFraction) / (s * (1f + gapFraction)));
                if (fit < 1) { s = Mathf.Max(20f, avail); fit = 1; }
                perRow = Mathf.Clamp(fit, 1, maxColumns);
            }
            foreach (var r in avoid) if (r.xMax > right - perRow * s * (1f + gapFraction) && r.yMin > top) bottom = Mathf.Min(bottom, r.yMin - 8f);
        }
        int cols = Mathf.Min(perRow, n);
        // キャラ固有/デッキを分ける時(groupChar>0): それぞれ別の行から始まり、間に段の隙間が入る分も高さに数える
        bool grouped = groupChar > 0 && groupChar < n;
        int rows = grouped ? Mathf.CeilToInt(groupChar / (float)perRow) + Mathf.CeilToInt((n - groupChar) / (float)perRow) : Mathf.CeilToInt(n / (float)perRow);
        float extra = grouped ? GroupGapFraction : 0f;
        float gap = s * gapFraction;
        float maxH = bottom - top;
        if (rows > 0 && rows * (s + gap) - gap + extra * s > maxH) { s = Mathf.Max(20f, maxH / (rows * (1f + gapFraction) - gapFraction + extra)); gap = s * gapFraction; } // 行が多すぎる時だけ小さくする
        s = Mathf.Round(s);
        size = s;
        grid = new Rect(right - cols * s - Mathf.Max(0, cols - 1) * gap, top, cols * s + Mathf.Max(0, cols - 1) * gap, rows * s + Mathf.Max(0, rows - 1) * gap);
        for (int i = 0; i < n; i++)
        {
            // 端(右)から中央へ向かって並べ、perRowごとに次の行へ
            int col = i % perRow, row = i / perRow;
            into.Add(new Rect(right - (col + 1) * s - col * gap, top + row * (s + gap), s, s));
        }
    }

    // 3択(uGUI)のカード/説明パネルの画面上の範囲。開いている間だけ、少し間隔をあけて取り直す。
    readonly List<Rect> choiceRects = new List<Rect>();
    RewardCardSequence seq;
    float choiceScanAt;
    public List<Rect> ChoiceAvoidRects()
    {
        if (Time.unscaledTime < choiceScanAt) return choiceRects;
        choiceScanAt = Time.unscaledTime + 0.25f;
        choiceRects.Clear();
        if (seq == null) seq = FindFirstObjectByType<RewardCardSequence>(FindObjectsInactive.Include);
        if (seq == null) return choiceRects;
        if (seq.cards != null) foreach (var ui in seq.cards) if (ui != null && ui.isActiveAndEnabled) choiceRects.Add(ScreenRect(ui.GetComponent<RectTransform>()));
        if (seq.detailPanelGroup != null && seq.detailPanelGroup.gameObject.activeInHierarchy) choiceRects.Add(ScreenRect(seq.detailPanelGroup.GetComponent<RectTransform>()));
        return choiceRects;
    }

    // Overlay CanvasのRectTransform → IMGUI座標(左上原点)
    public static Rect ScreenRect(RectTransform rt)
    {
        if (rt == null) return default;
        var c = new Vector3[4]; rt.GetWorldCorners(c);
        float x0 = Mathf.Min(c[0].x, c[2].x), x1 = Mathf.Max(c[0].x, c[2].x), y0 = Mathf.Min(c[0].y, c[2].y), y1 = Mathf.Max(c[0].y, c[2].y);
        return new Rect(x0, Screen.height - y1, x1 - x0, y1 - y0);
    }

    // 2026-10-31: 表示する段だけ(キャラ固有/デッキ)を並べる。shown[i] = 描く i 番目の Slot の番号
    readonly List<int> shown = new List<int>();
    public IReadOnlyList<int> ShownSlots => shown;

    void OnGUI()
    {
        IsVisible = ShouldShow(out bool compact);
        IsCompact = compact;
        if (Event.current.type == EventType.Repaint) { SurvivalBadgesDrawn = 0; SurvivalStripDrawn = 0; SurvivalDrawnLog.Clear(); }
        if (!IsVisible)
        {
            ComboRects.Clear();
            // 2026-12-05 依頼K: カードの欄が出ない表示(シンプル等)では、生存系の印だけ HP の下へ
            var gmS = GameManager.Instance;
            if (SurvivalStripAllowed(gmS)) { EnsureStyles(); DrawSurvivalStrip(gmS); }
            return;
        }
        EnsureStyles();
        smallNow = !compact && !Expanded;
        // キャラ固有カードを先頭に、デッキから取ったカードを後ろに(GameManager.CollectRunCardIdsの並び)
        shown.Clear();
        int nChar = 0;
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i].character ? !ShowChar : !ShowDeck) continue;
            shown.Add(i);
            if (slots[i].character) nChar++;
        }
        if (shown.Count == 0) { IsVisible = false; ComboRects.Clear(); return; }
        ComputeLayoutGrouped(nChar, shown.Count - nChar, compact, slotRects, out Rect grid, out float size, compact ? ChoiceAvoidRects() : null);
        LastGridRect = grid; LastSlotSize = size;

        Color prevColor = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, compact ? choiceAlpha : 1f);
        float now = Time.unscaledTime;
        DrawGroupLabels(nChar, size, compact);
        for (int i = 0; i < shown.Count; i++) DrawSlot(slots[shown[i]], slotRects[i], now);
        if (!compact && ShowDeck) DrawCombos(grid, size);
        else ComboRects.Clear();
        GUI.color = prevColor;
        HandleExpandTap(grid, compact);
    }

    // 標準の小さな表示: 欄を軽くタップすると6秒だけ大きく(名前の見出し付き)。もう一度タップで戻す。
    // 欄の上で始まった指はタップ攻撃にしない(GameManager.PointerOnRunHudButton)。フリック(指が動いた)では切り替えない
    void HandleExpandTap(Rect grid, bool compact)
    {
        if (HudPrefs.Legacy || compact) { tapArmed = false; return; }
        var gm = GameManager.Instance;
        if (gm != null && gm.PauseMenuOpen) { tapArmed = false; return; }
        var ev = Event.current;
        Rect hit = new Rect(grid.x - 8f, grid.y - 8f, grid.width + 16f, grid.height + 16f);
        if (ev.type == EventType.MouseDown && hit.Contains(ev.mousePosition)) { tapArmed = true; tapDownAt = ev.mousePosition; }
        else if (ev.type == EventType.MouseUp && tapArmed)
        {
            tapArmed = false;
            if (hit.Contains(ev.mousePosition) && (ev.mousePosition - tapDownAt).magnitude < 24f * GameManager.HudKBase)
                expandedUntil = Time.unscaledTime < expandedUntil ? 0f : Time.unscaledTime + expandSeconds;
        }
    }
    public void DebugSetExpanded(bool on) { expandedUntil = on ? Time.unscaledTime + 9999f : 0f; }

    // ===== COMBO(2026-10-06): カード一覧の下に小さなアイコンの列(仮のアイコン = 色の丸+2文字)。タップで内容 =====
    // FINAL EVOLUTION の金の枠/★とは重ねない(カード側は左下の小さな点だけ)。
    public readonly List<Rect> ComboRects = new List<Rect>();
    string comboDetailId; float comboDetailUntil;
    static GUIStyle comboIconStyle, comboDetailStyle, comboTitleStyle;
    static readonly Dictionary<string, Texture2D> comboIcons = new Dictionary<string, Texture2D>();
    public static Texture2D ComboIcon(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        if (!comboIcons.TryGetValue(id, out var t)) { t = Resources.Load<Texture2D>("UI/Combo/" + id); comboIcons[id] = t; }
        return t;
    }

    void DrawCombos(Rect grid, float slotSize)
    {
        ComboRects.Clear();
        var cs = ComboSystem.Instance;
        if (cs == null || cs.ActiveCombos.Count == 0 || !ComboSystem.Enabled) return;
        float s = Mathf.Round(slotSize * 0.62f), gap = Mathf.Max(3f, s * 0.14f);
        float right = grid.xMax, y = grid.yMax + Mathf.Max(6f, slotSize * 0.2f);
        if (comboIconStyle == null)
        {
            comboIconStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, clipping = TextClipping.Overflow };
            comboDetailStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft, wordWrap = true };
            comboTitleStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft, fontStyle = FontStyle.Bold };
        }
        comboIconStyle.fontSize = Mathf.Max(9, Mathf.RoundToInt(s * 0.36f));
        var list = cs.ActiveCombos;
        int perRow = Mathf.Max(1, Mathf.FloorToInt((grid.width + gap) / (s + gap)));
        for (int i = 0; i < list.Count; i++)
        {
            var a = list[i];
            int col = i % perRow, row = i / perRow;
            var r = new Rect(right - (col + 1) * s - col * gap, y + row * (s + gap), s, s);
            ComboRects.Add(r);
            float pulse = a.enhanced ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f) : 0f;
            if (a.enhanced) Round(Scale(r, 1.18f + 0.06f * pulse), new Color(1f, 0.6f, 0.2f, 0.5f + 0.3f * pulse)); // ENHANCED(最終進化中)
            // 2026-10-23: 正式な印(エステルさんと相談: 八角形の台 + 属性色の縁 + 白金の現象の印。Resources/UI/Combo/<id>.png)。無ければ今までの仮(色の丸+2文字)
            Texture2D comboIcon = ComboIcon(a.def.id);
            if (comboIcon != null) GUI.DrawTexture(Scale(r, 1.12f), comboIcon, ScaleMode.ScaleToFit, true);
            else
            {
                Round(r, new Color(0f, 0f, 0f, 0.55f));
                Color c = a.def.color; c.a = 0.95f;
                Round(Scale(r, 0.86f), c);
                comboIconStyle.normal.textColor = Color.black;
                LocGUI.Label(new Rect(r.x + 1f, r.y + 1f, r.width, r.height), a.def.iconText, comboIconStyle);
                comboIconStyle.normal.textColor = Color.white;
                LocGUI.Label(r, a.def.iconText, comboIconStyle);
            }
            if (a.awakened) { comboIconStyle.normal.textColor = new Color(1f, 0.85f, 0.35f); LocGUI.Label(new Rect(r.xMax - s * 0.38f, r.y - s * 0.22f, s * 0.4f, s * 0.4f), "★", comboIconStyle); }
            var ev = Event.current;
            if (ev.type == EventType.MouseDown && Scale(r, 1.2f).Contains(ev.mousePosition))
            {
                comboDetailId = comboDetailId == a.def.id && Time.unscaledTime < comboDetailUntil ? null : a.def.id;
                comboDetailUntil = Time.unscaledTime + 5f;
                ev.Use();
            }
        }
        // 内容(タップした COMBO の名前/構成カード/効果。5秒で閉じる)
        if (comboDetailId == null || Time.unscaledTime > comboDetailUntil) return;
        var d = cs.Get(comboDetailId);
        if (d == null) { comboDetailId = null; return; }
        bool portraitPanel = Screen.height > Screen.width; // 縦画面は幅の 42% だと狭すぎる(2026-10-13)
        float w = portraitPanel ? Mathf.Min(Screen.width - 24f, 560f) : Mathf.Min(Screen.width * 0.42f, 520f), fs = Mathf.Clamp(TextFit.Short * 0.024f, 13f, 22f);
        comboDetailStyle.fontSize = Mathf.RoundToInt(fs); comboTitleStyle.fontSize = Mathf.RoundToInt(fs * 1.25f);
        string parts = string.Join(" + ", d.def.abilities.ConvertAll(id => { var cd = CardDatabase.FindBaseById(id); return (cd != null ? cd.cardName : id) + $" Lv{(GameManager.Instance != null ? GameManager.Instance.GetAbilityRunStack(id) : 0)}"; }));
        string body = $"{parts}\n{d.def.description}{(d.enhanced ? "\n[ENHANCED] " + d.def.enhancedDescription : "")}\n強さ Lv{d.level:0.0}{(d.def.risk ? "  (リスクはそのまま)" : "")}";
        // 2026-10-08: 高さは訳した文で測る(以前は訳す前の日本語で測って、長い言語で切れていた)。ラン中なので指でスクロールさせず、
        // 枠を画面の 70% まで伸ばし、それでも入らない時だけ文字を少しだけ(85%まで)小さくする
        string bodyTr = Loc.Auto(body);
        float h = comboDetailStyle.CalcHeight(new GUIContent(bodyTr), w - 24f) + fs * 2.2f;
        for (int shrink = 0; shrink < 3 && h > Screen.height * 0.7f; shrink++)
        {
            comboDetailStyle.fontSize = Mathf.Max(10, Mathf.RoundToInt(comboDetailStyle.fontSize * 0.95f));
            h = comboDetailStyle.CalcHeight(new GUIContent(bodyTr), w - 24f) + fs * 2.2f;
        }
        var panel = new Rect(portraitPanel ? (Screen.width - w) * 0.5f : right - w, y + (Mathf.CeilToInt(list.Count / (float)perRow)) * (s + gap) + 4f, w, h);
        if (panel.yMax > Screen.height - 8f) panel.y = Screen.height - 8f - h;
        Round(panel, new Color(0.04f, 0.06f, 0.12f, 0.92f));
        comboTitleStyle.normal.textColor = d.def.color;
        var titleIcon = ComboIcon(d.def.id); // 2026-10-23: 名前の左に同じ印
        float tix = titleIcon != null ? fs * 1.7f : 0f;
        if (titleIcon != null) GUI.DrawTexture(new Rect(panel.x + 10f, panel.y + 4f, fs * 1.5f, fs * 1.5f), titleIcon, ScaleMode.ScaleToFit, true);
        LocGUI.Label(new Rect(panel.x + 12f + tix, panel.y + 6f, w - 24f - tix, fs * 1.6f), "COMBO  " + d.def.displayName, comboTitleStyle);
        comboDetailStyle.normal.textColor = new Color(0.9f, 0.92f, 1f);
        GUI.Label(new Rect(panel.x + 12f, panel.y + fs * 1.8f, w - 24f, h), bodyTr, comboDetailStyle);
    }

    static GUIStyle groupStyle;
    // 2026-10-01: 段ごとに背景の板を敷いて分ける(キャラ固有=金の縁 / デッキ=青の縁)。見出しは板の左端の中。
    // 3択中(compact)は、見出しが3択のカード/説明パネルに掛かる時だけ見出しを出さず、板だけで分ける。
    void DrawGroupLabels(int nChar, float size, bool compact)
    {
        if (groupStyle == null) groupStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow, wordWrap = false };
        groupStyle.fontSize = Mathf.Max(11, Mathf.RoundToInt(size * 0.3f));
        float pad = Mathf.Max(3f, size * 0.1f);
        float lw = Mathf.Max(groupStyle.fontSize * 3.4f, size * 1.1f);
        if (smallNow) lw = 0f; // 2026-10-31: 小さな表示では見出しの字を出さず、板の色(金 = キャラ / 青 = デッキ)だけで分ける
        if (compact)
        {
            float left = LastGridRect.xMin - pad - lw;
            var labelArea = Rect.MinMaxRect(left, LastGridRect.yMin - pad, LastGridRect.xMin, LastGridRect.yMax + pad);
            foreach (var a in ChoiceAvoidRects()) if (a.Overlaps(labelArea)) { lw = 0f; break; }
        }
        // 2026-10-10(全体点検): 縦画面では見出しが左の列(BEST/距離/速度)の下に潜って「キ」だけ見えていた → 左の列の右端まで。入らなければ字を縮め、それでも無理なら板だけ
        if (GameManager.HudStacked && lw > 0f)
        {
            float colRight = GameManager.RunCardsLeftLimitPx - 4f * GameManager.HudK;
            float room = LastGridRect.xMin - pad - colRight;
            if (room < lw)
            {
                var gc = new GUIContent(Loc.Auto("デッキ"));
                int fs = groupStyle.fontSize;
                while (fs > 10 && groupStyle.CalcSize(gc).x > room - 4f) groupStyle.fontSize = --fs;
                lw = groupStyle.CalcSize(gc).x <= room - 2f ? Mathf.Max(0f, room) : 0f;
            }
        }
        if (nChar > 0) Group(0, nChar, "キャラ", CharLabel, CharPanelEdge, CharPanelFill, pad, lw);
        if (nChar < slotRects.Count) Group(nChar, slotRects.Count, "デッキ", DeckLabel, DeckPanelEdge, DeckPanelFill, pad, lw);
    }

    static readonly Color CharPanelEdge = new Color(1f, 0.78f, 0.3f, 0.9f);
    static readonly Color CharPanelFill = new Color(0.22f, 0.14f, 0.04f, 0.62f);
    static readonly Color DeckPanelEdge = new Color(0.55f, 0.7f, 1f, 0.55f);
    static readonly Color DeckPanelFill = new Color(0.03f, 0.06f, 0.16f, 0.5f);

    void Group(int from, int to, string text, Color labelColor, Color edge, Color fill, float pad, float lw)
    {
        Rect u = slotRects[from];
        for (int i = from + 1; i < to; i++) { Rect r = slotRects[i]; u = Rect.MinMaxRect(Mathf.Min(u.xMin, r.xMin), Mathf.Min(u.yMin, r.yMin), Mathf.Max(u.xMax, r.xMax), Mathf.Max(u.yMax, r.yMax)); }
        Rect panel = Rect.MinMaxRect(u.xMin - pad - lw, u.yMin - pad, u.xMax + pad, u.yMax + pad);
        Round(panel, edge);
        Round(new Rect(panel.x + 1.5f, panel.y + 1.5f, panel.width - 3f, panel.height - 3f), fill);
        if (lw <= 0f) return;
        // 見出しはその段の1行目の高さに合わせる
        Rect first = slotRects[from];
        var r2 = new Rect(panel.x + 2f, first.y, lw - 2f, first.height);
        Color keep = groupStyle.normal.textColor;
        groupStyle.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
        LocGUI.Label(new Rect(r2.x + 1.5f, r2.y + 1.5f, r2.width, r2.height), text, groupStyle);
        groupStyle.normal.textColor = labelColor;
        LocGUI.Label(r2, text, groupStyle);
        groupStyle.normal.textColor = keep;
    }

    void DrawSlot(Slot slot, Rect r, float now)
    {
        // 追加の演出: 少し大きく出て元へ戻る+淡い光
        float ta = (now - slot.addedAt) / Mathf.Max(0.05f, addPopSeconds);
        float pop = 0f;
        if (ta >= 0f && ta < 1f) pop = 1f - EaseOut(ta);
        Rect body = pop > 0f ? Scale(r, 1f + (addPopScale - 1f) * pop) : r;
        // (透明度はGUI.color(3択中の半透明)がIMGUI側で全体に掛かる)
        if (pop > 0f)
        {
            Color g = GlowColor; g.a = 0.55f * pop;
            Round(Scale(body, 1.18f), g);
        }
        Round(new Rect(body.x + 1.5f, body.y + 2f, body.width, body.height), SlotShadow);
        Round(body, slot.character ? CharEdge : SlotEdge);
        float e = Mathf.Max(1f, body.width * (slot.character ? 0.06f : 0.035f));
        Round(new Rect(body.x + e, body.y + e, body.width - 2f * e, body.height - 2f * e), slot.character ? CharFill : SlotFill);

        // メインアイコン(カードUIと同じ絵)。縦長の絵は透明な上下の余白ぶん少し拡大してSlot内に切り抜く。
        Texture2D icon = slot.card != null ? slot.card.icon : null;
        Rect inner = new Rect(body.x + body.width * 0.07f, body.y + body.height * 0.07f, body.width * 0.86f, body.height * 0.86f);
        if (icon != null)
        {
            float aspect = icon.width / (float)Mathf.Max(1, icon.height);
            float h = inner.height * (aspect < 0.85f ? 1.14f : 1f);
            float w = h * aspect;
            if (w > inner.width) { w = inner.width; h = w / aspect; }
            GUI.BeginGroup(inner);
            GUI.DrawTexture(new Rect((inner.width - w) * 0.5f, (inner.height - h) * 0.5f, w, h), icon, ScaleMode.ScaleToFit);
            GUI.EndGroup();
        }

        DrawSlotOverlay(slot, body);
        DrawSurvivalBadge(slot, body); // 2026-12-05 依頼K: シールド系・復活系の今の状態(下中央)

        // キャラ固有: 左上に★。このランで重ねて取った分は左下に「+N」
        if (slot.character)
        {
            numStyle.fontSize = Mathf.Max(10, Mathf.RoundToInt(body.height * 0.3f));
            var star = new GUIContent("★");
            var ss = numStyle.CalcSize(star);
            var sr = new Rect(body.x + body.width * 0.04f, body.y - ss.y * 0.12f, ss.x, ss.y);
            numStyle.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
            LocGUI.Label(new Rect(sr.x + 1f, sr.y + 1f, sr.width, sr.height), star, numStyle);
            numStyle.normal.textColor = CharEdge;
            LocGUI.Label(sr, star, numStyle);
            if (slot.picked > 0)
            {
                numStyle.fontSize = Mathf.Max(10, Mathf.RoundToInt(body.height * 0.27f));
                var pc = new GUIContent("+" + slot.picked);
                var ps = numStyle.CalcSize(pc);
                var pr = new Rect(body.x + body.width * 0.05f, body.yMax - ps.y, ps.x, ps.y);
                numStyle.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
                LocGUI.Label(new Rect(pr.x + 1f, pr.y + 1f, pr.width, pr.height), pc, numStyle);
                numStyle.normal.textColor = DeckLabel;
                LocGUI.Label(pr, pc, numStyle);
            }
        }

        // 右下の数字 = 現在Lv(RUN BUILDの統一ルール)。Lv上昇時だけ数字が大きくなって戻る。
        float tl = (now - slot.levelUpAt) / Mathf.Max(0.05f, levelPopSeconds);
        float lp = tl >= 0f && tl < 1f ? 1f - EaseOut(tl) : 0f;
        int fs = Mathf.Max(11, Mathf.RoundToInt(body.height * 0.4f * (1f + (levelPopScale - 1f) * lp)));
        numStyle.fontSize = fs;
        string txt = slot.level.ToString();
        var content = new GUIContent(txt);
        Vector2 sz = numStyle.CalcSize(content);
        var nr = new Rect(body.xMax - sz.x - body.width * 0.06f, body.yMax - sz.y + fs * 0.12f, sz.x, sz.y);
        // 背景の明るさに負けないよう、黒い縁取り(8方向)を付ける
        numStyle.normal.textColor = new Color(0f, 0f, 0f, 0.9f);
        for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
                if (dx != 0 || dy != 0) LocGUI.Label(new Rect(nr.x + dx * 1.5f, nr.y + dy * 1.5f, nr.width, nr.height), content, numStyle);
        Color nc = Color.Lerp(Color.white, LevelUpColor, lp > 0f ? 1f : 0f);
        numStyle.normal.textColor = nc;
        LocGUI.Label(nr, content, numStyle);
    }

    // FINAL EVOLUTION(2026-10-04): READY=金の枠が脈動+★ / ACTIVE=明るい枠+残り(秒/m) / USED=小さな紋章(暗くはしない)。
    // 同じ能力のカードが複数並んでいる時(キャラカード+合成カード等)は最初の1枚にだけ描く。
    static readonly Color FeGold = new Color(1f, 0.82f, 0.25f);
    static readonly Color FeActive = new Color(1f, 0.55f, 0.18f);
    static Texture2D feLine;
    void DrawSlotOverlay(Slot slot, Rect body)
    {
        string ab = GameManager.MainAbilityOf(slot.cardId);
        // COMBO に使われているカード: 左下の小さな点(FINAL EVOLUTION の金の枠/右上の★とは重ならない位置)
        if (ComboSystem.UsedInCombo(ab) && !IsCompact)
        {
            float dsz = Mathf.Max(6f, body.width * 0.2f);
            Round(new Rect(body.x - dsz * 0.15f, body.yMax - dsz * 0.85f, dsz, dsz), new Color(0f, 0f, 0f, 0.7f));
            Round(new Rect(body.x - dsz * 0.15f + dsz * 0.18f, body.yMax - dsz * 0.85f + dsz * 0.18f, dsz * 0.64f, dsz * 0.64f), new Color(0.55f, 1f, 0.75f, 0.95f));
        }
        var st = FinalEvolution.StageOf(ab);
        if (st == FinalEvolution.Stage.None || st == FinalEvolution.Stage.Eligible) return;
        for (int i = 0; i < slots.Count; i++) { if (slots[i] == slot) break; if (GameManager.MainAbilityOf(slots[i].cardId) == ab) return; }
        float t = Time.unscaledTime;
        bool awake = FinalEvolution.IsAwakenedFor(ab);
        float th = Mathf.Max(2f, body.width * 0.06f);
        if (st == FinalEvolution.Stage.Ready || st == FinalEvolution.Stage.Active)
        {
            bool act = st == FinalEvolution.Stage.Active;
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * (act ? 9f : 4.5f));
            Color c = act ? FeActive : FeGold;
            if (awake) c = Color.Lerp(c, new Color(1f, 0.95f, 0.6f), 0.35f); // AWAKENED: 少し豪華(白金寄り)
            Rect g = Scale(body, 1.06f + 0.05f * pulse);
            c.a = (act ? 0.85f : 0.6f) + 0.15f * pulse;
            if (feLine == null) { feLine = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave }; feLine.SetPixel(0, 0, Color.white); feLine.Apply(); }
            Color keep = GUI.color;
            GUI.color = new Color(c.r, c.g, c.b, c.a * keep.a);
            GUI.DrawTexture(new Rect(g.x, g.y, g.width, th), feLine); GUI.DrawTexture(new Rect(g.x, g.yMax - th, g.width, th), feLine);
            GUI.DrawTexture(new Rect(g.x, g.y, th, g.height), feLine); GUI.DrawTexture(new Rect(g.xMax - th, g.y, th, g.height), feLine);
            GUI.color = keep;
        }
        string mark = st == FinalEvolution.Stage.Active ? "" : st == FinalEvolution.Stage.Ready ? (awake ? "✦" : "★") : "◆";
        if (mark != "")
        {
            numStyle.fontSize = Mathf.Max(10, Mathf.RoundToInt(body.height * 0.3f));
            var mc = new GUIContent(mark);
            var ms = numStyle.CalcSize(mc);
            var mr = new Rect(body.xMax - ms.x * 0.9f, body.y - ms.y * 0.15f, ms.x, ms.y);
            numStyle.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
            LocGUI.Label(new Rect(mr.x + 1f, mr.y + 1f, mr.width, mr.height), mc, numStyle);
            numStyle.normal.textColor = st == FinalEvolution.Stage.Used ? new Color(1f, 0.78f, 0.35f, 0.9f) : FeGold;
            LocGUI.Label(mr, mc, numStyle);
        }
        if (st == FinalEvolution.Stage.Active)
        {
            float rem = FinalEvolution.Remaining(ab);
            var e = FinalEvolutionTuning.I.For(ab);
            string txt = e != null && !FinalEvolution.CountsSeconds(ab) ? (rem >= 1000f ? $"{rem / 1000f:0.0}km" : $"{rem:0}m") : $"{Mathf.CeilToInt(rem)}s";
            numStyle.fontSize = Mathf.Max(9, Mathf.RoundToInt(body.height * 0.26f));
            var tc = new GUIContent(txt);
            var ts = numStyle.CalcSize(tc);
            var tr = new Rect(Mathf.Min(body.center.x - ts.x * 0.5f, Screen.width - ts.x - 4f), body.y - ts.y * 0.9f, ts.x, ts.y);
            Round(new Rect(tr.x - 3f, tr.y + ts.y * 0.1f, tr.width + 6f, ts.y * 0.9f), new Color(0f, 0f, 0f, 0.6f));
            numStyle.normal.textColor = new Color(0f, 0f, 0f, 0.9f);
            LocGUI.Label(new Rect(tr.x + 1f, tr.y + 1f, tr.width, tr.height), tc, numStyle);
            numStyle.normal.textColor = FeActive;
            LocGUI.Label(tr, tc, numStyle);
        }
    }

    static float EaseOut(float t) { t = Mathf.Clamp01(t); return 1f - (1f - t) * (1f - t); }
    static Rect Scale(Rect r, float k) { float w = r.width * k, h = r.height * k; return new Rect(r.center.x - w * 0.5f, r.center.y - h * 0.5f, w, h); }
}
