#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;

// 各画面の初回ガイドの確認(2026-12-11 初回アップデート 469): -qaGuide <dir> [-gdPhase main|restart|fit] [-gdLangs ja,en,...] [-gdShotLangs ja,en] -lbMock <dir>
//  専用の保存(-fileSave、新しいデータ)で動かすこと。
//  main   : A ホーム(初回だけ・背後の入力が止まる)/ B デッキ(スキップ・2回目は出ない)/ C 戻るキー / D 合成・キャラ / E マップ選択(説明中のタップが背後へ届かない)
//           F ランキング(「?」で出し直し)/ G プロフィール / H マルチ(段ごと)/ I ガチャ(MILE・引いた回数が変わらない)/ J お知らせと重ならない / K 設定の「もう一度見る」
//  restart: 同じ保存で起動し直す → どの画面でも出ない(印が残っている)
//  fit    : 言語ごとに全部のガイドの全部の手順を出して、文が吹き出しに入るか・画面(安全な範囲)の中か(guide_fit.tsv)。-gdShotLangs の言語は撮影
public partial class QaSweep
{
    readonly StringBuilder gdFit = new StringBuilder();
    int gdOk;
    void G(bool ok, string what) { if (ok) { gdOk++; L("[OK] " + what); } else Check(false, what); }
    static IEnumerator GdWait(System.Func<bool> c, float t) { float w = 0f; while (!c() && w < t) { yield return null; w += Time.unscaledDeltaTime; } }
    static IEnumerator GdFrames(int n) { for (int i = 0; i < n; i++) yield return null; }
    string GdOrient => Screen.width > Screen.height ? "land" : "port";

    IEnumerator GuideMode()
    {
        float w = 0f;
        while (GameManager.Instance == null && w < 10f) { yield return null; w += Time.unscaledDeltaTime; }
        gm = GameManager.Instance;
        NoticeQueue.QaAutoAcknowledge = true;
        string phase = Arg("-gdPhase", "main");
        L($"guide test phase={phase} screen={Screen.width}x{Screen.height} lang={Loc.Current} suppressed={ScreenGuide.Suppressed}");
        G(!ScreenGuide.Suppressed, "the guide is enabled for -qaGuide");
        if (phase == "restart") { yield return GuideRestart(); yield break; }
        if (phase == "fit") { yield return GuideFit(); yield break; }
        yield return GuideMain();
    }

    // 1 手順ぶんの記録(文が入っているか・安全な範囲の中か)と撮影
    void GdRecord(string tag, bool shot)
    {
        float s = UiScalePref.Menu(Mathf.Clamp(Mathf.Min(Screen.width, Screen.height) / 720f, 0.8f, 2.6f));
        Rect b = ScreenGuide.LastBubble, tr = ScreenGuide.LastTextRect, t = ScreenGuide.LastTarget;
        Rect sa = StableSafeArea.Rect; var safe = new Rect(sa.x, Screen.height - sa.yMax, sa.width, sa.height);
        bool inSafe = b.xMin >= safe.xMin - 0.5f && b.xMax <= safe.xMax + 0.5f && b.yMin >= safe.yMin - 0.5f && b.yMax <= safe.yMax + 0.5f;
        bool fits = ScreenGuide.LastTextNeed <= tr.height + 1f;
        bool fontOk = ScreenGuide.LastFontSize >= Mathf.RoundToInt(15f * s) - 0;
        bool covers = t.width > 0f && b.Overlaps(t) && !(t.width * t.height > Screen.width * Screen.height * 0.25f); // 小さな的を吹き出しで隠していないか
        gdFit.AppendLine($"{Loc.Current}\t{GdOrient}\t{ScreenGuide.Showing}\t{ScreenGuide.StepIndex + 1}/{ScreenGuide.StepCount}\t{ScreenGuide.LastFontSize}\t{ScreenGuide.LastTextNeed:F0}\t{tr.height:F0}\t{(fits ? "fit" : "OVER")}\t{(inSafe ? "safe" : "OUT")}\t{(t.width > 0f ? "target" : "none")}\t{(covers ? "COVERS" : "-")}\t{b}");
        if (!fits || !inSafe || covers) { failures++; L($"[FAIL] fit {tag}: fits={fits} inSafe={inSafe} covers={covers} bubble={b} target={t} need={ScreenGuide.LastTextNeed:F0} avail={tr.height:F0}"); }
        if (!fontOk) { warnings++; L($"[WARN] small font {tag}: {ScreenGuide.LastFontSize}"); }
        if (shot) Shot($"{Loc.Current}_{GdOrient}_{tag}");
    }

    // ガイドが出るのを待って、全部の手順を記録しながら進める(skipAt: その手順でスキップ、-1 = 最後まで)
    IEnumerator GdRun(ScreenGuide.Id id, string tag, bool shot, int skipAt = -1, float wait = 8f)
    {
        yield return GdWait(() => ScreenGuide.Showing == id, wait);
        G(ScreenGuide.Showing == id, $"{tag}: the {id} guide shows ({ScreenGuide.StepCount} step(s))");
        if (ScreenGuide.Showing != id) yield break;
        G(UiInputGate.ModalOpen == (id != ScreenGuide.Id.World), $"{tag}: input behind is held while the guide is open");
        int n = ScreenGuide.StepCount;
        for (int i = 0; i < n && ScreenGuide.Showing == id; i++)
        {
            yield return GdFrames(3);
            G(ScreenGuide.LastTarget.width > 0f, $"{tag}: step {i + 1}/{n} highlights its place ({ScreenGuide.LastTarget})");
            // 拡大して描く窓(マルチ・ランキング): 光る枠が窓の中にあるか(座標の変換の確かめ)
            Rect win = id == ScreenGuide.Id.Ranking ? RankingPanel.DebugPanelScreen : id == ScreenGuide.Id.MultiTop || id == ScreenGuide.Id.MultiMode || id == ScreenGuide.Id.MultiRoom ? NetDebugUI.DebugPanelScreen : Rect.zero;
            if (win.width > 0f)
            {
                Rect t = ScreenGuide.LastTarget;
                bool inside = t.xMin >= win.xMin - 8f && t.xMax <= win.xMax + 8f && t.yMin >= win.yMin - 8f && t.yMax <= win.yMax + 8f && t.width < win.width * 1.01f;
                G(inside, $"{tag}: step {i + 1} highlight is inside its window (target {t}, window {win})");
            }
            GdRecord($"{tag}_{i + 1}", shot);
            yield return GdFrames(2);
            if (i == skipAt) { ScreenGuide.Instance.Skip(); break; }
            ScreenGuide.Instance.Next();
        }
        yield return GdFrames(2);
        G(ScreenGuide.Showing == ScreenGuide.Id.None && ScreenGuide.Seen(id) && SaveStore.GetInt(ScreenGuide.KeyOf(id), 0) == 1, $"{tag}: closed and saved as seen ({ScreenGuide.KeyOf(id)}={SaveStore.GetInt(ScreenGuide.KeyOf(id), 0)})");
        G(!ScreenGuide.Open, $"{tag}: the guide no longer holds the input behind");
    }

    // 出ないこと(秒)
    IEnumerator GdNone(string what, float sec)
    {
        int before = ScreenGuide.ShownCount;
        float w = 0f; while (w < sec) { yield return null; w += Time.unscaledDeltaTime; }
        G(ScreenGuide.ShownCount == before && ScreenGuide.Showing == ScreenGuide.Id.None, $"{what}: no guide ({sec:F0}s)");
    }

    T Ui<T>() where T : Object => FindFirstObjectByType<T>(FindObjectsInactive.Include);
    IEnumerator GdOpen(ScreenGuide.Id id)
    {
        switch (id)
        {
            case ScreenGuide.Id.Deck: gm.OpenDeckEdit(); break;
            case ScreenGuide.Id.Fusion: gm.OpenCardFusion(); break;
            case ScreenGuide.Id.Character: gm.OpenCharacterSelect(); break;
            case ScreenGuide.Id.Stage: gm.OpenStageSelect(); break;
            case ScreenGuide.Id.Ranking: RankingPanel.OpenStatic(); break;
            case ScreenGuide.Id.Profile: ProfilePanel.OpenStatic(); break;
            case ScreenGuide.Id.MultiTop: NetDebugUI.OpenPanel(); GdMultiScreen("Top"); break;
            case ScreenGuide.Id.MultiMode: NetDebugUI.OpenPanel(); GdMultiScreen("Mode"); break;
            case ScreenGuide.Id.MultiRoom: NetDebugUI.OpenPanel(); GdMultiScreen("Choose"); break;
        }
        yield return new WaitForSecondsRealtime(1.3f);
    }
    IEnumerator GdClose(ScreenGuide.Id id)
    {
        ScreenGuide.DebugClose();
        switch (id)
        {
            case ScreenGuide.Id.Deck: Ui<DeckEditUI>()?.HandleBack(); break;
            case ScreenGuide.Id.Fusion: Ui<CardFusionUI>()?.HandleBack(); break;
            case ScreenGuide.Id.Character: Ui<CharacterSelectUI>()?.Close(); break;
            case ScreenGuide.Id.Stage: Ui<StageSelectUI>()?.Close(); break;
            case ScreenGuide.Id.Ranking: typeof(RankingPanel).GetMethod("Close", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(RankingPanel.Instance, null); break;
            case ScreenGuide.Id.Profile: ProfilePanel.CloseStatic(); break;
            case ScreenGuide.Id.MultiTop: case ScreenGuide.Id.MultiMode: case ScreenGuide.Id.MultiRoom: NetDebugUI.ClosePanel(); break;
        }
        yield return new WaitForSecondsRealtime(1.3f);
    }
    static void GdMultiScreen(string name)
    {
        var ui = FindFirstObjectByType<NetDebugUI>(FindObjectsInactive.Include);
        if (ui == null) return;
        var t = typeof(NetDebugUI);
        t.GetField("online", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(ui, false);
        var f = t.GetField("screen", BindingFlags.NonPublic | BindingFlags.Instance);
        if (f != null) f.SetValue(ui, System.Enum.Parse(typeof(NetDebugUI.MultiScreen), name));
    }

    IEnumerator GuideMain()
    {
        bool shot = true;
        // ---- A ホーム
        yield return GdWait(() => ScreenGuide.Showing == ScreenGuide.Id.Home, 15f);
        G(ScreenGuide.Showing == ScreenGuide.Id.Home && ScreenGuide.StepCount == 3, $"A: the home guide shows on the first home of a new data (steps {ScreenGuide.StepCount})");
        G(UiInputGate.Blocked, "A: the home room does not take taps while the guide is open (UiInputGate.Blocked)");
        yield return GdRun(ScreenGuide.Id.Home, "home", shot);
        yield return GdNone("A: home again (no MILE = no gacha guide)", 3f);

        // ---- B デッキ: 1つ目でスキップ → 閉じて開き直すと出ない
        yield return GdOpen(ScreenGuide.Id.Deck);
        yield return GdRun(ScreenGuide.Id.Deck, "deck", shot, skipAt: 0);
        G(gm.GuideDeckOpen, "B: skipping keeps the deck edit open");
        yield return GdClose(ScreenGuide.Id.Deck);
        yield return GdOpen(ScreenGuide.Id.Deck);
        yield return GdNone("B: deck edit the 2nd time", 3f);
        // ---- C 戻るキー: ガイドだけを閉じる(デッキ編集は開いたまま)
        ScreenGuide.Replay(ScreenGuide.Id.Deck);
        yield return GdWait(() => ScreenGuide.Showing == ScreenGuide.Id.Deck, 5f);
        G(ScreenGuide.Showing == ScreenGuide.Id.Deck, "C: replay shows the deck guide again");
        yield return GdFrames(3);
        gm.HandleBackButtonForTest();
        yield return GdFrames(3);
        G(ScreenGuide.Showing == ScreenGuide.Id.None && gm.GuideDeckOpen, "C: the back key closes only the guide (the deck edit stays open)");
        yield return GdClose(ScreenGuide.Id.Deck);

        // ---- D 合成・キャラ
        yield return GdOpen(ScreenGuide.Id.Fusion);
        yield return GdRun(ScreenGuide.Id.Fusion, "fusion", shot);
        yield return GdClose(ScreenGuide.Id.Fusion);
        yield return GdOpen(ScreenGuide.Id.Character);
        yield return GdRun(ScreenGuide.Id.Character, "character", shot);
        yield return GdClose(ScreenGuide.Id.Character);

        // ---- E マップ選択: 説明中の「戻る」へのタップは背後へ届かない / 閉じた後は届く(注入の確かめ)
        yield return GdOpen(ScreenGuide.Id.Stage);
        yield return GdWait(() => ScreenGuide.Showing == ScreenGuide.Id.Stage, 6f);
        var ss = Ui<StageSelectUI>();
        Rect back = ss != null ? ScreenGuide.GuiRectOf(ss.backButtonRect) : Rect.zero;
        if (ScreenGuide.Showing == ScreenGuide.Id.Stage && back.width > 0f)
        {
            TouchInputUtil.DebugTapPos = new Vector2(back.center.x, Screen.height - back.center.y); TouchInputUtil.DebugTapFrame = Time.frameCount + 1;
            yield return GdFrames(4);
            G(gm.StageSelectIsOpen && ScreenGuide.Showing == ScreenGuide.Id.Stage, "E: a tap on the back button during the guide does not reach the map select");
        }
        else G(false, $"E: stage guide / back button ({ScreenGuide.Showing}, {back})");
        yield return GdRun(ScreenGuide.Id.Stage, "stage", shot);
        G(ScreenGuide.StepCount == 0, "E: stage guide finished");
        yield return GdFrames(5);
        TouchInputUtil.DebugTapPos = new Vector2(back.center.x, Screen.height - back.center.y); TouchInputUtil.DebugTapFrame = Time.frameCount + 1;
        yield return new WaitForSecondsRealtime(1.3f);
        G(!gm.StageSelectIsOpen, "E: control - the same tap after the guide closes the map select (the injection works)");
        if (gm.StageSelectIsOpen) yield return GdClose(ScreenGuide.Id.Stage);

        // ---- F ランキング(模擬サーバー): 最後まで → 「?」で出し直し → スキップ
        yield return GdOpen(ScreenGuide.Id.Ranking);
        yield return GdRun(ScreenGuide.Id.Ranking, "ranking", shot);
        ScreenGuide.Replay(ScreenGuide.Id.Ranking);
        yield return GdWait(() => ScreenGuide.Showing == ScreenGuide.Id.Ranking, 3f);
        G(ScreenGuide.Showing == ScreenGuide.Id.Ranking, "F: the ? button shows the ranking guide again");
        yield return GdFrames(3);
        ScreenGuide.Instance.Skip();
        yield return GdFrames(3);
        G(RankingPanel.IsOpen && ScreenGuide.Showing == ScreenGuide.Id.None, "F: skip closes only the guide (the ranking stays open)");
        yield return GdClose(ScreenGuide.Id.Ranking);
        // ---- G プロフィール
        yield return GdOpen(ScreenGuide.Id.Profile);
        yield return GdRun(ScreenGuide.Id.Profile, "profile", shot);
        yield return GdClose(ScreenGuide.Id.Profile);
        // ---- H マルチ(段ごと)
        yield return GdOpen(ScreenGuide.Id.MultiTop);
        yield return GdRun(ScreenGuide.Id.MultiTop, "multi_top", shot);
        GdMultiScreen("Mode");
        yield return GdRun(ScreenGuide.Id.MultiMode, "multi_mode", shot);
        GdMultiScreen("Choose");
        yield return GdRun(ScreenGuide.Id.MultiRoom, "multi_room", shot);
        yield return GdClose(ScreenGuide.Id.MultiRoom);

        // ---- L キー/パッド: 最初のフォーカスは「次へ」、パッドの A で次へ、B でガイドだけ閉じる(プロフィールは開いたまま)
        ProfilePanel.OpenStatic();
        yield return new WaitForSecondsRealtime(1.3f);
        ScreenGuide.Replay(ScreenGuide.Id.Profile);
        yield return GdWait(() => ScreenGuide.Showing == ScreenGuide.Id.Profile, 4f);
        GameInput.DebugMarkDevice(InputDeviceKind.Gamepad);
        yield return GdFrames(6);
        Rect pb = ScreenGuide.PrimaryButtonRect;
        G(PadNav.TopLayer == 80 && PadNav.HasFocus && pb.width > 0f && PadNav.FocusRect.Contains(pb.center), $"L: pad focus starts on Next (top layer {PadNav.TopLayer}, focus {PadNav.FocusRect}, next {pb})");
        InputBindings.DebugPress((int)GamepadBindings.A); yield return new WaitForSecondsRealtime(0.08f); InputBindings.DebugRelease((int)GamepadBindings.A);
        yield return new WaitForSecondsRealtime(0.3f);
        G(ScreenGuide.Showing == ScreenGuide.Id.Profile && ScreenGuide.StepIndex == 1, $"L: pad A goes to the next step (step {ScreenGuide.StepIndex + 1})");
        InputBindings.DebugPress((int)GamepadBindings.B); yield return new WaitForSecondsRealtime(0.08f); InputBindings.DebugRelease((int)GamepadBindings.B);
        yield return new WaitForSecondsRealtime(0.3f);
        G(ScreenGuide.Showing == ScreenGuide.Id.None && ProfilePanel.IsOpen, "L: pad B closes only the guide (the profile stays open)");
        GameInput.DebugMarkDevice(InputDeviceKind.Mouse);
        yield return GdClose(ScreenGuide.Id.Profile);

        // ---- I ガチャ: MILE を持った時に出る。ガイドで MILE・引いた回数・所持カードは変わらない
        gm.AddMileWithoutFlush(GameManager.GachaCostMile * 2);
        G(TutorialProgress.ShouldOfferOnDoor, "I: a new data without a run waits for the first practice offer (no gacha guide yet)");
        yield return GdNone("I: gacha before the first door offer", 2.5f);
        TutorialProgress.MarkOffered();
        int mile0 = gm.TotalOwnedMile, pulls0 = gm.GachaPulls;
        yield return GdRun(ScreenGuide.Id.Gacha, "gacha", shot);
        G(gm.TotalOwnedMile == mile0 && gm.GachaPulls == pulls0 && !gm.GachaResultOpen, $"I: the gacha guide uses no MILE and draws nothing (MILE {mile0}->{gm.TotalOwnedMile}, pulls {pulls0}->{gm.GachaPulls})");

        // ---- J お知らせと重ならない: 印を外したホームでお知らせが先、閉じた後にガイド
        ScreenGuide.ResetAll();
        NoticeQueue.QaAutoAcknowledge = false;
        NoticeQueue.Enqueue("qa_guide_overlap", "テスト", "テスト", null);
        int overlap = 0, noticeFirst = 0; float t0 = 0f;
        while (t0 < 6f && !NoticeQueue.Open) { if (NoticeQueue.Open && ScreenGuide.Open) overlap++; if (ScreenGuide.Open) noticeFirst = -1; yield return null; t0 += Time.unscaledDeltaTime; }
        G(NoticeQueue.Open && noticeFirst == 0, "J: a waiting notice shows before the guide");
        for (int i = 0; i < 60; i++) { if (NoticeQueue.Open && ScreenGuide.Open) overlap++; yield return null; }
        if (NoticeQueue.Open) Shot($"{Loc.Current}_{GdOrient}_overlap_notice");
        NoticeQueue.DebugAnswer();
        NoticeQueue.QaAutoAcknowledge = true;
        t0 = 0f; while (t0 < 6f && ScreenGuide.Showing != ScreenGuide.Id.Home) { if (NoticeQueue.Open && ScreenGuide.Open) overlap++; yield return null; t0 += Time.unscaledDeltaTime; }
        G(ScreenGuide.Showing == ScreenGuide.Id.Home && overlap == 0, $"J: the guide shows after the notice and never at the same time (overlap frames {overlap})");
        ScreenGuide.Instance?.Skip();
        yield return GdFrames(3);

        // ---- K 設定の「ガイドをもう一度見る」(押した時と同じ: 全部の印を外して設定を閉じる)→ 今の画面(ホーム)で出る
        SettingsPanel.OpenStatic();
        yield return new WaitForSecondsRealtime(0.8f);
        SettingsPanel.DebugScroll(Mathf.Max(0f, SettingsPanel.DebugGuideRowY - 200f));
        yield return new WaitForSecondsRealtime(0.4f);
        SettingsPanel.DebugScroll(Mathf.Max(0f, SettingsPanel.DebugGuideRowY - 200f));
        yield return new WaitForSecondsRealtime(0.3f);
        G(SettingsPanel.DebugGuideRowY > 0f, $"K: the settings draw the guide row (y={SettingsPanel.DebugGuideRowY:F0})");
        Shot($"{Loc.Current}_{GdOrient}_settings_guide_row");
        G(ScreenGuide.Showing == ScreenGuide.Id.None, "K: no guide over the settings");
        ScreenGuide.ResetAll(); SettingsPanel.CloseStatic();
        int unseen = 0; foreach (var id in ScreenGuide.AllIds) if (!ScreenGuide.Seen(id) && SaveStore.GetInt(ScreenGuide.KeyOf(id), 1) == 0) unseen++;
        G(unseen == ScreenGuide.AllIds.Length, $"K: all guide marks were reset ({unseen}/{ScreenGuide.AllIds.Length})");
        yield return GdWait(() => ScreenGuide.Showing == ScreenGuide.Id.Home, 6f);
        G(ScreenGuide.Showing == ScreenGuide.Id.Home, "K: the home guide shows again after the reset");
        ScreenGuide.Instance?.Next(); ScreenGuide.Instance?.Next(); ScreenGuide.Instance?.Next();
        yield return GdFrames(3);
        // 次の起動(restart)のために、全部の画面を「出した」にしておく(WORLD はマルチのランの試験で見る)
        foreach (var id in ScreenGuide.AllIds) if (id != ScreenGuide.Id.World) ScreenGuide.MarkSeen(id);
        SaveStore.Save();
        GdFinish();
    }

    IEnumerator GuideRestart()
    {
        yield return new WaitForSecondsRealtime(2f);
        int marks = 0; foreach (var id in ScreenGuide.AllIds) if (id != ScreenGuide.Id.World && SaveStore.GetInt(ScreenGuide.KeyOf(id), 0) == 1) marks++;
        G(marks == ScreenGuide.AllIds.Length - 1, $"restart: the seen marks were kept ({marks}/{ScreenGuide.AllIds.Length - 1})");
        G(gm.TotalOwnedMile >= GameManager.GachaCostMile, $"restart: MILE for the gacha guide condition ({gm.TotalOwnedMile})");
        yield return GdNone("restart: home", 4f);
        foreach (var id in new[] { ScreenGuide.Id.Deck, ScreenGuide.Id.Fusion, ScreenGuide.Id.Character, ScreenGuide.Id.Stage, ScreenGuide.Id.Ranking, ScreenGuide.Id.Profile, ScreenGuide.Id.MultiTop, ScreenGuide.Id.MultiMode, ScreenGuide.Id.MultiRoom })
        {
            yield return GdOpen(id);
            yield return GdNone($"restart: {id}", 2f);
            yield return GdClose(id);
        }
        G(ScreenGuide.ShownCount == 0, $"restart: no guide shown after the restart ({ScreenGuide.ShownCount}: {ScreenGuide.LastShownLog})");
        GdFinish();
    }

    // 言語ごとに全部のガイドを出して、文が入るか(撮影は -gdShotLangs の言語だけ)
    IEnumerator GuideFit()
    {
        string[] langs = Arg("-gdLangs", "ja,en").Split(',');
        var shotLangs = new HashSet<string>(Arg("-gdShotLangs", "ja,en").Split(','));
        gm.AddMileWithoutFlush(GameManager.GachaCostMile * 2);
        yield return GdWait(() => ScreenGuide.Showing != ScreenGuide.Id.None, 6f);
        ScreenGuide.DebugClose();
        var ids = new[] { ScreenGuide.Id.Home, ScreenGuide.Id.Gacha, ScreenGuide.Id.Deck, ScreenGuide.Id.Fusion, ScreenGuide.Id.Stage, ScreenGuide.Id.Character,
            ScreenGuide.Id.MultiTop, ScreenGuide.Id.MultiMode, ScreenGuide.Id.MultiRoom, ScreenGuide.Id.Ranking, ScreenGuide.Id.Profile };
        foreach (var id in ScreenGuide.AllIds) ScreenGuide.MarkSeen(id); // 勝手に出ないように(DebugForce で 1 つずつ出す)
        foreach (string lang in langs)
        {
            if (!Loc.Supported(lang)) { L($"[WARN] unknown language {lang}"); continue; }
            Loc.Set(lang, false);
            yield return GdFrames(5);
            bool shot = shotLangs.Contains(lang);
            foreach (var id in ids)
            {
                bool home = id == ScreenGuide.Id.Home || id == ScreenGuide.Id.Gacha;
                if (!home) yield return GdOpen(id); else yield return new WaitForSecondsRealtime(0.4f);
                ScreenGuide.DebugForce(id);
                int n = ScreenGuide.StepCount;
                for (int i = 0; i < n && ScreenGuide.Showing == id; i++)
                {
                    yield return GdFrames(3);
                    GdRecord($"{id}_{i + 1}", shot);
                    yield return GdFrames(2);
                    ScreenGuide.Instance.Next();
                }
                ScreenGuide.MarkSeen(id);
                if (!home) yield return GdClose(id);
            }
            // 設定の「画面のガイド」の行(撮影する言語だけ)
            if (shot)
            {
                SettingsPanel.OpenStatic();
                yield return new WaitForSecondsRealtime(0.8f);
                SettingsPanel.DebugScroll(Mathf.Max(0f, SettingsPanel.DebugGuideRowY - 200f));
                yield return new WaitForSecondsRealtime(0.4f);
                SettingsPanel.DebugScroll(Mathf.Max(0f, SettingsPanel.DebugGuideRowY - 200f));
                yield return new WaitForSecondsRealtime(0.3f);
                Shot($"{Loc.Current}_{GdOrient}_settings_guide_row");
                SettingsPanel.CloseStatic();
                yield return new WaitForSecondsRealtime(0.8f);
                if (Loc.Current != lang) { Loc.Set(lang, false); yield return GdFrames(5); } // 設定を閉じると保存の言語へ戻る → 試験の言語へ戻す
            }
            // WORLD EFFECT(ラン中の小さな吹き出し): ホームで出して文の入り方だけ見る
            ScreenGuide.DebugWorldPreview = true;
            ScreenGuide.DebugForce(ScreenGuide.Id.World);
            yield return new WaitForSecondsRealtime(0.6f);
            G(Loc.Current == lang, $"fit {lang}: the world hint is measured in this language ({Loc.Current})");
            if (ScreenGuide.Showing == ScreenGuide.Id.World) GdRecord("World_1", shot); else { failures++; L($"[FAIL] fit {lang}: world hint did not show"); }
            yield return GdFrames(3); // 撮影はフレームの終わり → 閉じる前に描かれるのを待つ
            ScreenGuide.DebugClose(); ScreenGuide.DebugWorldPreview = false; ScreenGuide.MarkSeen(ScreenGuide.Id.World);
            L($"fit {lang}: done");
        }
        GdFinish();
    }

    void GdFinish()
    {
        File.WriteAllText(Path.Combine(outDir, $"guide_fit_{Arg("-gdPhase", "main")}_{GdOrient}.tsv"), "lang\torient\tguide\tstep\tfont\tneed\tavail\tfit\tsafe\ttarget\tcovers\tbubble\n" + gdFit);
        L($"guide checks OK {gdOk}, failures {failures}, warnings {warnings}");
    }
}
#endif
