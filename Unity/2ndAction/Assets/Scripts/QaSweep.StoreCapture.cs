#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using UnityEngine;

// Steam のストア素材の撮影(2026-10-23): -storeCapture <dir> [-scShots a,b,...] [-scLang ja|en] [-scFfmpeg <path>]
// 撮影用ビルド(BuildStoreCapture: 開発版の透かし無し)で、実際のゲームの場面を作って 60fps で書き出す。
//  ・場面づくり: 距離ワープ / 敵やボスを目の前に置く / レベルアップ(実際の3択から選ぶ)/ 補助(製品にもある自動のジャンプ/攻撃)
//  ・映像: 毎フレームの画面を ffmpeg へ渡して raw/<shot>.mkv(劣化なし、RGB)。音: AudioRenderer で同じ時間の流れ → raw/<shot>.wav
//    音は SE/環境音だけ(-scBgm 1 で BGM/ジングルも)。紹介動画では場面が切り替わっても途切れないよう、ゲームの BGM を1本通しで重ねるため
//  ・静止画: stills/<shot>_<n>.png(撮りたい瞬間に印を付けた所)
//  ・撮影の間は開発用の表示(build の番号/DEV BUILD/TEST FILE)を出さない(StoreCapture.Clean)
// 撮る場面は SteamShots(下)。どれも製品版で普通に遊んで起きる場面(ボスは関門と同じ出し方、カードは実際の選択)
public partial class QaSweep
{
    string scFfmpeg;
    bool scRecStop, scRecBusy;
    string scStillName; // 次に書き出すフレームを静止画にも
    bool scGuideHold;   // 脱出の説明を自動で閉じない(撮る間)
    bool scMuteBgm = true;
    static readonly System.Reflection.FieldInfo ScBgmField = typeof(AudioManager).GetField("bgm", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
    static readonly System.Reflection.FieldInfo ScJingleField = typeof(AudioManager).GetField("jingleSource", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

    // BGM/ジングルの音を止める(音量の設定は変えない。AudioSource.mute だけ)
    void ScApplyBgmMute()
    {
        var am = AudioManager.Instance;
        if (am == null) return;
        if (ScBgmField?.GetValue(am) is AudioSource[] arr) foreach (var a in arr) if (a != null) a.mute = scMuteBgm;
        if (ScJingleField?.GetValue(am) is AudioSource j && j != null) j.mute = scMuteBgm;
    }
    int scStillNo;
    readonly List<string> scIndex = new List<string>();

    IEnumerator StoreCaptureMode()
    {
        StoreCapture.Clean = true;
        float w0 = 0f;
        while (GameManager.Instance == null && w0 < 10f) { yield return null; w0 += Time.unscaledDeltaTime; }
        yield return new WaitForSecondsRealtime(1.5f);
        gm = GameManager.Instance;
        bool safe = FileSaveStore.Active || MemorySaveStore.Active;
        Check(safe, "runs on a dedicated save only");
        if (!safe) yield break;
        scFfmpeg = Arg("-scFfmpeg", "ffmpeg");
        scMuteBgm = Arg("-scBgm", "0") != "1";
        string lang = Arg("-scLang", "ja");
        if (Loc.Current != lang) Loc.Set(lang, false);
        // 2026-11-01 Google Play の動画: 画面情報の表示モード(-scHud simple|standard)。撮影用の保存にだけ書く
        string hud = Arg("-scHud", "");
        if (hud == "simple") HudPrefs.SetMode(HudPrefs.Mode.Simple); else if (hud == "standard") HudPrefs.SetMode(HudPrefs.Mode.Standard);
        // 2026-11-01 Google Play の最終版(エステルのレビュー): -scNoBonus 1 = この撮影では BONUS ZONE を自然発生させない
        //  (空中コンボ/操作説明の場面に BONUS の帯が写らないように。BONUS が起きない区間は通常のプレイでもある = 仕様は変えない)
        if (Arg("-scNoBonus", "0") == "1") { BonusZone.BlockedAt = _ => true; L("[capture] bonus zones blocked for this capture"); }
        L($"[capture] screen {Screen.width}x{Screen.height} lang={Loc.Current} debugBuild={Debug.isDebugBuild} devGate={DevGate.On} audio {AudioSettings.outputSampleRate}Hz {AudioSettings.speakerMode}");
        if (Screen.height > Screen.width) L($"[capture] portrait window {Screen.width}x{Screen.height} (video x{Arg("-scVideoSuper", "1")})"); // 2026-11-01 操作説明ショート(縦)
        else Check(Screen.width == 1920 && Screen.height == 1080, $"the screen is 1920x1080 (got {Screen.width}x{Screen.height})");
        ScPrepareSave();
        System.IO.Directory.CreateDirectory(System.IO.Path.Combine(outDir, "raw"));
        System.IO.Directory.CreateDirectory(System.IO.Path.Combine(outDir, "stills"));
        string[] shots = Arg("-scShots", "run_wasteland,aerial,cards,cave,sky,gunslinger,crowd,boss").Split(',');
        foreach (var s in shots)
        {
            L($"== shot {s} ==");
            IEnumerator body = s switch
            {
                "run_wasteland" => ScRunShot(s, "swordsman", "wasteland_road", 24000f, 7, 14f),
                "run_day" => ScRunShot(s, "swordsman", "wasteland_road", 6150f, 6, 14f),
                "dual" => ScRunShot(s, "dual_blade", "wasteland_road", 38150f, 8, 12f),
                "boss_hydra" => ScBossShot(s, "ninja", "wasteland_road", 0, (int)WildBossKind.Hydra, 30150f),
                "cave" => ScRunShot(s, "ninja", "natural_cave", 18000f, 7, 14f),
                "sky" => ScRunShot(s, "mage", "sky_corridor", 18000f, 7, 14f),
                "gunslinger" => ScRunShot(s, "gunslinger", "wasteland_road", 52000f, 8, 12f),
                "noble" => ScRunShot(s, "noble_lady", "natural_cave", 33000f, 8, 12f),
                "miko" => ScRunShot(s, "miko", "sky_corridor", 41000f, 8, 12f),
                "aerial" => ScAerialShot(s, "swordsman"),
                "aerial_dual" => ScAerialShot(s, "dual_blade"),
                "crowd" => ScCrowdShot(s, "swordsman"),
                "cards" => ScCardsShot(s),
                // 2026-11-01 Google Play のスクリーンショット 8枚(1枚目だけ黒剣士、他は別のキャラ)
                "gp_run" => ScRunShot(s, "swordsman", "wasteland_road", 6150f, 6, 14f),
                "gp_boss" => ScBossShot(s, "dragon_lancer", "wasteland_road", 0, (int)WildBossKind.Cyclops, 12150f, false),
                "gp_aerial" => ScAerialShot(s, "dual_blade"),
                "gp_cards" => ScCardsShot(s, "gunslinger"),
                "gp_stage" => ScRunShot(s, "miko", "sky_corridor", 41000f, 8, 12f),
                "gp_cave" => ScRunShot(s, "fighter", "natural_cave", 18000f, 7, 12f),
                "gp_escape" => ScBossShot(s, "vampire", "wasteland_road", 0, (int)WildBossKind.Hydra, 30150f, true, 25f),
                "gp_break" => ScBossShot(s, "noble_lady", "natural_cave", 1, (int)CaveBossKind.CrystalGolem, 16150f, false),
                // 2.6km 付近(約60km/h、カメラが寄ってキャラが大きく見える)で撮り直す分
                "gp_run2" => ScRunShot(s, "swordsman", "wasteland_road", 2600f, 5, 14f),
                "gp_stage2" => ScRunShot(s, "miko", "sky_corridor", 2600f, 5, 14f),
                "gp_escape2" => ScBossShot(s, "dragon_lancer", "wasteland_road", 0, (int)WildBossKind.Cyclops, 12150f, true, 25f),
                "gp_break2" => ScBreakShot(s, "noble_lady", "wasteland_road", (int)WildBossKind.Griffin, 2600f),
                "gp_skyboss" => ScBossShot(s, "miko", "sky_corridor", 2, (int)SkyBossKind.Behemoth, 16150f, false),
                "gp_skyrun" => ScRunShot(s, "miko", "sky_corridor", 9000f, 7, 14f),
                "gp_tutorial" => ScTutorialShot(s, Arg("-scTutorialChar", "dual_blade")), // 2026-11-01 操作説明ショート(縦)
                "boss" => ScBossShot(s, "swordsman", "wasteland_road", 0, (int)WildBossKind.Cyclops, 12150f),
                "boss_cave" => ScBossShot(s, "dual_blade", "natural_cave", 1, (int)CaveBossKind.CrystalGolem, 16150f),
                "boss_sky" => ScBossShot(s, "archer", "sky_corridor", 2, (int)SkyBossKind.Behemoth, 16150f, false), // 天空は足場が細く、脱出の溜め(補助のジャンプが止まる)で落ちる
                "start" => ScStartShot(s, "swordsman"),
                "charsel" => ScCharSelectShot(s, Arg("-scCharAt", "ninja")),
                "set_auto" => ScSetAutoShot(s),
                "set_volume" => ScSetVolumeShot(s),
                "set_display" => ScSetDisplayShot(s),
                "set_portrait" => ScSetPortraitShot(s),
                "result" => ScBossShot(s, "swordsman", "wasteland_road", 0, (int)WildBossKind.Cyclops, 12150f, true, 25f), // 2026-10-23: 脱出 → RESULT(脱出成功！)の撮り直し用
                "pf_launch" => PfLaunchShot(s), // 2026-11-28 宣伝動画「スマホでの遊び方」(QaSweep.PromoFlick.cs)
                "pf_combo" => PfComboShot(s),
                "pf_land" => PfLandShot(s),
                "pf_boss" => PfBossShot(s), // 2026-11-29: 2km の関門のボス(普通に走って迎える)
                _ when s.StartsWith("t30") => T30Shot(s), // 2026-12-13 30 秒の宣伝動画(QaSweep.Promo30.cs)
                _ => PvShot(s), // 2026-11-08 X の宣伝動画(QaSweep.PromoCapture.cs)
            };
            if (body == null) { L($"[capture] unknown shot {s}"); continue; }
            yield return body;
            if (scRecBusy) yield return ScRecStop();
            System.IO.File.WriteAllLines(System.IO.Path.Combine(outDir, "index.tsv"), scIndex);
        }
        StoreCapture.Clean = false;
    }

    // ---------------------------------------------------------------- 録画
    void ScRecStart(string name) { scRecStop = false; scRecBusy = true; scFrameNow = 0; StartCoroutine(ScRecLoop(name)); }
    int scFrameNow; // 録画したコマの数(操作説明ショートの指の矢印を、後から何コマ目に重ねるか)
    IEnumerator ScRecStop() { scRecStop = true; while (scRecBusy) yield return null; }
    IEnumerator ScRecord(string name, float seconds) { ScRecStart(name); yield return new WaitForSeconds(seconds); yield return ScRecStop(); }
    void ScStill(string tag) { scStillName = tag; }

    static int ScChannels(AudioSpeakerMode m) => m switch
    {
        AudioSpeakerMode.Mono => 1, AudioSpeakerMode.Quad => 4, AudioSpeakerMode.Surround => 5,
        AudioSpeakerMode.Mode5point1 => 6, AudioSpeakerMode.Mode7point1 => 8, _ => 2,
    };

    IEnumerator ScRecLoop(string name)
    {
        string raw = System.IO.Path.Combine(outDir, "raw");
        Time.captureFramerate = 60;
        StoreCapture.Recording = true; // 2026-11-09 画面の演出も動画の時間で進める(DevGate.cs の StoreCapture.UiDelta)
        int ch = ScChannels(AudioSettings.speakerMode), rate = AudioSettings.outputSampleRate;
        var pcm = new List<short>(rate * ch * 30);
        AudioRenderer.Start();
        System.Diagnostics.Process ff = null;
        System.IO.Stream ffIn = null;
        byte[] buf = null;
        int frames = 0;
        float t0 = Time.time;
        // 2026-12-13: コマごとのプレイヤーの画面の位置(左下 0、画面に対する割合)→ raw/<name>_pos.tsv(編集でキャラを追って寄せる)
        var posLog = new System.Text.StringBuilder("frame\tx\ty\tgrounded\n");
        while (!scRecStop)
        {
            ScApplyBgmMute();
            StoreCapture.Tick();
            yield return new WaitForEndOfFrame();
            // 2026-11-01: -scVideoSuper N = 動画のコマも N 倍で撮る(縦の 608x1080 の窓 → 1216x2160。画面より高い窓は作れない)
            var tex = ScreenCapture.CaptureScreenshotAsTexture(Mathf.Max(1, int.Parse(Arg("-scVideoSuper", "1"))));
            if (ff == null)
            {
                string pix = tex.format == TextureFormat.RGB24 ? "rgb24" : tex.format == TextureFormat.ARGB32 ? "argb" : tex.format == TextureFormat.BGRA32 ? "bgra" : "rgba";
                var psi = new System.Diagnostics.ProcessStartInfo(scFfmpeg,
                    $"-y -loglevel error -f rawvideo -pix_fmt {pix} -s {tex.width}x{tex.height} -r 60 -i - -vf vflip -c:v libx264rgb -preset ultrafast -qp 0 \"{System.IO.Path.Combine(raw, name + ".mkv")}\"")
                { UseShellExecute = false, RedirectStandardInput = true, CreateNoWindow = true };
                ff = System.Diagnostics.Process.Start(psi);
                ffIn = ff.StandardInput.BaseStream;
                L($"[capture] {name}: {tex.width}x{tex.height} {tex.format} -> {pix}");
            }
            var data = tex.GetRawTextureData<byte>();
            if (buf == null || buf.Length != data.Length) buf = new byte[data.Length];
            data.CopyTo(buf);
            ffIn.Write(buf, 0, buf.Length);
            if (scStillName != null)
            {
                // 2026-10-24: -scSuper N で静止画だけ N 倍の解像度で撮る(縦画面 1080x1920 は画面より高い窓が作れないため、608x1080 の窓を2倍で)
                int sup = int.Parse(Arg("-scSuper", "1"));
                if (sup > 1)
                {
                    var big = ScreenCapture.CaptureScreenshotAsTexture(sup);
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(outDir, "stills", $"{name}_{scStillNo++:00}_{scStillName}.png"), big.EncodeToPNG());
                    L($"[capture] still x{sup}: {big.width}x{big.height}");
                    Destroy(big);
                }
                else System.IO.File.WriteAllBytes(System.IO.Path.Combine(outDir, "stills", $"{name}_{scStillNo++:00}_{scStillName}.png"), tex.EncodeToPNG());
                L($"[capture] still {name} {scStillName} @frame {frames}");
                scStillName = null;
            }
            Destroy(tex);
            int n = AudioRenderer.GetSampleCountForCaptureFrame() * ch;
            using (var ab = new NativeArray<float>(n, Allocator.Temp))
            {
                AudioRenderer.Render(ab);
                for (int i = 0; i < n; i++) pcm.Add((short)Mathf.Clamp(Mathf.RoundToInt(ab[i] * 32767f), -32768, 32767));
            }
            {
                var ppc = PlayerController.Instance; var cam = Camera.main;
                if (ppc != null && cam != null)
                {
                    var sp = cam.WorldToScreenPoint(ppc.transform.position + Vector3.up * 0.6f);
                    posLog.Append(frames).Append('\t').Append((sp.x / Screen.width).ToString("F4", System.Globalization.CultureInfo.InvariantCulture)).Append('\t')
                          .Append((sp.y / Screen.height).ToString("F4", System.Globalization.CultureInfo.InvariantCulture)).Append('\t').Append(ppc.IsGrounded ? 1 : 0).Append('\n');
                }
            }
            frames++;
            scFrameNow = frames;
        }
        AudioRenderer.Stop();
        StoreCapture.Recording = false;
        Time.captureFramerate = 0;
        if (ffIn != null) { ffIn.Flush(); ffIn.Close(); }
        if (ff != null) { ff.WaitForExit(120000); }
        ScWriteWav(System.IO.Path.Combine(raw, name + ".wav"), pcm, ch, rate);
        System.IO.File.WriteAllText(System.IO.Path.Combine(raw, name + "_pos.tsv"), posLog.ToString());
        float secs = frames / 60f;
        L($"[capture] {name}: {frames} frames ({secs:F1}s, game time {Time.time - t0:F1}s), audio {pcm.Count / (float)ch / rate:F1}s");
        Check(frames > 0, $"{name}: frames written");
        scIndex.Add($"{name}\t{frames}\t{secs:F2}");
        scRecBusy = false;
    }

    static void ScWriteWav(string path, List<short> pcm, int ch, int rate)
    {
        using (var fs = new System.IO.FileStream(path, System.IO.FileMode.Create))
        using (var bw = new System.IO.BinaryWriter(fs))
        {
            int bytes = pcm.Count * 2;
            bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); bw.Write(36 + bytes); bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
            bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt ")); bw.Write(16); bw.Write((short)1); bw.Write((short)ch); bw.Write(rate); bw.Write(rate * ch * 2); bw.Write((short)(ch * 2)); bw.Write((short)16);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("data")); bw.Write(bytes);
            foreach (var s in pcm) bw.Write(s);
        }
    }

    // ---------------------------------------------------------------- 場面づくり
    // 撮影用の保存(新規)を、遊び込んだ人の状態へ: 全体の BEST 40km 台、ガチャで集めたカードのデッキ(炎/雷/氷/風など)。
    // レベルアップの3択はデッキから出るので、新規の初期デッキ(基本のカードだけ)では製品の中盤の見た目にならない
    static readonly string[] ScDeck = { "flame_blade", "thunder_strike", "frost_edge", "wind_cutter", "chain_lightning", "inferno", "tornado", "double_attack", "attack_speed_up", "attack_up", "heart_up", "vampire" };
    void ScPrepareSave()
    {
        gm.DebugSetBestDistance(41872.6f);
        var ids = new List<string>();
        foreach (var id in ScDeck) if (CardDatabase.FindById(id) != null) { CardInventory.AddCard(id, 1, 1); ids.Add(id); }
        gm.SetDeck(ids);
        L($"[capture] save: BEST {gm.BestDistance:F0}m, deck {string.Join(",", gm.DeckCards)}");
    }

    // レベルアップ/報酬の3択から、見た目の分かりやすいカード(属性/攻撃)を選ぶ。無ければ左
    static readonly string[] ScPickPrefer = { "inferno", "tornado", "chain_lightning", "flame_blade", "thunder_strike", "frost_edge", "wind_cutter", "double_attack", "attack_speed_up", "attack_up" };
    static readonly System.Reflection.FieldInfo ScCurrentCards = typeof(RewardCardSequence).GetField("currentCardData", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
    int ScPickIndex(RewardCardSequence seq)
    {
        if (seq == null || !(ScCurrentCards?.GetValue(seq) is RewardCardData[] cards) || cards.Length == 0) return 0;
        foreach (var want in ScPickPrefer)
            for (int i = 0; i < cards.Length; i++) if (cards[i].CardId == want) return i;
        return 0;
    }

    // 撮影区間の地形: 論理 X の範囲だけ、平地の一本道(穴/坂/上下の分かれ道/空中足場なし。闘技場の地形と同じ設定を区間だけ)
    static readonly System.Reflection.FieldInfo ScRouteBranch = typeof(TerrainManager).GetField("routeBranchEnabled", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
    float ScFlatStage(float from, float length)
    {
        var tm = TerrainManager.Instance;
        float lx = FloatingOrigin.ToLogical(pc.transform.position.x);
        float a = lx + from, b = lx + from + length;
        if (tm != null)
        {
            tm.forceFlatAt = x => x >= a - 40f && x <= b;
            tm.skyAllowedAt = x => x < a - 60f || x > b;
            ScRouteBranch?.SetValue(tm, false);
            tm.SetResumeFlatZone(a - 40f, b);
        }
        return a;
    }
    // 新しいランを始め、ワープ → レベル(実際の3択から選ぶ)→ 補助 ON(製品の設定と同じ自動のジャンプ/攻撃)
    IEnumerator ScBegin(string ch, string stage, float distance, int level, bool assist = true)
    {
        // 新しい保存なので BEST が 0 m のまま → 遊び込んだ人の記録らしい値(撮る距離より先、100km 未満)
        GameManager.WriteStageBest(stage, System.Math.Round(Mathf.Clamp(distance * 1.37f + 4127.4f, 24000f, 97000f), 2));
        yield return BeginRun(ch, stage);
        stopKeepAlive = true; // HP を 990 にする試験用の保ち方は使わない(HUD の HP が不自然になる)
        SetGod(true);         // 撮影中に倒れない(被弾の見た目は出る)
        var hsa = HighSpeedAssist.Instance;
        if (hsa != null) { hsa.SetEnabled(assist); hsa.SetAutoAttack(assist); }
        if (distance > 0f) { gm.DebugWarpToDistance(distance); yield return new WaitForSeconds(0.6f); }
        var gain = typeof(GameManager).GetMethod("GainExp", NP);
        for (int k = 0; k < 40 && gm.Level < level; k++)
        {
            gain.Invoke(gm, new object[] { gm.ExpToNext + 1f });
            float w = 0f;
            while ((gm.IsLocalChoiceOpen || gm.IsRewardSequenceWaitingForSelection) && w < 8f) { yield return null; w += Time.unscaledDeltaTime; }
            yield return new WaitForSecondsRealtime(0.4f);
        }
        L($"[capture] {ch} {stage} at {gm.MaxDistance:F0}m Lv{gm.Level} speed {pc.CurrentAutoRunSpeed * 3.6f:F0}km/h");
    }

    IEnumerator ScEnd()
    {
        if (gm != null) SetGod(false);
        yield return EndRun();
    }

    // 待つ: 録画中は動画の時間(1/60 秒のフレーム)で数える。一時停止(カードの選択/説明)の間も進む。
    // 録画していない時は実時間(WaitForSeconds は一時停止の間ずっと止まるため使わない)
    IEnumerator ScWait(float seconds)
    {
        if (scRecBusy) { int n = Mathf.RoundToInt(seconds * 60f); for (int i = 0; i < n; i++) yield return null; }
        else yield return new WaitForSecondsRealtime(seconds);
    }

    // 少し先を平らな地面にする(穴/坂を作らない区間。CONTINUE の足場と同じ仕組み)。区間の始まり(論理 X)を返す
    float ScFlatAhead(float from, float length)
    {
        var tm = TerrainManager.Instance;
        float lx = FloatingOrigin.ToLogical(pc.transform.position.x);
        if (tm != null) tm.SetResumeFlatZone(lx + from, lx + from + length);
        return lx + from;
    }

    IEnumerator ScWaitReach(float logicalX, float max = 30f)
    {
        float w = 0f;
        while (FloatingOrigin.ToLogical(pc.transform.position.x) < logicalX && w < max) { yield return null; w += Time.unscaledDeltaTime; }
    }

    // 走りながら戦う(補助 ON の実際のプレイ)
    IEnumerator ScRunShot(string name, string ch, string stage, float distance, int level, float seconds)
    {
        yield return ScBegin(ch, stage, distance, level);
        yield return new WaitForSeconds(3f); // ワープ直後の生成が落ち着くまで
        ScRecStart(name);
        for (float t = 1f; t <= seconds; t += 1f)
        {
            yield return ScWait(1f); ScStill($"t{t:00}");
        }
        yield return ScRecStop();
        yield return ScEnd();
    }

    // 打ち上げ → 空中コンボ(手で入れる操作。補助は切る)。2km 付近(45km/h 前後、カメラが寄っている)の平らな所で
    IEnumerator ScAerialShot(string name, string ch)
    {
        yield return ScBegin(ch, "wasteland_road", 1900f, 5, true); // 区間までは補助 ON(穴を越える)
        var tm = TerrainManager.Instance;
        if (tm != null) tm.enemySpawnChance = 0f;
        float zone = ScFlatStage(260f, 260f);
        yield return ScWaitReach(zone + 10f);
        if (HighSpeedAssist.Instance != null) { HighSpeedAssist.Instance.SetEnabled(false); HighSpeedAssist.Instance.SetAutoAttack(false); }
        yield return HaWaitIdle();
        float d = Mathf.Clamp(pc.CurrentAutoRunSpeed * 0.9f, 6f, 14f);
        var en = HaSpawn(d, "goblin_elite");
        var en2 = HaSpawn(d + 3.0f, "goblin");
        var en3 = HaSpawn(d + 5.5f, "goblin");
        foreach (var e in new[] { en, en2, en3 }) if (e != null) { AeHp.SetValue(e, -1); HaEnsureHp.Invoke(e, null); }
        ScRecStart(name);
        float upReach = AeUpReach(), w = 0f;
        while (en != null && en.isActiveAndEnabled && en.ComboAimPoint.x - pc.transform.position.x > upReach + 1.5f && w < 3f) { yield return null; w += Time.deltaTime; }
        string[] seq = { "F", "U", "F", "F", "F", "U", "F", "F", "D", "F", "F" };
        for (int i = 0; i < seq.Length; i++)
        {
            var f = seq[i] == "U" ? PlayerController.FlickDirection.Up : seq[i] == "D" ? PlayerController.FlickDirection.Down : PlayerController.FlickDirection.Forward;
            yield return HaFlick(f);
            yield return ScWait(i == 1 || i == 5 ? 0.3f : 0.26f);
            if (i == 3 || i == 4 || i == 6 || i == 7) ScStill($"air{i}");
        }
        yield return ScWait(1.4f);
        yield return ScRecStop();
        if (tm != null) tm.enemySpawnChance = 1f;
        yield return ScEnd();
    }

    // 操作説明ショート(2026-11-01、縦): 自動で走る → 前フリックで前の敵 → 後ろフリックで後ろの敵 → 上フリックで打ち上げ →
    //  空中で前フリックを続けてコンボ → 下フリックで急降下。入力は実際の操作と同じ入口(フリックの注入)。
    //  [flick] の行(何コマ目に、どの向き)を後から読み、指と矢印の絵を映像に重ねる(ゲームには描かない)。補助(自動のジャンプ/攻撃)は切る
    IEnumerator ScTutorialShot(string name, string ch)
    {
        yield return ScBegin(ch, "wasteland_road", 1900f, 5, true);
        var tm = TerrainManager.Instance;
        if (tm != null) tm.enemySpawnChance = 0f;
        float zone = ScFlatStage(220f, 700f);
        yield return ScWaitReach(zone + 10f);
        if (HighSpeedAssist.Instance != null) { HighSpeedAssist.Instance.SetEnabled(false); HighSpeedAssist.Instance.SetAutoAttack(false); }
        yield return HaWaitIdle();
        GameManager.BlockExpGain = true; // 説明の途中でレベルアップの3択が出ないように(撮影の間だけ)
        ScRecStart(name);
        yield return ScWait(2.4f);                                   // 自動で走る
        // 前の敵: 前フリック(1発で倒れる HP)
        var e1 = HaSpawn(Mathf.Clamp(pc.CurrentAutoRunSpeed * 0.9f, 7f, 14f), "goblin");
        if (e1 != null) AeHp.SetValue(e1, 1);
        yield return TutWaitAhead(e1, 2.2f, 4f);
        yield return TutFlick(PlayerController.FlickDirection.Forward);
        yield return ScWait(2.4f);
        // 後ろの敵: 走り抜けた直後の敵へ後ろフリック
        var e2 = HaSpawn(-1.6f, "goblin");
        if (e2 != null) AeHp.SetValue(e2, 1);
        yield return ScWait(0.15f);
        yield return TutFlick(PlayerController.FlickDirection.Backward);
        yield return ScWait(2.4f);
        // 上フリック: 敵の近くでジャンプ → 打ち上げ。空中で前フリックを続ける → 下フリックで急降下
        var en = HaSpawn(Mathf.Clamp(pc.CurrentAutoRunSpeed * 0.9f, 7f, 14f), "goblin_elite");
        if (en != null) { AeHp.SetValue(en, -1); HaEnsureHp.Invoke(en, null); }
        yield return TutWaitAhead(en, AeUpReach() + 1.2f, 4f);
        yield return TutFlick(PlayerController.FlickDirection.Up);
        yield return ScWait(0.32f);
        for (int i = 0; i < 5; i++) { yield return TutFlick(PlayerController.FlickDirection.Forward); yield return ScWait(0.27f); }
        yield return ScWait(0.3f);
        yield return TutFlick(PlayerController.FlickDirection.Down);
        yield return ScWait(1.0f);
        ScStill("tutorial_end");
        yield return ScWait(2.4f);
        yield return ScRecStop();
        GameManager.BlockExpGain = false;
        if (tm != null) tm.enemySpawnChance = 1f;
        yield return ScEnd();
    }
    IEnumerator TutFlick(PlayerController.FlickDirection f)
    {
        L($"[flick] {f} frame {scFrameNow} grounded {pc.IsGrounded}");
        yield return HaFlick(f);
    }
    IEnumerator TutWaitAhead(EnemyController en, float within, float max)
    {
        float w = 0f;
        while (en != null && en.isActiveAndEnabled && (en.transform.position.x - pc.transform.position.x) * HaFacing() > within && w < max) { yield return null; w += Time.deltaTime; }
    }

    // まとめて吹き飛ばす: 平らな所で敵の群れへ(補助 ON、レベルアップで取った追加攻撃つき)
    IEnumerator ScCrowdShot(string name, string ch)
    {
        yield return ScBegin(ch, "wasteland_road", 2500f, 9);
        float zone = ScFlatStage(260f, 300f);
        yield return ScWaitReach(zone + 10f);
        float ahead = Mathf.Clamp(pc.CurrentAutoRunSpeed * 1.2f, 10f, 22f);
        for (int i = 0; i < 7; i++)
        {
            var e = HaSpawn(ahead + i * 1.2f, i % 3 == 0 ? "goblin_elite" : "goblin");
            if (e != null) { AeHp.SetValue(e, -1); HaEnsureHp.Invoke(e, null); var sb = e.GetComponent<EnemySpecialBehavior>(); if (sb != null) sb.enabled = true; }
        }
        ScRecStart(name);
        for (int i = 0; i < 8; i++) { yield return ScWait(0.35f); if (i >= 2) ScStill($"c{i}"); }
        yield return ScWait(2.2f);
        yield return ScRecStop();
        yield return ScEnd();
    }

    // レベルアップの3択(実際の選択画面)。選んで閉じるまで
    IEnumerator ScCardsShot(string name, string ch = "swordsman")
    {
        yield return ScBegin(ch, "wasteland_road", 14000f, 4);
        yield return new WaitForSeconds(2f);
        autoPickHold = true;
        ScRecStart(name);
        yield return ScWait(1.5f);
        typeof(GameManager).GetMethod("GainExp", NP).Invoke(gm, new object[] { gm.ExpToNext + 1f });
        float w = 0f;
        while (!gm.IsRewardSequenceWaitingForSelection && w < 6f) { yield return null; w += Time.unscaledDeltaTime; }
        yield return ScWait(1.0f);
        ScStill("choice");
        var seq = FindFirstObjectByType<RewardCardSequence>();
        int pick = ScPickIndex(seq);
        L($"[capture] cards: pick #{pick}");
        yield return ScWait(1.0f);
        if (seq != null) seq.OnCardClicked(pick);
        yield return ScWait(0.7f);
        ScStill("picked");
        yield return ScWait(0.6f);
        if (seq != null) seq.OnCardClicked(pick);
        yield return ScWait(2.5f);
        yield return ScRecStop();
        autoPickHold = false;
        yield return ScEnd();
    }

    // ボス戦: 関門と同じ出し方(BossManager の関門の生成)。撃破 → 報酬 → 脱出の説明 → 長押しで脱出 → RESULT
    // 関門は 1km ごと。次の関門の前に脱出まで終えるよう、関門の直後から始める
    IEnumerator ScBossShot(string name, string ch, string stage, int family, int kind, float distance, bool escape = true, float killAfter = 0f)
    {
        yield return ScBegin(ch, stage, distance, 10);
        yield return new WaitForSeconds(1.5f);
        var bm = FindFirstObjectByType<BossManager>();
        if (bm == null) { L("[capture] no BossManager"); yield return ScEnd(); yield break; }
        // 脱出と RESULT だけを撮る時は、戦いの間も平らな所(穴に落ちて失敗にならない)。先の地形は作り済みなので、平らな区間に入ってから呼ぶ
        if (killAfter > 0f) yield return ScWaitReach(ScFlatStage(160f, 1300f));
        bm.DebugSpawnBossForTest(family, kind);
        yield return null;
        autoPickHold = true;
        scGuideHold = true;
        ScRecStart(name + "_fight");
        float t = 0f;
        int stills = 0;
        while (t < 120f)
        {
            yield return ScWait(0.5f); t += 0.5f;
            if (t >= 2f && stills < 12 && Mathf.Repeat(t, 2f) < 0.25f) { ScStill($"t{t:00}"); stills++; }
            bool alive = GameObject.FindGameObjectsWithTag("Boss").Any(o => o.activeInHierarchy);
            if (!alive || gm.IsRewardSequenceWaitingForSelection || gm.IsGameOver) break;
            // killAfter: 脱出と RESULT だけを撮る時、戦いが長引いたら撃破の演出つきで倒す(戦いの場面には使わない)
            if (killAfter > 0f && t >= killAfter && Mathf.Repeat(t, 2f) < 0.25f)
                foreach (var bb in FindObjectsByType<WildBossBase>(FindObjectsSortMode.None)) if (bb != null && !bb.IsDead && bb.isActiveAndEnabled && !bb.IsEntering) bb.DebugKillWithAttack(BossFinalAttack.Forward);
        }
        L($"[capture] {name}: boss fight {t:F1}s, boss alive={GameObject.FindGameObjectsWithTag("Boss").Any(o => o.activeInHierarchy)} at {gm.MaxDistance:F0}m");
        // 撃破の演出 → 報酬の選択
        float w = 0f;
        while (!gm.IsRewardSequenceWaitingForSelection && w < 12f) { yield return ScWait(0.1f); w += 0.1f; }
        yield return ScWait(1.2f);
        ScStill("reward");
        var seq = FindFirstObjectByType<RewardCardSequence>();
        int pick = ScPickIndex(seq);
        if (seq != null) { seq.OnCardClicked(pick); yield return ScWait(0.6f); seq.OnCardClicked(pick); }
        yield return ScWait(0.6f);
        autoPickHold = false; // この後のレベルアップ(撃破の EXP)は自動で選ぶ
        // 初めての脱出の説明(製品でも初めての1回だけ出る)
        w = 0f;
        while (!FirstRunGuide.Open && w < 6f) { yield return ScWait(0.1f); w += 0.1f; }
        if (FirstRunGuide.Open)
        {
            yield return ScWait(1.2f);
            ScStill("escape_guide");
            yield return ScWait(1.8f);
            FirstRunGuideDebug.Answer(0);
        }
        scGuideHold = false;
        yield return ScRecStop();
        if (!escape) { yield return ScEnd(); yield break; }
        // 平らな所で長押し → 脱出 → RESULT(脱出の溜めの間は補助のジャンプが止まるので、穴の無い所で)
        float zone = ScFlatAhead(90f, 220f);
        yield return ScWaitReach(zone);
        L($"[capture] escape from {gm.MaxDistance:F0}m (available={gm.EscapeAvailable})");
        ScRecStart(name + "_escape");
        yield return ScWait(0.8f);
        for (int f = 0; f < 60 * 4 && !gm.IsGameOver; f++)
        {
            GameInput.Inject(GameAction.Hold);
            if (f == 60 * 2) ScStill("escape_hold");
            yield return null;
        }
        w = 0f;
        while (!gm.IsGameOver && w < 8f) { yield return ScWait(0.1f); w += 0.1f; }
        L($"[capture] escape: game over={gm.IsGameOver}");
        yield return ScWait(2.5f);
        ScStill("result");
        yield return ScWait(1.0f);
        yield return ScRecStop();
        yield return ScEnd();
    }

    // BREAK の見せ場(2026-11-01、Google Play): ボス戦の途中で崩し(BREAK)を起こし、その間の連続攻撃を撮る。
    // BREAK は通常のプレイでも崩しのゲージが溜まると起きる。撮影の時間に収めるため、ゲージを満たす時刻だけを決めている(性能は変えない)
    IEnumerator ScBreakShot(string name, string ch, string stage, int kind, float distance)
    {
        yield return ScBegin(ch, stage, distance, 5);
        yield return new WaitForSeconds(1.5f);
        var bm = FindFirstObjectByType<BossManager>();
        if (bm == null) { L("[capture] no BossManager"); yield return ScEnd(); yield break; }
        bm.DebugSpawnBossForTest(0, kind);
        autoPickHold = true; scGuideHold = true;
        ScRecStart(name);
        float t = 0f; bool broke = false;
        while (t < 30f)
        {
            yield return ScWait(0.5f); t += 0.5f;
            var boss = FindObjectsByType<WildBossBase>(FindObjectsSortMode.None).FirstOrDefault(b => b != null && b.isActiveAndEnabled && !b.IsDead && !b.IsEntering);
            if (boss == null) { if (t > 8f) break; continue; }
            if (!broke && t >= 6f) { boss.DebugBreak(); broke = true; L($"[capture] {name}: BREAK at {t:F1}s"); }
            if (broke && Mathf.Repeat(t, 1f) < 0.25f) ScStill($"b{t:00}");
            if (broke && t >= 16f) break;
        }
        yield return ScRecStop();
        autoPickHold = false; scGuideHold = false;
        yield return ScEnd();
    }

    // 出発(カウントダウン → 走り出し)
    // キャラ選択(2026-10-24、Google Play のスクリーンショット): ホームからキャラ選択を開き、カルーセルの真ん中のキャラを選んだ所
    IEnumerator ScCharSelectShot(string name, string ch)
    {
        float w = 0f;
        while ((GameManager.Instance == null || GameManager.Instance.HasStarted) && w < 10f) { yield return null; w += Time.unscaledDeltaTime; }
        gm = GameManager.Instance;
        UnlockRules.DevUnlockAll = Arg("-scAllChars", "1") == "1"; // 撮影用の保存: 全員を選べる状態(鍵の絵を出さない)
        yield return new WaitForSecondsRealtime(1.5f);
        var ui = gm.characterSelectUI != null ? gm.characterSelectUI : FindFirstObjectByType<CharacterSelectUI>(FindObjectsInactive.Include);
        Check(ui != null, "charsel: the character select screen exists");
        if (ui == null) yield break;
        ScRecStart(name);
        yield return ScWait(0.5f);
        gm.OpenCharacterSelect(); // ホームのボタンと同じ入口(画面の切り替え → 開く)
        yield return ScWait(1.6f);
        int idx = -1;
        var all = CharacterDatabase.AllCharacters;
        for (int i = 0; i < all.Count; i++) if (all[i].characterId == ch) { idx = i; break; }
        if (idx >= 0) ui.DebugSelectAndCenter(idx);
        yield return ScWait(1.5f);
        ScStill("charsel");
        yield return ScWait(1.0f);
        yield return ScRecStop();
        gm.CloseCharacterSelect();
        yield return new WaitForSecondsRealtime(1.0f);
    }

    IEnumerator ScStartShot(string name, string ch)
    {
        float w = 0f;
        while ((GameManager.Instance == null || GameManager.Instance.HasStarted) && w < 10f) { yield return null; w += Time.unscaledDeltaTime; }
        gm = GameManager.Instance;
        gm.SetSelectedCharacter(ch);
        gm.SetSelectedStage("wasteland_road");
        ScRecStart(name);
        typeof(GameManager).GetMethod("StartGame", NP).Invoke(gm, null);
        yield return new WaitForSeconds(7f);
        yield return ScRecStop();
        pc = PlayerController.Instance;
        yield return EndRun();
    }
}
#endif
