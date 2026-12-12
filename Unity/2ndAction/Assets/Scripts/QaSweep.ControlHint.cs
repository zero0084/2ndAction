#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;

// 走行中の操作ヒントの確認(2026-12-12 初回アップデート 469): -qaHint <dir> [-htPhase main|restart|fit|views] [-htLangs ja,en,...] [-htShotLangs ja,en]
//  専用の保存(-fileSave、新しいデータ)で動かすこと。
//  main   : A 初期は ON(保存の値が無い)・ラン中に出る / B HUD・安全な範囲 / C 板の上のタップ・フリック・長押しが効く(表示だけ)/ D 隠す画面
//           (一時停止・設定・カード選択・RESULT)/ E 帰還の行は帰還できる時だけ / F キャラごとの行(実際の操作と同じ)/ G キーボード・パッドの名前 /
//           H 高速 / I ボス戦 / J 設定で OFF → すぐ消える・保存
//  restart: 同じ保存で起動し直す → OFF のまま出ない → ON に戻すと出る
//  fit    : 言語ごとに一番長い組み合わせ(剣士 + 帰還の行、指 / キーボード / パッド / マウス)で、板が画面に入るか・文字が小さすぎないか・HUD と重ならないか(hint_fit.tsv)
//  views  : 縦画面の3つの見せ方(横から/上下2段/斜め上)で走って、キャラと重なって薄くなった時間の割合
public partial class QaSweep
{
    readonly StringBuilder htFit = new StringBuilder();
    int htOk;
    void H(bool ok, string what) { if (ok) { htOk++; L("[OK] " + what); } else Check(false, what); }
    string HtOrient => Screen.width > Screen.height ? "land" : "port";
    static string HtText => GameManager.LastControlHintText ?? "";
    static bool HtShown => GameManager.LastControlHintRect.width > 0f && Time.frameCount - GameManager.LastControlHintFrame <= 2;

    IEnumerator ControlHintMode()
    {
        float w = 0f;
        while (GameManager.Instance == null && w < 10f) { yield return null; w += Time.unscaledDeltaTime; }
        gm = GameManager.Instance;
        NoticeQueue.QaAutoAcknowledge = true;
        string phase = Arg("-htPhase", "main");
        L($"control hint test phase={phase} screen={Screen.width}x{Screen.height} lang={Loc.Current} rebindable={InputBindings.Rebindable}");
        if (phase == "restart") { yield return HintRestart(); yield break; }
        if (phase == "fit") { yield return HintFit(); yield break; }
        if (phase == "views") { yield return HintViews(); yield break; }
        yield return HintMain();
    }

    IEnumerator HtWaitShown(float t = 6f, bool opaque = true) { float w = 0f; while (!(HtShown && (!opaque || GameManager.LastControlHintAlpha > 0.95f)) && w < t) { yield return null; w += Time.unscaledDeltaTime; } }
    IEnumerator HtHiddenCheck(string what, string reason)
    {
        yield return GdFrames(3);
        bool notDrawn = Time.frameCount - GameManager.LastControlHintFrame > 2; // RESULT などは HUD ごと描かない
        H(!HtShown && (GameManager.LastControlHintHidden == reason || (reason == "result" && notDrawn)), $"{what}: the hint is hidden (reason '{GameManager.LastControlHintHidden}', expected '{reason}')");
    }

    // HUD の各部(実際の画素)と重なっていないか・安全な範囲の中か
    List<(string name, Rect r)> HtHudRects()
    {
        var list = new List<(string, Rect)>();
        foreach (var m in new[] { "GetRunPanelRect", "GetLvChipRect", "GetHpRectV2", "GetPauseButtonRect" })
        {
            var mi = typeof(GameManager).GetMethod(m, NP);
            if (mi != null) list.Add((m, (Rect)mi.Invoke(gm, null)));
        }
        if (RunBuildHud.Instance != null && RunBuildHud.Instance.IsVisible) list.Add(("RunBuildHud", RunBuildHud.Instance.LastGridRect));
        if (UltimateArt.Instance != null && UltimateArt.Instance.ButtonVisible) list.Add(("Ultimate", UltimateArt.ButtonRect()));
        if (BossHudPanel.LastRows > 0 && BossHudPanel.LastRect.width > 0f) list.Add(("BossHud", BossHudPanel.LastRect));
        if (NetMatch.Active)
        {
            if (NetMatch.LastPartyHudRect.width > 0f) list.Add(("Party", NetMatch.LastPartyHudRect));
            if (NetMatch.LastWorldLineRect.width > 0f) list.Add(("World", NetMatch.LastWorldLineRect));
        }
        return list;
    }
    string HtLayoutProblems()
    {
        Rect h = GameManager.LastControlHintRect;
        if (h.width <= 0f) return "not shown";
        var sb = new StringBuilder();
        Rect sa = StableSafeArea.Rect; var safe = new Rect(sa.x, Screen.height - sa.yMax, sa.width, sa.height);
        if (h.xMin < safe.xMin - 0.5f || h.xMax > safe.xMax + 0.5f || h.yMin < safe.yMin - 0.5f || h.yMax > safe.yMax + 0.5f) sb.Append($"outside safe {safe}; ");
        foreach (var (n, r) in HtHudRects()) if (r.width > 0f && r.Overlaps(h)) sb.Append($"overlaps {n} {r}; ");
        return sb.ToString();
    }

    IEnumerator HintMain()
    {
        // A 初期は ON(新しい保存には値が無い)
        H(!SaveStore.HasKey(GameSettings.ControlHintsKey) && GameSettings.ControlHints, $"A: no saved value and the setting is ON by default (has key {SaveStore.HasKey(GameSettings.ControlHintsKey)})");
        yield return BeginRun("swordsman", "wasteland_road");
        SetGod(true);
        yield return HtWaitShown();
        H(HtShown, $"A: the hint shows during a normal run (rect {GameManager.LastControlHintRect}, alpha {GameManager.LastControlHintAlpha:F2}, hidden '{GameManager.LastControlHintHidden}')");
        L("[hint] rows:\n" + HtText);
        H(HtText.Contains("左右にフリック | 攻撃") && HtText.Contains("上へフリック | ジャンプ") && HtText.Contains("上へフリック(空中で再度) | 二段ジャンプ") && HtText.Contains("下へフリック(空中) | 急降下攻撃"),
            "A: swordsman rows = flick L/R attack, up jump, again up double jump, down in air dive attack");
        H(!HtText.Contains("帰還"), $"E: no return row before the return is available (EscapeAvailable={gm.EscapeAvailable})");
        Shot($"{HtOrient}_A_swordsman");
        yield return GdFrames(3);

        // B HUD と重ならない
        string prob = HtLayoutProblems();
        H(prob.Length == 0, $"B: inside the safe area and not over the HUD ({(prob.Length == 0 ? "ok" : prob)}) hint {GameManager.LastControlHintRect}");
        // 時間が経ってカードが増えても(自動で選ぶ)重ならない
        float t0 = Time.unscaledTime; int bad = 0, samples = 0;
        while (Time.unscaledTime - t0 < 25f)
        {
            yield return new WaitForSecondsRealtime(0.5f);
            if (!HtShown) continue;
            samples++;
            string p = HtLayoutProblems();
            if (p.Length > 0) { bad++; if (bad <= 3) L("[hint] layout problem: " + p); }
        }
        H(samples > 10 && bad == 0, $"B: 25s of running with level-ups: {bad}/{samples} samples overlapped the HUD");
        Shot($"{HtOrient}_B_after25s");
        yield return GdFrames(3);

        // C 板の上の指: タップ(前攻撃)・上フリック(ジャンプ)・長押しの判定はそのまま
        yield return WaitGrounded();
        Rect hr = GameManager.LastControlHintRect;
        Vector2 c = new Vector2(hr.center.x, Screen.height - hr.center.y); // 画面の座標(下が原点)
        int taps0 = PlayerController.TapAttacks;
        PlayerController.DebugPointer.active = true; PlayerController.DebugPointer.mouse = false;
        PlayerController.DebugPointer.pos = c; PlayerController.DebugPointer.down = true; yield return null; yield return null;
        PlayerController.DebugPointer.down = false; yield return null; yield return null;
        H(PlayerController.TapAttacks == taps0 + 1, $"C: a tap on the hint is a normal tap attack (taps {taps0} -> {PlayerController.TapAttacks}, reject '{PlayerController.LastTapReject}')");
        yield return new WaitForSecondsRealtime(0.6f);
        yield return WaitGrounded();
        float y0 = pc.transform.position.y;
        var fates = new List<string>();
        PlayerController.QaFlickFate = (id, d, f) => fates.Add(d + ":" + f);
        PlayerController.DebugPointer.pos = c; PlayerController.DebugPointer.down = true; yield return null;
        for (int i = 1; i <= 6; i++) { PlayerController.DebugPointer.pos = c + new Vector2(0f, i * Screen.height * 0.03f); yield return null; }
        PlayerController.DebugPointer.down = false; yield return null;
        float peak = y0; float tw = 0f; while (tw < 0.8f) { peak = Mathf.Max(peak, pc.transform.position.y); yield return null; tw += Time.deltaTime; }
        PlayerController.QaFlickFate = null;
        bool upTaken = fates.Exists(x => x.StartsWith("Up:"));
        H(upTaken, $"C: an up-flick that starts on the hint reaches the player as an up-flick (fates {string.Join(",", fates)}, rise {peak - y0:F2}, grounded {pc.IsGrounded})");
        PlayerController.DebugPointer.active = false;
        H(!UiInputGate.Blocked, "C: the hint does not block input");

        // D 隠す画面
        SetPrivate(gm, "showPauseMenu", true);
        yield return HtHiddenCheck("D pause menu", "menu");
        Shot($"{HtOrient}_D_pause");
        yield return GdFrames(3);
        SetPrivate(gm, "showPauseMenu", false);
        yield return HtWaitShown();
        H(HtShown, "D: shows again after closing the pause menu");
        SettingsPanel.OpenStatic();
        yield return HtHiddenCheck("D settings", "menu");
        SettingsPanel.CloseStatic();
        yield return HtWaitShown();
        autoPickHold = true;
        gm.TriggerBossRewardChoice();
        float lw = 0f; while (!gm.IsRewardSequenceWaitingForSelection && lw < 6f) { yield return null; lw += Time.unscaledDeltaTime; }
        yield return HtHiddenCheck("D card choice", "menu");
        Shot($"{HtOrient}_D_cards");
        yield return GdFrames(3);
        autoPickHold = false;
        lw = 0f; while ((gm.LevelUpPending || gm.IsRewardSequenceRunning) && lw < 8f) { yield return null; lw += Time.unscaledDeltaTime; }
        yield return HtWaitShown();
        H(HtShown, "D: shows again after the card choice");

        // E 帰還できる時だけ帰還の行
        GameManager.BlockExpGain = true; // E・G の間は自然なレベルアップの選択を出さない(隠れるのは D で確かめ済み)
        SetPrivate(gm, "escapeUnlocked", true);
        yield return new WaitForSecondsRealtime(1.3f);
        yield return HtWaitShown(12f); // 自然なレベルアップの選択が開いている時は閉じる(自動で選ぶ)まで待つ
        yield return new WaitForSecondsRealtime(1.1f);
        H(gm.EscapeAvailable && HtText.Contains("画面を3秒長押し | 帰還"), $"E: the return row shows once the return is available (EscapeAvailable={gm.EscapeAvailable})");
        string pe = HtLayoutProblems();
        H(pe.Length == 0, $"E: 5 rows still fit beside the HUD ({(pe.Length == 0 ? "ok" : pe)})");
        Shot($"{HtOrient}_E_return");
        yield return GdFrames(3);
        // 長押し(帰還の溜め)は指の状態を直接読む(Input)。板は HUD のボタンの扱いにもならない(タップ/長押しの判定から外れない)
        H(!GameManager.PointerOnRunHudButton(c), "E: the hint is not treated as a HUD button (taps/long presses on it count)");

        // G キーボード / パッド / マウスの名前
        foreach (var dev in new[] { InputDeviceKind.Keyboard, InputDeviceKind.Gamepad, InputDeviceKind.Mouse, InputDeviceKind.Touch })
        {
            GameInput.DebugMarkDevice(dev);
            yield return new WaitForSecondsRealtime(1.2f);
            yield return HtWaitShown(5f);
            L($"[hint] {dev} rows (hidden '{GameManager.LastControlHintHidden}', {gm.MaxDistance:F0} m):\n" + HtText);
            bool ok = dev == InputDeviceKind.Touch ? HtText.Contains("フリック") && !HtText.Contains("[")
                : dev == InputDeviceKind.Mouse ? HtText.Contains("マウスの左ボタンを3秒長押し")
                : HtText.Contains("[") && !HtText.Contains("左右にフリック") && HtText.Contains("3秒長押し");
            H(ok, $"G: {dev}: the left column follows the device and key settings (device now {GameInput.LastDevice})");
            string pg = HtLayoutProblems();
            H(pg.Length == 0, $"G: {dev}: fits beside the HUD ({(pg.Length == 0 ? "ok" : pg)}, font {GameManager.LastControlHintFont:F1})");
            Shot($"{HtOrient}_G_{dev}");
            yield return GdFrames(3);
        }

        GameManager.BlockExpGain = false;
        // H 高速
        // (途中でボスの登場の演出などに入った時は、その間は隠すのが正しい → 理由ごとに数える)
        float hs = Time.unscaledTime; int hsShown = 0, hsN = 0; var why = new Dictionary<string, int>();
        while (Time.unscaledTime - hs < 6f)
        {
            SetKmh(320f); yield return null; hsN++;
            if (HtShown) hsShown++;
            else { string r = GameManager.LastControlHintHidden ?? ""; why[r] = why.TryGetValue(r, out int q) ? q + 1 : 1; }
        }
        int unexpected = 0; foreach (var kv in why) if (kv.Key != "boss presentation" && kv.Key != "menu") unexpected += kv.Value;
        string whyS = string.Join(",", System.Linq.Enumerable.Select(why, kv => $"{(kv.Key == "" ? "drawn-but-zero" : kv.Key)}={kv.Value}"));
        H(hsShown > 0 && unexpected <= 3, $"H: shown while running at high speed ({hsShown}/{hsN} frames, hidden: {whyS}, {GameManager.SpeedKmh(pc.CurrentAutoRunSpeed):F0} km/h, {gm.MaxDistance:F0} m)");
        Shot($"{HtOrient}_H_fast");
        yield return GdFrames(3);

        // I ボス戦(1,000m): 登場の演出の間は隠す → 戦闘中は出る・ボスの欄と重ならない
        gm.DebugWarpToDistance(700f);
        var bm = BossManager.Instance;
        float bw = 0f; bool sawPresentHidden = false;
        while (!(bm != null && bm.IsBossPhase && !gm.IsBossPresentationActivePublic) && bw < 40f)
        {
            SetKmh(60f);
            if (gm.IsBossPresentationActivePublic && GameManager.LastControlHintHidden == "boss presentation") sawPresentHidden = true;
            yield return null; bw += Time.unscaledDeltaTime;
        }
        H(bm != null && bm.IsBossPhase, $"I: reached the boss fight ({bw:F1}s)");
        H(sawPresentHidden, "I: hidden during the boss presentation");
        yield return HtWaitShown();
        float bb = 0f; while (BossHudPanel.LastRows == 0 && bb < 8f) { SetKmh(60f); yield return null; bb += Time.unscaledDeltaTime; } // ボスの HP の欄が出るまで
        yield return new WaitForSecondsRealtime(0.5f);
        L($"[hint] boss HP rows {BossHudPanel.LastRows} rect {BossHudPanel.LastRect} hint {GameManager.LastControlHintRect} stacked {GameManager.HudStacked}");
        H(HtShown, "I: shown during the boss fight");
        string pb = HtLayoutProblems();
        H(pb.Length == 0, $"I: not over the boss HUD ({(pb.Length == 0 ? "ok" : pb)})");
        Shot($"{HtOrient}_I_boss");
        yield return GdFrames(3);
        yield return new WaitForSecondsRealtime(2f);
        Shot($"{HtOrient}_I_boss2");
        yield return GdFrames(3);

        // J 設定で OFF → すぐ消える・保存(このまま restart の段で起動し直す)
        GameSettings.SetControlHints(false);
        yield return HtHiddenCheck("J setting OFF", "setting off");
        H(SaveStore.GetInt(GameSettings.ControlHintsKey, -1) == 0, $"J: OFF is saved ({GameSettings.ControlHintsKey}={SaveStore.GetInt(GameSettings.ControlHintsKey, -1)})");
        Shot($"{HtOrient}_J_off");
        yield return GdFrames(3);
        SetGod(false);
        yield return EndRun();

        // F キャラごとの行
        yield return HintChars();

        // K RESULT
        GameSettings.SetControlHints(false); // restart の段のために OFF で終える(K は OFF でも理由が先に出る物だけ)
        L($"control hint main: {htOk} checks OK");
    }

    IEnumerator HintChars()
    {
        GameSettings.SetControlHints(true);
        bool unlock0 = UnlockRules.DevUnlockAll;
        UnlockRules.DevUnlockAll = true; // 試験だけ: 全部のキャラを選べるように(保存はしない)
        var expect = new (string ch, string[] has, string[] not)[]
        {
            ("swordsman", new[] { "上へフリック | ジャンプ", "二段ジャンプ", "下へフリック(空中) | 急降下攻撃" }, new[] { "高度", "結界" }),
            ("dual_blade", new[] { "二段ジャンプ", "下へフリック(空中) | 急降下攻撃" }, new[] { "高度" }),
            ("noble_lady", new[] { "二段ジャンプ", "下へフリック(空中) | 急降下攻撃" }, new[] { "高度" }),
            ("gunslinger", new[] { "二段ジャンプ", "下へフリック(空中) | 下攻撃" }, new[] { "急降下" }),
            ("archer", new[] { "二段ジャンプ", "下へフリック(空中) | 下攻撃" }, new[] { "急降下" }),
            ("dragon_lancer", new[] { "二段ジャンプ", "\n下へフリック | 下攻撃" }, new[] { "急降下", "(空中)" }),
            ("dragonkin", new[] { "二段ジャンプ", "\n下へフリック | 下攻撃" }, new[] { "急降下", "(空中)" }),
            ("miko", new[] { "二段ジャンプ", "\n下へフリック | 結界を張る" }, new[] { "急降下" }),
            ("mage", new[] { "上へフリック | 高度を上げる", "下へフリック | 高度を下げる" }, new[] { "ジャンプ", "急降下" }),
            ("fighter", new[] { "二段ジャンプ", "下へフリック(空中) | 急降下攻撃" }, new[] { "高度" }),
            ("ninja", new[] { "二段ジャンプ", "下へフリック(空中) | 急降下攻撃" }, new[] { "高度" }),
            ("vampire", new[] { "二段ジャンプ", "下へフリック(空中) | 急降下攻撃" }, new[] { "高度" }),
            ("luka", new[] { "二段ジャンプ", "下へフリック(空中) | 急降下攻撃" }, new[] { "高度" }),
            ("pentatuttulu", new[] { "二段ジャンプ", "下へフリック(空中) | 急降下攻撃" }, new[] { "高度" }),
        };
        foreach (var (ch, has, not) in expect)
        {
            yield return BeginRun(ch, "wasteland_road");
            SetGod(true);
            yield return HtWaitShown();
            GameInput.DebugMarkDevice(InputDeviceKind.Touch); // 机の上のマウスが動くと PC の表示に変わる → 指の表示に戻してから比べる
            yield return new WaitForSecondsRealtime(1.2f);
            if (GameInput.LastDevice != InputDeviceKind.Touch) { GameInput.DebugMarkDevice(InputDeviceKind.Touch); yield return new WaitForSecondsRealtime(1.2f); }
            string t = "\n" + HtText;
            // 指の時は文そのもの。キーボード/パッド/マウス(机の上の本物のマウスで変わることがある)の時は、左の「〜フリック」をキーの名前に置き換えた形で比べる
            bool touchNow = GameInput.LastDevice == InputDeviceKind.Touch;
            System.Predicate<string> hasRow = want =>
            {
                if (touchNow) return t.Contains(want);
                string re = System.Text.RegularExpressions.Regex.Escape(want).Replace("上へフリック", @"\[[^\n|]+?").Replace("下へフリック", @"\[[^\n|]+?");
                return System.Text.RegularExpressions.Regex.IsMatch(t, re);
            };
            bool ok = HtShown && System.Array.TrueForAll(has, hasRow) && !System.Array.Exists(not, s => t.Contains(s));
            H(ok, $"F: {ch} ({pc.Kit}, jumps {pc.maxJumps}, down {pc.HintDownKind}) rows match its moves:{t.Replace("\n", " / ")}");
            string p = HtLayoutProblems();
            H(p.Length == 0, $"F: {ch}: fits beside the HUD ({(p.Length == 0 ? "ok" : p)})");
            Shot($"{HtOrient}_F_{ch}");
            yield return GdFrames(3); // 撮影はフレームの終わり → すぐにランを閉じると閉じた後の画面が写る
            // 実際の動き: 下フリックの行がある時は、空中で下を入れて技が出るか(急降下 = 下へ動く / それ以外は攻撃中になる)
            if (pc.HintDownKind == PlayerController.HintDown.AirDive)
            {
                yield return WaitGrounded();
                yield return Flick(PlayerController.FlickDirection.Up);
                yield return new WaitForSeconds(0.22f);
                yield return Flick(PlayerController.FlickDirection.Down);
                float v0 = pc.transform.position.y; yield return new WaitForSeconds(0.12f);
                H(pc.transform.position.y < v0 - 0.05f || pc.IsGrounded, $"F: {ch}: down in midair really dives ({v0:F2} -> {pc.transform.position.y:F2})");
            }
            SetGod(false);
            yield return EndRun();
        }
        UnlockRules.DevUnlockAll = unlock0;
    }

    IEnumerator HintRestart()
    {
        H(SaveStore.HasKey(GameSettings.ControlHintsKey) && !GameSettings.ControlHints, $"restart: OFF is kept after restarting ({GameSettings.ControlHintsKey}={SaveStore.GetInt(GameSettings.ControlHintsKey, -1)})");
        yield return BeginRun("swordsman", "wasteland_road");
        SetGod(true);
        yield return new WaitForSecondsRealtime(3f);
        H(!HtShown && GameManager.LastControlHintHidden == "setting off", $"restart: not shown during the run (reason '{GameManager.LastControlHintHidden}')");
        Shot($"{HtOrient}_restart_off");
        yield return GdFrames(3);
        GameSettings.SetControlHints(true);
        yield return HtWaitShown();
        H(HtShown && SaveStore.GetInt(GameSettings.ControlHintsKey, -1) == 1, "restart: turning it ON again shows it at once and saves 1");
        Shot($"{HtOrient}_restart_on");
        yield return GdFrames(3);
        // RESULT では隠す
        SetGod(false); stopKeepAlive = true; // 無敵と HP の補充を止めてから倒れる(RESULT へ)
        float w = 0f; while (!gm.IsGameOver && w < 12f) { gm.ReapPlayer("qa hint result"); yield return new WaitForSecondsRealtime(0.3f); w += 0.3f; }
        H(gm.IsGameOver, $"K: reached RESULT ({w:F1}s)");
        yield return new WaitForSecondsRealtime(1.5f);
        yield return HtHiddenCheck("K RESULT", "result");
        Shot($"{HtOrient}_K_result");
        yield return GdFrames(3);
        SetGod(false);
        yield return EndRun();
    }

    // 言語ごと: 剣士 + 帰還の行(5 行)を、指 / キーボード / パッド / マウスで
    IEnumerator HintFit()
    {
        GameSettings.SetControlHints(true);
        string langs = Arg("-htLangs", "");
        var codes = new List<string>();
        if (langs.Length > 0) codes.AddRange(langs.Split(','));
        else foreach (var l in Loc.Languages) codes.Add(l.code);
        var shotLangs = new HashSet<string>(Arg("-htShotLangs", "ja,en,ar,my,de").Split(','));
        yield return BeginRun("swordsman", "wasteland_road");
        SetGod(true);
        GameManager.BlockExpGain = true; // カード選択を出さない(同じ HUD で比べる)
        PlayerController.DebugSpeedScale = 0.02f; // ほぼ止まって走る(ボスの距離に着かない。全部の言語を同じ画面で比べる)
        SetPrivate(gm, "escapeUnlocked", true);
        yield return HtWaitShown();
        htFit.AppendLine("lang\torient\tdevice\trows\tfont\trect\tproblems");
        foreach (string code in codes)
        {
            Loc.Set(code, false);
            foreach (var dev in new[] { InputDeviceKind.Touch, InputDeviceKind.Keyboard, InputDeviceKind.Gamepad, InputDeviceKind.Mouse })
            {
                GameInput.DebugMarkDevice(dev);
                yield return new WaitForSecondsRealtime(1.15f); // 行は 1 秒ごとに作り直す
                for (int tries = 0; tries < 3 && GameInput.LastDevice != dev; tries++) { GameInput.DebugMarkDevice(dev); yield return new WaitForSecondsRealtime(0.4f); } // 机の上のマウス/キーで変わった時
                yield return HtWaitShown(10f, false); // 出ているか(キャラと重なって薄い時も「出ている」。大きさ・位置だけを見る)
                int rows = HtText.Split('\n').Length - 1;
                string p = HtLayoutProblems();
                float font = GameManager.LastControlHintFont;
                bool small = font < 10f; // 14 → 0.7 倍未満は小さすぎ
                bool jp = code != "ja" && System.Text.RegularExpressions.Regex.IsMatch(HtText, "[぀-ヿ]");
                htFit.AppendLine($"{code}\t{HtOrient}\t{dev}{(GameInput.LastDevice != dev ? "->" + GameInput.LastDevice : "")}\t{rows}\t{font:F1}{(GameManager.LastControlHintWrapped ? " wrap" : "")}\t{GameManager.LastControlHintRect}\t{(p.Length == 0 ? "-" : p)}{(small ? " SMALL" : "")}{(jp ? " JAPANESE-LEFT" : "")}");
                if (!HtShown || rows != 5 || p.Length > 0) { failures++; L($"[FAIL] fit {code} {HtOrient} {dev}: shown={HtShown} rows={rows} {p}"); }
                else htOk++;
                if (small) { warnings++; L($"[WARN] small font {code} {HtOrient} {dev}: {font:F1}"); }
                if (jp) { warnings++; L($"[WARN] japanese left {code} {dev}: {HtText.Replace("\n", " / ")}"); }
                if (GameInput.LastDevice != dev) { warnings++; L($"[WARN] device changed during the check {code} {dev} -> {GameInput.LastDevice}"); }
                if (shotLangs.Contains(code) && (dev == InputDeviceKind.Touch || dev == InputDeviceKind.Keyboard)) { Shot($"{code}_{HtOrient}_{dev}"); yield return GdFrames(3); }
            }
        }
        System.IO.File.WriteAllText(System.IO.Path.Combine(outDir, "hint_fit.tsv"), htFit.ToString());
        GameInput.DebugMarkDevice(InputDeviceKind.Touch);
        Loc.Set("ja", false);
        GameManager.BlockExpGain = false;
        SetGod(false);
        L($"control hint fit: {htOk} OK");
        yield return EndRun();
    }

    // 縦画面の3つの見せ方: 走っている間にキャラ/敵と重なって薄くなった割合(重なりは隠さず薄くするだけ)
    IEnumerator HintViews()
    {
        GameSettings.SetControlHints(true);
        foreach (int v in new[] { PortraitRunView.Side, PortraitRunView.Fold, PortraitRunView.Oblique })
        {
            PortraitRunView.Set(v);
            yield return BeginRun("swordsman", "wasteland_road");
            SetGod(true);
            yield return HtWaitShown();
            float t0 = Time.unscaledTime; int n = 0, faded = 0, shots = 0;
            while (Time.unscaledTime - t0 < 20f)
            {
                yield return null;
                if (!HtShown) continue;
                n++; if (GameManager.LastControlHintAlpha < 0.6f) faded++;
                if (Time.unscaledTime - t0 > shots * 6f + 1f && shots < 3) { Shot($"{HtOrient}_view{v}_{shots}"); shots++; }
            }
            string p = HtLayoutProblems();
            L($"[hint] view {v}: faded {faded}/{n} frames ({(n > 0 ? 100f * faded / n : 0f):F0}%) layout {(p.Length == 0 ? "ok" : p)} rect {GameManager.LastControlHintRect}");
            H(n > 0 && p.Length == 0, $"views: view {v} shows the hint beside the HUD");
            H(n > 0 && faded < n * 0.5f, $"views: view {v} is not over the character most of the time ({faded}/{n} faded)");
            SetGod(false);
            yield return EndRun();
        }
        PortraitRunView.Set(PortraitRunView.Side);
    }
}
#endif
