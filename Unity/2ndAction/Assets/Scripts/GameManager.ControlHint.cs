using System.Collections.Generic;
using UnityEngine;

// 走行中の操作ヒント(2026-12-12 初回アップデート 469、マスターの依頼)。各画面の初回ガイド(ScreenGuide)・操作の練習(TutorialRun)とは別。
//  ・ラン中ずっと、画面の下の端(一時停止のボタンの左)に半透明の小さな板で「入力 | 効果」を並べる。初回だけではない
//  ・設定「操作ヒントを表示する」(GameSettings.ControlHints、初期は ON・既存の人も ON)で OFF にできる。ラン中に変えてもすぐ反映
//  ・中身は今のキャラの実際の操作だけ(PlayerController.ControlHint.cs)。PC/パッドは今のキー設定と最後に使った機器の名前
//  ・帰還(長押し)の行は帰還できる時だけ
//  ・表示だけ: 入力を受け付けない(ボタンにしない・PadNav に載せない・タップ/フリック/長押しの判定はそのまま)
//  ・隠す: カード選択とその演出 / 一時停止 / 設定などの画面 / RESULT / カウントダウン / 中断からの再開 / ボスの登場・撃破の演出 /
//    疾走 / 操作の練習 / 帰還の確定の後 / ULTIMATE の演出 / 倒れた・マルチで脱落 / 初回ガイドの吹き出し / ストアの撮影
//  ・キャラ・敵・マルチの吹き出し(クイックチャット)と重なった時は薄くする(重なりを隠さない)
public partial class GameManager
{
    public static Rect LastControlHintRect { get; private set; }   // 画面の座標(IMGUI、実際の画素)。出ていない時は zero(確認用)
    public static string LastControlHintText { get; private set; } = ""; // 出している行(確認用。「入力 | 効果」を改行でつなぐ)
    public static float LastControlHintAlpha { get; private set; }
    public static float LastControlHintFont { get; private set; }  // 縮めた後の文字の大きさ(設計の単位)
    public static string LastControlHintHidden { get; private set; } = ""; // 隠している理由(確認用)
    public static int LastControlHintFrame { get; private set; } = -1;    // 最後に判定したフレーム(RESULT などで HUD ごと描かない時は古いまま = 出ていない)

    const float HintInSize = 13f, HintEffSize = 14f, HintRowH = 19f, HintPadX = 9f, HintPadY = 5f, HintColGap = 12f;
    readonly List<(string inp, string eff)> hintRows = new List<(string, string)>();
    string hintSig; float hintRebuildAt;
    float hintAlpha, hintScanAt, hintMpLogAt; bool hintOverlap;
    readonly List<float> hintRowHs = new List<float>();
    public static bool LastControlHintWrapped { get; private set; } // 確認用: 左の列を折り返した
    static GUIStyle hintInSt, hintEffSt;

    // 今出すか(出さない理由を返す。null = 出す)
    string ControlHintHiddenReason()
    {
        if (!GameSettings.ControlHints) return "setting off";
        if (!HasStarted) return "not started";
        if (IsGameOver) return "result";
        if (RunMenuOpen) return "menu";                       // カード選択と演出 / 一時停止 / サブ画面 / 設定・確認などの共通の画面
        if (CountdownActive) return "countdown";
        if (ResumeGateActive) return "resume";
        if (IsBossPresentationActive()) return "boss presentation";
        if (SprintActive) return "sprint";
        if (TutorialMode.Active) return "practice";
        if (EscapeConfirmed) return "escaped";
        if (UltimateArt.Driving) return "ultimate";
        if (ScreenGuide.Open) return "guide";
        if (StoreCapture.Clean) return "store capture";
        var pc = PlayerController.Instance;
        if (pc == null) return "no player";
        if (pc.HasDied || pc.IsAscending || pc.IsFinishing) return "player";
        if (NetMatch.Active && !NetMatch.IsLocalAlive) return "net out";
        if (NetMatch.Active && NetMatch.WorldDetailOpen) return "world detail"; // WORLD EFFECT の詳細(タップで開く板)と重ねない
        return null;
    }

    void DrawControlHint()
    {
        if (Event.current.type != EventType.Repaint) return; // 表示だけ(入力の出来事には何もしない)
        LastControlHintFrame = Time.frameCount;
        string why = ControlHintHiddenReason();
        LastControlHintHidden = why ?? "";
        if (why != null) { hintAlpha = 0f; LastControlHintRect = Rect.zero; LastControlHintAlpha = 0f; return; }
        var pc = PlayerController.Instance;
        BuildHintRows(pc);
        if (hintRows.Count == 0) { LastControlHintRect = Rect.zero; return; }

        BeginHud();
        float k = HudK;
        if (hintInSt == null)
        {
            hintInSt = new GUIStyle(GUI.skin.label) { clipping = TextClipping.Overflow, wordWrap = false, richText = false };
            hintEffSt = new GUIStyle(GUI.skin.label) { clipping = TextClipping.Overflow, wordWrap = false, richText = false, fontStyle = FontStyle.Bold };
        }
        // 置ける範囲: 右は一時停止のボタンの左、左は必殺技のボタン(出ている時)の右 / 画面の端
        Rect pause = GetPauseButtonRect();
        float right = pause.x / k - HudStyle.Gap;
        float bottom = pause.yMax / k;
        float leftLimit = VSafeLeft + HudStyle.Margin;
        if (UltimateArt.Instance != null && UltimateArt.Instance.ButtonVisible) leftLimit = Mathf.Max(leftLimit, UltimateArt.ButtonRect().xMax / k + HudStyle.Gap);
        // 縦画面の「上下2段」: 下の段は地面が画面の下の方にあり、右下だとキャラと重なり続ける → 下の段の上(空の所)の右へ
        float topAnchor = -1f;
        if (FoldView.Active && FoldView.Instance != null)
        {
            topAnchor = Screen.height * (1f - FoldView.Instance.bottomFrac) / k + HudStyle.Gap + 3f;
            right = Screen.width / k - VSafeRight - HudStyle.Margin;
            leftLimit = VSafeLeft + HudStyle.Margin;
        }
        // 縦画面のボスの HP の欄は下の段(一時停止の左)に出る → その上へ
        else if (HudStacked && BossHudPanel.LastRows > 0 && BossHudPanel.LastRect.width > 0f)
            bottom = Mathf.Min(bottom, BossHudPanel.LastRect.yMin / k - HudStyle.Gap);
        float maxW = Mathf.Max(120f, right - leftLimit);

        // 大きさ: 入らなければ文字を縮める(最小 0.8 倍)。それでも入らない時は、左の列(入力)の長い文を 2 行に折り返す(縦の狭い画面・長い言語)。
        //  右から左の言語(字形の処理を済ませた文)は折り返すと行の順が崩れるので折り返さず、0.6 倍まで縮める
        bool rtl = Loc.IsRtl;
        float minF = rtl ? 0.6f : 0.8f;
        float f = 1f, w = 0f, h = 0f, inW = 0f, effW = 0f;
        hintInSt.wordWrap = false;
        for (int pass = 0; pass < 3; pass++)
        {
            hintInSt.fontSize = Mathf.Max(8, Mathf.RoundToInt(HintInSize * f));
            hintEffSt.fontSize = Mathf.Max(8, Mathf.RoundToInt(HintEffSize * f));
            inW = 0f; effW = 0f;
            foreach (var r in hintRows)
            {
                inW = Mathf.Max(inW, hintInSt.CalcSize(new GUIContent(r.inp)).x);
                effW = Mathf.Max(effW, hintEffSt.CalcSize(new GUIContent(r.eff)).x);
            }
            w = HintPadX * 2f * f + inW + HintColGap * f + effW;
            if (w <= maxW || f <= minF) break;
            f = Mathf.Max(minF, f * maxW / w);
        }
        bool wrap = w > maxW && !rtl;
        if (wrap)
        {
            inW = Mathf.Max(40f * f, maxW - HintPadX * 2f * f - HintColGap * f - effW);
            hintInSt.wordWrap = true;
            w = maxW;
        }
        hintRowHs.Clear();
        h = HintPadY * 2f * f;
        foreach (var r in hintRows)
        {
            float rh = HintRowH * f;
            if (wrap) rh = Mathf.Max(rh, hintInSt.CalcHeight(new GUIContent(r.inp), inW) + 2f * f);
            hintRowHs.Add(rh); h += rh;
        }
        LastControlHintWrapped = wrap;
        w = Mathf.Min(w, maxW);
        Rect box = new Rect(right - w, topAnchor >= 0f ? topAnchor : bottom - h, w, h);
        LastControlHintFont = HintEffSize * f;

        // キャラ・敵・吹き出しと重なったら薄くする(0.2 秒ごとに調べる)
        Rect real = new Rect(box.x * k, box.y * k, box.width * k, box.height * k);
        if (Time.unscaledTime >= hintScanAt) { hintScanAt = Time.unscaledTime + 0.2f; hintOverlap = HintOverlapsSomething(real, pc); }
        float target = hintOverlap ? 0.22f : 1f;
        hintAlpha = Mathf.MoveTowards(hintAlpha, target, Time.unscaledDeltaTime / 0.2f);
        LastControlHintRect = real;
        LastControlHintAlpha = hintAlpha;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // 確認用(開発版だけ): マルチでは 5 秒ごとに、参加者の表示・WORLD EFFECT の行と重なっていないかをログへ
        if (NetMatch.Active && Time.unscaledTime >= hintMpLogAt)
        {
            hintMpLogAt = Time.unscaledTime + 5f;
            Rect party = NetMatch.LastPartyHudRect, world = NetMatch.LastWorldLineRect;
            bool bad = (party.width > 0f && party.Overlaps(real)) || (world.width > 0f && world.Overlaps(real));
            Debug.Log($"[HINTMP] rect={real} party={party} world={world} overlap={(bad ? "YES" : "no")} alpha={hintAlpha:F2} rows={hintRows.Count} screen={Screen.width}x{Screen.height}");
        }
#endif

        // 色は前の HUD の描画の残りに頼らない(白・透明度は自分の値だけ)
        Color keep = GUI.color, keepC = GUI.contentColor, keepB = GUI.backgroundColor;
        GUI.color = new Color(1f, 1f, 1f, hintAlpha); GUI.contentColor = Color.white; GUI.backgroundColor = Color.white;
        HudStyle.Panel(box, 0.5f);
        float x0 = box.x + HintPadX * f, y = box.y + HintPadY * f;
        float colIn = inW, colEff = w - HintPadX * 2f * f - inW - HintColGap * f;
        for (int i = 0; i < hintRows.Count; i++)
        {
            var r = hintRows[i]; float rowH = hintRowHs[i];
            Rect ri, re;
            if (!rtl) { ri = new Rect(x0, y, colIn, rowH); re = new Rect(x0 + colIn + HintColGap * f, y, colEff, rowH); }
            else { re = new Rect(x0, y, colEff, rowH); ri = new Rect(x0 + colEff + HintColGap * f, y, colIn, rowH); }
            hintInSt.alignment = rtl ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            hintEffSt.alignment = rtl ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            HintText(ri, r.inp, hintInSt, HudStyle.Label);
            HintText(re, r.eff, hintEffSt, HudStyle.Value);
            y += rowH;
        }
        GUI.color = keep; GUI.contentColor = keepC; GUI.backgroundColor = keepB;
        EndHud();
    }

    // 影付きの文字。文はもう訳して字形の処理を済ませてある(Loc.Auto を通さない = 2回処理しない)
    static void HintText(Rect r, string s, GUIStyle st, Color c)
    {
        float a = GUI.color.a;
        st.normal.textColor = new Color(0f, 0f, 0f, 0.8f * c.a);
        GUI.Label(new Rect(r.x + 1f, r.y + 1.2f, r.width, r.height), s, st);
        st.normal.textColor = new Color(c.r, c.g, c.b, c.a);
        GUI.Label(r, s, st);
    }

    // 重なりの確認: 自分のキャラ / 画面に見えている敵 / マルチのクイックチャットの吹き出し
    bool HintOverlapsSomething(Rect real, PlayerController pc)
    {
        Rect probe = new Rect(real.x - 4f, real.y - 4f, real.width + 8f, real.height + 8f);
        var cam = Camera.main;
        if (cam != null)
        {
            if (pc.HintScreenRect(cam, out Rect pr) && pr.Overlaps(probe)) return true;
            foreach (var e in FindObjectsByType<EnemyController>(FindObjectsSortMode.None))
            {
                if (e == null || !e.isActiveAndEnabled) continue;
                var sr = e.GetComponentInChildren<SpriteRenderer>();
                if (sr == null || !sr.enabled) continue;
                if (PlayerController.WorldBoundsToGui(cam, sr.bounds, out Rect er) && er.Overlaps(probe)) return true;
            }
        }
        if (QuickChat.LastBubbleArea.width > 0f && QuickChat.LastBubbleArea.Overlaps(probe)) return true;
        return false;
    }

    // ---------------------------------------------------------------- 行の中身
    void BuildHintRows(PlayerController pc)
    {
        var dev = GameInput.LastDevice;
        bool esc = EscapeAvailable && !(NetMatch.Active && !NetMatch.IsLocalAlive);
        string sig = Loc.Version + "|" + Loc.Current + "|" + dev + "|" + InputBindings.Rebindable + "|" + pc.HintIsMage + "|" + pc.HintHasDoubleJump + "|" + pc.HintDownKind + "|" + esc;
        if (sig == hintSig && Time.unscaledTime < hintRebuildAt) return; // キー設定の変更も拾うよう、変わらなくても 1 秒ごとに作り直す
        hintSig = sig; hintRebuildAt = Time.unscaledTime + 1f;
        hintRows.Clear();

        string up = HintKey(GameAction.Jump, dev), down = HintKey(GameAction.AttackDown, dev);
        string fwd = HintKey(GameAction.AttackForward, dev), back = HintKey(GameAction.AttackBack, dev);
        string T(string key) => LocControlHint.T(key);

        string lr = fwd != null && back != null ? fwd + " / " + back : fwd ?? back ?? T(LocControlHint.InFlickLR);
        hintRows.Add((lr, T(LocControlHint.Attack)));
        if (pc.HintIsMage)
        {
            hintRows.Add((up ?? T(LocControlHint.InUp), T(LocControlHint.MageUp)));
            hintRows.Add((down ?? T(LocControlHint.InDown), T(LocControlHint.MageDown)));
        }
        else
        {
            hintRows.Add((up ?? T(LocControlHint.InUp), T(LocControlHint.Jump)));
            if (pc.HintHasDoubleJump) hintRows.Add((LocControlHint.Format(LocControlHint.InAgain, up ?? LocControlHint.Plain(LocControlHint.InUp)), T(LocControlHint.DoubleJump)));
            string airDown = LocControlHint.Format(LocControlHint.InAir, down ?? LocControlHint.Plain(LocControlHint.InDown));
            switch (pc.HintDownKind)
            {
                case PlayerController.HintDown.AirDive: hintRows.Add((airDown, T(LocControlHint.Dive))); break;
                case PlayerController.HintDown.AirDownAttack: hintRows.Add((airDown, T(LocControlHint.DownAttack))); break;
                case PlayerController.HintDown.DownAttack: hintRows.Add((down ?? T(LocControlHint.InDown), T(LocControlHint.DownAttack))); break;
                case PlayerController.HintDown.Barrier: hintRows.Add((down ?? T(LocControlHint.InDown), T(LocControlHint.Barrier))); break;
            }
        }
        if (esc) hintRows.Add((HintHoldText(dev), T(LocControlHint.Escape)));
        var sb = new System.Text.StringBuilder();
        foreach (var r in hintRows) sb.Append(r.inp).Append(" | ").Append(r.eff).Append('\n');
        LastControlHintText = sb.ToString();
    }

    // キー/ボタンの名前(英字と記号だけ = 訳さない)。指の操作の時は null(フリックの文を出す)。
    //  PC はキー設定の今の割り当て(TutorialRun.Key と同じ考え方)。キー設定の無い環境の Bluetooth のキーボード/パッドは初期の割り当て
    static string HintKey(GameAction a, InputDeviceKind dev)
    {
        if (dev == InputDeviceKind.Touch) return null;
        if (InputBindings.Rebindable) return a == GameAction.Jump ? InputBindings.HintForUp(dev) : InputBindings.HintFor(a, dev);
        if (dev == InputDeviceKind.Keyboard)
        {
            switch (a)
            {
                case GameAction.AttackForward: return "[→] [D] [Z]";
                case GameAction.AttackBack: return "[←] [A] [X]";
                case GameAction.Jump: return "[↑] [W] [SPACE]";
                case GameAction.AttackDown: return "[↓] [S]";
            }
        }
        if (dev == InputDeviceKind.Gamepad)
        {
            switch (a)
            {
                case GameAction.AttackForward: return "[X]";
                case GameAction.AttackBack: return "[Y]";
                case GameAction.Jump: return "[A]";
                case GameAction.AttackDown: return "[B]";
            }
        }
        return null;
    }

    // 帰還の長押しの入力(FirstRunGuide.HoldIn と同じ分け方。既存の訳を使う)
    static string HintHoldText(InputDeviceKind dev)
    {
        if (InputBindings.Rebindable)
        {
            if (dev == InputDeviceKind.Mouse) return LocControlHint.T(LocControlHint.HoldMouse);
            string h = dev == InputDeviceKind.Keyboard || dev == InputDeviceKind.Gamepad ? InputBindings.HintFor(GameAction.Hold, dev) : null;
            if (h != null) return LocControlHint.Format(LocControlHint.HoldFmt, h);
        }
        switch (dev)
        {
            case InputDeviceKind.Keyboard: return LocControlHint.T(LocControlHint.HoldKeysOld);
            case InputDeviceKind.Gamepad: return LocControlHint.T(LocControlHint.HoldPadOld);
            default: return LocControlHint.T(LocControlHint.HoldTouch);
        }
    }
}
