using System;
using System.Collections.Generic;
using UnityEngine;

// 各画面の初回ガイド(2026-12-11 初回アップデート 469、マスター依頼)。
//  ・画面を初めて開いた時だけ、操作する場所を光らせて、その近くに小さな吹き出しで短い説明(1画面 1〜3 ステップ)。
//    「次へ」「スキップ」(最後は「OK」)。光っている所をタップしても次へ進む(その場所の操作は行わない = ガチャを引かせない・MILE を使わせない)。
//  ・表示済みの印はデータごと(Guide.<画面>、SaveKeys の進行)。既存のプレイヤーも、その画面のガイドを初めて見る時は出す。
//  ・待つ: お知らせ/確認の窓/設定/遷移/通信中/購入・広告/ロード/指が画面に触れている間/初回の練習・脱出・MILE の案内。出している間は
//    UiInputGate.ModalOpen に入る(背後の uGUI 画面・ホームの部屋は動かない)。IMGUI の窓(ランキング等)より手前で押下を吸い取る。
//  ・ラン中は止めない: マルチの WORLD EFFECT だけ、ボタンの無い小さな吹き出しを数秒(押下を吸い取らない・時間を止めない)。
//  ・もう一度見る: 設定の「ガイドをもう一度見る」(全部の印を外す → 次にその画面を開いた時に出る。今の画面はすぐ)。
//    ランキング/プロフィール/マルチの窓は右上の「?」でその窓のガイドをすぐ出す。各 uGUI 画面の上の帯は 30 言語・縦横で空きが無いので「?」は置かない。
//  ・戻る(Esc / Android の戻る / パッドの B)はガイドのスキップだけ(背後の画面は戻さない)。
public class ScreenGuide : MonoBehaviour
{
    public enum Id { None, Home, Gacha, Deck, Fusion, Stage, Character, MultiTop, MultiMode, MultiRoom, Ranking, Profile, World }
    public static readonly Id[] AllIds = { Id.Home, Id.Gacha, Id.Deck, Id.Fusion, Id.Stage, Id.Character, Id.MultiTop, Id.MultiMode, Id.MultiRoom, Id.Ranking, Id.Profile, Id.World };
    public const string KeyPrefix = "Guide.";
    public static string KeyOf(Id id) => KeyPrefix + id;

    public static ScreenGuide Instance { get; private set; }
    public static Id Showing => Instance != null ? Instance.showing : Id.None;
    public static bool Open => Instance != null && Instance.showing != Id.None && Instance.modal; // 背後の操作を止める(UiInputGate.ModalOpen)
    public static int StepIndex => Instance != null ? Instance.step : -1;
    public static int StepCount => Instance != null ? Instance.steps.Count : 0;
    public static bool Suppressed;            // 自動テスト(開発版の -qa… 等)では出さない。-qaGuide / -guideOn では出す
    // 確認用
    public static int ShownCount { get; private set; }
    public static string LastShownLog = "";
    public static Rect LastBubble { get; private set; }
    public static Rect LastTarget { get; private set; }
    public static Rect LastTextRect { get; private set; }
    public static float LastTextNeed { get; private set; }  // 文に要る高さ(LastTextRect の高さを超えたら欠けている)
    public static int LastFontSize { get; private set; }
    public static int TapsSwallowed { get; private set; }
    public static Rect PrimaryButtonRect { get; private set; } // 「次へ」/「OK」(キー/パッドの最初のフォーカス、GUI 座標)

    struct Step { public string text; public Func<Rect> target; }
    readonly List<Step> steps = new List<Step>();
    Id showing;
    int step;
    bool modal;
    float idle, openedAt;
    Id idleFor;
    Id replayNow = Id.None;
    bool tapArmed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Instance != null) return;
        var go = new GameObject("[ScreenGuide]");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<ScreenGuide>();
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => { if (Instance != null) Instance.Close(false, "scene loaded"); };
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        bool on = false, qa = false;
        foreach (var a in QaArgs.All)
        {
            if (a == "-qaGuide" || a == "-guideOn") on = true;
            else if (a.StartsWith("-qa") || a.StartsWith("-netAuto") || a.StartsWith("-lanAuto") || a.StartsWith("-lanRoom") || a == "-guideOff") qa = true;
        }
        Suppressed = qa && !on;
        if (Suppressed) Debug.Log("[Guide] suppressed for an automated test (use -guideOn to show)");
#endif
    }

    // ---------------------------------------------------------------- 表示済みの印(データごと)
    static readonly Dictionary<Id, bool> seenCache = new Dictionary<Id, bool>();
    static float cacheAt = -99f;
    public static bool Seen(Id id)
    {
        if (Time.realtimeSinceStartup - cacheAt > 1f) { seenCache.Clear(); cacheAt = Time.realtimeSinceStartup; } // データの切り替えにも 1 秒で追いつく
        if (!seenCache.TryGetValue(id, out bool v)) { v = SaveStore.GetInt(KeyOf(id), 0) != 0; seenCache[id] = v; }
        return v;
    }
    static void SetSeen(Id id, bool v) { SaveStore.SetInt(KeyOf(id), v ? 1 : 0); seenCache[id] = v; }
    public static void MarkSeen(Id id) { SetSeen(id, true); SaveStore.Save(); }
    // 設定の「ガイドをもう一度見る」: 全部の印を外す(次にその画面を開いた時に出る)
    public static void ResetAll()
    {
        foreach (var id in AllIds) SetSeen(id, false);
        SaveStore.Save();
        if (Instance != null) Instance.Close(false, "reset");
        Debug.Log("[Guide] all guides reset (settings)");
    }
    // 窓の「?」: その窓のガイドをすぐ出す
    public static void Replay(Id id)
    {
        SetSeen(id, false); SaveStore.Save();
        if (Instance == null) return;
        Instance.replayNow = id;
        Debug.Log($"[Guide] replay {id}");
    }

    // ---------------------------------------------------------------- 今の画面
    static Id CurrentScreen(GameManager gm)
    {
        if (gm == null) return Id.None;
        if (gm.HasStarted)
            return !gm.IsGameOver && (NetRunLauncher.IsMultiplayerRun || NetSession.IsActive) && NetMatch.WorldLineVisible ? Id.World : Id.None;
        if (RankingPanel.IsOpen) return Id.Ranking;
        if (ProfilePanel.IsOpen) return ProfilePanel.OnMainPage ? Id.Profile : Id.None;
        if (NetDebugUI.PanelOpen) return NetDebugUI.GuideScreen;
        if (gm.GuideDeckOpen) return Id.Deck;
        if (gm.GuideFusionOpen) return Id.Fusion;
        if (gm.GuideCharacterOpen) return Id.Character;
        if (gm.StageSelectIsOpen) return Id.Stage;
        if (!Seen(Id.Home)) return Id.Home;
        return gm.GuideGachaReady ? Id.Gacha : Id.None;
    }

    // その画面のままか(出している間。ホームとガチャは同じホーム)
    static bool StillOn(GameManager gm, Id id)
    {
        if (gm == null) return false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (id == Id.World && DebugWorldPreview) return true;
#endif
        if (id == Id.World) return gm.HasStarted && !gm.IsGameOver && NetMatch.WorldLineVisible;
        if (gm.HasStarted) return false;
        if (id == Id.Home || id == Id.Gacha)
            return !RankingPanel.IsOpen && !ProfilePanel.IsOpen && !NetDebugUI.PanelOpen && !gm.IsOverlayOpen;
        return CurrentScreenIgnoringSeen(gm) == id;
    }
    static Id CurrentScreenIgnoringSeen(GameManager gm)
    {
        if (RankingPanel.IsOpen) return Id.Ranking;
        if (ProfilePanel.IsOpen) return ProfilePanel.OnMainPage ? Id.Profile : Id.None;
        if (NetDebugUI.PanelOpen) return NetDebugUI.GuideScreen;
        if (gm.GuideDeckOpen) return Id.Deck;
        if (gm.GuideFusionOpen) return Id.Fusion;
        if (gm.GuideCharacterOpen) return Id.Character;
        if (gm.StageSelectIsOpen) return Id.Stage;
        return Id.Home;
    }

    // 割り込んで来る物(お知らせ・確認の窓・遷移・通信・購入・広告・ロード・他の案内)
    static bool OthersOpen(Id id)
    {
        if (ScreenTransitionManager.Instance != null && ScreenTransitionManager.Instance.IsTransitioning) return true;
        if (FirstRunGuide.Open || NoticeQueue.Open || SettingsPanel.IsVisible || UiInputGate.DebugPanelOpen || UiInputGate.SprintPanelOpen || UiInputGate.SupportPanelOpen
            || SaveTransferUi.IsOpen || TutorialRun.PanelOpen || AdManager.Showing || MonetizationUi.Open || DataDeletionUi.IsOpen || LoadingScreen.BlocksInput
            || BootSplash.BlocksInput || TitleScreen.BlocksInput || AppExit.Open || ArenaLauncher.Covering || TutorialLauncher.Covering || DeckPresetUi.Open
            || PatchNotesUi.IsOpen || UpdateCheck.PromptOpen || GachaOddsPanel.IsOpen || PlayerSafetyUi.IsOpen || LicensesUi.IsOpen) return true;
        if (TutorialMode.Active || TutorialMode.PendingStart || ArenaMode.Active || ArenaMode.PendingStart) return true;
        if (id != Id.Ranking && RankingPanel.IsOpen) return true;
        if (id != Id.Profile && ProfilePanel.IsOpen) return true;
        if (NetDebugUI.BannerShown) return true; // 切断の案内
        return false;
    }

    // 出してよい落ち着いた時か(出す前だけ見る)
    static bool CalmFor(GameManager gm, Id id)
    {
        if (Suppressed || StoreCapture.Clean || DebugRun.WritesBlocked) return false;
        if (OthersOpen(id)) return false;
        if (Input.touchCount > 0 || Input.GetMouseButton(0) || UiInputGate.Latched) return false; // 指が触れている間(ドラッグ・長押しの途中)は出さない
        switch (id)
        {
            case Id.Home:
            case Id.Gacha:
                if (NoticeQueue.Pending > 0 || TutorialProgress.MileGuide == 1 || gm.HomeModalOpen || NetDebugUI.BlocksHomeInput) return false;
                if (TutorialProgress.ShouldOfferOnDoor && id == Id.Gacha) return false;
                return true;
            case Id.Deck: return gm.GuideDeckCalm;
            case Id.Fusion: return gm.GuideFusionCalm;
            case Id.Character: return gm.GuideCharacterCalm;
            case Id.Stage: return !SprintDeparturePanel.Open;
            case Id.MultiTop: case Id.MultiMode: case Id.MultiRoom: return !OnlineServices.Busy;
            case Id.World: return true;
        }
        return true;
    }

    // ---------------------------------------------------------------- 手順
    static float UiS => UiScalePref.Menu(Mathf.Clamp(Mathf.Min(Screen.width, Screen.height) / 720f, 0.8f, 2.6f));

    void Build(Id id, GameManager gm)
    {
        steps.Clear();
        void Add(string text, Func<Rect> target) => steps.Add(new Step { text = text, target = target });
        switch (id)
        {
            case Id.Home:
                Add(LocGuide.Src(LocGuide.HomeGacha), () => gm.GuideHomeRect("gacha"));
                Add(LocGuide.Src(LocGuide.HomeDeck), () => gm.GuideHomeRect("deck"));
                Add(LocGuide.Src(LocGuide.HomeDepart), () => gm.GuideHomeRect("depart"));
                break;
            case Id.Gacha:
                Add(LocGuide.Src(LocGuide.GachaPull, GameManager.GachaCostMile.ToString("N0")), () => gm.GuideHomeRect("gacha"));
                Add(LocGuide.Src(LocGuide.GachaOdds), () => gm.GuideHomeRect("odds"));
                break;
            case Id.Deck:
                Add(LocGuide.Src(LocGuide.DeckOwned), () => gm.GuideUiRect(Id.Deck, 0));
                Add(LocGuide.Src(LocGuide.DeckSlots, GameManager.DeckCapacity), () => gm.GuideUiRect(Id.Deck, 1));
                Add(LocGuide.Src(LocGuide.DeckPreset, DeckPresets.Count), () => gm.GuideUiRect(Id.Deck, 2));
                break;
            case Id.Fusion:
                Add(LocGuide.Src(LocGuide.FusionList), () => gm.GuideUiRect(Id.Fusion, 0));
                Add(LocGuide.Src(LocGuide.FusionSlots), () => gm.GuideUiRect(Id.Fusion, 1));
                Add(LocGuide.Src(LocGuide.FusionButton), () => gm.GuideUiRect(Id.Fusion, 2));
                break;
            case Id.Stage:
                Add(LocGuide.Src(LocGuide.StageMaps), () => gm.GuideUiRect(Id.Stage, 0));
                Add(LocGuide.Src(LocGuide.StageDepart), () => gm.GuideUiRect(Id.Stage, 1));
                if (Time.frameCount - SprintDeparturePanel.LastButtonFrame <= 3 && SprintDeparturePanel.LastButtonRect.width > 0f) Add(LocGuide.Src(LocGuide.StageSprint), () => SprintDeparturePanel.LastButtonRect);
                break;
            case Id.Character:
                Add(LocGuide.Src(LocGuide.CharPick), () => gm.GuideUiRect(Id.Character, 0));
                Add(LocGuide.Src(LocGuide.CharStats), () => gm.GuideUiRect(Id.Character, 1));
                Add(LocGuide.Src(LocGuide.CharDecide), () => gm.GuideUiRect(Id.Character, 2));
                break;
            case Id.MultiTop:
                Add(LocGuide.Src(PlatformCaps.SupportsLocalPlay ? LocGuide.MultiTop : LocGuide.MultiTopIos), () => NetDebugUI.GuideRect(0));
                break;
            case Id.MultiMode:
                Add(LocGuide.Src(LocGuide.MultiCoop), () => NetDebugUI.GuideRect(1));
                Add(LocGuide.Src(LocGuide.MultiVersus), () => NetDebugUI.GuideRect(2));
                break;
            case Id.MultiRoom:
                Add(LocGuide.Src(LocGuide.MultiRoom), () => NetDebugUI.GuideRect(3));
                break;
            case Id.Ranking:
                Add(LocGuide.Src(LocGuide.RankOptional), () => RankingPanel.GuideRect(0));
                Add(LocGuide.Src(LocGuide.RankPublic), () => RankingPanel.GuideRect(1));
                break;
            case Id.Profile:
                Add(LocGuide.Src(LocGuide.ProfRecords), () => ProfilePanel.GuideRect(0));
                Add(LocGuide.Src(LocGuide.ProfBadges), () => ProfilePanel.GuideRect(1));
                break;
            case Id.World:
                Add(LocGuide.Src(LocGuide.World), () => NetMatch.GuideWorldLineRect);
                break;
        }
    }

    void Show(Id id, GameManager gm)
    {
        Build(id, gm);
        if (steps.Count == 0) return;
        showing = id; step = 0; modal = id != Id.World; openedAt = Time.realtimeSinceStartup; tapArmed = false; replayNow = Id.None;
        ShownCount++;
        LastShownLog += id + ";";
        if (id == Id.World) MarkSeen(id); // ラン中の小さな吹き出し: 出したら済み(ランが終わっても次のランで出し直さない)
        if (modal && AudioManager.Instance != null) AudioManager.Instance.PlaySe(SeId.UiOpen);
        Debug.Log($"[Guide] show {id} ({steps.Count} step(s)) lang={Loc.Current} {Screen.width}x{Screen.height}");
    }

    void Close(bool markSeen, string why)
    {
        if (showing == Id.None) return;
        var id = showing;
        bool wasModal = modal;
        if (markSeen) MarkSeen(id);
        showing = Id.None; steps.Clear(); step = 0; idle = 0f; tapArmed = false; PrimaryButtonRect = Rect.zero;
        if (wasModal) UiInputGate.LatchUntilRelease(); // 閉じた指は離すまで背後へ通さない
        Debug.Log($"[Guide] close {id} ({why}){(markSeen ? " -> seen" : "")}");
    }

    public void Next()
    {
        if (showing == Id.None) return;
        if (step + 1 < steps.Count) { step++; tapArmed = false; if (AudioManager.Instance != null) AudioManager.Instance.PlaySe(SeId.UiTab); Debug.Log($"[Guide] {showing} step {step + 1}/{steps.Count}"); }
        else { if (AudioManager.Instance != null) AudioManager.Instance.PlaySe(SeId.Decide); Close(true, "done"); }
    }
    public void Skip() { if (showing == Id.None) return; if (AudioManager.Instance != null) AudioManager.Instance.PlaySe(SeId.Cancel); Close(true, $"skipped at {step + 1}/{steps.Count}"); }

    // 戻る(Esc / Android / パッドの B): 開いている手順の窓だけを閉じる(背後の画面は戻さない)
    public static bool HandleBack()
    {
        if (!Open) return false;
        Instance.Skip();
        return true;
    }

    void Update()
    {
        var gm = GameManager.Instance;
        if (showing != Id.None)
        {
            if (!StillOn(gm, showing)) { Close(modal, "left the screen"); return; }              // 画面を離れた: 見たことにする(戻って来るたびに出さない)
            if (modal && OthersOpen(showing)) { Close(false, "interrupted"); return; }           // 割り込み(切断・広告・遷移): 出し直す
            if (showing == Id.World && (Time.realtimeSinceStartup - openedAt > 8f || NetMatch.WorldDetailOpen)) Close(true, "world hint over");
            return;
        }
        var id = CurrentScreen(gm);
        if (id == Id.None || Seen(id) || !CalmFor(gm, id) || (id != Id.World && !TargetReady(id, gm)))
        {
            idle = 0f; idleFor = Id.None;
            return;
        }
        if (idleFor != id) { idleFor = id; idle = 0f; }
        idle += Time.unscaledDeltaTime;
        float wait = replayNow == id ? 0.15f : id == Id.Home || id == Id.Gacha ? 1.0f : id == Id.World ? 2.0f : 0.6f;
        if (idle >= wait) Show(id, gm);
    }

    // 最初の手順の場所が画面に出てから(レイアウトが済む前に光らせない)
    bool TargetReady(Id id, GameManager gm)
    {
        Build(id, gm);
        bool ok = steps.Count > 0 && Valid(steps[0].target());
        steps.Clear();
        return ok;
    }
    static bool Valid(Rect r) => r.width > 4f && r.height > 4f && r.xMax > 0f && r.yMax > 0f && r.x < Screen.width && r.y < Screen.height;

    // ---------------------------------------------------------------- 描く
    GUIStyle textSt, countSt;
    Rect cachedT; int cachedStep = -1; Id cachedFor = Id.None;
    void OnGUI()
    {
        if (showing == Id.None || steps.Count == 0) return;
        GUI.depth = -2000; // 一番手前(ランキング等の窓 -1900 / お知らせ -1850 より前)
        float s = UiS;
        var ev = Event.current;
        Step st = steps[Mathf.Clamp(step, 0, steps.Count - 1)];
        // 光らせる所は描く時(Repaint)に測って、押下の時はそれを使う(ほかの画面の OnGUI が押下の時に場所を消して描き直すことがあるため)
        Rect t;
        if (ev == null || ev.type == EventType.Repaint || cachedStep != step || cachedFor != showing)
        {
            t = st.target != null ? st.target() : Rect.zero;
            if (!Valid(t)) t = Rect.zero;
            else t = Rect.MinMaxRect(Mathf.Max(0f, t.xMin), Mathf.Max(0f, t.yMin), Mathf.Min(Screen.width, t.xMax), Mathf.Min(Screen.height, t.yMax));
            if (ev == null || ev.type == EventType.Repaint) { cachedT = t; cachedStep = step; cachedFor = showing; }
        }
        else t = cachedT;
        LastTarget = t;
        float age = Time.realtimeSinceStartup - openedAt;

        if (!modal) { DrawWorldHint(st.text, t, s, age); return; }

        // 暗くする(光らせる所は抜く)。手順の間は同じ濃さのまま(何度も暗転させない)。始めだけ 0.2 秒で薄く入る
        float dimA = 0.42f * Mathf.Clamp01(age / 0.2f);
        Rect hole = t.width > 0f ? new Rect(t.x - 6f * s, t.y - 6f * s, t.width + 12f * s, t.height + 12f * s) : Rect.zero;
        DrawDim(hole, new Color(0f, 0f, 0f, dimA));
        if (hole.width > 0f)
        {
            float pulse = 0.65f + 0.35f * Mathf.Sin(Time.realtimeSinceStartup * 4f);
            DrawFrame(hole, Mathf.Max(2f, 3f * s), new Color(1f, 0.84f, 0.38f, pulse));
        }

        // 吹き出し
        Rect safe = SafeGui();
        float pad = 18f * s, btnH = 50f * s, gap = 12f * s;
        float bw = Mathf.Min(safe.width - 16f * s, 640f * s);
        if (textSt == null) { textSt = new GUIStyle(GUI.skin.label) { wordWrap = true, alignment = TextAnchor.UpperLeft }; countSt = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleRight }; }
        textSt.alignment = Loc.IsRtl ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
        textSt.normal.textColor = Color.white;
        float maxBubbleH = Mathf.Max(160f * s, Mathf.Min(safe.height * 0.62f, 420f * s));
        int fs = Mathf.RoundToInt(22f * s);
        string shown = Loc.Auto(st.text);
        float tw = bw - pad * 2f, th;
        while (true)
        {
            textSt.fontSize = fs;
            th = textSt.CalcHeight(new GUIContent(shown), tw);
            if (pad * 2f + th + gap + btnH <= maxBubbleH || fs <= Mathf.RoundToInt(15f * s)) break;
            fs--;
        }
        float bh = pad * 2f + th + gap + btnH;
        Rect b = PlaceBubble(t, bw, bh, safe, 14f * s);
        LastBubble = b; LastFontSize = fs; LastTextNeed = th;
        // 吹き出しの先(光っている所の方へ小さな三角)
        if (t.width > 0f) DrawPointer(b, t, s);
        OrnateUi.DrawPanel(b, 0.97f);
        Rect tr = new Rect(b.x + pad, b.y + pad, tw, Mathf.Max(th, b.height - pad * 2f - gap - btnH));
        LastTextRect = tr;
        LocGUI.Label(tr, st.text, textSt);
        if (steps.Count > 1)
        {
            countSt.fontSize = Mathf.RoundToInt(15f * s); countSt.normal.textColor = new Color(1f, 0.86f, 0.5f, 0.85f);
            countSt.alignment = Loc.IsRtl ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
            GUI.Label(new Rect(b.x + pad, b.yMax - pad - btnH, b.width - pad * 2f, btnH), Loc.IsRtl ? $"{steps.Count}/{step + 1}" : $"{step + 1}/{steps.Count}", countSt);
        }
        // ボタン: 最後以外は「スキップ」「次へ」、最後は「OK」(右から左の言語では左右を入れ替える)
        int pl = PadNav.BeginLayer(80);
        float by = b.yMax - pad - btnH, w1 = Mathf.Min(220f * s, (b.width - pad * 2f - 70f * s) * 0.5f);
        bool last = step + 1 >= steps.Count;
        bool rtl = Loc.IsRtl;
        Rect primary = rtl ? new Rect(b.x + pad, by, w1, btnH) : new Rect(b.xMax - pad - w1, by, w1, btnH);
        Rect secondary = rtl ? new Rect(b.xMax - pad - w1, by, w1, btnH) : new Rect(b.x + pad, by, w1, btnH);
        if (ev != null && ev.type == EventType.Repaint) PrimaryButtonRect = primary;
        if (!last && UiKit.Button(secondary, "スキップ", 20f * s, false)) Skip();
        else if (UiKit.Button(primary, last ? "OK" : "次へ", 21f * s, true)) Next();
        PadNav.EndLayer(pl);
        if (showing == Id.None) return;

        // 光っている所のタップ = 次へ(その場所の操作はしない)。ほかの所は吸い取る(背後へ通さない)
        if (ev != null && (ev.type == EventType.MouseDown || ev.type == EventType.MouseUp || ev.type == EventType.MouseDrag || ev.type == EventType.ScrollWheel))
        {
            if (ev.type == EventType.MouseDown) tapArmed = hole.width > 0f && hole.Contains(ev.mousePosition) && !b.Contains(ev.mousePosition);
            else if (ev.type == EventType.MouseUp && tapArmed && hole.Contains(ev.mousePosition)) { tapArmed = false; ev.Use(); TapsSwallowed++; Next(); return; }
            TapsSwallowed++;
            ev.Use();
        }
    }

    // WORLD EFFECT: ボタンの無い小さな吹き出し(押下を吸い取らない・止めない)。行の下(入らなければ上)
    void DrawWorldHint(string text, Rect t, float s, float age)
    {
        float a = Mathf.Clamp01(age / 0.3f) * Mathf.Clamp01((8f - age) / 0.5f);
        if (a <= 0.01f) return;
        Rect safe = SafeGui();
        if (textSt == null) { textSt = new GUIStyle(GUI.skin.label) { wordWrap = true, alignment = TextAnchor.UpperLeft }; countSt = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleRight }; }
        textSt.alignment = Loc.IsRtl ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
        textSt.normal.textColor = Color.white;
        float pad = 12f * s, bw = Mathf.Min(safe.width - 16f * s, 440f * s);
        int fs = Mathf.RoundToInt(16f * s);
        textSt.fontSize = fs;
        float th = textSt.CalcHeight(new GUIContent(Loc.Auto(text)), bw - pad * 2f);
        Rect b = PlaceBubble(t, bw, th + pad * 2f, safe, 8f * s);
        LastBubble = b; LastFontSize = fs; LastTextNeed = th;
        Color keep = GUI.color; GUI.color = new Color(1f, 1f, 1f, a);
        if (t.width > 0f) { DrawFrame(new Rect(t.x - 3f * s, t.y - 3f * s, t.width + 6f * s, t.height + 6f * s), Mathf.Max(1.5f, 2f * s), new Color(1f, 0.84f, 0.38f, 0.9f)); DrawPointer(b, t, s); }
        UiBackdrop.Draw(b, 0.88f);
        Rect tr = new Rect(b.x + pad, b.y + pad, bw - pad * 2f, th);
        LastTextRect = tr;
        LocGUI.Label(tr, text, textSt);
        GUI.color = keep;
    }

    // 安全な範囲(GUI の座標 = 左上が原点)
    static Rect SafeGui()
    {
        Rect sa = StableSafeArea.Rect;
        return new Rect(sa.x, Screen.height - sa.yMax, sa.width, sa.height);
    }

    // 吹き出しの置き場所: 光る所の下 → 上 → 右 → 左。どこにも入らなければ、光る所から遠い側の端(下/上)
    static Rect PlaceBubble(Rect t, float w, float h, Rect safe, float gap)
    {
        float m = 8f;
        float Cx(float cx) => Mathf.Clamp(cx - w * 0.5f, safe.x + m, safe.xMax - m - w);
        float Cy(float cy) => Mathf.Clamp(cy - h * 0.5f, safe.y + m, safe.yMax - m - h);
        if (t.width <= 0f) return new Rect(Cx(safe.center.x), Cy(safe.center.y), w, h);
        if (t.yMax + gap + h <= safe.yMax - m) return new Rect(Cx(t.center.x), t.yMax + gap, w, h);
        if (t.y - gap - h >= safe.y + m) return new Rect(Cx(t.center.x), t.y - gap - h, w, h);
        if (t.xMax + gap + w <= safe.xMax - m) return new Rect(t.xMax + gap, Cy(t.center.y), w, h);
        if (t.x - gap - w >= safe.x + m) return new Rect(t.x - gap - w, Cy(t.center.y), w, h);
        // 大きな場所(一覧など): 光る所の中で、中心から遠い側の端へ
        bool lower = t.center.y < safe.center.y;
        return new Rect(Cx(t.center.x), lower ? safe.yMax - m - h : safe.y + m, w, h);
    }

    static void DrawDim(Rect hole, Color c)
    {
        if (c.a <= 0.001f) return;
        float W = Screen.width, H = Screen.height;
        if (hole.width <= 0f) { UiKit.Fill(new Rect(0, 0, W, H), c); return; }
        // 継ぎ目に細い明るい線が出ないよう、抜く所の縁は画素にそろえる(4 枚の板の境目を同じ整数に)
        hole = Rect.MinMaxRect(Mathf.Floor(hole.xMin), Mathf.Floor(hole.yMin), Mathf.Ceil(hole.xMax), Mathf.Ceil(hole.yMax));
        UiKit.Fill(new Rect(0, 0, W, Mathf.Max(0f, hole.y)), c);
        UiKit.Fill(new Rect(0, hole.yMax, W, Mathf.Max(0f, H - hole.yMax)), c);
        UiKit.Fill(new Rect(0, hole.y, Mathf.Max(0f, hole.x), hole.height), c);
        UiKit.Fill(new Rect(hole.xMax, hole.y, Mathf.Max(0f, W - hole.xMax), hole.height), c);
    }

    static void DrawFrame(Rect r, float th, Color c)
    {
        UiKit.Fill(new Rect(r.x, r.y, r.width, th), c);
        UiKit.Fill(new Rect(r.x, r.yMax - th, r.width, th), c);
        UiKit.Fill(new Rect(r.x, r.y, th, r.height), c);
        UiKit.Fill(new Rect(r.xMax - th, r.y, th, r.height), c);
    }

    // 吹き出しの縁から光る所の方へ小さなひし形(重なっている時は描かない)
    static void DrawPointer(Rect b, Rect t, float s)
    {
        if (b.Overlaps(t)) return;
        float k = 11f * s;
        Vector2 p;
        if (t.yMax <= b.y) p = new Vector2(Mathf.Clamp(t.center.x, b.x + k * 2f, b.xMax - k * 2f), b.y);
        else if (t.y >= b.yMax) p = new Vector2(Mathf.Clamp(t.center.x, b.x + k * 2f, b.xMax - k * 2f), b.yMax);
        else if (t.xMax <= b.x) p = new Vector2(b.x, Mathf.Clamp(t.center.y, b.y + k * 2f, b.yMax - k * 2f));
        else p = new Vector2(b.xMax, Mathf.Clamp(t.center.y, b.y + k * 2f, b.yMax - k * 2f));
        Matrix4x4 keep = GUI.matrix;
        GUIUtility.RotateAroundPivot(45f, p);
        UiKit.Fill(new Rect(p.x - k * 0.5f, p.y - k * 0.5f, k, k), new Color(1f, 0.84f, 0.38f, 0.95f));
        GUI.matrix = keep;
    }

    // uGUI の RectTransform → GUI の座標(左上が原点)
    public static Rect GuiRectOf(RectTransform rt)
    {
        if (rt == null || !rt.gameObject.activeInHierarchy) return Rect.zero;
        var c = new Vector3[4]; rt.GetWorldCorners(c);
        var cv = rt.GetComponentInParent<Canvas>();
        Camera cam = cv != null && cv.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? cv.rootCanvas.worldCamera : null;
        Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, c[0]), b = RectTransformUtility.WorldToScreenPoint(cam, c[2]);
        return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Screen.height - Mathf.Max(a.y, b.y), Mathf.Max(a.x, b.x), Screen.height - Mathf.Min(a.y, b.y));
    }
    public static Rect Union(Rect a, Rect b)
    {
        if (a.width <= 0f) return b; if (b.width <= 0f) return a;
        return Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));
    }
    // IMGUI の今の座標(GUI.matrix・領域・スクロールの中)→ 画面の GUI 座標
    //  GUI.matrix の拡大(マルチ・ランキングの窓)がある時の GUIToScreenPoint(2026-12-11 450x800 / 1280x720 / 1920x1080 の記録で確認):
    //   領域(BeginArea/BeginGroup)の中では、領域の原点は拡大されていない値のまま、原点からの長さだけが拡大される
    //   (例 1920x1080 の拡大 1.5: 原点 354 = 窓の中の領域の位置 354 のまま)。領域の外では原点が 0 なので、そのまま正しい。
    //   → 原点に拡大を掛け、長さは 1 画素の長さ(unit)を測って拡大に合わせる
    public static Rect ToScreen(Rect r)
    {
        Vector2 o = GUIUtility.GUIToScreenPoint(Vector2.zero);
        Vector2 a = GUIUtility.GUIToScreenPoint(r.min), b = GUIUtility.GUIToScreenPoint(r.max);
        Matrix4x4 m = GUI.matrix;
        float sx = m.m00, sy = m.m11;
        if (Mathf.Abs(sx - 1f) > 0.001f || Mathf.Abs(sy - 1f) > 0.001f)
        {
            float unit = (GUIUtility.GUIToScreenPoint(new Vector2(100f, 0f)) - o).x / 100f;
            float k = unit > 0.001f ? sx / unit : 1f; // 長さに拡大が掛かっていれば 1
            Vector2 so = new Vector2(o.x * sx + m.m03, o.y * sy + m.m13);
            a = so + (a - o) * k;
            b = so + (b - o) * k;
        }
        return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
    }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // 確認用: 変換の中身(1 回だけ記録)
    static readonly HashSet<string> toScreenLogged = new HashSet<string>();
    public static void DebugLogToScreen(string tag, Rect r)
    {
        if (!toScreenLogged.Add(tag + Screen.width)) return;
        Vector2 o = GUIUtility.GUIToScreenPoint(Vector2.zero);
        float unit = (GUIUtility.GUIToScreenPoint(new Vector2(100f, 0f)) - o).x / 100f;
        Debug.Log($"[Guide] toScreen {tag} {Screen.width}x{Screen.height} m00={GUI.matrix.m00:F3} origin={o} unit={unit:F3} local={r} -> {ToScreen(r)}");
    }
#endif

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public static void DebugForce(Id id) { var gm = GameManager.Instance; if (Instance == null || gm == null) return; Instance.Close(false, "debug force"); SetSeen(id, false); Instance.Show(id, gm); }
    public static void DebugReloadSeen() { seenCache.Clear(); }
    public static void DebugClose() { if (Instance != null) Instance.Close(false, "debug close"); }
    public static bool DebugWorldPreview; // 文の入り方の確認用: WORLD EFFECT の吹き出しをホームで出す
#endif
}

// 「?」のボタン(IMGUI の窓の右上)。押すとその窓のガイドをすぐ出す
public static class GuideHelpButton
{
    public static bool Draw(Rect r, float fontSize) => UiKit.Button(r, "?", fontSize, false, true);
}
